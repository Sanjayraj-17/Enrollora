using Enrollora.Tests.Helpers;
using Microsoft.AspNetCore.Authorization;

namespace Enrollora.Tests.Controllers;

public class EnrollmentsControllerTests
{
    private readonly Mock<IEnrollmentService> _service = new();

    private EnrollmentsController CreateSut(ClaimsPrincipal? user = null)
    {
        var controller = new EnrollmentsController(_service.Object);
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
        var query = new EnrollmentQuery();
        var expected = new PagedResult<EnrollmentResponse>([], 1, 10, 0, 0);
        _service.Setup(s => s.GetAllAsync(query, It.IsAny<CancellationToken>())).ReturnsAsync(expected);

        var result = await CreateSut().GetAll(query, CancellationToken.None);

        Assert.Equal(expected, result);
    }

    [Fact]
    public async Task GetMine_UsesCurrentStudentIdClaim()
    {
        var query = new EnrollmentQuery();
        var expected = new PagedResult<EnrollmentResponse>([], 1, 10, 0, 0);
        _service.Setup(s => s.GetMineAsync(25, query, It.IsAny<CancellationToken>())).ReturnsAsync(expected);

        var result = await CreateSut(TestAuthHelper.CreatePrincipal("25", "Student")).GetMine(query, CancellationToken.None);

        Assert.Equal(expected, result);
        _service.Verify(s => s.GetMineAsync(25, query, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetMine_WhenClaimMissing_ThrowsUnauthorizedAccessException()
    {
        var controller = CreateSut(new ClaimsPrincipal(new ClaimsIdentity()));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => controller.GetMine(new EnrollmentQuery(), CancellationToken.None));
    }

    [Fact]
    public async Task GetForStudent_DelegatesToService()
    {
        var query = new EnrollmentQuery();
        var expected = new PagedResult<EnrollmentResponse>([], 1, 10, 0, 0);
        _service.Setup(s => s.GetForStudentAsync(7, query, It.IsAny<CancellationToken>())).ReturnsAsync(expected);

        var result = await CreateSut().GetForStudent(7, query, CancellationToken.None);

        Assert.Equal(expected, result);
    }

    [Fact]
    public async Task GetForCourse_DelegatesToService()
    {
        var query = new EnrollmentQuery();
        var expected = new PagedResult<EnrollmentResponse>([], 1, 10, 0, 0);
        _service.Setup(s => s.GetForCourseAsync(3, query, It.IsAny<CancellationToken>())).ReturnsAsync(expected);

        var result = await CreateSut().GetForCourse(3, query, CancellationToken.None);

        Assert.Equal(expected, result);
    }

    [Fact]
    public async Task Create_ReturnsCreatedAtActionWithEnrollmentResponse()
    {
        var created = new EnrollmentResponse(10, 25, "Student", "s@test.edu", 3, "Course", DateTime.UtcNow, EnrollmentStatus.Active);
        _service.Setup(s => s.CreateAsync(25, 3, It.IsAny<CancellationToken>())).ReturnsAsync(created);

        var controller = CreateSut(TestAuthHelper.CreatePrincipal("25", "Student"));
        var result = await controller.Create(new CreateEnrollmentRequest { CourseId = 3 }, CancellationToken.None);

        var createdResult = Assert.IsType<CreatedAtActionResult>(result);
        Assert.Equal(nameof(EnrollmentsController.GetMine), createdResult.ActionName);
        Assert.Equal(created, createdResult.Value);
    }

    [Theory]
    [InlineData(nameof(EnrollmentsController.GetAll), "Administrator")]
    [InlineData(nameof(EnrollmentsController.GetForStudent), "Administrator")]
    [InlineData(nameof(EnrollmentsController.GetForCourse), "Administrator")]
    [InlineData(nameof(EnrollmentsController.GetMine), "Student")]
    [InlineData(nameof(EnrollmentsController.Create), "Student")]
    public void Actions_HaveExpectedRoleAuthorizationAttributes(string methodName, string expectedRole)
    {
        var method = typeof(EnrollmentsController).GetMethod(methodName)!;
        var attr = Assert.Single(method.GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>());
        Assert.Equal(expectedRole, attr.Roles);
    }
}
