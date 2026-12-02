# ENROLLORA – BACKEND TESTING DOCUMENTATION

**Project:** Enrollora – Student Enrollment Management System  
**Technology Stack:** ASP.NET Core Web API (.NET 10), EF Core 10, SQL Server, JWT Bearer, xUnit, Moq, SQLite, Coverlet  
**Executed Tests:** 195 Passed / 0 Failed / 0 Skipped  
**Latest Coverage Summary:** 54.9% Line (848/1544 incl. EF Migrations) | 94.2% App Line (excl. Migrations) | 80.3% Branch | 97.6% Method  
**Date:** December 2, 2026

---

## Table of Contents

- **Chapter 1 – Introduction:** Backend testing concepts, Enrollora goals, and technology stack
- **Chapter 2 – Project Architecture:** Layered API structure, DI, EF Core, and architecture diagram
- **Chapter 3 – Testing Project Structure:** Folder layout of tests/Enrollora.Tests and configuration files
- **Chapter 4 – Types of Testing:** Unit, Repository, Controller, Integration, AuthN/AuthZ, Negative & Edge
- **Chapter 5 – Complete Backend Testing Workflow:** AAA pattern and full HTTP request-to-database testing flow
- **Chapter 6 – Complete Test Code Explanation:** Walkthrough of helpers, fixtures, services, repos, controllers & E2E code
- **Chapter 7 – Authentication Testing Workflow:** AuthService registration, hashing, login gating, JWT & RBAC tests
- **Chapter 8 – API Endpoint Testing:** Endpoint inventory tables across all 6 controllers (26 endpoints)
- **Chapter 9 – Test Execution:** Visual Studio, Antigravity, and PowerShell dotnet CLI commands
- **Chapter 10 – Code Coverage Analysis:** Latest Coverlet & ReportGenerator metrics, charts & module breakdown
- **Chapter 11 – Test Results:** Complete 195-case execution results table from TRX output
- **Chapter 12 – How to View the Coverage Report:** Guide to exploring docs/coverage-report/index.html
- **Chapter 13 – Bugs and Limitations:** Verified testability fixes, SQLite limitations & future improvements
- **Chapter 14 – Conclusion:** Summary of quality, test coverage, and readiness for project review

---


## Chapter 1 – Introduction

Backend testing is the systematic verification of server-side application logic, REST API endpoints, database persistence, authentication rules, authorization guards, and error-handling middleware without requiring a graphical user interface. In an ASP.NET Core Web API such as Enrollora, backend tests ensure that every HTTP request, business validation rule, and Entity Framework Core query behaves predictably.


### 1.1 Why Automated Testing Is Necessary

- **Repeatability & Speed: **Manual testing via Swagger or Postman requires repetitive data setup and human checks after every code change. Automated xUnit tests verify 195 scenarios in ~5 seconds.
- **Regression Protection: **When developers refactor services or EF Core queries, automated tests immediately detect broken contracts or unintended side effects.
- **Isolation & Safety: **Running automated tests against an isolated SQLite in-memory database prevents destructive modifications to the development SQL Server database (EnrolloraDb).


### 1.2 Why Testing Is Critical for Enrollora

Enrollora manages academic enrollment workflows where bugs can cause serious data integrity or security issues:

- **Enrollment Capacity Integrity: **Courses have strict seat limits (Capacity > 0). Tests verify that active enrollments decrement available seats, full courses reject new enrollments, and approved cancellations free seats.
- **Registration Approval Gating: **Newly registered students default to Pending status and must not log in until an Administrator approves them.
- **Role-Based Security: **Students must not approve registrations, modify their own CGPA, create courses, or view other students' enrollments; Administrators must not invoke student-only self-service routes.
- **History Preservation: **Courses are soft-deactivated rather than hard-deleted, and students with enrollment history cannot be deleted.


### 1.3 Objectives & Technologies Used

| Category | Technology / Package | Version | Role in Enrollora |
|---|---|---|---|
| Runtime & Web API | .NET / ASP.NET Core | 10.0 | Controllers, Routing, Middleware, DI, JWT |
| ORM & Production DB | EF Core + SQL Server | 10.0.14 | Code-first entities, migrations, LINQ queries |
| Test Framework | xUnit + xunit.runner.visualstudio | 2.9.3 / 3.1.4 | Test discovery, assertions, parameterized [Theory] |
| Mocking | Moq | 4.21.0 | Mocking IRepository<T>, IPasswordHasher, services |
| Integration Host | Microsoft.AspNetCore.Mvc.Testing | 10.0.0 | In-memory TestServer via WebApplicationFactory<Program> |
| Isolated Test DB | Microsoft.EntityFrameworkCore.Sqlite | 10.0.14 | Relational SQLite in-memory database for tests |
| Coverage | coverlet.collector + ReportGenerator | 6.0.4 / 5.6.1 | Cobertura XML instrumentation & HTML/text reports |


## Chapter 2 – Project Architecture

Enrollora follows a clean layered architecture built around ASP.NET Core Dependency Injection (DI) and the Generic Repository Pattern. Every dependency is registered in Program.cs with a scoped lifetime so each HTTP request receives its own ApplicationDbContext and service instances.

![Figure 2.1: Enrollora Backend Layered Architecture and Request Pipeline](charts/architecture_diagram.png)
*Figure 2.1: Enrollora Backend Layered Architecture and Request Pipeline*


### 2.1 Architectural Layers

