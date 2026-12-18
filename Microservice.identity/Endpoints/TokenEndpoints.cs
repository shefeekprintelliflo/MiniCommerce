using System.Security.Cryptography;
using System.Text;
using Microservice.identity.Options;
using Microservice.identity.Services;

namespace Microservice.identity.Endpoints;

// OAuth 2.0 client credentials grant (RFC 6749, section 4.4). A service sends its client id and secret and gets a token for itself.
// The request is form-encoded and errors use the RFC's error names.
public static class TokenEndpoints
{
    public static IEndpointRouteBuilder MapTokenEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/auth/token", async Task<IResult> (
            HttpRequest httpRequest,
            Dictionary<string, ServiceClientOptions> clients,
            TokenService tokens) =>
        {
            var form = await httpRequest.ReadFormAsync();

            if (form["grant_type"].ToString() != "client_credentials")
            {
                return OAuthError(StatusCodes.Status400BadRequest, "unsupported_grant_type");
            }

            var clientId = form["client_id"].ToString();
            var secret = form["client_secret"].ToString();

            // Same answer for an unknown client and a wrong secret, so the response does not reveal which client ids exist.
            if (!clients.TryGetValue(clientId, out var client) || !SecretMatches(client.Secret, secret))
            {
                return OAuthError(StatusCodes.Status401Unauthorized, "invalid_client");
            }

            // No scope parameter means every scope this client is allowed.
            var requested = form["scope"].ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var granted = requested.Length == 0 ? client.Scopes.ToArray() : requested;
            if (granted.Any(scope => !client.Scopes.Contains(scope)))
            {
                return OAuthError(StatusCodes.Status400BadRequest, "invalid_scope");
            }

            var token = tokens.IssueServiceToken(clientId, granted);
            return Results.Ok(new
            {
                access_token = token,
                token_type = "Bearer",
                expires_in = (int)TokenService.ServiceTokenLifetime.TotalSeconds
            });
        }).AllowAnonymous();

        return app;
    }

    private static IResult OAuthError(int status, string error) =>
        Results.Json(new { error }, statusCode: status);

    // Compares the secrets in constant time so the response time does not reveal how much of a secret matched.
    private static bool SecretMatches(string expected, string actual) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(actual));
}
