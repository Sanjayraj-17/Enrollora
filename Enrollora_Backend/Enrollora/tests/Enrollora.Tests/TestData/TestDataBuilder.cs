namespace Enrollora.Tests.TestData;

public static class TestDataBuilder
{
    public static Student CreateStudent(
        int id = 0,
        string name = "Aarav Sharma",
        string email = "aarav.sharma@test.edu",
        string passwordHash = "hashed-password",
        string department = "Computer Science",
        int age = 21,
        decimal cgpa = 8.50m,
        StudentStatus status = StudentStatus.Pending,
        DateTime? registeredAt = null,
        DateTime? reviewedAt = null) =>
        new()
        {
            StudentId = id,
            Name = name,
            Email = email,
            PasswordHash = passwordHash,
            Department = department,
            Age = age,
            CGPA = cgpa,
            Status = status,
            RegisteredAt = registeredAt ?? DateTime.UtcNow,
            ReviewedAt = reviewedAt
        };

    public static AdminUser CreateAdmin(
        int id = 0,
        string name = "Test Administrator",
        string email = "admin@test.edu",
        string passwordHash = "hashed-admin-password",
        bool isActive = true) =>
        new()
        {
            AdminUserId = id,
            Name = name,
            Email = email,
            PasswordHash = passwordHash,
            IsActive = isActive
        };

    public static Course CreateCourse(
        int id = 0,
        string courseName = "Distributed Systems",
        string duration = "12 Weeks",
        decimal fees = 15000m,
        int capacity = 30,
        bool isActive = true) =>
        new()
        {
            CourseId = id,
            CourseName = courseName,
            Duration = duration,
            Fees = fees,
            Capacity = capacity,
            IsActive = isActive
        };

    public static Enrollment CreateEnrollment(
        int id = 0,
        int studentId = 1,
        int courseId = 1,
        EnrollmentStatus status = EnrollmentStatus.Active,
        DateTime? enrolledAt = null,
        Student? student = null,
        Course? course = null) =>
        new()
        {
            EnrollmentId = id,
            StudentId = studentId,
            CourseId = courseId,
            Status = status,
            EnrolledAt = enrolledAt ?? DateTime.UtcNow,
            Student = student!,
            Course = course!
        };

    public static CancellationRequest CreateCancellationRequest(
        int id = 0,
        int enrollmentId = 1,
        int studentId = 1,
        string reason = "Schedule conflict with mandatory lab",
        CancellationStatus status = CancellationStatus.Pending,
        DateTime? requestedAt = null,
        DateTime? reviewedAt = null,
        string? adminRemarks = null,
        Student? student = null,
        Enrollment? enrollment = null) =>
        new()
        {
            CancellationRequestId = id,
            EnrollmentId = enrollmentId,
            StudentId = studentId,
            Reason = reason,
            Status = status,
            RequestedAt = requestedAt ?? DateTime.UtcNow,
            ReviewedAt = reviewedAt,
            AdminRemarks = adminRemarks,
            Student = student!,
            Enrollment = enrollment!
        };

    public static RegisterStudentRequest CreateRegisterRequest(
        string name = "Aarav Sharma",
        string email = "aarav.sharma@test.edu",
        string password = "Student@1234",
        string department = "Computer Science",
        int age = 21,
        decimal cgpa = 8.5m) =>
        new()
        {
            Name = name,
            Email = email,
            Password = password,
            Department = department,
            Age = age,
            CGPA = cgpa
        };

    public static SaveCourseRequest CreateSaveCourseRequest(
        string courseName = "Cloud Architecture",
        string duration = "8 Weeks",
        decimal fees = 12000m,
        int capacity = 25,
        bool isActive = true) =>
        new()
        {
            CourseName = courseName,
            Duration = duration,
            Fees = fees,
            Capacity = capacity,
            IsActive = isActive
        };
}
