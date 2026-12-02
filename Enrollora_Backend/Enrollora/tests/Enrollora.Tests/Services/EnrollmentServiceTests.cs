using Enrollora.Tests.Helpers;
using Enrollora.Tests.TestData;

namespace Enrollora.Tests.Services;

public class EnrollmentServiceTests
{
    private static EnrollmentService CreateSut(ApplicationDbContext db) =>
        new(db, new Repository<Enrollment>(db), new Repository<Student>(db), new Repository<Course>(db));

    [Fact]
    public async Task CreateAsync_WithApprovedStudentActiveCourseAndAvailableSeats_CreatesActiveEnrollment()
    {
        await using var testDb = new SqliteTestDatabase();
        await using var db = testDb.CreateContext();

        var student = TestDataBuilder.CreateStudent(email: "approved@test.edu", status: StudentStatus.Approved);
        var course = TestDataBuilder.CreateCourse(courseName: "Entity Framework Core", capacity: 2, isActive: true);
        db.Students.Add(student);
        db.Courses.Add(course);
        await db.SaveChangesAsync();

        var result = await CreateSut(db).CreateAsync(student.StudentId, course.CourseId, CancellationToken.None);

        Assert.True(result.EnrollmentId > 0);
        Assert.Equal(student.StudentId, result.StudentId);
        Assert.Equal(course.CourseId, result.CourseId);
        Assert.Equal("Entity Framework Core", result.CourseName);
        Assert.Equal(EnrollmentStatus.Active, result.Status);
    }

