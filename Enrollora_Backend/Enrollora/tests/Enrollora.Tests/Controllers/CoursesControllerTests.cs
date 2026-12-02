using Enrollora.Tests.Helpers;
using Enrollora.Tests.TestData;
using Microsoft.AspNetCore.Authorization;

namespace Enrollora.Tests.Controllers;

public class CoursesControllerTests
{
    private readonly Mock<ICourseService> _service = new();

    private CoursesController CreateSut() => new(_service.Object);

    [Fact]
    public async Task GetAll_DelegatesToService()
    {
        var query = new CourseQuery { Search = "Cloud" };
        var expected = new PagedResult<CourseResponse>([], 1, 10, 0, 0);
        _service.Setup(s => s.GetCoursesAsync(query, It.IsAny<CancellationToken>())).ReturnsAsync(expected);

        var result = await CreateSut().GetAll(query, CancellationToken.None);

        Assert.Equal(expected, result);
    }

    [Fact]
    public async Task GetById_DelegatesToService()
    {
        var expected = new CourseResponse(3, "Cloud", "8 Weeks", 10000m, 30, 5, 25, true);
        _service.Setup(s => s.GetByIdAsync(3, It.IsAny<CancellationToken>())).ReturnsAsync(expected);

        var result = await CreateSut().GetById(3, CancellationToken.None);

        Assert.Equal(expected, result);
    }

    [Fact]
    public async Task Create_Returns201CreatedAtActionWithCreatedCourse()
    {
        var request = TestDataBuilder.CreateSaveCourseRequest();
        var created = new CourseResponse(11, request.CourseName, request.Duration, request.Fees, request.Capacity, 0, request.Capacity, true);
        _service.Setup(s => s.CreateAsync(request, It.IsAny<CancellationToken>())).ReturnsAsync(created);

        var result = await CreateSut().Create(request, CancellationToken.None);

        var createdResult = Assert.IsType<CreatedAtActionResult>(result);
        Assert.Equal(StatusCodes.Status201Created, createdResult.StatusCode);
        Assert.Equal(nameof(CoursesController.GetById), createdResult.ActionName);
        Assert.Equal(11, createdResult.RouteValues!["id"]);
        Assert.Equal(created, createdResult.Value);
    }

    [Fact]
    public async Task Update_DelegatesToService()
    {
        var request = TestDataBuilder.CreateSaveCourseRequest(courseName: "Updated");
        var updated = new CourseResponse(4, "Updated", request.Duration, request.Fees, request.Capacity, 2, 23, true);
        _service.Setup(s => s.UpdateAsync(4, request, It.IsAny<CancellationToken>())).ReturnsAsync(updated);

        var result = await CreateSut().Update(4, request, CancellationToken.None);

        Assert.Equal(updated, result);
    }

    [Fact]
    public async Task Deactivate_CallsServiceAndReturnsApiMessage()
    {
        var result = await CreateSut().Deactivate(4, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var msg = Assert.IsType<ApiMessage>(ok.Value);
        Assert.Equal("Course deactivated. Historical enrollments are preserved.", msg.Message);
        _service.Verify(s => s.DeactivateAsync(4, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void CoursesController_AuthorizationPoliciesMatchSpecification()
    {
        var classAuth = Assert.Single(typeof(CoursesController).GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>());
        Assert.Equal("Administrator,Student", classAuth.Roles);

        foreach (var methodName in new[] { nameof(CoursesController.Create), nameof(CoursesController.Update), nameof(CoursesController.Deactivate) })
        {
            var methodAuth = Assert.Single(typeof(CoursesController).GetMethod(methodName)!
                .GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>());
            Assert.Equal("Administrator", methodAuth.Roles);
        }
    }

    [Theory]
    [InlineData("", "8 Weeks", 1000, 10)]
    [InlineData("Course", "", 1000, 10)]
    [InlineData("Course", "8 Weeks", -1, 10)]
    [InlineData("Course", "8 Weeks", 1000, 0)]
    public void SaveCourseRequest_InvalidValues_FailValidation(string name, string duration, double fees, int capacity)
    {
        var dto = TestDataBuilder.CreateSaveCourseRequest(name, duration, (decimal)fees, capacity);
        Assert.NotEmpty(ValidationHelper.ValidateModel(dto));
    }
}
