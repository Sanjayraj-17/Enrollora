using Enrollora.Tests.Helpers;
using Enrollora.Tests.TestData;

namespace Enrollora.Tests.Services;

public class CourseServiceTests
{
    private readonly Mock<IRepository<Course>> _coursesRepo = new();
    private readonly Mock<IRepository<Enrollment>> _enrollmentsRepo = new();

    private CourseService CreateSut() => new(_coursesRepo.Object, _enrollmentsRepo.Object);

    [Fact]
    public async Task GetCoursesAsync_CalculatesActiveSeatsAndAppliesFilters()
    {
        var courses = new[]
        {
            TestDataBuilder.CreateCourse(1, "ASP.NET Core", "10 Weeks", 15000m, capacity: 2, isActive: true),
            TestDataBuilder.CreateCourse(2, "Azure Cloud", "8 Weeks", 20000m, capacity: 1, isActive: true),
            TestDataBuilder.CreateCourse(3, "Legacy Course", "4 Weeks", 5000m, capacity: 10, isActive: false)
        };
        var enrollments = new[]
        {
            TestDataBuilder.CreateEnrollment(1, 10, 1, EnrollmentStatus.Active),
            TestDataBuilder.CreateEnrollment(2, 11, 1, EnrollmentStatus.Cancelled),
            TestDataBuilder.CreateEnrollment(3, 12, 2, EnrollmentStatus.Active)
        };

        _coursesRepo.Setup(r => r.Query(false)).Returns(courses.BuildMockQueryable());
        _enrollmentsRepo.Setup(r => r.Query(false)).Returns(enrollments.BuildMockQueryable());

        var availableResult = await CreateSut().GetCoursesAsync(
            new CourseQuery { IsActive = true, Availability = "available", SortBy = "fees", SortOrder = "asc" },
            CancellationToken.None);

        Assert.Single(availableResult.Items);
        Assert.Equal("ASP.NET Core", availableResult.Items[0].CourseName);
        Assert.Equal(1, availableResult.Items[0].EnrolledCount);
        Assert.Equal(1, availableResult.Items[0].AvailableSeats);

        var fullResult = await CreateSut().GetCoursesAsync(
            new CourseQuery { IsActive = true, Availability = "full" },
            CancellationToken.None);

        Assert.Single(fullResult.Items);
        Assert.Equal("Azure Cloud", fullResult.Items[0].CourseName);
        Assert.Equal(0, fullResult.Items[0].AvailableSeats);
    }

    [Fact]
    public async Task GetCoursesAsync_WithSearchFeeAndCapacityFilters_ReturnsMatchingCourses()
    {
        var courses = new[]
        {
            TestDataBuilder.CreateCourse(1, "DotNet Microservices", "12 Weeks", 25000m, 40),
            TestDataBuilder.CreateCourse(2, "DotNet Basics", "6 Weeks", 8000m, 15)
        };

        _coursesRepo.Setup(r => r.Query(false)).Returns(courses.BuildMockQueryable());
        _enrollmentsRepo.Setup(r => r.Query(false)).Returns(Array.Empty<Enrollment>().BuildMockQueryable());

        var result = await CreateSut().GetCoursesAsync(
            new CourseQuery { Search = "DotNet", MinFees = 10000m, MaxFees = 30000m, MinCapacity = 20, MaxCapacity = 50 },
            CancellationToken.None);

        Assert.Single(result.Items);
        Assert.Equal("DotNet Microservices", result.Items[0].CourseName);
    }

    [Fact]
    public async Task GetByIdAsync_WhenCourseExists_ReturnsCourseWithSeatCounts()
    {
        var course = TestDataBuilder.CreateCourse(5, "Docker & K8s", "6 Weeks", 10000m, 20);
        var enrollments = new[]
        {
            TestDataBuilder.CreateEnrollment(1, 1, 5, EnrollmentStatus.Active),
            TestDataBuilder.CreateEnrollment(2, 2, 5, EnrollmentStatus.Active),
            TestDataBuilder.CreateEnrollment(3, 3, 5, EnrollmentStatus.Cancelled)
        };

        _coursesRepo.Setup(r => r.Query(true)).Returns(new[] { course }.BuildMockQueryable());
        _enrollmentsRepo.Setup(r => r.Query(false)).Returns(enrollments.BuildMockQueryable());

        var result = await CreateSut().GetByIdAsync(5, CancellationToken.None);

        Assert.Equal(5, result.CourseId);
        Assert.Equal(2, result.EnrolledCount);
        Assert.Equal(18, result.AvailableSeats);
    }

