using Enrollora.Tests.Helpers;
using Enrollora.Tests.TestData;

namespace Enrollora.Tests.Services;

public class CancellationRequestServiceTests
{
    private static CancellationRequestService CreateSut(ApplicationDbContext db) =>
        new(new Repository<CancellationRequest>(db), new Repository<Enrollment>(db));

    [Fact]
    public async Task CreateAsync_WithActiveOwnedEnrollment_CreatesPendingRequest()
    {
        await using var testDb = new SqliteTestDatabase();
        await using var db = testDb.CreateContext();

        var student = TestDataBuilder.CreateStudent(email: "cancel@test.edu", status: StudentStatus.Approved);
        var course = TestDataBuilder.CreateCourse(courseName: "Cyber Security");
        db.Students.Add(student);
        db.Courses.Add(course);
        await db.SaveChangesAsync();

        var enrollment = TestDataBuilder.CreateEnrollment(studentId: student.StudentId, courseId: course.CourseId, status: EnrollmentStatus.Active);
        db.Enrollments.Add(enrollment);
        await db.SaveChangesAsync();

        var result = await CreateSut(db).CreateAsync(
            student.StudentId,
            enrollment.EnrollmentId,
            new CreateCancellationRequest { Reason = "  Timetable clash with project seminar  " },
            CancellationToken.None);

        Assert.True(result.CancellationRequestId > 0);
        Assert.Equal(CancellationStatus.Pending, result.Status);
        Assert.Equal("Timetable clash with project seminar", result.Reason);
        Assert.Equal("Cyber Security", result.CourseName);
    }

