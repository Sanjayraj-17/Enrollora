using Enrollora.Tests.Helpers;
using Enrollora.Tests.TestData;

namespace Enrollora.Tests.Services;

public class DashboardServiceTests
{
    [Fact]
    public async Task GetSummaryAsync_WhenDatabaseEmpty_ReturnsZeroMetrics()
    {
        await using var testDb = new SqliteTestDatabase();
        await using var db = testDb.CreateContext();
        var sut = new DashboardService(db);

        var summary = await sut.GetSummaryAsync(CancellationToken.None);

        Assert.Equal(0, summary.TotalStudents);
        Assert.Equal(0, summary.PendingApprovals);
        Assert.Equal(0, summary.ApprovedStudents);
        Assert.Equal(0, summary.RejectedStudents);
        Assert.Equal(0, summary.TotalCourses);
        Assert.Equal(0, summary.ActiveCourses);
        Assert.Equal(0, summary.ActiveEnrollments);
        Assert.Equal(0, summary.CancelledEnrollments);
        Assert.Equal(0, summary.PendingCancellationRequests);
        Assert.Equal(0m, summary.AverageCgpa);
        Assert.Equal(0, summary.TotalAvailableSeats);
    }

    [Fact]
    public async Task GetSummaryAsync_WithMixedRecords_ComputesAccurateKpisAndAvailableSeats()
    {
        await using var testDb = new SqliteTestDatabase();
        await using var db = testDb.CreateContext();

        var s1 = TestDataBuilder.CreateStudent(email: "d1@test.edu", cgpa: 8.50m, status: StudentStatus.Approved);
        var s2 = TestDataBuilder.CreateStudent(email: "d2@test.edu", cgpa: 9.00m, status: StudentStatus.Pending);
        var s3 = TestDataBuilder.CreateStudent(email: "d3@test.edu", cgpa: 6.50m, status: StudentStatus.Rejected);
        db.Students.AddRange(s1, s2, s3);

        var c1 = TestDataBuilder.CreateCourse(courseName: "Active Course 1", capacity: 10, isActive: true);
        var c2 = TestDataBuilder.CreateCourse(courseName: "Active Course 2", capacity: 5, isActive: true);
        var c3 = TestDataBuilder.CreateCourse(courseName: "Inactive Course", capacity: 20, isActive: false);
        db.Courses.AddRange(c1, c2, c3);
        await db.SaveChangesAsync();

        var e1 = TestDataBuilder.CreateEnrollment(studentId: s1.StudentId, courseId: c1.CourseId, status: EnrollmentStatus.Active);
        var e2 = TestDataBuilder.CreateEnrollment(studentId: s1.StudentId, courseId: c2.CourseId, status: EnrollmentStatus.Cancelled);
        db.Enrollments.AddRange(e1, e2);
        await db.SaveChangesAsync();

        db.CancellationRequests.AddRange(
            TestDataBuilder.CreateCancellationRequest(enrollmentId: e1.EnrollmentId, studentId: s1.StudentId, status: CancellationStatus.Pending),
            TestDataBuilder.CreateCancellationRequest(enrollmentId: e2.EnrollmentId, studentId: s1.StudentId, status: CancellationStatus.Approved)
        );
        await db.SaveChangesAsync();

        var summary = await new DashboardService(db).GetSummaryAsync(CancellationToken.None);

        Assert.Equal(3, summary.TotalStudents);
        Assert.Equal(1, summary.PendingApprovals);
        Assert.Equal(1, summary.ApprovedStudents);
        Assert.Equal(1, summary.RejectedStudents);
        Assert.Equal(3, summary.TotalCourses);
        Assert.Equal(2, summary.ActiveCourses);
        Assert.Equal(1, summary.ActiveEnrollments);
        Assert.Equal(1, summary.CancelledEnrollments);
        Assert.Equal(1, summary.PendingCancellationRequests);
        Assert.Equal(8.00m, summary.AverageCgpa);
        Assert.Equal(14, summary.TotalAvailableSeats);
    }
}
