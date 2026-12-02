using Enrollora.Tests.Helpers;
using Microsoft.AspNetCore.Authorization;

namespace Enrollora.Tests.Controllers;

public class StudentsControllerTests
{
    private readonly Mock<IStudentService> _service = new();

    private StudentsController CreateSut(ClaimsPrincipal? user = null)
    {
        var controller = new StudentsController(_service.Object);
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
    public async Task GetAll_DelegatesToServiceWithQuery()
    {
        var query = new StudentQuery { PageNumber = 1, PageSize = 10 };
        var expected = new PagedResult<StudentResponse>([], 1, 10, 0, 0);
        _service.Setup(s => s.GetStudentsAsync(query, It.IsAny<CancellationToken>())).ReturnsAsync(expected);

        var result = await CreateSut().GetAll(query, CancellationToken.None);

        Assert.Equal(expected, result);
        _service.Verify(s => s.GetStudentsAsync(query, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetById_DelegatesToService()
    {
        var expected = new StudentResponse(5, "Riya", "riya@test.edu", "IT", 21, 8.9m, StudentStatus.Approved, DateTime.UtcNow, null);
        _service.Setup(s => s.GetByIdAsync(5, It.IsAny<CancellationToken>())).ReturnsAsync(expected);

        var result = await CreateSut().GetById(5, CancellationToken.None);

        Assert.Equal(expected, result);
    }

    [Fact]
    public async Task GetMe_ExtractsStudentIdFromJwtClaimAndReturnsProfile()
    {
        var expected = new StudentResponse(42, "Self", "self@test.edu", "CS", 20, 8.2m, StudentStatus.Approved, DateTime.UtcNow, null);
        _service.Setup(s => s.GetMeAsync(42, It.IsAny<CancellationToken>())).ReturnsAsync(expected);

        var controller = CreateSut(TestAuthHelper.CreatePrincipal("42", "Student"));
        var result = await controller.GetMe(CancellationToken.None);

        Assert.Equal(expected, result);
        _service.Verify(s => s.GetMeAsync(42, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetMe_WhenNameIdentifierClaimMissing_ThrowsUnauthorizedAccessException()
    {
        var controller = CreateSut(new ClaimsPrincipal(new ClaimsIdentity()));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => controller.GetMe(CancellationToken.None));
    }

    [Fact]
    public async Task UpdateMe_ExtractsStudentIdFromClaimAndDelegatesToService()
    {
        var request = new UpdateStudentProfileRequest { Name = "Updated", Department = "ECE", Age = 22 };
        var expected = new StudentResponse(14, "Updated", "s@test.edu", "ECE", 22, 8.1m, StudentStatus.Approved, DateTime.UtcNow, null);
        _service.Setup(s => s.UpdateMeAsync(14, request, It.IsAny<CancellationToken>())).ReturnsAsync(expected);

        var controller = CreateSut(TestAuthHelper.CreatePrincipal("14", "Student"));
        var result = await controller.UpdateMe(request, CancellationToken.None);

        Assert.Equal(expected, result);
    }

    [Fact]
    public async Task Update_DelegatesToAdminUpdateService()
    {
        var request = new UpdateStudentRequest { Name = "Admin Edit", Department = "CS", Age = 22, CGPA = 9.3m };
        var expected = new StudentResponse(8, "Admin Edit", "a@test.edu", "CS", 22, 9.3m, StudentStatus.Approved, DateTime.UtcNow, null);
        _service.Setup(s => s.UpdateAsync(8, request, It.IsAny<CancellationToken>())).ReturnsAsync(expected);

        var result = await CreateSut().Update(8, request, CancellationToken.None);

        Assert.Equal(expected, result);
    }

    [Fact]
    public async Task Approve_CallsReviewWithApprovedAndReturnsOkMessage()
    {
        var result = await CreateSut().Approve(9, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var msg = Assert.IsType<ApiMessage>(ok.Value);
        Assert.Equal("Student approved.", msg.Message);
        _service.Verify(s => s.ReviewAsync(9, StudentStatus.Approved, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Reject_CallsReviewWithRejectedAndReturnsOkMessage()
    {
        var result = await CreateSut().Reject(9, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var msg = Assert.IsType<ApiMessage>(ok.Value);
        Assert.Equal("Student registration rejected.", msg.Message);
        _service.Verify(s => s.ReviewAsync(9, StudentStatus.Rejected, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Delete_CallsDeleteServiceAndReturnsOkMessage()
    {
        var result = await CreateSut().Delete(9, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var msg = Assert.IsType<ApiMessage>(ok.Value);
        Assert.Equal("Student deleted.", msg.Message);
        _service.Verify(s => s.DeleteAsync(9, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(nameof(StudentsController.GetAll), "Administrator")]
    [InlineData(nameof(StudentsController.GetById), "Administrator")]
    [InlineData(nameof(StudentsController.Update), "Administrator")]
    [InlineData(nameof(StudentsController.Approve), "Administrator")]
    [InlineData(nameof(StudentsController.Reject), "Administrator")]
    [InlineData(nameof(StudentsController.Delete), "Administrator")]
    [InlineData(nameof(StudentsController.GetMe), "Student")]
    [InlineData(nameof(StudentsController.UpdateMe), "Student")]
    public void Actions_HaveExpectedRoleAuthorizationAttributes(string methodName, string expectedRole)
    {
        var method = typeof(StudentsController).GetMethod(methodName)!;
        var attr = Assert.Single(method.GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>());
        Assert.Equal(expectedRole, attr.Roles);
    }
}