    [Fact]
    public async Task CreateAsync_WhenEnrollmentBelongsToDifferentStudent_ThrowsKeyNotFoundException()
    {
        await using var testDb = new SqliteTestDatabase();
        await using var db = testDb.CreateContext();

        var owner = TestDataBuilder.CreateStudent(email: "owner@test.edu", status: StudentStatus.Approved);
        var other = TestDataBuilder.CreateStudent(email: "other@test.edu", status: StudentStatus.Approved);
        var course = TestDataBuilder.CreateCourse();
        db.Students.AddRange(owner, other);
        db.Courses.Add(course);
        await db.SaveChangesAsync();

        var enrollment = TestDataBuilder.CreateEnrollment(studentId: owner.StudentId, courseId: course.CourseId);
        db.Enrollments.Add(enrollment);
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            CreateSut(db).CreateAsync(other.StudentId, enrollment.EnrollmentId, new CreateCancellationRequest { Reason = "Unauthorized attempt" }, CancellationToken.None));
    }

    [Fact]
    public async Task CreateAsync_WhenEnrollmentAlreadyCancelled_ThrowsInvalidOperationException()
    {
        await using var testDb = new SqliteTestDatabase();
        await using var db = testDb.CreateContext();

        var student = TestDataBuilder.CreateStudent(email: "c2@test.edu", status: StudentStatus.Approved);
        var course = TestDataBuilder.CreateCourse();
        db.Students.Add(student);
        db.Courses.Add(course);
        await db.SaveChangesAsync();

        var enrollment = TestDataBuilder.CreateEnrollment(studentId: student.StudentId, courseId: course.CourseId, status: EnrollmentStatus.Cancelled);
        db.Enrollments.Add(enrollment);
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateSut(db).CreateAsync(student.StudentId, enrollment.EnrollmentId, new CreateCancellationRequest { Reason = "Cancel" }, CancellationToken.None));

        Assert.Equal("Only active enrollments can be cancelled.", ex.Message);
    }

    [Fact]
    public async Task CreateAsync_WhenPendingRequestAlreadyExists_ThrowsInvalidOperationException()
    {
        await using var testDb = new SqliteTestDatabase();
        await using var db = testDb.CreateContext();

        var student = TestDataBuilder.CreateStudent(email: "c3@test.edu", status: StudentStatus.Approved);
        var course = TestDataBuilder.CreateCourse();
        db.Students.Add(student);
        db.Courses.Add(course);
        await db.SaveChangesAsync();

        var enrollment = TestDataBuilder.CreateEnrollment(studentId: student.StudentId, courseId: course.CourseId, status: EnrollmentStatus.Active);
        db.Enrollments.Add(enrollment);
        await db.SaveChangesAsync();

        db.CancellationRequests.Add(TestDataBuilder.CreateCancellationRequest(
            enrollmentId: enrollment.EnrollmentId,
            studentId: student.StudentId,
            status: CancellationStatus.Pending));
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateSut(db).CreateAsync(student.StudentId, enrollment.EnrollmentId, new CreateCancellationRequest { Reason = "Duplicate" }, CancellationToken.None));

        Assert.Equal("A pending cancellation request already exists.", ex.Message);
    }

    [Fact]
    public async Task ReviewAsync_Approve_CancelsEnrollmentAndSavesRemarks()
    {
        await using var testDb = new SqliteTestDatabase();
        await using var db = testDb.CreateContext();

        var student = TestDataBuilder.CreateStudent(email: "rev1@test.edu", status: StudentStatus.Approved);
        var course = TestDataBuilder.CreateCourse();
        db.Students.Add(student);
        db.Courses.Add(course);
        await db.SaveChangesAsync();

        var enrollment = TestDataBuilder.CreateEnrollment(studentId: student.StudentId, courseId: course.CourseId, status: EnrollmentStatus.Active);
        db.Enrollments.Add(enrollment);
        await db.SaveChangesAsync();

        var cancelReq = TestDataBuilder.CreateCancellationRequest(
            enrollmentId: enrollment.EnrollmentId,
            studentId: student.StudentId,
            status: CancellationStatus.Pending);
        db.CancellationRequests.Add(cancelReq);
        await db.SaveChangesAsync();

        var response = await CreateSut(db).ReviewAsync(
            cancelReq.CancellationRequestId,
            approve: true,
            new ReviewCancellationRequest { AdminRemarks = "  Approved due to medical leave  " },
            CancellationToken.None);

        Assert.Equal(CancellationStatus.Approved, response.Status);
        Assert.Equal("Approved due to medical leave", response.AdminRemarks);
        Assert.NotNull(response.ReviewedAt);

        var updatedEnrollment = await db.Enrollments.FindAsync(enrollment.EnrollmentId);
        Assert.Equal(EnrollmentStatus.Cancelled, updatedEnrollment!.Status);
    }

    [Fact]
    public async Task ReviewAsync_Reject_KeepsEnrollmentActiveAndSavesRemarks()
    {
        await using var testDb = new SqliteTestDatabase();
        await using var db = testDb.CreateContext();

        var student = TestDataBuilder.CreateStudent(email: "rev2@test.edu", status: StudentStatus.Approved);
        var course = TestDataBuilder.CreateCourse();
        db.Students.Add(student);
        db.Courses.Add(course);
        await db.SaveChangesAsync();

        var enrollment = TestDataBuilder.CreateEnrollment(studentId: student.StudentId, courseId: course.CourseId, status: EnrollmentStatus.Active);
        db.Enrollments.Add(enrollment);
        await db.SaveChangesAsync();

        var cancelReq = TestDataBuilder.CreateCancellationRequest(
            enrollmentId: enrollment.EnrollmentId,
            studentId: student.StudentId,
            status: CancellationStatus.Pending);
        db.CancellationRequests.Add(cancelReq);
        await db.SaveChangesAsync();

        var response = await CreateSut(db).ReviewAsync(
            cancelReq.CancellationRequestId,
            approve: false,
            new ReviewCancellationRequest { AdminRemarks = "  Past drop deadline " },
            CancellationToken.None);

        Assert.Equal(CancellationStatus.Rejected, response.Status);
        Assert.Equal("Past drop deadline", response.AdminRemarks);

        var updatedEnrollment = await db.Enrollments.FindAsync(enrollment.EnrollmentId);
        Assert.Equal(EnrollmentStatus.Active, updatedEnrollment!.Status);
    }

    [Fact]
    public async Task ReviewAsync_WhenRequestAlreadyReviewed_ThrowsInvalidOperationException()
    {
        await using var testDb = new SqliteTestDatabase();
        await using var db = testDb.CreateContext();

        var student = TestDataBuilder.CreateStudent(email: "rev3@test.edu", status: StudentStatus.Approved);
        var course = TestDataBuilder.CreateCourse();
        db.Students.Add(student);
        db.Courses.Add(course);
        await db.SaveChangesAsync();

        var enrollment = TestDataBuilder.CreateEnrollment(studentId: student.StudentId, courseId: course.CourseId);
        db.Enrollments.Add(enrollment);
        await db.SaveChangesAsync();

        var cancelReq = TestDataBuilder.CreateCancellationRequest(
            enrollmentId: enrollment.EnrollmentId,
            studentId: student.StudentId,
            status: CancellationStatus.Approved);
        db.CancellationRequests.Add(cancelReq);
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateSut(db).ReviewAsync(cancelReq.CancellationRequestId, false, new ReviewCancellationRequest(), CancellationToken.None));

        Assert.Equal("This request has already been reviewed.", ex.Message);
    }

    [Fact]
    public async Task ReviewAsync_WhenMissing_ThrowsKeyNotFoundException()
    {
        await using var testDb = new SqliteTestDatabase();
        await using var db = testDb.CreateContext();

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            CreateSut(db).ReviewAsync(9999, true, new ReviewCancellationRequest(), CancellationToken.None));
    }

    [Fact]
    public async Task GetAllAsync_And_GetMineAsync_FilterAndSortCorrectly()
    {
        await using var testDb = new SqliteTestDatabase();
        await using var db = testDb.CreateContext();

        var s1 = TestDataBuilder.CreateStudent(name: "Student One", email: "one@test.edu", status: StudentStatus.Approved);
        var s2 = TestDataBuilder.CreateStudent(name: "Student Two", email: "two@test.edu", status: StudentStatus.Approved);
        var c1 = TestDataBuilder.CreateCourse(courseName: "Course A");
        db.Students.AddRange(s1, s2);
        db.Courses.Add(c1);
        await db.SaveChangesAsync();

        var e1 = TestDataBuilder.CreateEnrollment(studentId: s1.StudentId, courseId: c1.CourseId);
        var e2 = TestDataBuilder.CreateEnrollment(studentId: s2.StudentId, courseId: c1.CourseId);
        db.Enrollments.AddRange(e1, e2);
        await db.SaveChangesAsync();

        db.CancellationRequests.AddRange(
            TestDataBuilder.CreateCancellationRequest(enrollmentId: e1.EnrollmentId, studentId: s1.StudentId, status: CancellationStatus.Pending, requestedAt: new DateTime(2026, 3, 1)),
            TestDataBuilder.CreateCancellationRequest(enrollmentId: e2.EnrollmentId, studentId: s2.StudentId, status: CancellationStatus.Rejected, requestedAt: new DateTime(2026, 3, 2))
        );
        await db.SaveChangesAsync();

        var sut = CreateSut(db);

        var allPending = await sut.GetAllAsync(new CancellationQuery { Status = CancellationStatus.Pending }, CancellationToken.None);
        Assert.Single(allPending.Items);
        Assert.Equal("Student One", allPending.Items[0].StudentName);

        var mine = await sut.GetMineAsync(s2.StudentId, new CancellationQuery { SortOrder = "desc" }, CancellationToken.None);
        Assert.Single(mine.Items);
        Assert.Equal("Student Two", mine.Items[0].StudentName);
    }
}
