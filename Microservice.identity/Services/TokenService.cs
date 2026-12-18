using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microservice.identity.Models;
using Microservice.identity.Options;
using Microservice.identity.Repositories;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Microservice.identity.Services;

// Issues short-lived access tokens and the refresh tokens that renew them. Also issues tokens for services (client credentials).
public class TokenService(IOptions<JwtOptions> jwtOptions, IRefreshTokenRepository refreshTokens)
{
    private static readonly TimeSpan AccessLifetime = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan RefreshLifetime = TimeSpan.FromDays(7);

    // Service tokens are short because a service asks for a new one whenever it needs it.
    public static readonly TimeSpan ServiceTokenLifetime = TimeSpan.FromMinutes(10);

    private const string RoleClaimType = "role";
    private const string ScopeClaimType = "scope";

    // Creates a new access token and a new refresh token. Only the refresh token's hash is saved.
    public async Task<AuthResponse> IssueAsync(AppUser user, IEnumerable<string> roles, CancellationToken cancellationToken = default)
    {
        var accessExpires = DateTime.UtcNow.Add(AccessLifetime);
        var accessToken = CreateAccessToken(user, roles, accessExpires);

        var rawRefreshToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var refreshExpires = DateTime.UtcNow.Add(RefreshLifetime);

        await refreshTokens.AddAsync(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = HashRefreshToken(rawRefreshToken),
            CreatedAtUtc = DateTime.UtcNow,
            ExpiresAtUtc = refreshExpires
        }, cancellationToken);

        return new AuthResponse(accessToken, accessExpires, rawRefreshToken, refreshExpires);
    }

    // Token for a service. The subject is the client id. There is no email or role, only the scopes that were granted.
    public string IssueServiceToken(string clientId, IEnumerable<string> scopes)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, clientId),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        // One "scope" claim per scope. Services check them with RequireClaim("scope", "<name>").
        claims.AddRange(scopes.Select(scope => new Claim(ScopeClaimType, scope)));

        return Sign(claims, DateTime.UtcNow.Add(ServiceTokenLifetime));
    }

    // Lookups compare hashes, so the raw token is never stored and a database leak does not expose live tokens.
    public static string HashRefreshToken(string rawToken) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));

    private string CreateAccessToken(AppUser user, IEnumerable<string> roles, DateTime expires)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        // One "role" claim per role. The bearer middleware maps these to ClaimTypes.Role for policies and [Authorize(Roles)].
        claims.AddRange(roles.Select(role => new Claim(RoleClaimType, role)));

        return Sign(claims, expires);
    }

    private string Sign(IEnumerable<Claim> claims, DateTime expires)
    {
        var jwt = jwtOptions.Value;
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey));
        var token = new JwtSecurityToken(
            issuer: jwt.Issuer,
            audience: jwt.Audience,
            claims: claims,
            expires: expires,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
