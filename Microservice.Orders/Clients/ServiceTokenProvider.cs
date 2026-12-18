using System.Text.Json.Serialization;
using Microservice.Orders.Options;
using Microsoft.Extensions.Options;

namespace Microservice.Orders.Clients;

// Gets Orders' own access token from Microservice.identity (client credentials grant) and caches it until shortly before it expires.
// Concurrent callers wait on one request instead of each asking identity for a token.
public class ServiceTokenProvider(IHttpClientFactory httpClientFactory, IOptions<ServiceAuthOptions> options)
{
    // Renew this long before expiry so a token does not run out while a request is in flight.
    private static readonly TimeSpan RenewBeforeExpiry = TimeSpan.FromMinutes(1);

    private readonly SemaphoreSlim gate = new(1, 1);
    private CachedToken? cached;

    public async Task<string> GetTokenAsync(CancellationToken cancellationToken)
    {
        var current = cached;
        if (current is not null && DateTime.UtcNow < current.ExpiresAtUtc - RenewBeforeExpiry)
        {
            return current.Value;
        }

        await gate.WaitAsync(cancellationToken);
        try
        {
            // Another caller may have renewed the token while this one waited.
            current = cached;
            if (current is not null && DateTime.UtcNow < current.ExpiresAtUtc - RenewBeforeExpiry)
            {
                return current.Value;
            }

            var fresh = await RequestAsync(cancellationToken);
            cached = fresh;
            return fresh.Value;
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<CachedToken> RequestAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var http = httpClientFactory.CreateClient("identity");

        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = settings.ClientId,
            ["client_secret"] = settings.ClientSecret
        });

        using var response = await http.PostAsync("/api/auth/token", form, cancellationToken);
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<ServiceTokenResponse>(cancellationToken)
            ?? throw new InvalidOperationException("Identity returned an empty token response.");

        return new CachedToken(body.AccessToken, DateTime.UtcNow.AddSeconds(body.ExpiresIn));
    }

    private sealed record CachedToken(string Value, DateTime ExpiresAtUtc);

    private sealed record ServiceTokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);
}
