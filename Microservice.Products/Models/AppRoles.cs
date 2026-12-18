namespace Microservice.Products.Models;

// Role names issued by Microservice.identity in the "role" claim.
public static class AppRoles
{
    public const string Admin = "Admin";
    public const string Customer = "Customer";
}

// Named authorization policies. Registered in Program.cs.
public static class AuthPolicies
{
    public const string AdminOnly = "AdminOnly";

    // Service-to-service: only a client credentials token from Microservice.identity that was granted "products.reserve".
    public const string ReserveStock = "ReserveStock";
}

// Scopes carried in the "scope" claim of service tokens issued by Microservice.identity.
public static class AppScopes
{
    public const string ProductsReserve = "products.reserve";
}
