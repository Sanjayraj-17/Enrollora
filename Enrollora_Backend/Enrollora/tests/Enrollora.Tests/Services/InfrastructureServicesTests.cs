using System.IdentityModel.Tokens.Jwt;
using Enrollora.Tests.Helpers;
using Microsoft.Extensions.Configuration;

namespace Enrollora.Tests.Services;

public class InfrastructureServicesTests
{
    [Fact]
    public void PasswordHasher_Hash_GeneratesSaltedHashDifferentFromPlaintext()
    {
        var hasher = new PasswordHasher();

        var hash1 = hasher.Hash("StrongPass@2026");
        var hash2 = hasher.Hash("StrongPass@2026");

        Assert.False(string.IsNullOrWhiteSpace(hash1));
        Assert.NotEqual("StrongPass@2026", hash1);
        Assert.NotEqual(hash1, hash2);
    }

    [Fact]
    public void PasswordHasher_Verify_ReturnsTrueForMatchingPasswordAndFalseForMismatch()
    {
        var hasher = new PasswordHasher();
        var hash = hasher.Hash("StrongPass@2026");

        Assert.True(hasher.Verify(hash, "StrongPass@2026"));
        Assert.False(hasher.Verify(hash, "WrongPass@2026"));
    }

    [Fact]
    public void TokenService_CreateToken_EmbedsExpectedClaimsAndMetadata()
    {
        var service = TestAuthHelper.CreateTokenService(expiryMinutes: 90);

        var response = service.CreateToken("17", "Rohan Verma", "rohan@test.edu", "Student");

        Assert.False(string.IsNullOrWhiteSpace(response.Token));
        Assert.Equal("Student", response.Role);
        Assert.Equal("Rohan Verma", response.Name);
        Assert.Equal("rohan@test.edu", response.Email);
        Assert.True(response.ExpiresAt > DateTime.UtcNow.AddMinutes(85));

        var parsed = new JwtSecurityTokenHandler().ReadJwtToken(response.Token);
        Assert.Equal(TestAuthHelper.TestIssuer, parsed.Issuer);
        Assert.Contains(TestAuthHelper.TestAudience, parsed.Audiences);
        Assert.Equal("17", parsed.Claims.First(c => c.Type == ClaimTypes.NameIdentifier).Value);
        Assert.Equal("Rohan Verma", parsed.Claims.First(c => c.Type == ClaimTypes.Name).Value);
        Assert.Equal("rohan@test.edu", parsed.Claims.First(c => c.Type == ClaimTypes.Email).Value);
        Assert.Equal("Student", parsed.Claims.First(c => c.Type == ClaimTypes.Role).Value);
    }

    [Fact]
    public void TokenService_CreateToken_WhenExpiryInvalid_DefaultsTo120Minutes()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = TestAuthHelper.TestJwtKey,
                ["Jwt:Issuer"] = TestAuthHelper.TestIssuer,
                ["Jwt:Audience"] = TestAuthHelper.TestAudience,
                ["Jwt:ExpiryMinutes"] = "not-a-number"
            })
            .Build();

        var service = new TokenService(config);
        var response = service.CreateToken("1", "Admin", "admin@test.edu", "Administrator");

        Assert.True(response.ExpiresAt > DateTime.UtcNow.AddMinutes(115));
        Assert.True(response.ExpiresAt <= DateTime.UtcNow.AddMinutes(121));
    }
}
