using Enrollora.Tests.Helpers;
using Microsoft.AspNetCore.Authorization;

namespace Enrollora.Tests.Controllers;

public class CancellationRequestsControllerTests
{
    private readonly Mock<ICancellationRequestService> _service = new();

    private CancellationRequestsController CreateSut(ClaimsPrincipal? user = null)
    {
        var controller = new CancellationRequestsController(_service.Object);
        if (user is not null)
        {
            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = user }
            };
        }
        return controller;
    }

    [Fact]
    public async Task GetAll_DelegatesToService()
    {
        var query = new CancellationQuery();
        var expected = new PagedResult<CancellationResponse>([], 1, 10, 0, 0);
        _service.Setup(s => s.GetAllAsync(query, It.IsAny<CancellationToken>())).ReturnsAsync(expected);

        var result = await CreateSut().GetAll(query, CancellationToken.None);

        Assert.Equal(expected, result);
    }

    [Fact]
    public async Task GetMine_UsesCurrentStudentIdClaim()
    {
        var query = new CancellationQuery();
        var expected = new PagedResult<CancellationResponse>([], 1, 10, 0, 0);
        _service.Setup(s => s.GetMineAsync(19, query, It.IsAny<CancellationToken>())).ReturnsAsync(expected);

        var result = await CreateSut(TestAuthHelper.CreatePrincipal("19", "Student")).GetMine(query, CancellationToken.None);

        Assert.Equal(expected, result);
    }

    [Fact]
    public async Task GetMine_WhenClaimMissing_ThrowsUnauthorizedAccessException()
    {
        var controller = CreateSut(new ClaimsPrincipal(new ClaimsIdentity()));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            controller.GetMine(new CancellationQuery(), CancellationToken.None));
    }

    [Fact]
    public async Task Create_Returns201CreatedWithCancellationResponse()
    {
        var req = new CreateCancellationRequest { Reason = "Clash" };
        var expected = new CancellationResponse(1, 5, 19, "Neha", "neha@test.edu", "Cloud", "Clash", CancellationStatus.Pending, DateTime.UtcNow, null, null);
        _service.Setup(s => s.CreateAsync(19, 5, req, It.IsAny<CancellationToken>())).ReturnsAsync(expected);

        var result = await CreateSut(TestAuthHelper.CreatePrincipal("19", "Student")).Create(5, req, CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status201Created, objectResult.StatusCode);
        Assert.Equal(expected, objectResult.Value);
    }

    [Fact]
    public async Task Approve_CallsReviewAsyncWithTrue()
    {
        var req = new ReviewCancellationRequest { AdminRemarks = "Approved" };
        var expected = new CancellationResponse(2, 5, 19, "Neha", "neha@test.edu", "Cloud", "Clash", CancellationStatus.Approved, DateTime.UtcNow, DateTime.UtcNow, "Approved");
        _service.Setup(s => s.ReviewAsync(2, true, req, It.IsAny<CancellationToken>())).ReturnsAsync(expected);

        var result = await CreateSut().Approve(2, req, CancellationToken.None);

        Assert.Equal(expected, result);
        _service.Verify(s => s.ReviewAsync(2, true, req, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Reject_CallsReviewAsyncWithFalse()
    {
        var req = new ReviewCancellationRequest { AdminRemarks = "Rejected" };
        var expected = new CancellationResponse(2, 5, 19, "Neha", "neha@test.edu", "Cloud", "Clash", CancellationStatus.Rejected, DateTime.UtcNow, DateTime.UtcNow, "Rejected");
        _service.Setup(s => s.ReviewAsync(2, false, req, It.IsAny<CancellationToken>())).ReturnsAsync(expected);

        var result = await CreateSut().Reject(2, req, CancellationToken.None);

        Assert.Equal(expected, result);
        _service.Verify(s => s.ReviewAsync(2, false, req, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(nameof(CancellationRequestsController.GetAll), "Administrator")]
    [InlineData(nameof(CancellationRequestsController.Approve), "Administrator")]
    [InlineData(nameof(CancellationRequestsController.Reject), "Administrator")]
    [InlineData(nameof(CancellationRequestsController.GetMine), "Student")]
    [InlineData(nameof(CancellationRequestsController.Create), "Student")]
    public void Actions_HaveExpectedRoleAuthorizationAttributes(string methodName, string expectedRole)
    {
        var method = typeof(CancellationRequestsController).GetMethod(methodName)!;
        var attr = Assert.Single(method.GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>());
        Assert.Equal(expectedRole, attr.Roles);
    }

    [Fact]
    public void CreateCancellationRequest_WhenReasonEmpty_FailsValidation()
    {
        var dto = new CreateCancellationRequest { Reason = "" };
        Assert.NotEmpty(ValidationHelper.ValidateModel(dto));
    }
}
