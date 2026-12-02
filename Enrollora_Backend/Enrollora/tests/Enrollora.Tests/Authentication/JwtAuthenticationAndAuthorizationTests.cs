using Enrollora.Tests.Fixtures;
using Enrollora.Tests.Helpers;

namespace Enrollora.Tests.Authentication;

public class JwtAuthenticationAndAuthorizationTests(EnrolloraWebApplicationFactory factory)
    : IClassFixture<EnrolloraWebApplicationFactory>
{
    [Theory]
    [InlineData("GET", "/api/students")]
    [InlineData("GET", "/api/students/1")]
    [InlineData("GET", "/api/students/me")]
    [InlineData("PUT", "/api/students/me")]
    [InlineData("PUT", "/api/students/1")]
    [InlineData("PUT", "/api/students/1/approve")]
    [InlineData("PUT", "/api/students/1/reject")]
    [InlineData("DELETE", "/api/students/1")]
    [InlineData("GET", "/api/courses")]
    [InlineData("GET", "/api/courses/1")]
    [InlineData("POST", "/api/courses")]
    [InlineData("PUT", "/api/courses/1")]
    [InlineData("DELETE", "/api/courses/1")]
    [InlineData("GET", "/api/enrollments")]
    [InlineData("GET", "/api/enrollments/my")]
    [InlineData("GET", "/api/enrollments/student/1")]
    [InlineData("GET", "/api/enrollments/course/1")]
    [InlineData("POST", "/api/enrollments")]
    [InlineData("POST", "/api/enrollments/1/cancellation-request")]
    [InlineData("GET", "/api/cancellation-requests")]
    [InlineData("GET", "/api/cancellation-requests/my")]
    [InlineData("PUT", "/api/cancellation-requests/1/approve")]
    [InlineData("PUT", "/api/cancellation-requests/1/reject")]
    [InlineData("GET", "/api/dashboard/summary")]
    public async Task ProtectedEndpoints_WithoutToken_Return401Unauthorized(string method, string url)
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), url);

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_WithMalformedJwt_Returns401Unauthorized()
    {
        using var client = factory.CreateClient();
        TestAuthHelper.AttachBearerToken(client, "not.a.valid.jwt.token");

        var response = await client.GetAsync("/api/courses");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_WithInvalidSignatureJwt_Returns401Unauthorized()
    {
        using var client = factory.CreateClient();
        var forgedToken = TestAuthHelper.GenerateToken(
            "1",
            "Forged Admin",
            "forged@test.edu",
            "Administrator",
            signingKeyOverride: "Wrong_Signing_Key_Used_By_Attacker_That_Must_Fail_Validation_2026!");

        TestAuthHelper.AttachBearerToken(client, forgedToken);

        var response = await client.GetAsync("/api/dashboard/summary");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_WithExpiredJwt_Returns401Unauthorized()
    {
        using var client = factory.CreateClient();
        var expiredToken = TestAuthHelper.GenerateExpiredToken(
            "1",
            "Expired Admin",
            "expired@test.edu",
            "Administrator");

        TestAuthHelper.AttachBearerToken(client, expiredToken);

        var response = await client.GetAsync("/api/dashboard/summary");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("GET", "/api/students")]
    [InlineData("GET", "/api/students/1")]
    [InlineData("PUT", "/api/students/1")]
    [InlineData("PUT", "/api/students/1/approve")]
    [InlineData("PUT", "/api/students/1/reject")]
    [InlineData("DELETE", "/api/students/1")]
    [InlineData("POST", "/api/courses")]
    [InlineData("PUT", "/api/courses/1")]
    [InlineData("DELETE", "/api/courses/1")]
    [InlineData("GET", "/api/enrollments")]
    [InlineData("GET", "/api/enrollments/student/1")]
    [InlineData("GET", "/api/enrollments/course/1")]
    [InlineData("GET", "/api/cancellation-requests")]
    [InlineData("PUT", "/api/cancellation-requests/1/approve")]
    [InlineData("PUT", "/api/cancellation-requests/1/reject")]
    [InlineData("GET", "/api/dashboard/summary")]
    public async Task AdminOnlyEndpoints_WhenCalledByStudent_Return403Forbidden(string method, string url)
    {
        using var client = factory.CreateClient();
        var studentToken = TestAuthHelper.GenerateToken("1", "Student User", "student@test.edu", "Student");
        TestAuthHelper.AttachBearerToken(client, studentToken);

        using var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (method is "POST" or "PUT")
        {
            request.Content = JsonContent.Create(new { });
        }

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData("GET", "/api/students/me")]
    [InlineData("PUT", "/api/students/me")]
    [InlineData("GET", "/api/enrollments/my")]
    [InlineData("POST", "/api/enrollments")]
    [InlineData("POST", "/api/enrollments/1/cancellation-request")]
    [InlineData("GET", "/api/cancellation-requests/my")]
    public async Task StudentOnlyEndpoints_WhenCalledByAdministrator_Return403Forbidden(string method, string url)
    {
        using var client = factory.CreateClient();
        var adminToken = TestAuthHelper.GenerateToken("1", "Admin User", "admin@test.edu", "Administrator");
        TestAuthHelper.AttachBearerToken(client, adminToken);

        using var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (method is "POST" or "PUT")
        {
            request.Content = JsonContent.Create(new { });
        }

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task SharedCoursesEndpoint_AllowsBothAdministratorAndStudent()
    {
        await factory.ResetDatabaseAsync();
        using var client = factory.CreateClient();

        TestAuthHelper.AttachBearerToken(client, TestAuthHelper.GenerateToken("1", "Admin", "admin@test.edu", "Administrator"));
        var adminResponse = await client.GetAsync("/api/courses");
        Assert.Equal(HttpStatusCode.OK, adminResponse.StatusCode);

        TestAuthHelper.AttachBearerToken(client, TestAuthHelper.GenerateToken("1", "Student", "student@test.edu", "Student"));
        var studentResponse = await client.GetAsync("/api/courses");
        Assert.Equal(HttpStatusCode.OK, studentResponse.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_WithUnknownRole_Returns403Forbidden()
    {
        using var client = factory.CreateClient();
        var unknownRoleToken = TestAuthHelper.GenerateToken("99", "Guest", "guest@test.edu", "Guest");
        TestAuthHelper.AttachBearerToken(client, unknownRoleToken);

        var response = await client.GetAsync("/api/courses");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
