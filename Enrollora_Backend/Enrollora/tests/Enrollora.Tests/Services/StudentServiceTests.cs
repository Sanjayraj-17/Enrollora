using Enrollora.Tests.Helpers;
using Enrollora.Tests.TestData;

namespace Enrollora.Tests.Services;

public class StudentServiceTests
{
    private readonly Mock<IRepository<Student>> _studentsRepo = new();

    private StudentService CreateSut() => new(_studentsRepo.Object);

    [Fact]
    public async Task GetStudentsAsync_WithFiltersSortingAndPagination_ReturnsExpectedPage()
    {
        var data = new[]
        {
            TestDataBuilder.CreateStudent(1, "Zara Ali", "zara@test.edu", department: "Computer Science", age: 23, cgpa: 9.2m, status: StudentStatus.Approved, registeredAt: new DateTime(2026, 1, 1)),
            TestDataBuilder.CreateStudent(2, "Aarav Rao", "aarav@test.edu", department: "Computer Science", age: 20, cgpa: 8.4m, status: StudentStatus.Approved, registeredAt: new DateTime(2026, 1, 5)),
            TestDataBuilder.CreateStudent(3, "Meera Nair", "meera@test.edu", department: "Electronics", age: 21, cgpa: 9.5m, status: StudentStatus.Pending, registeredAt: new DateTime(2026, 1, 10)),
            TestDataBuilder.CreateStudent(4, "Kabir Sen", "kabir@test.edu", department: "Computer Science", age: 18, cgpa: 7.0m, status: StudentStatus.Approved, registeredAt: new DateTime(2026, 1, 3))
        };

        _studentsRepo.Setup(r => r.Query(false)).Returns(data.BuildMockQueryable());

        var query = new StudentQuery
        {
            Status = StudentStatus.Approved,
            Department = "Computer Science",
            MinAge = 19,
            MaxAge = 25,
            MinCgpa = 8.0m,
            MaxCgpa = 9.5m,
            SortBy = "cgpa",
            SortOrder = "desc",
            PageNumber = 1,
            PageSize = 10
        };

        var result = await CreateSut().GetStudentsAsync(query, CancellationToken.None);

        Assert.Equal(2, result.TotalRecords);
        Assert.Equal(2, result.Items.Count);
        Assert.Equal("Zara Ali", result.Items[0].Name);
        Assert.Equal("Aarav Rao", result.Items[1].Name);
    }

    [Fact]
    public async Task GetStudentsAsync_WithSearchAndInvalidPaging_NormalizesPagingAndFilters()
    {
        var data = new[]
        {
            TestDataBuilder.CreateStudent(1, "Aarav", "aarav@test.edu", age: 20),
            TestDataBuilder.CreateStudent(2, "Bella", "bella@test.edu", age: 22)
        };

        _studentsRepo.Setup(r => r.Query(false)).Returns(data.BuildMockQueryable());

        var result = await CreateSut().GetStudentsAsync(
            new StudentQuery { Search = "  bella ", PageNumber = 0, PageSize = 500, SortBy = "name", SortOrder = "asc" },
            CancellationToken.None);

        Assert.Equal(1, result.PageNumber);
        Assert.Equal(100, result.PageSize);
        Assert.Single(result.Items);
        Assert.Equal("Bella", result.Items[0].Name);
    }

    [Fact]
    public async Task GetByIdAsync_WhenStudentExists_ReturnsMappedResponse()
    {
        var student = TestDataBuilder.CreateStudent(id: 7, name: "Neha", email: "neha@test.edu", cgpa: 8.8m);
        _studentsRepo.Setup(r => r.Query(true)).Returns(new[] { student }.BuildMockQueryable());

        var result = await CreateSut().GetByIdAsync(7, CancellationToken.None);

        Assert.Equal(7, result.StudentId);
        Assert.Equal("Neha", result.Name);
        Assert.Equal("neha@test.edu", result.Email);
        Assert.Equal(8.8m, result.CGPA);
    }

    [Fact]
    public async Task GetByIdAsync_WhenStudentMissing_ThrowsKeyNotFoundException()
    {
        _studentsRepo.Setup(r => r.Query(true)).Returns(Array.Empty<Student>().BuildMockQueryable());

        await Assert.ThrowsAsync<KeyNotFoundException>(() => CreateSut().GetByIdAsync(404, CancellationToken.None));
    }

    [Fact]
    public async Task GetMeAsync_WhenStudentExists_ReturnsOwnProfile()
    {
        var student = TestDataBuilder.CreateStudent(id: 12, name: "Self User", email: "self@test.edu");
        _studentsRepo.Setup(r => r.Query(true)).Returns(new[] { student }.BuildMockQueryable());

        var result = await CreateSut().GetMeAsync(12, CancellationToken.None);

        Assert.Equal(12, result.StudentId);
        Assert.Equal("Self User", result.Name);
    }

