namespace Microservice.identity.Options;

// One entry per service allowed to use the client credentials grant. Bound from the "ServiceClients" section, keyed by client id.
public class ServiceClientOptions
{
    // Shared secret the calling service sends as client_secret. Set it per environment (user secrets, env var, or .env in Docker).
    public string Secret { get; set; } = string.Empty;

    // Scopes this client may ask for. Any other scope in a request is refused.
    public List<string> Scopes { get; set; } = [];
}
