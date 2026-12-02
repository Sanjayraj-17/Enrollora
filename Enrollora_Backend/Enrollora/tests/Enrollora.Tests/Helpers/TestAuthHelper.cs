using System.IdentityModel.Tokens.Jwt;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace Enrollora.Tests.Helpers;

/// <summary>
/// Provides isolated test-only JWT settings, token generation, and ClaimsPrincipal helpers.
/// Never uses production or development secrets.
/// </summary>
public static class TestAuthHelper
{
    public const string TestJwtKey = "Enrollora_Test_Only_Signing_Key_For_Automated_Tests_2026_64Bytes!";
    public const string TestIssuer = "Enrollora.Tests.Api";
    public const string TestAudience = "Enrollora.Tests.Client";

    public static IConfiguration BuildJwtConfiguration(int expiryMinutes = 60) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = TestJwtKey,
                ["Jwt:Issuer"] = TestIssuer,
                ["Jwt:Audience"] = TestAudience,
                ["Jwt:ExpiryMinutes"] = expiryMinutes.ToString()
            })
            .Build();

    public static TokenService CreateTokenService(int expiryMinutes = 60) =>
        new(BuildJwtConfiguration(expiryMinutes));

    public static string GenerateToken(
        string userId,
        string name,
        string email,
        string role,
        DateTime? expiresOverride = null,
        string? signingKeyOverride = null)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKeyOverride ?? TestJwtKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId),
            new Claim(ClaimTypes.Name, name),
            new Claim(ClaimTypes.Email, email),
            new Claim(ClaimTypes.Role, role)
        };

        var expires = expiresOverride ?? DateTime.UtcNow.AddMinutes(60);
        var notBefore = expires <= DateTime.UtcNow ? expires.AddMinutes(-5) : DateTime.UtcNow.AddMinutes(-1);

        var token = new JwtSecurityToken(
            issuer: TestIssuer,
            audience: TestAudience,
            claims: claims,
            notBefore: notBefore,
            expires: expires,
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public static string GenerateExpiredToken(string userId, string name, string email, string role) =>
        GenerateToken(userId, name, email, role, expiresOverride: DateTime.UtcNow.AddMinutes(-10));

    public static ClaimsPrincipal CreatePrincipal(string userId, string role, string email = "user@test.local", string name = "Test User")
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId),
            new Claim(ClaimTypes.Name, name),
            new Claim(ClaimTypes.Email, email),
            new Claim(ClaimTypes.Role, role)
        };
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "TestBearer"));
    }

    public static ControllerContext CreateControllerContext(string userId, string role, string email = "user@test.local", string name = "Test User") =>
        new()
        {
            HttpContext = new DefaultHttpContext
            {
                User = CreatePrincipal(userId, role, email, name)
            }
        };

    public static void AttachBearerToken(HttpClient client, string token) =>
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
}