    [Fact]
    public async Task UpdateMeAsync_UpdatesAllowedFieldsAndPreservesCgpaEmailAndStatus()
    {
        var student = TestDataBuilder.CreateStudent(
            id: 15,
            name: "Old Name",
            email: "keep@test.edu",
            department: "Old Dept",
            age: 20,
            cgpa: 8.75m,
            status: StudentStatus.Approved);

        _studentsRepo.Setup(r => r.Query(true)).Returns(new[] { student }.BuildMockQueryable());
        _studentsRepo.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var result = await CreateSut().UpdateMeAsync(
            15,
            new UpdateStudentProfileRequest { Name = "  New Name  ", Department = "  AI & ML  ", Age = 21 },
            CancellationToken.None);

        Assert.Equal("New Name", result.Name);
        Assert.Equal("AI & ML", result.Department);
        Assert.Equal(21, result.Age);
        Assert.Equal(8.75m, result.CGPA);
        Assert.Equal("keep@test.edu", result.Email);
        Assert.Equal(StudentStatus.Approved, result.Status);

        _studentsRepo.Verify(r => r.Update(student), Times.Once);
        _studentsRepo.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateAsync_AsAdmin_UpdatesAllEditableFieldsIncludingCgpa()
    {
        var student = TestDataBuilder.CreateStudent(id: 20, cgpa: 7.5m);
        _studentsRepo.Setup(r => r.Query(true)).Returns(new[] { student }.BuildMockQueryable());
        _studentsRepo.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var result = await CreateSut().UpdateAsync(
            20,
            new UpdateStudentRequest { Name = "  Admin Updated ", Department = " Data Science ", Age = 23, CGPA = 9.4m },
            CancellationToken.None);

        Assert.Equal("Admin Updated", result.Name);
        Assert.Equal("Data Science", result.Department);
        Assert.Equal(23, result.Age);
        Assert.Equal(9.4m, result.CGPA);
        _studentsRepo.Verify(r => r.Update(student), Times.Once);
        _studentsRepo.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ReviewAsync_ApprovePendingStudent_UpdatesStatusAndReviewedAt()
    {
        var student = TestDataBuilder.CreateStudent(id: 30, status: StudentStatus.Pending);
        _studentsRepo.Setup(r => r.Query(true)).Returns(new[] { student }.BuildMockQueryable());
        _studentsRepo.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        await CreateSut().ReviewAsync(30, StudentStatus.Approved, CancellationToken.None);

        Assert.Equal(StudentStatus.Approved, student.Status);
        Assert.NotNull(student.ReviewedAt);
        _studentsRepo.Verify(r => r.Update(student), Times.Once);
        _studentsRepo.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ReviewAsync_RejectPendingStudent_UpdatesStatusAndReviewedAt()
    {
        var student = TestDataBuilder.CreateStudent(id: 31, status: StudentStatus.Pending);
        _studentsRepo.Setup(r => r.Query(true)).Returns(new[] { student }.BuildMockQueryable());
        _studentsRepo.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        await CreateSut().ReviewAsync(31, StudentStatus.Rejected, CancellationToken.None);

        Assert.Equal(StudentStatus.Rejected, student.Status);
        Assert.NotNull(student.ReviewedAt);
    }

    [Fact]
    public async Task ReviewAsync_WithPendingStatusArgument_ThrowsArgumentException()
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            CreateSut().ReviewAsync(31, StudentStatus.Pending, CancellationToken.None));

        _studentsRepo.Verify(r => r.Query(It.IsAny<bool>()), Times.Never);
    }

    [Fact]
    public async Task ReviewAsync_WhenStudentAlreadyReviewed_ThrowsInvalidOperationException()
    {
        var student = TestDataBuilder.CreateStudent(id: 32, status: StudentStatus.Approved);
        _studentsRepo.Setup(r => r.Query(true)).Returns(new[] { student }.BuildMockQueryable());

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateSut().ReviewAsync(32, StudentStatus.Rejected, CancellationToken.None));

        Assert.Equal("Only pending registrations can be reviewed.", ex.Message);
        _studentsRepo.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteAsync_WhenNoEnrollmentHistory_RemovesStudent()
    {
        var student = TestDataBuilder.CreateStudent(id: 40);
        student.Enrollments = [];

        _studentsRepo.Setup(r => r.Query(true)).Returns(new[] { student }.BuildMockQueryable());
        _studentsRepo.Setup(r => r.Query(false)).Returns(new[] { student }.BuildMockQueryable());
        _studentsRepo.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        await CreateSut().DeleteAsync(40, CancellationToken.None);

        _studentsRepo.Verify(r => r.Remove(student), Times.Once);
        _studentsRepo.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeleteAsync_WhenHasEnrollmentHistory_ThrowsInvalidOperationException()
    {
        var student = TestDataBuilder.CreateStudent(id: 41);
        student.Enrollments = [TestDataBuilder.CreateEnrollment(id: 1, studentId: 41, courseId: 2)];

        _studentsRepo.Setup(r => r.Query(true)).Returns(new[] { student }.BuildMockQueryable());
        _studentsRepo.Setup(r => r.Query(false)).Returns(new[] { student }.BuildMockQueryable());

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateSut().DeleteAsync(41, CancellationToken.None));

        Assert.Equal("Student has enrollment history and cannot be deleted.", ex.Message);
        _studentsRepo.Verify(r => r.Remove(It.IsAny<Student>()), Times.Never);
    }

    [Fact]
    public async Task UpdateAsync_WhenDatabaseSaveFails_PropagatesDbUpdateException()
    {
        var student = TestDataBuilder.CreateStudent(id: 50);
        _studentsRepo.Setup(r => r.Query(true)).Returns(new[] { student }.BuildMockQueryable());
        _studentsRepo.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DbUpdateException("Database error"));

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            CreateSut().UpdateAsync(50, new UpdateStudentRequest { Name = "Test", Department = "CS", Age = 20, CGPA = 8m }, CancellationToken.None));
    }
}
