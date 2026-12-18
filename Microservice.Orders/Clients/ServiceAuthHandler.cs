using System.Net.Http.Headers;

namespace Microservice.Orders.Clients;

// Adds Orders' service token to every request made through the HttpClient it is attached to. Used for calls to Products.
public class ServiceAuthHandler(ServiceTokenProvider tokens) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var token = await tokens.GetTokenAsync(cancellationToken);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await base.SendAsync(request, cancellationToken);
    }
}
