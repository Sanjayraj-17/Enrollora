using Enrollora.Tests.Helpers;
using Enrollora.Tests.TestData;

namespace Enrollora.Tests.Services;

public class AuthServiceTests
{
    private readonly Mock<IRepository<Student>> _studentsRepo = new();
    private readonly Mock<IRepository<AdminUser>> _adminsRepo = new();
    private readonly Mock<IPasswordHasher> _hasher = new();
    private readonly Mock<ITokenService> _tokens = new();

    private AuthService CreateSut() =>
        new(_studentsRepo.Object, _adminsRepo.Object, _hasher.Object, _tokens.Object);

    [Fact]
    public async Task RegisterAsync_WithValidRequest_CreatesPendingStudentWithNormalizedEmailAndHashedPassword()
    {
        var students = new List<Student>();
        var admins = new List<AdminUser>();
        _studentsRepo.Setup(r => r.Query(false)).Returns(() => students.BuildMockQueryable());
        _adminsRepo.Setup(r => r.Query(false)).Returns(() => admins.BuildMockQueryable());
        _hasher.Setup(h => h.Hash("Student@1234")).Returns("HASHED_PW");

        Student? addedStudent = null;
        _studentsRepo.Setup(r => r.AddAsync(It.IsAny<Student>(), It.IsAny<CancellationToken>()))
            .Callback<Student, CancellationToken>((s, _) => addedStudent = s)
            .Returns(Task.CompletedTask);
        _studentsRepo.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var request = TestDataBuilder.CreateRegisterRequest(
            name: "  Priya Nair  ",
            email: "  PRIYA.Nair@Test.EDU ",
            password: "Student@1234",
            department: "  Computer Science  ",
            age: 22,
            cgpa: 9.1m);

        await CreateSut().RegisterAsync(request, CancellationToken.None);

        Assert.NotNull(addedStudent);
        Assert.Equal("Priya Nair", addedStudent!.Name);
        Assert.Equal("priya.nair@test.edu", addedStudent.Email);
        Assert.Equal("HASHED_PW", addedStudent.PasswordHash);
        Assert.Equal("Computer Science", addedStudent.Department);
        Assert.Equal(22, addedStudent.Age);
        Assert.Equal(9.1m, addedStudent.CGPA);
        Assert.Equal(StudentStatus.Pending, addedStudent.Status);
        Assert.Null(addedStudent.ReviewedAt);

        _hasher.Verify(h => h.Hash("Student@1234"), Times.Once);
        _studentsRepo.Verify(r => r.AddAsync(It.IsAny<Student>(), It.IsAny<CancellationToken>()), Times.Once);
        _studentsRepo.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RegisterAsync_WhenStudentEmailAlreadyExists_ThrowsInvalidOperationException()
    {
        var existing = new[] { TestDataBuilder.CreateStudent(id: 1, email: "existing@test.edu") };
        _studentsRepo.Setup(r => r.Query(false)).Returns(existing.BuildMockQueryable());
        _adminsRepo.Setup(r => r.Query(false)).Returns(Array.Empty<AdminUser>().BuildMockQueryable());

        var request = TestDataBuilder.CreateRegisterRequest(email: "EXISTING@test.edu");

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateSut().RegisterAsync(request, CancellationToken.None));

        Assert.Equal("An account with this email already exists.", ex.Message);
        _studentsRepo.Verify(r => r.AddAsync(It.IsAny<Student>(), It.IsAny<CancellationToken>()), Times.Never);
        _studentsRepo.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RegisterAsync_WhenAdminEmailAlreadyExists_ThrowsInvalidOperationException()
    {
        var admins = new[] { TestDataBuilder.CreateAdmin(id: 1, email: "admin@test.edu") };
        _studentsRepo.Setup(r => r.Query(false)).Returns(Array.Empty<Student>().BuildMockQueryable());
        _adminsRepo.Setup(r => r.Query(false)).Returns(admins.BuildMockQueryable());

        var request = TestDataBuilder.CreateRegisterRequest(email: "  Admin@Test.Edu ");

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateSut().RegisterAsync(request, CancellationToken.None));

        Assert.Equal("An account with this email already exists.", ex.Message);
        _studentsRepo.Verify(r => r.AddAsync(It.IsAny<Student>(), It.IsAny<CancellationToken>()), Times.Never);
        _studentsRepo.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RegisterAsync_WhenSaveChangesFails_PropagatesDbUpdateException()
    {
        _studentsRepo.Setup(r => r.Query(false)).Returns(Array.Empty<Student>().BuildMockQueryable());
        _adminsRepo.Setup(r => r.Query(false)).Returns(Array.Empty<AdminUser>().BuildMockQueryable());
        _hasher.Setup(h => h.Hash(It.IsAny<string>())).Returns("HASH");
        _studentsRepo.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DbUpdateException("Database write failed"));

        await Assert.ThrowsAsync<DbUpdateException>(
            () => CreateSut().RegisterAsync(TestDataBuilder.CreateRegisterRequest(), CancellationToken.None));
    }

