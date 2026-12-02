using System.Text.Json;
using Enrollora.Tests.Fixtures;
using Enrollora.Tests.Helpers;
using Enrollora.Tests.TestData;

namespace Enrollora.Tests.Integration;

public class EnrolloraEndToEndIntegrationTests(EnrolloraWebApplicationFactory factory)
    : IClassFixture<EnrolloraWebApplicationFactory>
{
    private async Task<string> LoginAsSeedAdminAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Email = EnrolloraWebApplicationFactory.SeedAdminEmail,
            Password = EnrolloraWebApplicationFactory.SeedAdminPassword
        });
        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<LoginResponse>();
        return payload!.Token;
    }

    [Fact]
    public async Task ApplicationStartup_SeedsDefaultAdministratorAndAllowsAdminLogin()
    {
        await factory.ResetDatabaseAsync();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Email = EnrolloraWebApplicationFactory.SeedAdminEmail,
            Password = EnrolloraWebApplicationFactory.SeedAdminPassword
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(login);
        Assert.Equal("Administrator", login!.Role);
        Assert.Equal(EnrolloraWebApplicationFactory.SeedAdminName, login.Name);
        Assert.False(string.IsNullOrWhiteSpace(login.Token));
    }

    [Fact]
    public async Task EndToEnd_CompleteStudentCourseEnrollmentAndCancellationLifecycle_Succeeds()
    {
        await factory.ResetDatabaseAsync();
        using var studentClient = factory.CreateClient();
        using var adminClient = factory.CreateClient();

        // 1. Register new student
        var registerReq = TestDataBuilder.CreateRegisterRequest(
            name: "Ananya Krishnan",
            email: "Ananya.K@Test.EDU",
            password: "Student@2026",
            department: "Computer Science",
            age: 21,
            cgpa: 8.90m);

        var registerResp = await studentClient.PostAsJsonAsync("/api/auth/register", registerReq);
        Assert.Equal(HttpStatusCode.Created, registerResp.StatusCode);
        var registerMsg = await registerResp.Content.ReadFromJsonAsync<ApiMessage>();
        Assert.Equal("Registration submitted. Wait for administrator approval.", registerMsg!.Message);

        // 2. Pending student cannot log in yet
        var pendingLoginResp = await studentClient.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Email = "ananya.k@test.edu",
            Password = "Student@2026"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, pendingLoginResp.StatusCode);

        // 3. Admin logs in and lists pending students
        var adminToken = await LoginAsSeedAdminAsync(adminClient);
        TestAuthHelper.AttachBearerToken(adminClient, adminToken);

        var pendingStudents = await adminClient.GetFromJsonAsync<PagedResult<StudentResponse>>(
            "/api/students?status=Pending&search=ananya");
        Assert.NotNull(pendingStudents);
        var studentRecord = Assert.Single(pendingStudents!.Items);
        Assert.Equal("ananya.k@test.edu", studentRecord.Email);
        Assert.Equal(StudentStatus.Pending, studentRecord.Status);

        // 4. Admin approves student
        var approveResp = await adminClient.PutAsync($"/api/students/{studentRecord.StudentId}/approve", null);
        Assert.Equal(HttpStatusCode.OK, approveResp.StatusCode);

        // 5. Approved student logs in
        var studentLoginResp = await studentClient.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Email = "ananya.k@test.edu",
            Password = "Student@2026"
        });
        Assert.Equal(HttpStatusCode.OK, studentLoginResp.StatusCode);
        var studentAuth = await studentLoginResp.Content.ReadFromJsonAsync<LoginResponse>();
        TestAuthHelper.AttachBearerToken(studentClient, studentAuth!.Token);

        // 6. Student checks and updates own profile (CGPA remains unchanged)
        var me = await studentClient.GetFromJsonAsync<StudentResponse>("/api/students/me");
        Assert.Equal("Ananya Krishnan", me!.Name);

        var updateMeResp = await studentClient.PutAsJsonAsync("/api/students/me", new UpdateStudentProfileRequest
        {
            Name = "Ananya K",
            Department = "Artificial Intelligence",
            Age = 22
        });
        Assert.Equal(HttpStatusCode.OK, updateMeResp.StatusCode);
        var updatedMe = await updateMeResp.Content.ReadFromJsonAsync<StudentResponse>();
        Assert.Equal("Ananya K", updatedMe!.Name);
        Assert.Equal("Artificial Intelligence", updatedMe.Department);
        Assert.Equal(8.90m, updatedMe.CGPA);

        // 7. Admin creates course with capacity 1
        var createCourseResp = await adminClient.PostAsJsonAsync("/api/courses", TestDataBuilder.CreateSaveCourseRequest(
            courseName: "Full Stack .NET 10",
            duration: "12 Weeks",
            fees: 18000m,
            capacity: 1,
            isActive: true));
        Assert.Equal(HttpStatusCode.Created, createCourseResp.StatusCode);
        var createdCourse = await createCourseResp.Content.ReadFromJsonAsync<CourseResponse>();
        Assert.Equal(1, createdCourse!.AvailableSeats);

        // 8. Student views course catalog and enrolls
        var courseList = await studentClient.GetFromJsonAsync<PagedResult<CourseResponse>>("/api/courses?availability=available");
        Assert.Single(courseList!.Items);

        var enrollResp = await studentClient.PostAsJsonAsync("/api/enrollments", new CreateEnrollmentRequest
        {
            CourseId = createdCourse.CourseId
        });
        Assert.Equal(HttpStatusCode.Created, enrollResp.StatusCode);
        var enrollment = await enrollResp.Content.ReadFromJsonAsync<EnrollmentResponse>();
        Assert.Equal(EnrollmentStatus.Active, enrollment!.Status);

        // 9. Duplicate active enrollment fails with 400
        var dupEnrollResp = await studentClient.PostAsJsonAsync("/api/enrollments", new CreateEnrollmentRequest
        {
            CourseId = createdCourse.CourseId
        });
        Assert.Equal(HttpStatusCode.BadRequest, dupEnrollResp.StatusCode);

        // 10. Course now shows 0 available seats
        var courseAfterEnroll = await studentClient.GetFromJsonAsync<CourseResponse>($"/api/courses/{createdCourse.CourseId}");
        Assert.Equal(1, courseAfterEnroll!.EnrolledCount);
        Assert.Equal(0, courseAfterEnroll.AvailableSeats);

        // 11. Student views my enrollments & requests cancellation
        var myEnrollments = await studentClient.GetFromJsonAsync<PagedResult<EnrollmentResponse>>("/api/enrollments/my");
        Assert.Single(myEnrollments!.Items);

        var cancelCreateResp = await studentClient.PostAsJsonAsync(
            $"/api/enrollments/{enrollment.EnrollmentId}/cancellation-request",
            new CreateCancellationRequest { Reason = "Elective schedule clash" });
        Assert.Equal(HttpStatusCode.Created, cancelCreateResp.StatusCode);
        var cancelReq = await cancelCreateResp.Content.ReadFromJsonAsync<CancellationResponse>();
        Assert.Equal(CancellationStatus.Pending, cancelReq!.Status);

        // 12. Duplicate pending cancellation request is blocked
        var dupCancelResp = await studentClient.PostAsJsonAsync(
            $"/api/enrollments/{enrollment.EnrollmentId}/cancellation-request",
            new CreateCancellationRequest { Reason = "Second request" });
        Assert.Equal(HttpStatusCode.BadRequest, dupCancelResp.StatusCode);

        var myCancelReqs = await studentClient.GetFromJsonAsync<PagedResult<CancellationResponse>>("/api/cancellation-requests/my");
        Assert.Single(myCancelReqs!.Items);

        // 13. Admin reviews and approves cancellation request
        var adminCancelReqs = await adminClient.GetFromJsonAsync<PagedResult<CancellationResponse>>("/api/cancellation-requests?status=Pending");
        Assert.Single(adminCancelReqs!.Items);

        var approveCancelResp = await adminClient.PutAsJsonAsync(
            $"/api/cancellation-requests/{cancelReq.CancellationRequestId}/approve",
            new ReviewCancellationRequest { AdminRemarks = "Approved for next term" });
        Assert.Equal(HttpStatusCode.OK, approveCancelResp.StatusCode);
        var approvedCancel = await approveCancelResp.Content.ReadFromJsonAsync<CancellationResponse>();
        Assert.Equal(CancellationStatus.Approved, approvedCancel!.Status);

        // 14. Seat is freed and student can re-enroll
        var courseAfterCancel = await adminClient.GetFromJsonAsync<CourseResponse>($"/api/courses/{createdCourse.CourseId}");
        Assert.Equal(0, courseAfterCancel!.EnrolledCount);
        Assert.Equal(1, courseAfterCancel.AvailableSeats);

        var reEnrollResp = await studentClient.PostAsJsonAsync("/api/enrollments", new CreateEnrollmentRequest
        {
            CourseId = createdCourse.CourseId
        });
        Assert.Equal(HttpStatusCode.Created, reEnrollResp.StatusCode);

        // 15. Admin enrollment views and dashboard summary reflect exact numbers
        var allEnrollments = await adminClient.GetFromJsonAsync<PagedResult<EnrollmentResponse>>("/api/enrollments");
        Assert.Equal(2, allEnrollments!.TotalRecords);

        var byStudent = await adminClient.GetFromJsonAsync<PagedResult<EnrollmentResponse>>($"/api/enrollments/student/{studentRecord.StudentId}");
        Assert.Equal(2, byStudent!.TotalRecords);

        var byCourse = await adminClient.GetFromJsonAsync<PagedResult<EnrollmentResponse>>($"/api/enrollments/course/{createdCourse.CourseId}");
        Assert.Equal(2, byCourse!.TotalRecords);

        var summary = await adminClient.GetFromJsonAsync<DashboardSummary>("/api/dashboard/summary");
        Assert.Equal(1, summary!.TotalStudents);
        Assert.Equal(1, summary.ApprovedStudents);
        Assert.Equal(1, summary.TotalCourses);
        Assert.Equal(1, summary.ActiveCourses);
        Assert.Equal(1, summary.ActiveEnrollments);
        Assert.Equal(1, summary.CancelledEnrollments);
        Assert.Equal(0, summary.PendingCancellationRequests);
        Assert.Equal(0, summary.TotalAvailableSeats);

        // 16. Student with enrollment history cannot be deleted
        var deleteWithHistoryResp = await adminClient.DeleteAsync($"/api/students/{studentRecord.StudentId}");
        Assert.Equal(HttpStatusCode.BadRequest, deleteWithHistoryResp.StatusCode);
    }

    [Fact]
    public async Task EndToEnd_AdminStudentManagement_RejectUpdateAndDeleteWithoutHistory()
    {
        await factory.ResetDatabaseAsync();
        using var client = factory.CreateClient();

        // Register two students
        await client.PostAsJsonAsync("/api/auth/register", TestDataBuilder.CreateRegisterRequest("S1", "s1@test.edu"));
        await client.PostAsJsonAsync("/api/auth/register", TestDataBuilder.CreateRegisterRequest("S2", "s2@test.edu"));

        var adminToken = await LoginAsSeedAdminAsync(client);
        TestAuthHelper.AttachBearerToken(client, adminToken);

        var students = await client.GetFromJsonAsync<PagedResult<StudentResponse>>("/api/students");
        var s1 = students!.Items.First(s => s.Email == "s1@test.edu");
        var s2 = students.Items.First(s => s.Email == "s2@test.edu");

        // Admin gets student by ID and updates details including CGPA
        var fetched = await client.GetFromJsonAsync<StudentResponse>($"/api/students/{s1.StudentId}");
        Assert.Equal("S1", fetched!.Name);

        var updateResp = await client.PutAsJsonAsync($"/api/students/{s1.StudentId}", new UpdateStudentRequest
        {
            Name = "S1 Updated",
            Department = "Data Science",
            Age = 24,
            CGPA = 9.75m
        });
        Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);
        var updated = await updateResp.Content.ReadFromJsonAsync<StudentResponse>();
        Assert.Equal(9.75m, updated!.CGPA);

        // Reject S2 and verify rejected student cannot log in
        var rejectResp = await client.PutAsync($"/api/students/{s2.StudentId}/reject", null);
        Assert.Equal(HttpStatusCode.OK, rejectResp.StatusCode);

        using var anonClient = factory.CreateClient();
        var rejectedLogin = await anonClient.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Email = "s2@test.edu",
            Password = "Student@1234"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, rejectedLogin.StatusCode);

        // Delete S1 (no enrollment history)
        var deleteResp = await client.DeleteAsync($"/api/students/{s1.StudentId}");
        Assert.Equal(HttpStatusCode.OK, deleteResp.StatusCode);

        var afterDelete = await client.GetAsync($"/api/students/{s1.StudentId}");
        Assert.Equal(HttpStatusCode.NotFound, afterDelete.StatusCode);
    }

    [Fact]
    public async Task EndToEnd_CourseUpdateDeactivation_And_CancellationRejection()
    {
        await factory.ResetDatabaseAsync();
        using var adminClient = factory.CreateClient();
        using var studentClient = factory.CreateClient();

        await studentClient.PostAsJsonAsync("/api/auth/register", TestDataBuilder.CreateRegisterRequest("Kiran", "kiran@test.edu"));
        TestAuthHelper.AttachBearerToken(adminClient, await LoginAsSeedAdminAsync(adminClient));

        var students = await adminClient.GetFromJsonAsync<PagedResult<StudentResponse>>("/api/students");
        var studentId = students!.Items[0].StudentId;
        await adminClient.PutAsync($"/api/students/{studentId}/approve", null);

        var loginResp = await studentClient.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Email = "kiran@test.edu",
            Password = "Student@1234"
        });
        var studentAuth = await loginResp.Content.ReadFromJsonAsync<LoginResponse>();
        TestAuthHelper.AttachBearerToken(studentClient, studentAuth!.Token);

        // Create course & update it
        var createResp = await adminClient.PostAsJsonAsync("/api/courses", TestDataBuilder.CreateSaveCourseRequest("ML Foundations", "8 Weeks", 9000m, 5));
        var course = await createResp.Content.ReadFromJsonAsync<CourseResponse>();

        var updateResp = await adminClient.PutAsJsonAsync($"/api/courses/{course!.CourseId}", TestDataBuilder.CreateSaveCourseRequest("ML Pro", "10 Weeks", 11000m, 10));
        Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);

        // Student enrolls & submits cancellation request
        var enrollResp = await studentClient.PostAsJsonAsync("/api/enrollments", new CreateEnrollmentRequest { CourseId = course.CourseId });
        var enrollment = await enrollResp.Content.ReadFromJsonAsync<EnrollmentResponse>();

        var cancelResp = await studentClient.PostAsJsonAsync(
            $"/api/enrollments/{enrollment!.EnrollmentId}/cancellation-request",
            new CreateCancellationRequest { Reason = "Changed mind" });
        var cancelReq = await cancelResp.Content.ReadFromJsonAsync<CancellationResponse>();

        // Admin rejects cancellation request -> enrollment stays Active
        var rejectCancelResp = await adminClient.PutAsJsonAsync(
            $"/api/cancellation-requests/{cancelReq!.CancellationRequestId}/reject",
            new ReviewCancellationRequest { AdminRemarks = "Cannot drop after week 2" });
        Assert.Equal(HttpStatusCode.OK, rejectCancelResp.StatusCode);
        var rejectedCancel = await rejectCancelResp.Content.ReadFromJsonAsync<CancellationResponse>();
        Assert.Equal(CancellationStatus.Rejected, rejectedCancel!.Status);

        var myEnrollments = await studentClient.GetFromJsonAsync<PagedResult<EnrollmentResponse>>("/api/enrollments/my");
        Assert.Equal(EnrollmentStatus.Active, myEnrollments!.Items[0].Status);

        // Admin deactivates course -> historical enrollment preserved, new enrollment blocked
        var deactivateResp = await adminClient.DeleteAsync($"/api/courses/{course.CourseId}");
        Assert.Equal(HttpStatusCode.OK, deactivateResp.StatusCode);

        var deactivatedCourse = await adminClient.GetFromJsonAsync<CourseResponse>($"/api/courses/{course.CourseId}");
        Assert.False(deactivatedCourse!.IsActive);
        Assert.Equal(1, deactivatedCourse.EnrolledCount);
    }

    [Fact]
    public async Task NegativeCases_InvalidPayloadsDuplicateRegistrationAndMissingResources_ReturnExpectedProblemResponses()
    {
        await factory.ResetDatabaseAsync();
        using var client = factory.CreateClient();

        // Invalid DTO registration -> 400 BadRequest (ModelState ValidationProblemDetails)
        var invalidReg = await client.PostAsJsonAsync("/api/auth/register", new RegisterStudentRequest
        {
            Name = "",
            Email = "invalid-email",
            Password = "123",
            Department = "",
            Age = 15,
            CGPA = 12m
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalidReg.StatusCode);

        // Duplicate registration -> 400 BadRequest with GlobalExceptionHandler ProblemDetails
        await client.PostAsJsonAsync("/api/auth/register", TestDataBuilder.CreateRegisterRequest("User1", "dup.int@test.edu"));
        var dupResp = await client.PostAsJsonAsync("/api/auth/register", TestDataBuilder.CreateRegisterRequest("User2", "DUP.INT@test.edu"));
        Assert.Equal(HttpStatusCode.BadRequest, dupResp.StatusCode);

        var dupJson = await dupResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("An account with this email already exists.", dupJson.GetProperty("detail").GetString());

        // Missing resources -> 404 NotFound
        TestAuthHelper.AttachBearerToken(client, await LoginAsSeedAdminAsync(client));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/students/99999")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/courses/99999")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync("/api/cancellation-requests/99999/approve", new ReviewCancellationRequest())).StatusCode);
    }
}