    [Fact]
    public async Task GetByIdAsync_WhenMissing_ThrowsKeyNotFoundException()
    {
        _coursesRepo.Setup(r => r.Query(true)).Returns(Array.Empty<Course>().BuildMockQueryable());

        await Assert.ThrowsAsync<KeyNotFoundException>(() => CreateSut().GetByIdAsync(99, CancellationToken.None));
    }

    [Fact]
    public async Task CreateAsync_TrimsStringsAndSavesCourse()
    {
        Course? captured = null;
        _coursesRepo.Setup(r => r.AddAsync(It.IsAny<Course>(), It.IsAny<CancellationToken>()))
            .Callback<Course, CancellationToken>((c, _) =>
            {
                c.CourseId = 10;
                captured = c;
            })
            .Returns(Task.CompletedTask);
        _coursesRepo.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var request = TestDataBuilder.CreateSaveCourseRequest("  System Design  ", "  10 Weeks  ", 18000m, 35, true);

        var result = await CreateSut().CreateAsync(request, CancellationToken.None);

        Assert.NotNull(captured);
        Assert.Equal("System Design", result.CourseName);
        Assert.Equal("10 Weeks", result.Duration);
        Assert.Equal(0, result.EnrolledCount);
        Assert.Equal(35, result.AvailableSeats);
        _coursesRepo.Verify(r => r.AddAsync(It.IsAny<Course>(), It.IsAny<CancellationToken>()), Times.Once);
        _coursesRepo.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateAsync_WhenCapacityLowerThanActiveEnrollments_ThrowsInvalidOperationException()
    {
        var course = TestDataBuilder.CreateCourse(3, capacity: 10);
        var enrollments = new[]
        {
            TestDataBuilder.CreateEnrollment(1, 1, 3, EnrollmentStatus.Active),
            TestDataBuilder.CreateEnrollment(2, 2, 3, EnrollmentStatus.Active),
            TestDataBuilder.CreateEnrollment(3, 3, 3, EnrollmentStatus.Active)
        };

        _coursesRepo.Setup(r => r.Query(true)).Returns(new[] { course }.BuildMockQueryable());
        _enrollmentsRepo.Setup(r => r.Query(false)).Returns(enrollments.BuildMockQueryable());

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateSut().UpdateAsync(3, TestDataBuilder.CreateSaveCourseRequest(capacity: 2), CancellationToken.None));

        Assert.Equal("Capacity cannot be lower than current active enrollments.", ex.Message);
        _coursesRepo.Verify(r => r.Update(It.IsAny<Course>()), Times.Never);
        _coursesRepo.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UpdateAsync_WithValidCapacity_UpdatesAndReturnsRecalculatedSeats()
    {
        var course = TestDataBuilder.CreateCourse(3, capacity: 10);
        var enrollments = new[] { TestDataBuilder.CreateEnrollment(1, 1, 3, EnrollmentStatus.Active) };

        _coursesRepo.Setup(r => r.Query(true)).Returns(new[] { course }.BuildMockQueryable());
        _enrollmentsRepo.Setup(r => r.Query(false)).Returns(enrollments.BuildMockQueryable());
        _coursesRepo.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var result = await CreateSut().UpdateAsync(
            3,
            TestDataBuilder.CreateSaveCourseRequest("  Updated Course ", " 12 Weeks ", 22000m, 15, false),
            CancellationToken.None);

        Assert.Equal("Updated Course", result.CourseName);
        Assert.Equal(15, result.Capacity);
        Assert.Equal(1, result.EnrolledCount);
        Assert.Equal(14, result.AvailableSeats);
        Assert.False(result.IsActive);
        _coursesRepo.Verify(r => r.Update(course), Times.Once);
        _coursesRepo.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeactivateAsync_WhenCourseExists_SetsIsActiveFalse()
    {
        var course = TestDataBuilder.CreateCourse(8, isActive: true);
        _coursesRepo.Setup(r => r.Query(true)).Returns(new[] { course }.BuildMockQueryable());
        _coursesRepo.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        await CreateSut().DeactivateAsync(8, CancellationToken.None);

        Assert.False(course.IsActive);
        _coursesRepo.Verify(r => r.Update(course), Times.Once);
        _coursesRepo.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeactivateAsync_WhenCourseMissing_ThrowsKeyNotFoundException()
    {
        _coursesRepo.Setup(r => r.Query(true)).Returns(Array.Empty<Course>().BuildMockQueryable());

        await Assert.ThrowsAsync<KeyNotFoundException>(() => CreateSut().DeactivateAsync(77, CancellationToken.None));
    }
}