    [Fact]
    public async Task LoginAsync_WithValidActiveAdmin_ReturnsAdministratorTokenResponse()
    {
        var admin = TestDataBuilder.CreateAdmin(
            id: 10,
            name: "System Admin",
            email: "admin@test.edu",
            passwordHash: "ADMIN_HASH",
            isActive: true);

        _adminsRepo.Setup(r => r.Query(false)).Returns(new[] { admin }.BuildMockQueryable());
        _hasher.Setup(h => h.Verify("ADMIN_HASH", "Admin@123")).Returns(true);

        var expected = new LoginResponse("jwt-admin-token", "Administrator", "System Admin", "admin@test.edu", DateTime.UtcNow.AddHours(1));
        _tokens.Setup(t => t.CreateToken("10", "System Admin", "admin@test.edu", "Administrator")).Returns(expected);

        var response = await CreateSut().LoginAsync(
            new LoginRequest { Email = "  ADMIN@test.edu ", Password = "Admin@123" },
            CancellationToken.None);

        Assert.Equal(expected, response);
        _tokens.Verify(t => t.CreateToken("10", "System Admin", "admin@test.edu", "Administrator"), Times.Once);
        _studentsRepo.Verify(r => r.Query(It.IsAny<bool>()), Times.Never);
    }

    [Fact]
    public async Task LoginAsync_WithInactiveAdmin_ThrowsUnauthorizedAccessException()
    {
        var admin = TestDataBuilder.CreateAdmin(id: 10, email: "admin@test.edu", passwordHash: "ADMIN_HASH", isActive: false);
        _adminsRepo.Setup(r => r.Query(false)).Returns(new[] { admin }.BuildMockQueryable());
        _hasher.Setup(h => h.Verify("ADMIN_HASH", "Admin@123")).Returns(true);

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            CreateSut().LoginAsync(new LoginRequest { Email = "admin@test.edu", Password = "Admin@123" }, CancellationToken.None));