    [Fact]
    public async Task CreateAsync_WhenStudentNotFound_ThrowsKeyNotFoundException()
    {
        await using var testDb = new SqliteTestDatabase();
        await using var db = testDb.CreateContext();

        var course = TestDataBuilder.CreateCourse(capacity: 5);
        db.Courses.Add(course);
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            CreateSut(db).CreateAsync(999, course.CourseId, CancellationToken.None));
    }

    [Theory]
    [InlineData(StudentStatus.Pending)]
    [InlineData(StudentStatus.Rejected)]
    public async Task CreateAsync_WhenStudentNotApproved_ThrowsInvalidOperationException(StudentStatus status)
    {
        await using var testDb = new SqliteTestDatabase();
        await using var db = testDb.CreateContext();

        var student = TestDataBuilder.CreateStudent(email: $"student.{status}@test.edu", status: status);
        var course = TestDataBuilder.CreateCourse(capacity: 5);
        db.Students.Add(student);
        db.Courses.Add(course);
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateSut(db).CreateAsync(student.StudentId, course.CourseId, CancellationToken.None));

        Assert.Equal("Only approved students can enroll.", ex.Message);
    }

    [Fact]
    public async Task CreateAsync_WhenCourseNotFound_ThrowsKeyNotFoundException()
    {
        await using var testDb = new SqliteTestDatabase();
        await using var db = testDb.CreateContext();

        var student = TestDataBuilder.CreateStudent(email: "s@test.edu", status: StudentStatus.Approved);
        db.Students.Add(student);
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            CreateSut(db).CreateAsync(student.StudentId, 9999, CancellationToken.None));
    }

    [Fact]
    public async Task CreateAsync_WhenCourseInactive_ThrowsInvalidOperationException()
    {
        await using var testDb = new SqliteTestDatabase();
        await using var db = testDb.CreateContext();

        var student = TestDataBuilder.CreateStudent(email: "s@test.edu", status: StudentStatus.Approved);
        var course = TestDataBuilder.CreateCourse(capacity: 10, isActive: false);
        db.Students.Add(student);
        db.Courses.Add(course);
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateSut(db).CreateAsync(student.StudentId, course.CourseId, CancellationToken.None));

        Assert.Equal("This course is not available for enrollment.", ex.Message);
    }

    [Fact]
    public async Task CreateAsync_WhenDuplicateActiveEnrollment_ThrowsInvalidOperationException()
    {
        await using var testDb = new SqliteTestDatabase();
        await using var db = testDb.CreateContext();

        var student = TestDataBuilder.CreateStudent(email: "dup@test.edu", status: StudentStatus.Approved);
        var course = TestDataBuilder.CreateCourse(capacity: 10, isActive: true);
        db.Students.Add(student);
        db.Courses.Add(course);
        await db.SaveChangesAsync();

        db.Enrollments.Add(TestDataBuilder.CreateEnrollment(
            studentId: student.StudentId,
            courseId: course.CourseId,
            status: EnrollmentStatus.Active));
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateSut(db).CreateAsync(student.StudentId, course.CourseId, CancellationToken.None));

        Assert.Equal("You already have an active enrollment in this course.", ex.Message);
    }

    [Fact]
    public async Task CreateAsync_WhenPreviousEnrollmentWasCancelled_AllowsReEnrollment()
    {
        await using var testDb = new SqliteTestDatabase();
        await using var db = testDb.CreateContext();

        var student = TestDataBuilder.CreateStudent(email: "reenroll@test.edu", status: StudentStatus.Approved);
        var course = TestDataBuilder.CreateCourse(capacity: 1, isActive: true);
        db.Students.Add(student);
        db.Courses.Add(course);
        await db.SaveChangesAsync();

        db.Enrollments.Add(TestDataBuilder.CreateEnrollment(
            studentId: student.StudentId,
            courseId: course.CourseId,
            status: EnrollmentStatus.Cancelled));
        await db.SaveChangesAsync();

        var result = await CreateSut(db).CreateAsync(student.StudentId, course.CourseId, CancellationToken.None);

        Assert.Equal(EnrollmentStatus.Active, result.Status);
    }

    [Fact]
    public async Task CreateAsync_WhenCourseAtCapacity_ThrowsInvalidOperationException()
    {
        await using var testDb = new SqliteTestDatabase();
        await using var db = testDb.CreateContext();

        var s1 = TestDataBuilder.CreateStudent(email: "s1@test.edu", status: StudentStatus.Approved);
        var s2 = TestDataBuilder.CreateStudent(email: "s2@test.edu", status: StudentStatus.Approved);
        var course = TestDataBuilder.CreateCourse(capacity: 1, isActive: true);
        db.Students.AddRange(s1, s2);
        db.Courses.Add(course);
        await db.SaveChangesAsync();

        db.Enrollments.Add(TestDataBuilder.CreateEnrollment(studentId: s1.StudentId, courseId: course.CourseId, status: EnrollmentStatus.Active));
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateSut(db).CreateAsync(s2.StudentId, course.CourseId, CancellationToken.None));

        Assert.Equal("This course has reached its enrollment capacity.", ex.Message);
    }

    [Fact]
    public async Task GetQueries_ReturnFilteredSortedAndScopedEnrollments()
    {
        await using var testDb = new SqliteTestDatabase();
        await using var db = testDb.CreateContext();

        var s1 = TestDataBuilder.CreateStudent(name: "Ananya", email: "ananya@test.edu", status: StudentStatus.Approved);
        var s2 = TestDataBuilder.CreateStudent(name: "Vikram", email: "vikram@test.edu", status: StudentStatus.Approved);
        var c1 = TestDataBuilder.CreateCourse(courseName: "Algorithms", capacity: 10);
        var c2 = TestDataBuilder.CreateCourse(courseName: "Compilers", capacity: 10);
        db.Students.AddRange(s1, s2);
        db.Courses.AddRange(c1, c2);
        await db.SaveChangesAsync();

        db.Enrollments.AddRange(
            TestDataBuilder.CreateEnrollment(studentId: s1.StudentId, courseId: c1.CourseId, status: EnrollmentStatus.Active, enrolledAt: new DateTime(2026, 2, 1)),
            TestDataBuilder.CreateEnrollment(studentId: s1.StudentId, courseId: c2.CourseId, status: EnrollmentStatus.Cancelled, enrolledAt: new DateTime(2026, 2, 10)),
            TestDataBuilder.CreateEnrollment(studentId: s2.StudentId, courseId: c1.CourseId, status: EnrollmentStatus.Active, enrolledAt: new DateTime(2026, 2, 5))
        );
        await db.SaveChangesAsync();

        var sut = CreateSut(db);

        var allActive = await sut.GetAllAsync(new EnrollmentQuery { Status = EnrollmentStatus.Active, SortBy = "student", SortOrder = "desc" }, CancellationToken.None);
        Assert.Equal(2, allActive.TotalRecords);
        Assert.Equal("Vikram", allActive.Items[0].StudentName);

        var mine = await sut.GetMineAsync(s1.StudentId, new EnrollmentQuery { CourseId = c2.CourseId }, CancellationToken.None);
        Assert.Single(mine.Items);
        Assert.Equal("Compilers", mine.Items[0].CourseName);

        var forStudent = await sut.GetForStudentAsync(s1.StudentId, new EnrollmentQuery(), CancellationToken.None);
        Assert.Equal(2, forStudent.TotalRecords);

        var forCourse = await sut.GetForCourseAsync(c1.CourseId, new EnrollmentQuery { Search = "ananya" }, CancellationToken.None);
        Assert.Single(forCourse.Items);
        Assert.Equal("Ananya", forCourse.Items[0].StudentName);
    }

    [Fact]
    public async Task CreateAsync_WhenRepositorySaveFails_PropagatesDbUpdateException()
    {
        await using var testDb = new SqliteTestDatabase();
        await using var db = testDb.CreateContext();

        var student = TestDataBuilder.CreateStudent(email: "dbfail@test.edu", status: StudentStatus.Approved);
        var course = TestDataBuilder.CreateCourse(capacity: 5, isActive: true);
        db.Students.Add(student);
        db.Courses.Add(course);
        await db.SaveChangesAsync();

        var enrollmentRepoMock = new Mock<IRepository<Enrollment>>();
        enrollmentRepoMock.Setup(r => r.Query(false)).Returns(Array.Empty<Enrollment>().BuildMockQueryable());
        enrollmentRepoMock.Setup(r => r.AddAsync(It.IsAny<Enrollment>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        enrollmentRepoMock.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DbUpdateException("Simulated commit failure"));

        var sut = new EnrollmentService(db, enrollmentRepoMock.Object, new Repository<Student>(db), new Repository<Course>(db));

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            sut.CreateAsync(student.StudentId, course.CourseId, CancellationToken.None));
    }
}