- **Client Layer: **Angular SPA (CORS origin http://localhost:4200), Swagger/Postman during development, and xUnit WebApplicationFactory HttpClient during automated integration tests.
- **Middleware & Security Pipeline: **GlobalExceptionHandler catches unhandled exceptions and serializes RFC-style ProblemDetails JSON; CORS enables Angular calls; JwtBearer validates Bearer tokens; [Authorize(Roles)] enforces role access.
- **API Controllers (6): **AuthController, StudentsController, CoursesController, EnrollmentsController, CancellationRequestsController, and DashboardController handle routing, model validation, and JWT ClaimTypes.NameIdentifier extraction.
- **Service Layer (7 + Infrastructure): **AuthService, StudentService, CourseService, EnrollmentService, CancellationRequestService, DashboardService, plus PasswordHasher and TokenService implement all business rules.
- **Repository Layer: **IRepository<TEntity> and Repository<TEntity> wrap EF Core DbSet<TEntity> operations (Query, GetByIdAsync, AddAsync, Update, Remove, SaveChangesAsync).
- **Entity Framework Core & Database: **ApplicationDbContext defines 5 entities (AdminUser, Student, Course, Enrollment, CancellationRequest), unique Email indexes, decimal precision, check constraints, and DeleteBehavior.Restrict foreign keys.


## Chapter 3 – Testing Project Structure

The test suite is located in tests/Enrollora.Tests and linked to src/Enrollora.Api in Enrollora.sln. Its folder structure separates unit tests, repository tests, controller tests, authentication/authorization tests, integration tests, and shared helpers:

**Folder layout of tests/Enrollora.Tests**

```text
tests/Enrollora.Tests/
├── Authentication/
│   └── JwtAuthenticationAndAuthorizationTests.cs
├── Controllers/
│   ├── AuthControllerTests.cs
│   ├── CancellationRequestsControllerTests.cs
│   ├── CoursesControllerTests.cs
│   ├── DashboardControllerTests.cs
│   ├── EnrollmentsControllerTests.cs
│   └── StudentsControllerTests.cs
├── Fixtures/
│   └── EnrolloraWebApplicationFactory.cs
├── Helpers/
│   ├── AsyncQueryableHelper.cs
│   ├── TestAuthHelper.cs
│   ├── TestDbContextFactory.cs
│   └── ValidationHelper.cs
├── Integration/
│   ├── EnrolloraEndToEndIntegrationTests.cs
│   └── MiddlewareTests.cs
├── Repositories/
│   └── RepositoryTests.cs
├── Services/
│   ├── AuthServiceTests.cs
│   ├── CancellationRequestServiceTests.cs
│   ├── CourseServiceTests.cs
│   ├── DashboardServiceTests.cs
│   ├── EnrollmentServiceTests.cs
│   ├── InfrastructureServicesTests.cs
│   └── StudentServiceTests.cs
├── TestData/
│   └── TestDataBuilder.cs
├── Usings.cs
├── coverlet.runsettings
└── Enrollora.Tests.csproj
```

| Folder / File | Responsibility |
|---|---|
| Authentication/ | Verifies JWT validation (missing, malformed, invalid signature, expired) and role-based 401/403 enforcement. |
| Controllers/ | Unit-tests all 6 controllers with mocked services, claim parsing, DTO validation, and [Authorize] attributes. |
| Fixtures/ | Hosts EnrolloraWebApplicationFactory for isolated full-stack ASP.NET Core integration testing. |
| Helpers/ | Provides SqliteTestDatabase, AsyncQueryableHelper, TestAuthHelper, and ValidationHelper. |
| Integration/ | Tests middleware exception mapping and complete multi-step HTTP + database lifecycles. |
| Repositories/ | Verifies Repository<TEntity> CRUD, tracking modes, and SQLite constraint enforcement. |
| Services/ | Unit-tests every business service and security infrastructure service. |
| TestData/ | TestDataBuilder creates consistent Student, AdminUser, Course, Enrollment, and DTO objects. |
| Usings.cs & coverlet.runsettings | Global xUnit/Moq/API namespaces and Coverlet Cobertura coverage rules. |


## Chapter 4 – Types of Testing

To achieve high confidence across both isolated business rules and real HTTP/database wiring, the Enrollora test suite implements eight complementary testing types:

| Testing Type | Purpose | How Implemented in Enrollora |
|---|---|---|
| 1. Unit Testing | Verify individual service methods in isolation from databases or HTTP. | AuthServiceTests, StudentServiceTests, CourseServiceTests, InfrastructureServicesTests using Moq + AsyncQueryableHelper; plus SQLite-backed service tests for transactional/relational services. |
| 2. Repository Testing | Verify EF Core data-access behavior and tracking semantics. | RepositoryTests exercises AddAsync, GetByIdAsync, Query(tracking), Update, Remove, SaveChangesAsync, and unique-email DbUpdateException on SQLite. |
| 3. Controller Testing | Verify controller HTTP responses, claim parsing, and attributes. | All 6 controller test classes mock their service interfaces and inspect OkObjectResult, CreatedAtActionResult, NameIdentifier extraction, and [Authorize] attributes. |
| 4. Integration Testing | Verify full request pipeline: routing, DI, middleware, EF Core, and DB. | EnrolloraEndToEndIntegrationTests boots WebApplicationFactory<Program> with SQLite and executes multi-step student/course/enrollment/cancellation workflows. |
| 5. Authentication Testing | Verify JWT token issuance, signing, claims, and expiry checks. | JwtAuthenticationAndAuthorizationTests and TokenService tests verify valid tokens, malformed strings, wrong signing keys, and expired tokens (401). |
| 6. Authorization Testing | Verify Role-Based Access Control (Administrator vs Student). | Parameterized [Theory] tests verify 403 Forbidden across all 16 admin-only and 6 student-only routes plus unknown role 'Guest'. |
| 7. Negative Testing | Verify clean rejection of invalid inputs and rule violations. | Tests duplicate emails, wrong passwords, invalid DTOs, inactive courses, duplicate active enrollments, and missing records (400/401/404). |
| 8. Edge Case Testing | Verify boundary values and state-transition edge conditions. | Tests Age 17/60 and CGPA 0/10 boundaries, PageSize clamping (>100), re-enrollment after Cancelled status, and empty DB dashboard zeros. |


## Chapter 5 – Complete Backend Testing Workflow

Every automated test in Enrollora follows the structured Arrange–Act–Assert (AAA) pattern at the code level, while integration tests also traverse the entire ASP.NET Core HTTP-to-database request pipeline.

![Figure 5.1: AAA Unit Testing Pipeline and End-to-End Integration Request Flow](charts/testing_workflow_diagram.png)
*Figure 5.1: AAA Unit Testing Pipeline and End-to-End Integration Request Flow*


### 5.1 The Arrange – Act – Assert (AAA) Execution Flow

- **Test Input: **Realistic inputs or boundary values are built using TestDataBuilder or xUnit [InlineData] parameters.
- **Arrange: **Dependencies are prepared—either Moq mocks (e.g., _studentsRepo.Setup(...)) or a fresh SQLite in-memory database (new SqliteTestDatabase() or factory.ResetDatabaseAsync()).
- **Act: **The target controller, service, repository method, or HTTP endpoint is invoked.
- **Assert: **Return values, HTTP status codes, persisted database state, thrown exceptions, and repository method invocations (Times.Once / Times.Never) are verified.
- **Test Result: **xUnit reports Passed/Failed per test case while Coverlet records line, branch, and method execution counts.


### 5.2 Request Flow Between Layers in Integration Tests

- **1. Client / HttpClient: **Sends HTTP request with JSON body and optional Authorization: Bearer <JWT> header.
- **2. Middleware Pipeline: **GlobalExceptionHandler wraps execution; UseAuthentication() validates the JWT signature, issuer, audience, and lifetime; UseAuthorization() checks [Authorize(Roles)].
- **3. API Controller: **ASP.NET Core binds DTOs, runs DataAnnotation validation (returning 400 ValidationProblemDetails on invalid input), and extracts ClaimTypes.NameIdentifier for student endpoints.
- **4. Service Layer: **Executes domain validations (e.g., checking StudentStatus.Approved, Course.IsActive, seat capacity inside a Serializable transaction) or throws typed exceptions (KeyNotFoundException -> 404, InvalidOperationException -> 400, UnauthorizedAccessException -> 401).
- **5. Repository & EF Core: **Translates LINQ queries and entity changes into SQLite SQL commands and enforces unique indexes and CHECK constraints.


## Chapter 6 – Complete Test Code Explanation

This chapter walks through the actual helper classes, fixtures, and test classes implemented in tests/Enrollora.Tests, explaining what each important code block does and how it verifies the production backend.


### 6.1 Helpers/TestDbContextFactory.cs (SqliteTestDatabase & SqliteDecimalModelCustomizer)

Related Application Class: ApplicationDbContext (src/Enrollora.Api/Data/ApplicationDbContext.cs)

Purpose: Creates an isolated in-memory SQLite database per test and resolves SQLite's decimal-to-TEXT affinity issue so numeric CHECK constraints and AVG() queries behave like SQL Server.

**tests/Enrollora.Tests/Helpers/TestDbContextFactory.cs**

```csharp
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Enrollora.Tests.Helpers;

/// <summary>
/// Manages an isolated SQLite in-memory database for unit, repository, and service tests.
/// Keeping the SqliteConnection open preserves the in-memory database across DbContext instances.
/// </summary>
public sealed class SqliteTestDatabase : IDisposable, IAsyncDisposable
{
    private readonly SqliteConnection _connection;

    public SqliteTestDatabase()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        using var context = CreateContext();
        context.Database.EnsureCreated();
    }

    public ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection)
            .ReplaceService<IModelCustomizer, SqliteDecimalModelCustomizer>()
            .Options;

        return new ApplicationDbContext(options);
    }

    public void Dispose() => _connection.Dispose();

    public ValueTask DisposeAsync() => _connection.DisposeAsync();
}

/// <summary>
/// Converts decimal properties to REAL (double) under SQLite so numeric CHECK constraints
/// (e.g., CK_Students_CGPA, CK_Courses_Fees) and AVG() aggregates behave like SQL Server.
/// </summary>
public sealed class SqliteDecimalModelCustomizer(ModelCustomizerDependencies dependencies)
    : RelationalModelCustomizer(dependencies)
{
    public override void Customize(ModelBuilder modelBuilder, DbContext context)
    {
        base.Customize(modelBuilder, context);

        if (!context.Database.IsSqlite())
            return;

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entityType.GetProperties())
            {
                if (property.ClrType == typeof(decimal))
                {
                    property.SetValueConverter(
                        new ValueConverter<decimal, double>(v => (double)v, v => (decimal)v));
                }
                else if (property.ClrType == typeof(decimal?))
                {
                    property.SetValueConverter(
                        new ValueConverter<decimal?, double?>(
                            v => v.HasValue ? (double)v.Value : null,
                            v => v.HasValue ? (decimal)v.Value : null));
                }
            }
```

> **Line-by-Line Code Explanation**
> - new SqliteConnection("DataSource=:memory:") + _connection.Open(): Keeps the in-memory SQLite database alive across multiple DbContext instances until Dispose() closes the connection.
> - context.Database.EnsureCreated(): Builds tables, indexes, foreign keys, and CHECK constraints directly from ApplicationDbContext without running SQL Server-only migration DDL.
> - SqliteDecimalModelCustomizer: Overrides EF Core's RelationalModelCustomizer only when context.Database.IsSqlite() is true, adding a ValueConverter<decimal, double> so SQLite stores CGPA and Fees as REAL instead of TEXT (fixing CK_Students_CGPA comparison '[CGPA] <= 10').


### 6.2 Helpers/AsyncQueryableHelper.cs

Purpose: Enables Moq setups on IRepository<T>.Query() to support EF Core asynchronous LINQ methods such as AnyAsync(), FirstOrDefaultAsync(), CountAsync(), and ToListAsync().

**tests/Enrollora.Tests/Helpers/AsyncQueryableHelper.cs (lines 1–45)**

```csharp
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;

namespace Enrollora.Tests.Helpers;

/// <summary>
/// Wraps an in-memory collection as an EF Core-compatible async IQueryable
/// so mocked IRepository&lt;T&gt;.Query() calls support AnyAsync, FirstOrDefaultAsync, CountAsync, and ToListAsync.
/// </summary>
public static class AsyncQueryableHelper
{
    public static IQueryable<T> BuildMockQueryable<T>(this IEnumerable<T> source) =>
        new TestAsyncEnumerable<T>(source);
}

internal sealed class TestAsyncQueryProvider<TEntity>(IQueryProvider inner) : IAsyncQueryProvider
{
    public IQueryable CreateQuery(Expression expression) =>
        new TestAsyncEnumerable<TEntity>(expression);

    public IQueryable<TElement> CreateQuery<TElement>(Expression expression) =>
        new TestAsyncEnumerable<TElement>(expression);

    public object? Execute(Expression expression) =>
        inner.Execute(expression);

    public TResult Execute<TResult>(Expression expression) =>
        inner.Execute<TResult>(expression);

    public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken = default)
    {
        var expectedResultType = typeof(TResult).GetGenericArguments()[0];
        var executionResult = typeof(IQueryProvider)
            .GetMethod(
                name: nameof(IQueryProvider.Execute),
                genericParameterCount: 1,
                types: [typeof(Expression)])!
            .MakeGenericMethod(expectedResultType)
            .Invoke(this, [expression]);

        return (TResult)typeof(Task)
            .GetMethod(nameof(Task.FromResult))!
            .MakeGenericMethod(expectedResultType)
            .Invoke(null, [executionResult])!;
    }
```

> **How It Works**
> - BuildMockQueryable<T>() wraps any IEnumerable<T> inside TestAsyncEnumerable<T> implementing both IAsyncEnumerable<T> and IOrderedQueryable<T>.
> - TestAsyncQueryProvider<TEntity>.ExecuteAsync<TResult>() evaluates the LINQ expression synchronously against the in-memory collection and wraps the result in Task.FromResult(...) so EF Core async extensions complete seamlessly in unit tests.


### 6.3 Fixtures/EnrolloraWebApplicationFactory.cs & Helpers/TestAuthHelper.cs

Related Application Class: Program.cs, DbSeeder.cs, TokenService.cs

Purpose: Boots the real ASP.NET Core Web API inside an in-memory TestServer, replacing SQL Server with isolated SQLite and overriding secrets with test-only values.

**tests/Enrollora.Tests/Fixtures/EnrolloraWebApplicationFactory.cs (lines 26–70)**

```csharp

    public EnrolloraWebApplicationFactory()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, configBuilder) =>
        {
            configBuilder.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "DataSource=:memory:",
                ["Jwt:Key"] = TestAuthHelper.TestJwtKey,
                ["Jwt:Issuer"] = TestAuthHelper.TestIssuer,
                ["Jwt:Audience"] = TestAuthHelper.TestAudience,
                ["Jwt:ExpiryMinutes"] = "60",
                ["SeedAdmin:Name"] = SeedAdminName,
                ["SeedAdmin:Email"] = SeedAdminEmail,
                ["SeedAdmin:Password"] = SeedAdminPassword
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<ApplicationDbContext>>();
            services.RemoveAll<ApplicationDbContext>();

            services.AddDbContext<ApplicationDbContext>(options =>
                options.UseSqlite(_connection)
                       .ReplaceService<IModelCustomizer, SqliteDecimalModelCustomizer>());

            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                options.TokenValidationParameters.ValidIssuer = TestAuthHelper.TestIssuer;
                options.TokenValidationParameters.ValidAudience = TestAuthHelper.TestAudience;
                options.TokenValidationParameters.IssuerSigningKey =
                    new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestAuthHelper.TestJwtKey));
            });
        });
    }
```

> **Key Configuration Decisions Explained**
> - ConfigureAppConfiguration overrides ConnectionStrings:DefaultConnection, Jwt:*, and SeedAdmin:* so tests never read or modify production/development secrets.
> - RemoveAll<IDbContextOptionsConfiguration<ApplicationDbContext>>() is required in EF Core 10 alongside RemoveAll<DbContextOptions<ApplicationDbContext>>() to avoid 'multiple database providers registered' errors.
> - PostConfigure<JwtBearerOptions> ensures JwtBearer middleware uses the exact same TestAuthHelper signing key, issuer, and audience as TokenService, even though Program.cs reads builder.Configuration['Jwt:Key'] early during startup.


### 6.4 Repositories/RepositoryTests.cs

Related Application Class: Repository<TEntity> (src/Enrollora.Api/Repositories/Repository.cs)

Test Methods (8, all Passed): AddAsync_And_SaveChangesAsync_PersistsEntityAndGeneratesId, GetByIdAsync_WhenRecordExists_ReturnsEntity, GetByIdAsync_WhenRecordMissing_ReturnsNull, Query_WithTrackingFalse_DoesNotTrackReturnedEntities, Query_WithTrackingTrue_PersistsModificationsOnSaveChanges, Update_PersistsModifiedEntityChanges, Remove_DeletesEntityFromDatabase, SaveChangesAsync_WhenDuplicateStudentEmail_ThrowsDbUpdateException.

**Tracking vs No-Tracking Verification in RepositoryTests.cs**

```csharp

        Assert.Null(found);
    }

    [Fact]
    public async Task Query_WithTrackingFalse_DoesNotTrackReturnedEntities()
    {
        await using var testDb = new SqliteTestDatabase();
        await using var seedContext = testDb.CreateContext();
        var student = TestDataBuilder.CreateStudent(email: "notrack@test.edu", name: "Original Name");
        seedContext.Students.Add(student);
        await seedContext.SaveChangesAsync();

        await using var readContext = testDb.CreateContext();
        var repo = new Repository<Student>(readContext);

        var fetched = await repo.Query(tracking: false)
            .FirstOrDefaultAsync(x => x.StudentId == student.StudentId);

        Assert.NotNull(fetched);
        fetched!.Name = "Mutated Unsaved";
        await repo.SaveChangesAsync();

        await using var verifyContext = testDb.CreateContext();
        var persisted = await verifyContext.Students.FindAsync(student.StudentId);
```

> **AAA Breakdown**
> - Arrange: Seeds a Student with Name = 'Original Name' in one DbContext, then opens a fresh readContext with Repository<Student>.
> - Act: Fetches via Query(tracking: false), modifies Name = 'Mutated Unsaved', and calls SaveChangesAsync().
> - Assert: Opens a third verifyContext and confirms the persisted Name is still 'Original Name', proving AsNoTracking() worked.


### 6.5 Services/AuthServiceTests.cs

Related Application Class: AuthService (src/Enrollora.Api/Services/AuthService.cs)

Dependencies Mocked: IRepository<Student>, IRepository<AdminUser>, IPasswordHasher, ITokenService.

Test Methods (12, all Passed): Covers valid registration, email normalization, duplicate student/admin email rejection, DB SaveChanges failure, active/inactive admin login, wrong passwords, approved/pending/rejected student login, and unknown email.

**AuthServiceTests.RegisterAsync_WithValidRequest_CreatesPendingStudentWithNormalizedEmailAndHashedPassword**

```csharp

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
```

> **Explanation of Verified Behavior**
> - Input email '  PRIYA.Nair@Test.EDU ' is verified to normalize to 'priya.nair@test.edu', while Name and Department are trimmed.
> - PasswordHasher.Hash('Student@1234') is verified to be called exactly once and stored as PasswordHash.
> - Status is verified to default to StudentStatus.Pending with ReviewedAt == null, and SaveChangesAsync is called once.


### 6.6 StudentServiceTests, CourseServiceTests, DashboardServiceTests & InfrastructureServicesTests

- **StudentServiceTests (14 Passed): **Mocks IRepository<Student> to verify filtering (Status, Department, Age, CGPA), paging normalization (PageNumber < 1, PageSize > 100), sorting, UpdateMeAsync preserving CGPA/Email/Status, Admin UpdateAsync updating CGPA, ReviewAsync (Approved/Rejected, rejecting Pending argument and non-pending students), DeleteAsync blocking students with enrollment history, and DbUpdateException propagation.
- **CourseServiceTests (9 Passed): **Mocks IRepository<Course> and IRepository<Enrollment> to verify Active-only enrollment seat calculations, 'available' vs 'full' filtering, fee/capacity filters, capacity-below-active-enrollments guard in UpdateAsync, and DeactivateAsync soft-delete.
- **DashboardServiceTests (2 Passed): **Uses SqliteTestDatabase with DashboardService to verify zero metrics on an empty database and exact student/course/enrollment/cancellation counts, rounded AverageCgpa (8.00), and TotalAvailableSeats (14) on mixed data.
- **InfrastructureServicesTests (4 Passed): **Tests real PasswordHasher salting/verification and TokenService JWT claim generation (NameIdentifier, Name, Email, Role) plus 120-minute default expiry fallback.


### 6.7 Services/EnrollmentServiceTests.cs & Services/CancellationRequestServiceTests.cs

Related Application Classes: EnrollmentService, CancellationRequestService

Because EnrollmentService starts a Serializable database transaction directly on ApplicationDbContext and both services perform multi-table Include/ThenInclude joins, tests use SqliteTestDatabase with real Repository<T> instances (plus a Moq SaveChangesAsync failure test in EnrollmentServiceTests).

**Re-enrollment after Cancelled status in EnrollmentServiceTests.cs**

```csharp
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
```

**Approving cancellation request updates enrollment status in CancellationRequestServiceTests.cs**

```csharp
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
```


### 6.8 Controllers/*Tests.cs (All 6 Controllers)

Each controller test class mocks its corresponding service interface, tests return types and status codes, verifies ClaimTypes.NameIdentifier extraction and missing-claim UnauthorizedAccessException guards, validates DTO DataAnnotations via ValidationHelper, and inspects [Authorize(Roles = ...)] attributes via reflection.

**JWT Claim Extraction & Missing-Claim Guard in StudentsControllerTests.cs**

```csharp
        var result = await CreateSut().GetById(5, CancellationToken.None);

        Assert.Equal(expected, result);
    }

    [Fact]
    public async Task GetMe_ExtractsStudentIdFromJwtClaimAndReturnsProfile()
    {
        var expected = new StudentResponse(42, "Self", "self@test.edu", "CS", 20, 8.2m, StudentStatus.Approved, DateTime.UtcNow, null);
        _service.Setup(s => s.GetMeAsync(42, It.IsAny<CancellationToken>())).ReturnsAsync(expected);

        var controller = CreateSut(TestAuthHelper.CreatePrincipal("42", "Student"));
        var result = await controller.GetMe(CancellationToken.None);

        Assert.Equal(expected, result);
        _service.Verify(s => s.GetMeAsync(42, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetMe_WhenNameIdentifierClaimMissing_ThrowsUnauthorizedAccessException()
    {
```


### 6.9 Authentication & Integration Tests

JwtAuthenticationAndAuthorizationTests (46 parameterized/fact cases, all Passed) verifies 401 Unauthorized on 24 protected endpoints without tokens, 401 on malformed/wrong-key/expired tokens, and 403 Forbidden across all role-restricted routes. MiddlewareTests (6 cases, all Passed) tests GlobalExceptionHandler mapping for all 5 exception types. EnrolloraEndToEndIntegrationTests (5 multi-step E2E scenarios, all Passed) exercises full registration -> approval -> login -> course creation -> enrollment -> cancellation -> approval -> re-enrollment -> dashboard KPIs -> negative error responses.


## Chapter 7 – Authentication Testing Workflow

Authentication and role-based authorization form the security backbone of Enrollora. AuthService handles both student registration and unified Admin/Student login.

![Figure 7.1: Enrollora Registration, Login, JWT Issuance, and RBAC Testing Workflow](charts/auth_workflow_diagram.png)
*Figure 7.1: Enrollora Registration, Login, JWT Issuance, and RBAC Testing Workflow*

**Production AuthService Implementation (src/Enrollora.Api/Services/AuthService.cs)**

```csharp
    public async Task RegisterAsync(RegisterStudentRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();

        if (await students.Query().AnyAsync(x => x.Email == email, ct) ||
            await admins.Query().AnyAsync(x => x.Email == email, ct))
            throw new InvalidOperationException("An account with this email already exists.");

        await students.AddAsync(new Student
        {
            Name = request.Name.Trim(),
            Email = email,
            PasswordHash = hasher.Hash(request.Password),
            Department = request.Department.Trim(),
            Age = request.Age,
            CGPA = request.CGPA,
            Status = StudentStatus.Pending,
            RegisteredAt = DateTime.UtcNow
        }, ct);

        await students.SaveChangesAsync(ct);
    }

    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();

        var admin = await admins.Query().FirstOrDefaultAsync(x => x.Email == email, ct);
        if (admin is not null)
        {
            if (!admin.IsActive || !hasher.Verify(admin.PasswordHash, request.Password))
                throw new UnauthorizedAccessException("Invalid email or password.");

            return tokens.CreateToken(
                admin.AdminUserId.ToString(), admin.Name, admin.Email, "Administrator");
        }

        var student = await students.Query().FirstOrDefaultAsync(x => x.Email == email, ct);
        if (student is null || !hasher.Verify(student.PasswordHash, request.Password))
            throw new UnauthorizedAccessException("Invalid email or password.");

        if (student.Status == StudentStatus.Pending)
            throw new UnauthorizedAccessException("Your account is pending administrator approval.");

        if (student.Status == StudentStatus.Rejected)
            throw new UnauthorizedAccessException("Your registration was rejected. Contact the administrator.");

        return tokens.CreateToken(
            student.StudentId.ToString(), student.Name, student.Email, "Student");
    }
```


### 7.1 Step-by-Step Code & Test Verification

- **Email Normalization: **var email = request.Email.Trim().ToLowerInvariant(); removes leading/trailing spaces and converts uppercase letters to lowercase so 'ADMIN@TEST.EDU' and 'admin@test.edu' resolve identically.
- **Cross-Table Duplicate Check: **Checks both students.Query().AnyAsync(x => x.Email == email) and admins.Query().AnyAsync(x => x.Email == email). AuthServiceTests confirms InvalidOperationException is thrown for both student and admin collisions without calling AddAsync.
- **Password Hashing & Pending Status: **hasher.Hash(request.Password) generates a salted ASP.NET Core Identity hash and sets Status = StudentStatus.Pending. InfrastructureServicesTests verifies distinct salted hashes and verification results.
- **Admin Login Branch: **Checks AdminUsers first. If !admin.IsActive or !hasher.Verify(...) fails, throws UnauthorizedAccessException('Invalid email or password.'). Active admins receive a token with Role = 'Administrator'.
- **Student Login Gating: **Verifies password hash, then blocks StudentStatus.Pending ('Your account is pending administrator approval.') and StudentStatus.Rejected ('Your registration was rejected. Contact the administrator.') with HTTP 401.
- **JWT Claims & RBAC Enforcement: **TokenService embeds NameIdentifier, Name, Email, and Role claims signed with HmacSha256. JwtAuthenticationAndAuthorizationTests proves expired, tampered, and cross-role tokens are rejected with 401 or 403.


## Chapter 8 – API Endpoint Testing

The table below documents all 26 actual endpoints implemented across the 6 Enrollora API controllers and verified via controller unit tests, RBAC tests, and integration tests:

| Module | Method | Endpoint | Access Role | Test Scenario | Expected Response |
|---|---|---|---|---|---|
| Authentication | POST | /api/auth/register | Public (Anonymous) | Valid student registration payload | 201 Created with ApiMessage; Student saved as Pending |
| Authentication | POST | /api/auth/register | Public (Anonymous) | Duplicate email (student/admin) or invalid DTO | 400 BadRequest (ProblemDetails / ValidationProblemDetails) |
| Authentication | POST | /api/auth/login | Public (Anonymous) | Active admin or approved student valid credentials | 200 OK with LoginResponse (JWT, Role, Name, Email, ExpiresAt) |
| Authentication | POST | /api/auth/login | Public (Anonymous) | Wrong password, inactive admin, pending or rejected student | 401 Unauthorized |
| Students | GET | /api/students | Administrator | Query with search, status, department, age/CGPA & paging | 200 OK with PagedResult<StudentResponse> (403 for Student) |
| Students | GET | /api/students/{id} | Administrator | Existing student ID vs missing ID | 200 OK (StudentResponse) or 404 NotFound |
| Students | GET | /api/students/me | Student | Authenticated student retrieves own profile via JWT claim | 200 OK (StudentResponse) (403 for Admin) |
| Students | PUT | /api/students/me | Student | Update own name, department, age (CGPA protected) | 200 OK with updated profile; CGPA unchanged |
| Students | PUT | /api/students/{id} | Administrator | Admin updates student details including CGPA | 200 OK with updated StudentResponse |
| Students | PUT | /api/students/{id}/approve | Administrator | Approve Pending student vs already-reviewed student | 200 OK ('Student approved.') or 400 BadRequest |
| Students | PUT | /api/students/{id}/reject | Administrator | Reject Pending student registration | 200 OK ('Student registration rejected.') |
| Students | DELETE | /api/students/{id} | Administrator | Delete student without vs with enrollment history | 200 OK ('Student deleted.') or 400 BadRequest |
| Courses | GET | /api/courses | Administrator, Student | Filter by search, active state, availability, fees, capacity | 200 OK with PagedResult<CourseResponse> |
| Courses | GET | /api/courses/{id} | Administrator, Student | Existing course ID vs missing course ID | 200 OK (CourseResponse with AvailableSeats) or 404 NotFound |
| Courses | POST | /api/courses | Administrator | Create course with valid DTO vs Student attempt | 201 CreatedAtAction (CourseResponse) / 403 for Student |
| Courses | PUT | /api/courses/{id} | Administrator | Update course; reject if capacity < active enrollments | 200 OK (CourseResponse) or 400 BadRequest |
| Courses | DELETE | /api/courses/{id} | Administrator | Deactivate course while preserving enrollment history | 200 OK (ApiMessage); IsActive becomes false |
| Enrollments | GET | /api/enrollments | Administrator | List all enrollments with filters & sorting | 200 OK with PagedResult<EnrollmentResponse> |
| Enrollments | GET | /api/enrollments/my | Student | List current student's enrollments from JWT claim | 200 OK with PagedResult<EnrollmentResponse> |
| Enrollments | GET | /api/enrollments/student/{studentId} | Administrator | List enrollments for specified student ID | 200 OK with PagedResult<EnrollmentResponse> |
| Enrollments | GET | /api/enrollments/course/{courseId} | Administrator | List enrollments for specified course ID | 200 OK with PagedResult<EnrollmentResponse> |
| Enrollments | POST | /api/enrollments | Student | Enroll approved student vs duplicate / full / inactive course | 201 CreatedAtAction or 400 BadRequest |
| Cancellation Requests | POST | /api/enrollments/{enrollmentId}/cancellation-request | Student | Submit cancellation for active owned enrollment vs duplicate | 201 Created (CancellationResponse) or 400 BadRequest |
| Cancellation Requests | GET | /api/cancellation-requests | Administrator | List all cancellation requests with status/course filters | 200 OK with PagedResult<CancellationResponse> |
| Cancellation Requests | GET | /api/cancellation-requests/my | Student | List current student's cancellation requests | 200 OK with PagedResult<CancellationResponse> |
| Cancellation Requests | PUT | /api/cancellation-requests/{id}/approve | Administrator | Approve pending request; marks enrollment Cancelled | 200 OK (Approved) or 404/400 on missing/reviewed |
| Cancellation Requests | PUT | /api/cancellation-requests/{id}/reject | Administrator | Reject pending request; enrollment remains Active | 200 OK (Rejected); enrollment stays Active |
| Dashboard | GET | /api/dashboard/summary | Administrator | Retrieve aggregated student, course, enrollment & CGPA KPIs | 200 OK (DashboardSummary) (403 for Student) |


## Chapter 9 – Test Execution

Tests can be executed from Visual Studio Test Explorer, inside Antigravity, or directly from PowerShell at the solution root (D:\projects\Enrollora\Enrollora_Backend\Enrollora).


### 9.1 Executing in Visual Studio & Antigravity

- **Visual Studio 2026: **Open Enrollora.sln, open Test -> Test Explorer (Ctrl+E, T), and click 'Run All Tests in View'. All 195 tests appear grouped by namespace.
- **Antigravity IDE: **Run dotnet test commands directly in the integrated terminal or ask the agent to execute, collect coverage, and analyze failures.


### 9.2 PowerShell CLI Commands Explained

**Exact PowerShell commands for restore, build, test, coverage, and report generation**

```powershell
# 1. Restore NuGet dependencies for Enrollora.Api and Enrollora.Tests
dotnet restore

# 2. Compile both projects without re-running NuGet restore
dotnet build --no-restore

# 3. Execute all 195 xUnit tests
dotnet test --no-build

# 4. Run tests in a specific test class (e.g., AuthServiceTests)
dotnet test --filter "FullyQualifiedName~AuthServiceTests"

# 5. Run one specific test method
dotnet test --filter "FullyQualifiedName=Enrollora.Tests.Services.AuthServiceTests.LoginAsync_WithPendingStudent_ThrowsUnauthorizedAccessException"

# 6. Execute tests and collect XPlat Cobertura code coverage
dotnet test --settings "tests\Enrollora.Tests\coverlet.runsettings" --collect:"XPlat Code Coverage" --results-directory "tests\Enrollora.Tests\TestResults"

# 7. Generate the interactive HTML coverage dashboard
reportgenerator -reports:"tests\Enrollora.Tests\TestResults\*\coverage.cobertura.xml" -targetdir:"docs\coverage-report" -reporttypes:"Html;TextSummary;MarkdownSummaryGithub" 
```


## Chapter 10 – Code Coverage Analysis

Code coverage measures how much of the production codebase (src/Enrollora.Api) is executed when running the automated test suite. The latest verified Coverlet + ReportGenerator output in docs/coverage-report/Summary.txt (generated December 2, 2026 at 22:35:17 from Cobertura XML) reports:

| Coverage Metric | Latest Full Report (All 48 Classes) | Application Code Excl. Migrations (46 Classes) | Meaning |
|---|---|---|---|
| Line Coverage | 54.9% (848 / 1544 lines) | 94.2% (848 / 900 lines) | Percentage of executable code lines executed by tests |
| Branch Coverage | 80.3% (164 / 204 branches) | 80.3% (164 / 204 branches) | Percentage of if/switch/ternary decision paths taken |
| Method Coverage | 97.6% (254 / 260 methods) | 99.2% (254 / 256 methods) | Percentage of methods entered at least once |
| Full Method Coverage | 95.3% (248 / 260 methods) | 96.8% (248 / 256 methods) | Percentage of methods with 100% of their lines covered |

> **Why Full Assembly Line Coverage Is 54.9% While App Code Coverage Is 94.2%**
> - The full ReportGenerator run includes Enrollora.Api.Migrations.InitialCreate and ApplicationDbContextModelSnapshot (644 coverable lines and 4 methods), which are auto-generated SQL Server DDL files at 0% coverage under SQLite tests.
> - When those 2 generated migration files are excluded (as configured in coverlet.runsettings), 848 of 900 application lines (94.2%) are covered, and all 6 controllers reach 100% line coverage.

![Figure 10.1: Enrollora Overall Coverage Metrics (Full Assembly vs Application Code)](charts/coverage_summary_chart.png)
*Figure 10.1: Enrollora Overall Coverage Metrics (Full Assembly vs Application Code)*

![Figure 10.2: Line Coverage by Enrollora Backend Module](charts/module_coverage_chart.png)
*Figure 10.2: Line Coverage by Enrollora Backend Module*


### 10.1 Module-by-Module Coverage Breakdown

| Module / Class | Line Coverage | Branch Coverage | Notes |
|---|---|---|---|
| Controllers (All 6) | 100.0% | 100.0% (where applicable) | All endpoints, claims, attributes & DTO rules covered |
| ApplicationDbContext | 100.0% | — | EF model builder, indexes, check constraints & FKs verified |
| Repository<TEntity> | 100.0% | 100.0% | All CRUD, tracking, and SaveChanges paths covered |
| GlobalExceptionHandler | 100.0% | 100.0% | All 5 exception branches + passthrough covered |
| AuthService | 100.0% | 100.0% | Registration & all Admin/Student login branches covered |
| DashboardService | 100.0% | 100.0% | Empty DB & mixed KPI aggregation covered |
| PasswordHasher & TokenService | 100.0% | 100.0% | Hashing, verification, claims & default expiry fallback |
| EnrollmentService | 97.2% | 79.4% | CreateAsync 100%; optional date/sort combinations in GetPageAsync |
| CancellationRequestService | 94.5% | 82.1% | CreateAsync & ReviewAsync covered; some GetPageAsync filters remain |
| CourseService | 94.4% | 76.3% | CRUD & availability covered; duration/capacity sort branches remain |
| StudentService | 93.9% | 80.9% | CRUD, review & delete covered; some optional sort switches remain |
| DbSeeder | 90.0% | 50.0% | SQLite EnsureCreatedAsync path tested; SQL Server MigrateAsync branch skipped |
| Enrollment (Model) | 88.8% | — | CancellationRequests collection getter not directly read |
| Program (Startup) | 69.2% | 50.0% | Development-only UseSwagger/UseSwaggerUI block skipped in Testing env |
| QueryHelpers | 66.6% | 0.0% | ToPagedResultAsync 100%; unused internal ApplySort helper is 0% |
| Migrations (InitialCreate + Snapshot) | 0.0% | — | Auto-generated SQL Server DDL; excluded by coverlet.runsettings |


### 10.2 Areas Requiring Additional Testing

- **Optional Query Sort/Filter Permutations: **StudentService.GetStudentsAsync (85.0% method lines), CourseService.GetCoursesAsync (90.0%), EnrollmentService.GetPageAsync (92.8%), and CancellationRequestService.GetPageAsync (84.0%) have a few untested optional sort-by and date-range combinations.
- **Startup & Seeder Branches: **Program.cs Development-only Swagger block (69.2% line) and DbSeeder SQL Server MigrateAsync() branch (90.0% line) are skipped in the SQLite Testing environment.
- **Unused Internal Helper: **QueryHelpers.ApplySort (0%) is defined in Services/QueryHelpers.cs but never called by production services.


## Chapter 11 – Test Results

All 195 test cases implemented in tests/Enrollora.Tests were executed cleanly via dotnet test, with zero skipped or mocked-out assertions:

| Execution Metric | Verified Result |
|---|---|
| Tests Implemented | 195 |
| Tests Executed | 195 |
| Tests Passed | 195 |
| Tests Failed | 0 |
| Tests Skipped | 0 |
| Build Result | Succeeded (0 Warnings, 0 Errors) |
| Execution Duration | 5 s (instrumented coverlet run) / 6.0450 s (verbose run) |


### 11.1 Complete Executed Test Case Register (195 Test Cases)

| Test ID | Module | Test Scenario | Expected Result | Actual Result | Status |
|---|---|---|---|---|---|
| TC-001 | Authentication & RBAC | AdminOnlyEndpoints_WhenCalledByStudent_Return403Forbidden(method: "DELETE", url: "/api/courses/1") | HTTP 403 Forbidden | Passed (4.9 ms) | Passed |
| TC-002 | Authentication & RBAC | AdminOnlyEndpoints_WhenCalledByStudent_Return403Forbidden(method: "DELETE", url: "/api/students/1") | HTTP 403 Forbidden | Passed (4.6 ms) | Passed |
| TC-003 | Authentication & RBAC | AdminOnlyEndpoints_WhenCalledByStudent_Return403Forbidden(method: "GET", url: "/api/cancellation-requests") | HTTP 403 Forbidden | Passed (5.8 ms) | Passed |
| TC-004 | Authentication & RBAC | AdminOnlyEndpoints_WhenCalledByStudent_Return403Forbidden(method: "GET", url: "/api/dashboard/summary") | HTTP 403 Forbidden | Passed (12.7 ms) | Passed |
| TC-005 | Authentication & RBAC | AdminOnlyEndpoints_WhenCalledByStudent_Return403Forbidden(method: "GET", url: "/api/enrollments") | HTTP 403 Forbidden | Passed (4.5 ms) | Passed |
| TC-006 | Authentication & RBAC | AdminOnlyEndpoints_WhenCalledByStudent_Return403Forbidden(method: "GET", url: "/api/enrollments/course/1") | HTTP 403 Forbidden | Passed (5.0 ms) | Passed |
| TC-007 | Authentication & RBAC | AdminOnlyEndpoints_WhenCalledByStudent_Return403Forbidden(method: "GET", url: "/api/enrollments/student/1") | HTTP 403 Forbidden | Passed (7.3 ms) | Passed |
| TC-008 | Authentication & RBAC | AdminOnlyEndpoints_WhenCalledByStudent_Return403Forbidden(method: "GET", url: "/api/students") | HTTP 403 Forbidden | Passed (4.8 ms) | Passed |
| TC-009 | Authentication & RBAC | AdminOnlyEndpoints_WhenCalledByStudent_Return403Forbidden(method: "GET", url: "/api/students/1") | HTTP 403 Forbidden | Passed (5.0 ms) | Passed |
| TC-010 | Authentication & RBAC | AdminOnlyEndpoints_WhenCalledByStudent_Return403Forbidden(method: "POST", url: "/api/courses") | HTTP 403 Forbidden | Passed (12.7 ms) | Passed |
| TC-011 | Authentication & RBAC | AdminOnlyEndpoints_WhenCalledByStudent_Return403Forbidden(method: "PUT", url: "/api/cancellation-requests/1/approve") | HTTP 403 Forbidden | Passed (5.3 ms) | Passed |
| TC-012 | Authentication & RBAC | AdminOnlyEndpoints_WhenCalledByStudent_Return403Forbidden(method: "PUT", url: "/api/cancellation-requests/1/reject") | HTTP 403 Forbidden | Passed (8.5 ms) | Passed |
| TC-013 | Authentication & RBAC | AdminOnlyEndpoints_WhenCalledByStudent_Return403Forbidden(method: "PUT", url: "/api/courses/1") | HTTP 403 Forbidden | Passed (5.1 ms) | Passed |
| TC-014 | Authentication & RBAC | AdminOnlyEndpoints_WhenCalledByStudent_Return403Forbidden(method: "PUT", url: "/api/students/1") | HTTP 403 Forbidden | Passed (4.7 ms) | Passed |
| TC-015 | Authentication & RBAC | AdminOnlyEndpoints_WhenCalledByStudent_Return403Forbidden(method: "PUT", url: "/api/students/1/approve") | HTTP 403 Forbidden | Passed (5.2 ms) | Passed |
| TC-016 | Authentication & RBAC | AdminOnlyEndpoints_WhenCalledByStudent_Return403Forbidden(method: "PUT", url: "/api/students/1/reject") | HTTP 403 Forbidden | Passed (5.4 ms) | Passed |
| TC-017 | Authentication & RBAC | ProtectedEndpoint_WithExpiredJwt_Returns401Unauthorized | HTTP 401 Unauthorized | Passed (37.0 ms) | Passed |
| TC-018 | Authentication & RBAC | ProtectedEndpoint_WithInvalidSignatureJwt_Returns401Unauthorized | HTTP 401 Unauthorized | Passed (6.2 ms) | Passed |
| TC-019 | Authentication & RBAC | ProtectedEndpoint_WithMalformedJwt_Returns401Unauthorized | HTTP 401 Unauthorized | Passed (7.3 ms) | Passed |
| TC-020 | Authentication & RBAC | ProtectedEndpoint_WithUnknownRole_Returns403Forbidden | HTTP 403 Forbidden | Passed (2.65 s) | Passed |
| TC-021 | Authentication & RBAC | ProtectedEndpoints_WithoutToken_Return401Unauthorized(method: "DELETE", url: "/api/courses/1") | HTTP 401 Unauthorized | Passed (5.7 ms) | Passed |
| TC-022 | Authentication & RBAC | ProtectedEndpoints_WithoutToken_Return401Unauthorized(method: "DELETE", url: "/api/students/1") | HTTP 401 Unauthorized | Passed (5.8 ms) | Passed |
| TC-023 | Authentication & RBAC | ProtectedEndpoints_WithoutToken_Return401Unauthorized(method: "GET", url: "/api/cancellation-requests") | HTTP 401 Unauthorized | Passed (12.0 ms) | Passed |
| TC-024 | Authentication & RBAC | ProtectedEndpoints_WithoutToken_Return401Unauthorized(method: "GET", url: "/api/cancellation-requests/my") | HTTP 401 Unauthorized | Passed (9.0 ms) | Passed |
| TC-025 | Authentication & RBAC | ProtectedEndpoints_WithoutToken_Return401Unauthorized(method: "GET", url: "/api/courses") | HTTP 401 Unauthorized | Passed (4.7 ms) | Passed |
| TC-026 | Authentication & RBAC | ProtectedEndpoints_WithoutToken_Return401Unauthorized(method: "GET", url: "/api/courses/1") | HTTP 401 Unauthorized | Passed (4.0 ms) | Passed |
| TC-027 | Authentication & RBAC | ProtectedEndpoints_WithoutToken_Return401Unauthorized(method: "GET", url: "/api/dashboard/summary") | HTTP 401 Unauthorized | Passed (4.2 ms) | Passed |
| TC-028 | Authentication & RBAC | ProtectedEndpoints_WithoutToken_Return401Unauthorized(method: "GET", url: "/api/enrollments") | HTTP 401 Unauthorized | Passed (53.1 ms) | Passed |
| TC-029 | Authentication & RBAC | ProtectedEndpoints_WithoutToken_Return401Unauthorized(method: "GET", url: "/api/enrollments/course/1") | HTTP 401 Unauthorized | Passed (6.0 ms) | Passed |
| TC-030 | Authentication & RBAC | ProtectedEndpoints_WithoutToken_Return401Unauthorized(method: "GET", url: "/api/enrollments/my") | HTTP 401 Unauthorized | Passed (6.9 ms) | Passed |
| TC-031 | Authentication & RBAC | ProtectedEndpoints_WithoutToken_Return401Unauthorized(method: "GET", url: "/api/enrollments/student/1") | HTTP 401 Unauthorized | Passed (7.2 ms) | Passed |
| TC-032 | Authentication & RBAC | ProtectedEndpoints_WithoutToken_Return401Unauthorized(method: "GET", url: "/api/students") | HTTP 401 Unauthorized | Passed (5.3 ms) | Passed |
| TC-033 | Authentication & RBAC | ProtectedEndpoints_WithoutToken_Return401Unauthorized(method: "GET", url: "/api/students/1") | HTTP 401 Unauthorized | Passed (6.8 ms) | Passed |
| TC-034 | Authentication & RBAC | ProtectedEndpoints_WithoutToken_Return401Unauthorized(method: "GET", url: "/api/students/me") | HTTP 401 Unauthorized | Passed (7.1 ms) | Passed |
| TC-035 | Authentication & RBAC | ProtectedEndpoints_WithoutToken_Return401Unauthorized(method: "POST", url: "/api/courses") | HTTP 401 Unauthorized | Passed (4.9 ms) | Passed |
| TC-036 | Authentication & RBAC | ProtectedEndpoints_WithoutToken_Return401Unauthorized(method: "POST", url: "/api/enrollments") | HTTP 401 Unauthorized | Passed (5.4 ms) | Passed |
| TC-037 | Authentication & RBAC | ProtectedEndpoints_WithoutToken_Return401Unauthorized(method: "POST", url: "/api/enrollments/1/cancellation-request") | HTTP 401 Unauthorized | Passed (4.2 ms) | Passed |
| TC-038 | Authentication & RBAC | ProtectedEndpoints_WithoutToken_Return401Unauthorized(method: "PUT", url: "/api/cancellation-requests/1/approve") | HTTP 401 Unauthorized | Passed (14.3 ms) | Passed |
| TC-039 | Authentication & RBAC | ProtectedEndpoints_WithoutToken_Return401Unauthorized(method: "PUT", url: "/api/cancellation-requests/1/reject") | HTTP 401 Unauthorized | Passed (5.1 ms) | Passed |
| TC-040 | Authentication & RBAC | ProtectedEndpoints_WithoutToken_Return401Unauthorized(method: "PUT", url: "/api/courses/1") | HTTP 401 Unauthorized | Passed (14.2 ms) | Passed |
| TC-041 | Authentication & RBAC | ProtectedEndpoints_WithoutToken_Return401Unauthorized(method: "PUT", url: "/api/students/1") | HTTP 401 Unauthorized | Passed (5.1 ms) | Passed |
| TC-042 | Authentication & RBAC | ProtectedEndpoints_WithoutToken_Return401Unauthorized(method: "PUT", url: "/api/students/1/approve") | HTTP 401 Unauthorized | Passed (6.0 ms) | Passed |
| TC-043 | Authentication & RBAC | ProtectedEndpoints_WithoutToken_Return401Unauthorized(method: "PUT", url: "/api/students/1/reject") | HTTP 401 Unauthorized | Passed (13.5 ms) | Passed |
| TC-044 | Authentication & RBAC | ProtectedEndpoints_WithoutToken_Return401Unauthorized(method: "PUT", url: "/api/students/me") | HTTP 401 Unauthorized | Passed (5.2 ms) | Passed |
| TC-045 | Authentication & RBAC | SharedCoursesEndpoint_AllowsBothAdministratorAndStudent | Behaves per business & persistence specification | Passed (213.5 ms) | Passed |
| TC-046 | Authentication & RBAC | StudentOnlyEndpoints_WhenCalledByAdministrator_Return403Forbidden(method: "GET", url: "/api/cancellation-requests/my") | HTTP 403 Forbidden | Passed (5.0 ms) | Passed |
| TC-047 | Authentication & RBAC | StudentOnlyEndpoints_WhenCalledByAdministrator_Return403Forbidden(method: "GET", url: "/api/enrollments/my") | HTTP 403 Forbidden | Passed (5.2 ms) | Passed |
| TC-048 | Authentication & RBAC | StudentOnlyEndpoints_WhenCalledByAdministrator_Return403Forbidden(method: "GET", url: "/api/students/me") | HTTP 403 Forbidden | Passed (8.3 ms) | Passed |
| TC-049 | Authentication & RBAC | StudentOnlyEndpoints_WhenCalledByAdministrator_Return403Forbidden(method: "POST", url: "/api/enrollments") | HTTP 403 Forbidden | Passed (4.5 ms) | Passed |
| TC-050 | Authentication & RBAC | StudentOnlyEndpoints_WhenCalledByAdministrator_Return403Forbidden(method: "POST", url: "/api/enrollments/1/cancellation-request") | HTTP 403 Forbidden | Passed (5.0 ms) | Passed |
| TC-051 | Authentication & RBAC | StudentOnlyEndpoints_WhenCalledByAdministrator_Return403Forbidden(method: "PUT", url: "/api/students/me") | HTTP 403 Forbidden | Passed (7.3 ms) | Passed |
| TC-052 | AuthController | AuthController_EndpointsAllowAnonymous | Controller/action authorization attribute matches policy | Passed (0.3 ms) | Passed |
| TC-053 | AuthController | Login_WithValidCredentials_Returns200OkWithLoginResponse | HTTP 200 OK with LoginResponse | Passed (142.8 ms) | Passed |
| TC-054 | AuthController | Register_WithValidRequest_Returns201CreatedWithApiMessage | HTTP 201 Created with response payload | Passed (6.3 ms) | Passed |
| TC-055 | AuthController | RegisterStudentRequest_InvalidInputs_FailDataAnnotationValidation(name: "", email: "valid@test.edu", password: "Password@1", dept: "CS", age: 20, cgpa: 8) | DataAnnotation validation fails with errors | Passed (0.1 ms) | Passed |
| TC-056 | AuthController | RegisterStudentRequest_InvalidInputs_FailDataAnnotationValidation(name: "Name", email: "not-an-email", password: "Password@1", dept: "CS", age: 20, cgpa: 8) | DataAnnotation validation fails with errors | Passed (0.2 ms) | Passed |
| TC-057 | AuthController | RegisterStudentRequest_InvalidInputs_FailDataAnnotationValidation(name: "Name", email: "valid@test.edu", password: "Password@1", dept: "", age: 20, cgpa: 8) | DataAnnotation validation fails with errors | Passed (3.5 ms) | Passed |
| TC-058 | AuthController | RegisterStudentRequest_InvalidInputs_FailDataAnnotationValidation(name: "Name", email: "valid@test.edu", password: "Password@1", dept: "CS", age: 16, cgpa: 8) | DataAnnotation validation fails with errors | Passed (0.2 ms) | Passed |
| TC-059 | AuthController | RegisterStudentRequest_InvalidInputs_FailDataAnnotationValidation(name: "Name", email: "valid@test.edu", password: "Password@1", dept: "CS", age: 20, cgpa: -0.10000000000000001) | DataAnnotation validation fails with errors | Passed (0.5 ms) | Passed |
| TC-060 | AuthController | RegisterStudentRequest_InvalidInputs_FailDataAnnotationValidation(name: "Name", email: "valid@test.edu", password: "Password@1", dept: "CS", age: 20, cgpa: 10.1) | DataAnnotation validation fails with errors | Passed (0.2 ms) | Passed |
| TC-061 | AuthController | RegisterStudentRequest_InvalidInputs_FailDataAnnotationValidation(name: "Name", email: "valid@test.edu", password: "Password@1", dept: "CS", age: 61, cgpa: 8) | DataAnnotation validation fails with errors | Passed (0.2 ms) | Passed |
| TC-062 | AuthController | RegisterStudentRequest_InvalidInputs_FailDataAnnotationValidation(name: "Name", email: "valid@test.edu", password: "short", dept: "CS", age: 20, cgpa: 8) | DataAnnotation validation fails with errors | Passed (34.4 ms) | Passed |
| TC-063 | AuthController | RegisterStudentRequest_ValidBoundaryValues_PassesValidation | DataAnnotation validation passes with 0 errors | Passed (2.5 ms) | Passed |
| TC-064 | CancellationController | Actions_HaveExpectedRoleAuthorizationAttributes(methodName: "Approve", expectedRole: "Administrator") | Controller/action authorization attribute matches policy | Passed (0.1 ms) | Passed |
| TC-065 | CancellationController | Actions_HaveExpectedRoleAuthorizationAttributes(methodName: "Create", expectedRole: "Student") | Controller/action authorization attribute matches policy | Passed (26.7 ms) | Passed |
| TC-066 | CancellationController | Actions_HaveExpectedRoleAuthorizationAttributes(methodName: "GetAll", expectedRole: "Administrator") | Controller/action authorization attribute matches policy | Passed (< 0.1 ms) | Passed |
| TC-067 | CancellationController | Actions_HaveExpectedRoleAuthorizationAttributes(methodName: "GetMine", expectedRole: "Student") | Controller/action authorization attribute matches policy | Passed (0.2 ms) | Passed |
| TC-068 | CancellationController | Actions_HaveExpectedRoleAuthorizationAttributes(methodName: "Reject", expectedRole: "Administrator") | Controller/action authorization attribute matches policy | Passed (1.4 ms) | Passed |
| TC-069 | CancellationController | Approve_CallsReviewAsyncWithTrue | Controller delegates with expected parameters/claims | Passed (23.5 ms) | Passed |
| TC-070 | CancellationController | Create_Returns201CreatedWithCancellationResponse | HTTP 201 Created with response payload | Passed (2.6 ms) | Passed |
| TC-071 | CancellationController | CreateCancellationRequest_WhenReasonEmpty_FailsValidation | DataAnnotation validation fails with errors | Passed (0.8 ms) | Passed |
| TC-072 | CancellationController | GetAll_DelegatesToService | Controller delegates with expected parameters/claims | Passed (125.3 ms) | Passed |
| TC-073 | CancellationController | GetMine_UsesCurrentStudentIdClaim | Controller delegates with expected parameters/claims | Passed (2.7 ms) | Passed |
| TC-074 | CancellationController | GetMine_WhenClaimMissing_ThrowsUnauthorizedAccessException | Throws UnauthorizedAccessException | Passed (3.2 ms) | Passed |
| TC-075 | CancellationController | Reject_CallsReviewAsyncWithFalse | Controller delegates with expected parameters/claims | Passed (4.6 ms) | Passed |
| TC-076 | CoursesController | CoursesController_AuthorizationPoliciesMatchSpecification | Controller/action authorization attribute matches policy | Passed (0.6 ms) | Passed |
| TC-077 | CoursesController | Create_Returns201CreatedAtActionWithCreatedCourse | HTTP 201 Created with response payload | Passed (5.2 ms) | Passed |
| TC-078 | CoursesController | Deactivate_CallsServiceAndReturnsApiMessage | Controller delegates with expected parameters/claims | Passed (7.7 ms) | Passed |
| TC-079 | CoursesController | GetAll_DelegatesToService | Controller delegates with expected parameters/claims | Passed (9.2 ms) | Passed |
| TC-080 | CoursesController | GetById_DelegatesToService | Controller delegates with expected parameters/claims | Passed (166.2 ms) | Passed |
| TC-081 | CoursesController | SaveCourseRequest_InvalidValues_FailValidation(name: "", duration: "8 Weeks", fees: 1000, capacity: 10) | DataAnnotation validation fails with errors | Passed (2.8 ms) | Passed |
| TC-082 | CoursesController | SaveCourseRequest_InvalidValues_FailValidation(name: "Course", duration: "", fees: 1000, capacity: 10) | DataAnnotation validation fails with errors | Passed (0.1 ms) | Passed |
| TC-083 | CoursesController | SaveCourseRequest_InvalidValues_FailValidation(name: "Course", duration: "8 Weeks", fees: -1, capacity: 10) | DataAnnotation validation fails with errors | Passed (0.4 ms) | Passed |
| TC-084 | CoursesController | SaveCourseRequest_InvalidValues_FailValidation(name: "Course", duration: "8 Weeks", fees: 1000, capacity: 0) | DataAnnotation validation fails with errors | Passed (1.2 ms) | Passed |
| TC-085 | CoursesController | Update_DelegatesToService | Controller delegates with expected parameters/claims | Passed (2.9 ms) | Passed |
| TC-086 | DashboardController | DashboardController_RequiresAdministratorRole | Controller/action authorization attribute matches policy | Passed (0.6 ms) | Passed |
| TC-087 | DashboardController | GetSummary_DelegatesToDashboardService | Controller delegates with expected parameters/claims | Passed (5.7 ms) | Passed |
| TC-088 | EnrollmentsController | Actions_HaveExpectedRoleAuthorizationAttributes(methodName: "Create", expectedRole: "Student") | Controller/action authorization attribute matches policy | Passed (< 0.1 ms) | Passed |
| TC-089 | EnrollmentsController | Actions_HaveExpectedRoleAuthorizationAttributes(methodName: "GetAll", expectedRole: "Administrator") | Controller/action authorization attribute matches policy | Passed (0.3 ms) | Passed |
| TC-090 | EnrollmentsController | Actions_HaveExpectedRoleAuthorizationAttributes(methodName: "GetForCourse", expectedRole: "Administrator") | Controller/action authorization attribute matches policy | Passed (0.3 ms) | Passed |
| TC-091 | EnrollmentsController | Actions_HaveExpectedRoleAuthorizationAttributes(methodName: "GetForStudent", expectedRole: "Administrator") | Controller/action authorization attribute matches policy | Passed (< 0.1 ms) | Passed |
| TC-092 | EnrollmentsController | Actions_HaveExpectedRoleAuthorizationAttributes(methodName: "GetMine", expectedRole: "Student") | Controller/action authorization attribute matches policy | Passed (< 0.1 ms) | Passed |
| TC-093 | EnrollmentsController | Create_ReturnsCreatedAtActionWithEnrollmentResponse | Behaves per business & persistence specification | Passed (3.7 ms) | Passed |
| TC-094 | EnrollmentsController | GetAll_DelegatesToService | Controller delegates with expected parameters/claims | Passed (5.5 ms) | Passed |
| TC-095 | EnrollmentsController | GetForCourse_DelegatesToService | Controller delegates with expected parameters/claims | Passed (3.1 ms) | Passed |
| TC-096 | EnrollmentsController | GetForStudent_DelegatesToService | Controller delegates with expected parameters/claims | Passed (2.6 ms) | Passed |
| TC-097 | EnrollmentsController | GetMine_UsesCurrentStudentIdClaim | Controller delegates with expected parameters/claims | Passed (4.3 ms) | Passed |
| TC-098 | EnrollmentsController | GetMine_WhenClaimMissing_ThrowsUnauthorizedAccessException | Throws UnauthorizedAccessException | Passed (1.0 ms) | Passed |
| TC-099 | StudentsController | Actions_HaveExpectedRoleAuthorizationAttributes(methodName: "Approve", expectedRole: "Administrator") | Controller/action authorization attribute matches policy | Passed (< 0.1 ms) | Passed |
| TC-100 | StudentsController | Actions_HaveExpectedRoleAuthorizationAttributes(methodName: "Delete", expectedRole: "Administrator") | Controller/action authorization attribute matches policy | Passed (0.2 ms) | Passed |
| TC-101 | StudentsController | Actions_HaveExpectedRoleAuthorizationAttributes(methodName: "GetAll", expectedRole: "Administrator") | Controller/action authorization attribute matches policy | Passed (< 0.1 ms) | Passed |
| TC-102 | StudentsController | Actions_HaveExpectedRoleAuthorizationAttributes(methodName: "GetById", expectedRole: "Administrator") | Controller/action authorization attribute matches policy | Passed (< 0.1 ms) | Passed |
| TC-103 | StudentsController | Actions_HaveExpectedRoleAuthorizationAttributes(methodName: "GetMe", expectedRole: "Student") | Controller/action authorization attribute matches policy | Passed (< 0.1 ms) | Passed |
| TC-104 | StudentsController | Actions_HaveExpectedRoleAuthorizationAttributes(methodName: "Reject", expectedRole: "Administrator") | Controller/action authorization attribute matches policy | Passed (1.4 ms) | Passed |
| TC-105 | StudentsController | Actions_HaveExpectedRoleAuthorizationAttributes(methodName: "Update", expectedRole: "Administrator") | Controller/action authorization attribute matches policy | Passed (26.4 ms) | Passed |
| TC-106 | StudentsController | Actions_HaveExpectedRoleAuthorizationAttributes(methodName: "UpdateMe", expectedRole: "Student") | Controller/action authorization attribute matches policy | Passed (0.1 ms) | Passed |
| TC-107 | StudentsController | Approve_CallsReviewWithApprovedAndReturnsOkMessage | Controller delegates with expected parameters/claims | Passed (2.2 ms) | Passed |
| TC-108 | StudentsController | Delete_CallsDeleteServiceAndReturnsOkMessage | Behaves per business & persistence specification | Passed (2.4 ms) | Passed |
| TC-109 | StudentsController | GetAll_DelegatesToServiceWithQuery | Controller delegates with expected parameters/claims | Passed (11.0 ms) | Passed |
| TC-110 | StudentsController | GetById_DelegatesToService | Controller delegates with expected parameters/claims | Passed (2.2 ms) | Passed |
| TC-111 | StudentsController | GetMe_ExtractsStudentIdFromJwtClaimAndReturnsProfile | Controller delegates with expected parameters/claims | Passed (2.3 ms) | Passed |
| TC-112 | StudentsController | GetMe_WhenNameIdentifierClaimMissing_ThrowsUnauthorizedAccessException | Throws UnauthorizedAccessException | Passed (1.1 ms) | Passed |
| TC-113 | StudentsController | Reject_CallsReviewWithRejectedAndReturnsOkMessage | Controller delegates with expected parameters/claims | Passed (2.1 ms) | Passed |
| TC-114 | StudentsController | Update_DelegatesToAdminUpdateService | Controller delegates with expected parameters/claims | Passed (3.8 ms) | Passed |
| TC-115 | StudentsController | UpdateMe_ExtractsStudentIdFromClaimAndDelegatesToService | Controller delegates with expected parameters/claims | Passed (137.9 ms) | Passed |
| TC-116 | Integration (E2E) | ApplicationStartup_SeedsDefaultAdministratorAndAllowsAdminLogin | Behaves per business & persistence specification | Passed (173.3 ms) | Passed |
| TC-117 | Integration (E2E) | EndToEnd_AdminStudentManagement_RejectUpdateAndDeleteWithoutHistory | Behaves per business & persistence specification | Passed (422.5 ms) | Passed |
| TC-118 | Integration (E2E) | EndToEnd_CompleteStudentCourseEnrollmentAndCancellationLifecycle_Succeeds | Behaves per business & persistence specification | Passed (4.09 s) | Passed |
| TC-119 | Integration (E2E) | EndToEnd_CourseUpdateDeactivation_And_CancellationRejection | Behaves per business & persistence specification | Passed (427.7 ms) | Passed |
| TC-120 | Integration (E2E) | NegativeCases_InvalidPayloadsDuplicateRegistrationAndMissingResources_ReturnExpectedProblemResponses | Behaves per business & persistence specification | Passed (282.2 ms) | Passed |
| TC-121 | Middleware | GlobalExceptionHandler_MapsExceptionToExpectedProblemDetails(exceptionType: typeof(System.ArgumentException), expectedStatus: 400, expectedTitle: "Invalid request", exceptionMessage: "Bad argument") | Maps exception to expected ProblemDetails HTTP status & JSON | Passed (0.1 ms) | Passed |
| TC-122 | Middleware | GlobalExceptionHandler_MapsExceptionToExpectedProblemDetails(exceptionType: typeof(System.Collections.Generic.KeyNotFoundException), expectedStatus: 404, expectedTitle: "Resource not found", exceptionMessage: "Missing entity") | Maps exception to expected ProblemDetails HTTP status & JSON | Passed (108.5 ms) | Passed |
| TC-123 | Middleware | GlobalExceptionHandler_MapsExceptionToExpectedProblemDetails(exceptionType: typeof(System.Exception), expectedStatus: 500, expectedTitle: "An unexpected error occurred", exceptionMessage: "Sensitive internal detail") | Maps exception to expected ProblemDetails HTTP status & JSON | Passed (0.7 ms) | Passed |
| TC-124 | Middleware | GlobalExceptionHandler_MapsExceptionToExpectedProblemDetails(exceptionType: typeof(System.InvalidOperationException), expectedStatus: 400, expectedTitle: "Operation could not be completed", exceptionMessage: "Invalid state") | Maps exception to expected ProblemDetails HTTP status & JSON | Passed (0.1 ms) | Passed |
| TC-125 | Middleware | GlobalExceptionHandler_MapsExceptionToExpectedProblemDetails(exceptionType: typeof(System.UnauthorizedAccessException), expectedStatus: 401, expectedTitle: "Unauthorized", exceptionMessage: "Access denied") | Maps exception to expected ProblemDetails HTTP status & JSON | Passed (< 0.1 ms) | Passed |
| TC-126 | Middleware | GlobalExceptionHandler_WhenNoException_CallsNextMiddleware | Maps exception to expected ProblemDetails HTTP status & JSON | Passed (1.2 ms) | Passed |
| TC-127 | Repository | AddAsync_And_SaveChangesAsync_PersistsEntityAndGeneratesId | Behaves per business & persistence specification | Passed (50.8 ms) | Passed |
| TC-128 | Repository | GetByIdAsync_WhenRecordExists_ReturnsEntity | Behaves per business & persistence specification | Passed (28.3 ms) | Passed |
| TC-129 | Repository | GetByIdAsync_WhenRecordMissing_ReturnsNull | Behaves per business & persistence specification | Passed (47.6 ms) | Passed |
| TC-130 | Repository | Query_WithTrackingFalse_DoesNotTrackReturnedEntities | Behaves per business & persistence specification | Passed (2.27 s) | Passed |
| TC-131 | Repository | Query_WithTrackingTrue_PersistsModificationsOnSaveChanges | Behaves per business & persistence specification | Passed (67.2 ms) | Passed |
| TC-132 | Repository | Remove_DeletesEntityFromDatabase | Behaves per business & persistence specification | Passed (131.7 ms) | Passed |
| TC-133 | Repository | SaveChangesAsync_WhenDuplicateStudentEmail_ThrowsDbUpdateException | Throws / propagates DbUpdateException | Passed (96.0 ms) | Passed |
| TC-134 | Repository | Update_PersistsModifiedEntityChanges | Behaves per business & persistence specification | Passed (115.5 ms) | Passed |
| TC-135 | AuthService | LoginAsync_WithAdminWrongPassword_ThrowsUnauthorizedAccessException | Throws UnauthorizedAccessException | Passed (3.1 ms) | Passed |
| TC-136 | AuthService | LoginAsync_WithInactiveAdmin_ThrowsUnauthorizedAccessException | Throws UnauthorizedAccessException | Passed (11.7 ms) | Passed |
| TC-137 | AuthService | LoginAsync_WithPendingStudent_ThrowsUnauthorizedAccessException | Throws UnauthorizedAccessException | Passed (5.1 ms) | Passed |
| TC-138 | AuthService | LoginAsync_WithRejectedStudent_ThrowsUnauthorizedAccessException | Throws UnauthorizedAccessException | Passed (18.9 ms) | Passed |
| TC-139 | AuthService | LoginAsync_WithUnknownEmail_ThrowsUnauthorizedAccessException | Throws UnauthorizedAccessException | Passed (3.8 ms) | Passed |
| TC-140 | AuthService | LoginAsync_WithValidActiveAdmin_ReturnsAdministratorTokenResponse | Behaves per business & persistence specification | Passed (221.4 ms) | Passed |
| TC-141 | AuthService | LoginAsync_WithValidApprovedStudent_ReturnsStudentTokenResponse | Behaves per business & persistence specification | Passed (6.7 ms) | Passed |
| TC-142 | AuthService | LoginAsync_WithWrongStudentPassword_ThrowsUnauthorizedAccessException | Throws UnauthorizedAccessException | Passed (5.3 ms) | Passed |
| TC-143 | AuthService | RegisterAsync_WhenAdminEmailAlreadyExists_ThrowsInvalidOperationException | Throws InvalidOperationException | Passed (7.0 ms) | Passed |
| TC-144 | AuthService | RegisterAsync_WhenSaveChangesFails_PropagatesDbUpdateException | Throws / propagates DbUpdateException | Passed (6.1 ms) | Passed |
| TC-145 | AuthService | RegisterAsync_WhenStudentEmailAlreadyExists_ThrowsInvalidOperationException | Throws InvalidOperationException | Passed (6.3 ms) | Passed |
| TC-146 | AuthService | RegisterAsync_WithValidRequest_CreatesPendingStudentWithNormalizedEmailAndHashedPassword | Behaves per business & persistence specification | Passed (11.4 ms) | Passed |
| TC-147 | CancellationService | CreateAsync_WhenEnrollmentAlreadyCancelled_ThrowsInvalidOperationException | Throws InvalidOperationException | Passed (75.6 ms) | Passed |
| TC-148 | CancellationService | CreateAsync_WhenEnrollmentBelongsToDifferentStudent_ThrowsKeyNotFoundException | Throws KeyNotFoundException | Passed (2.37 s) | Passed |
| TC-149 | CancellationService | CreateAsync_WhenPendingRequestAlreadyExists_ThrowsInvalidOperationException | Throws InvalidOperationException | Passed (76.7 ms) | Passed |
| TC-150 | CancellationService | CreateAsync_WithActiveOwnedEnrollment_CreatesPendingRequest | Behaves per business & persistence specification | Passed (44.1 ms) | Passed |
| TC-151 | CancellationService | GetAllAsync_And_GetMineAsync_FilterAndSortCorrectly | Behaves per business & persistence specification | Passed (140.1 ms) | Passed |
| TC-152 | CancellationService | ReviewAsync_Approve_CancelsEnrollmentAndSavesRemarks | Behaves per business & persistence specification | Passed (60.5 ms) | Passed |
| TC-153 | CancellationService | ReviewAsync_Reject_KeepsEnrollmentActiveAndSavesRemarks | Behaves per business & persistence specification | Passed (184.3 ms) | Passed |
| TC-154 | CancellationService | ReviewAsync_WhenMissing_ThrowsKeyNotFoundException | Throws KeyNotFoundException | Passed (28.2 ms) | Passed |
| TC-155 | CancellationService | ReviewAsync_WhenRequestAlreadyReviewed_ThrowsInvalidOperationException | Throws InvalidOperationException | Passed (37.7 ms) | Passed |
| TC-156 | CourseService | CreateAsync_TrimsStringsAndSavesCourse | Behaves per business & persistence specification | Passed (13.5 ms) | Passed |
| TC-157 | CourseService | DeactivateAsync_WhenCourseExists_SetsIsActiveFalse | Behaves per business & persistence specification | Passed (11.2 ms) | Passed |
| TC-158 | CourseService | DeactivateAsync_WhenCourseMissing_ThrowsKeyNotFoundException | Throws KeyNotFoundException | Passed (3.7 ms) | Passed |
| TC-159 | CourseService | GetByIdAsync_WhenCourseExists_ReturnsCourseWithSeatCounts | Behaves per business & persistence specification | Passed (4.8 ms) | Passed |
| TC-160 | CourseService | GetByIdAsync_WhenMissing_ThrowsKeyNotFoundException | Throws KeyNotFoundException | Passed (3.0 ms) | Passed |
| TC-161 | CourseService | GetCoursesAsync_CalculatesActiveSeatsAndAppliesFilters | Behaves per business & persistence specification | Passed (77.1 ms) | Passed |
| TC-162 | CourseService | GetCoursesAsync_WithSearchFeeAndCapacityFilters_ReturnsMatchingCourses | Behaves per business & persistence specification | Passed (26.2 ms) | Passed |
| TC-163 | CourseService | UpdateAsync_WhenCapacityLowerThanActiveEnrollments_ThrowsInvalidOperationException | Throws InvalidOperationException | Passed (4.2 ms) | Passed |
| TC-164 | CourseService | UpdateAsync_WithValidCapacity_UpdatesAndReturnsRecalculatedSeats | Behaves per business & persistence specification | Passed (32.6 ms) | Passed |
| TC-165 | DashboardService | GetSummaryAsync_WhenDatabaseEmpty_ReturnsZeroMetrics | Behaves per business & persistence specification | Passed (56.9 ms) | Passed |
| TC-166 | DashboardService | GetSummaryAsync_WithMixedRecords_ComputesAccurateKpisAndAvailableSeats | Behaves per business & persistence specification | Passed (2.61 s) | Passed |
| TC-167 | EnrollmentService | CreateAsync_WhenCourseAtCapacity_ThrowsInvalidOperationException | Throws InvalidOperationException | Passed (56.3 ms) | Passed |
| TC-168 | EnrollmentService | CreateAsync_WhenCourseInactive_ThrowsInvalidOperationException | Throws InvalidOperationException | Passed (65.8 ms) | Passed |
| TC-169 | EnrollmentService | CreateAsync_WhenCourseNotFound_ThrowsKeyNotFoundException | Throws KeyNotFoundException | Passed (37.6 ms) | Passed |
| TC-170 | EnrollmentService | CreateAsync_WhenDuplicateActiveEnrollment_ThrowsInvalidOperationException | Throws InvalidOperationException | Passed (66.4 ms) | Passed |
| TC-171 | EnrollmentService | CreateAsync_WhenPreviousEnrollmentWasCancelled_AllowsReEnrollment | Behaves per business & persistence specification | Passed (24.3 ms) | Passed |
| TC-172 | EnrollmentService | CreateAsync_WhenRepositorySaveFails_PropagatesDbUpdateException | Throws / propagates DbUpdateException | Passed (70.9 ms) | Passed |
| TC-173 | EnrollmentService | CreateAsync_WhenStudentNotApproved_ThrowsInvalidOperationException(status: Pending) | Throws InvalidOperationException | Passed (2.13 s) | Passed |
| TC-174 | EnrollmentService | CreateAsync_WhenStudentNotApproved_ThrowsInvalidOperationException(status: Rejected) | Throws InvalidOperationException | Passed (43.7 ms) | Passed |
| TC-175 | EnrollmentService | CreateAsync_WhenStudentNotFound_ThrowsKeyNotFoundException | Throws KeyNotFoundException | Passed (44.4 ms) | Passed |
| TC-176 | EnrollmentService | CreateAsync_WithApprovedStudentActiveCourseAndAvailableSeats_CreatesActiveEnrollment | Behaves per business & persistence specification | Passed (64.5 ms) | Passed |
| TC-177 | EnrollmentService | GetQueries_ReturnFilteredSortedAndScopedEnrollments | Behaves per business & persistence specification | Passed (250.4 ms) | Passed |
| TC-178 | Infrastructure | PasswordHasher_Hash_GeneratesSaltedHashDifferentFromPlaintext | Behaves per business & persistence specification | Passed (169.5 ms) | Passed |
| TC-179 | Infrastructure | PasswordHasher_Verify_ReturnsTrueForMatchingPasswordAndFalseForMismatch | Behaves per business & persistence specification | Passed (246.8 ms) | Passed |
| TC-180 | Infrastructure | TokenService_CreateToken_EmbedsExpectedClaimsAndMetadata | Behaves per business & persistence specification | Passed (53.6 ms) | Passed |
| TC-181 | Infrastructure | TokenService_CreateToken_WhenExpiryInvalid_DefaultsTo120Minutes | Behaves per business & persistence specification | Passed (0.7 ms) | Passed |
| TC-182 | StudentService | DeleteAsync_WhenHasEnrollmentHistory_ThrowsInvalidOperationException | Throws InvalidOperationException | Passed (5.9 ms) | Passed |
| TC-183 | StudentService | DeleteAsync_WhenNoEnrollmentHistory_RemovesStudent | Behaves per business & persistence specification | Passed (26.2 ms) | Passed |
| TC-184 | StudentService | GetByIdAsync_WhenStudentExists_ReturnsMappedResponse | Behaves per business & persistence specification | Passed (3.8 ms) | Passed |
| TC-185 | StudentService | GetByIdAsync_WhenStudentMissing_ThrowsKeyNotFoundException | Throws KeyNotFoundException | Passed (2.5 ms) | Passed |
| TC-186 | StudentService | GetMeAsync_WhenStudentExists_ReturnsOwnProfile | Behaves per business & persistence specification | Passed (3.0 ms) | Passed |
| TC-187 | StudentService | GetStudentsAsync_WithFiltersSortingAndPagination_ReturnsExpectedPage | Behaves per business & persistence specification | Passed (22.3 ms) | Passed |
| TC-188 | StudentService | GetStudentsAsync_WithSearchAndInvalidPaging_NormalizesPagingAndFilters | Behaves per business & persistence specification | Passed (236.2 ms) | Passed |
| TC-189 | StudentService | ReviewAsync_ApprovePendingStudent_UpdatesStatusAndReviewedAt | Behaves per business & persistence specification | Passed (4.7 ms) | Passed |
| TC-190 | StudentService | ReviewAsync_RejectPendingStudent_UpdatesStatusAndReviewedAt | Behaves per business & persistence specification | Passed (4.8 ms) | Passed |
| TC-191 | StudentService | ReviewAsync_WhenStudentAlreadyReviewed_ThrowsInvalidOperationException | Throws InvalidOperationException | Passed (3.9 ms) | Passed |
| TC-192 | StudentService | ReviewAsync_WithPendingStatusArgument_ThrowsArgumentException | Throws ArgumentException | Passed (1.9 ms) | Passed |
| TC-193 | StudentService | UpdateAsync_AsAdmin_UpdatesAllEditableFieldsIncludingCgpa | Behaves per business & persistence specification | Passed (5.0 ms) | Passed |
| TC-194 | StudentService | UpdateAsync_WhenDatabaseSaveFails_PropagatesDbUpdateException | Throws / propagates DbUpdateException | Passed (5.6 ms) | Passed |
| TC-195 | StudentService | UpdateMeAsync_UpdatesAllowedFieldsAndPreservesCgpaEmailAndStatus | Behaves per business & persistence specification | Passed (14.7 ms) | Passed |


## Chapter 12 – How to View the Coverage Report

ReportGenerator produces a static, self-contained HTML website inside docs/coverage-report/ that can be opened directly in any web browser without a server.

- **Step 1 – Open the Dashboard: **Navigate to D:\projects\Enrollora\Enrollora_Backend\Enrollora\docs\coverage-report\index.html and double-click it (or open it in Chrome/Edge).
- **Step 2 – Inspect Summary Cards: **The top summary table displays total assemblies, classes (48), files (34), covered/uncovered lines (848 / 696 of 1544 = 54.9%), branch coverage (164 / 204 = 80.3%), and method coverage (254 / 260 = 97.6%).
- **Step 3 – Filter & Sort Classes: **Use the filter box to search for specific classes (e.g., AuthService, EnrollmentService) or click column headers to sort by Line or Branch percentage.
- **Step 4 – Inspect Line-by-Line Source Coverage: **Click any class link (such as Enrollora.Api_StudentService.html) to open the annotated C# file. Green lines were executed during tests, red lines were not executed, and yellow/partial branch indicators identify decision paths needing additional test cases.


## Chapter 13 – Bugs and Limitations


### 13.1 Issues Discovered & Fixes Applied

| Finding | Root Cause | Verified Fix Applied |
|---|---|---|
| Program inaccessible to WebApplicationFactory | Top-level Program.cs generated an internal Program class. | Added 'public partial class Program { }' at the end of src/Enrollora.Api/Program.cs. |
| SQL Server migration failed on SQLite tests | DbSeeder.SeedAsync always called MigrateAsync() using SqlServer:Identity DDL. | Updated DbSeeder.cs to run MigrateAsync() when db.Database.IsSqlServer() and EnsureCreatedAsync() otherwise. |
| CK_Students_CGPA failed on SQLite inserts | EF Core SQLite maps decimal to TEXT, causing '[CGPA] <= 10' to evaluate false. | Added test-only SqliteDecimalModelCustomizer in TestDbContextFactory.cs converting decimal to double under SQLite. |
| IDX10517 JWT signature mismatch in WebApplicationFactory | Program.cs captured appsettings.json Jwt:Key before ConfigureAppConfiguration ran. | Added PostConfigure<JwtBearerOptions> in EnrolloraWebApplicationFactory.cs to align JwtBearer validation with test keys. |


### 13.2 Known Limitations & Untested Areas

- **SQLite vs SQL Server Concurrency Locking: **EnrollmentService.CreateAsync uses IsolationLevel.Serializable. SQLite validates sequential transaction behavior, but true multi-connection SQL Server lock contention is not exercised by in-memory SQLite.
- **EF Core Generated Migrations (0%): **InitialCreate and ApplicationDbContextModelSnapshot target SQL Server and are not executed against SQLite.
- **Development Swagger & Unused Helper: **Program.cs Swagger middleware only runs in Development, and QueryHelpers.ApplySort is currently unused in production services.


### 13.3 Future Testing Improvements

- **SQL Server Integration Profile: **Add an optional CI test job using SQL Server LocalDB or Testcontainers to validate SQL Server migrations and concurrent seat-booking race conditions.
- **Expanded Query Permutation Tests: **Add parameterized [Theory] tests for every optional sortBy and date-range combination across StudentService, CourseService, EnrollmentService, and CancellationRequestService.


## Chapter 14 – Conclusion

The Enrollora backend now has a complete, modular, and fully automated testing system built with xUnit, Moq, Microsoft.AspNetCore.Mvc.Testing, SQLite in-memory databases, Coverlet, and ReportGenerator. All 195 test cases across unit, repository, controller, authentication, authorization, middleware, and end-to-end integration layers execute reliably in ~5 seconds with a 100% pass rate (195 passed, 0 failed, 0 skipped).

Coverage analysis confirms 100% line coverage across all 6 API controllers, Repository<T>, GlobalExceptionHandler, AuthService, DashboardService, PasswordHasher, and TokenService, and 94.2% line coverage across application code (54.9% overall when including auto-generated SQL Server migration files), with 80.3% branch coverage and 97.6% method coverage. Combined with the detailed architecture diagrams, code walkthroughs, and test case register in this document, the backend testing suite is verified, transparent, and ready for academic project review.