        Assert.Equal("Invalid email or password.", ex.Message);
        _tokens.Verify(t => t.CreateToken(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task LoginAsync_WithAdminWrongPassword_ThrowsUnauthorizedAccessException()
    {
        var admin = TestDataBuilder.CreateAdmin(id: 10, email: "admin@test.edu", passwordHash: "ADMIN_HASH", isActive: true);
        _adminsRepo.Setup(r => r.Query(false)).Returns(new[] { admin }.BuildMockQueryable());
        _hasher.Setup(h => h.Verify("ADMIN_HASH", "WrongPass")).Returns(false);

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            CreateSut().LoginAsync(new LoginRequest { Email = "admin@test.edu", Password = "WrongPass" }, CancellationToken.None));

        Assert.Equal("Invalid email or password.", ex.Message);
    }

    [Fact]
    public async Task LoginAsync_WithValidApprovedStudent_ReturnsStudentTokenResponse()
    {
        var student = TestDataBuilder.CreateStudent(
            id: 42,
            name: "Kavya Iyer",
            email: "kavya@test.edu",
            passwordHash: "STUDENT_HASH",
            status: StudentStatus.Approved);

        _adminsRepo.Setup(r => r.Query(false)).Returns(Array.Empty<AdminUser>().BuildMockQueryable());
        _studentsRepo.Setup(r => r.Query(false)).Returns(new[] { student }.BuildMockQueryable());
        _hasher.Setup(h => h.Verify("STUDENT_HASH", "Student@1234")).Returns(true);

        var expected = new LoginResponse("jwt-student-token", "Student", "Kavya Iyer", "kavya@test.edu", DateTime.UtcNow.AddHours(1));
        _tokens.Setup(t => t.CreateToken("42", "Kavya Iyer", "kavya@test.edu", "Student")).Returns(expected);

        var response = await CreateSut().LoginAsync(
            new LoginRequest { Email = "Kavya@Test.EDU", Password = "Student@1234" },
            CancellationToken.None);

        Assert.Equal(expected, response);
        _tokens.Verify(t => t.CreateToken("42", "Kavya Iyer", "kavya@test.edu", "Student"), Times.Once);
    }

    [Fact]
    public async Task LoginAsync_WithUnknownEmail_ThrowsUnauthorizedAccessException()
    {
        _adminsRepo.Setup(r => r.Query(false)).Returns(Array.Empty<AdminUser>().BuildMockQueryable());
        _studentsRepo.Setup(r => r.Query(false)).Returns(Array.Empty<Student>().BuildMockQueryable());

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            CreateSut().LoginAsync(new LoginRequest { Email = "missing@test.edu", Password = "Password@123" }, CancellationToken.None));

        Assert.Equal("Invalid email or password.", ex.Message);
    }

    [Fact]
    public async Task LoginAsync_WithWrongStudentPassword_ThrowsUnauthorizedAccessException()
    {
        var student = TestDataBuilder.CreateStudent(id: 5, email: "student@test.edu", passwordHash: "STUDENT_HASH", status: StudentStatus.Approved);
        _adminsRepo.Setup(r => r.Query(false)).Returns(Array.Empty<AdminUser>().BuildMockQueryable());
        _studentsRepo.Setup(r => r.Query(false)).Returns(new[] { student }.BuildMockQueryable());
        _hasher.Setup(h => h.Verify("STUDENT_HASH", "BadPass")).Returns(false);

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            CreateSut().LoginAsync(new LoginRequest { Email = "student@test.edu", Password = "BadPass" }, CancellationToken.None));

        Assert.Equal("Invalid email or password.", ex.Message);
    }

    [Fact]
    public async Task LoginAsync_WithPendingStudent_ThrowsUnauthorizedAccessException()
    {
        var student = TestDataBuilder.CreateStudent(id: 6, email: "pending@test.edu", passwordHash: "STUDENT_HASH", status: StudentStatus.Pending);
        _adminsRepo.Setup(r => r.Query(false)).Returns(Array.Empty<AdminUser>().BuildMockQueryable());
        _studentsRepo.Setup(r => r.Query(false)).Returns(new[] { student }.BuildMockQueryable());
        _hasher.Setup(h => h.Verify("STUDENT_HASH", "Student@1234")).Returns(true);

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            CreateSut().LoginAsync(new LoginRequest { Email = "pending@test.edu", Password = "Student@1234" }, CancellationToken.None));

        Assert.Equal("Your account is pending administrator approval.", ex.Message);
        _tokens.Verify(t => t.CreateToken(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task LoginAsync_WithRejectedStudent_ThrowsUnauthorizedAccessException()
    {
        var student = TestDataBuilder.CreateStudent(id: 7, email: "rejected@test.edu", passwordHash: "STUDENT_HASH", status: StudentStatus.Rejected);
        _adminsRepo.Setup(r => r.Query(false)).Returns(Array.Empty<AdminUser>().BuildMockQueryable());
        _studentsRepo.Setup(r => r.Query(false)).Returns(new[] { student }.BuildMockQueryable());
        _hasher.Setup(h => h.Verify("STUDENT_HASH", "Student@1234")).Returns(true);

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            CreateSut().LoginAsync(new LoginRequest { Email = "rejected@test.edu", Password = "Student@1234" }, CancellationToken.None));

        Assert.Equal("Your registration was rejected. Contact the administrator.", ex.Message);
        _tokens.Verify(t => t.CreateToken(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }
}
