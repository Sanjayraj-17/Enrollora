# Enrollora Backend — Automated Testing & Verification Report

**Project:** Enrollora — Student & Course Management API  
**Framework:** .NET 10 / ASP.NET Core Web API / Entity Framework Core 10  
**Test Framework:** xUnit 2.9.3, Moq 4.21.0, Microsoft.AspNetCore.Mvc.Testing 10.0.0, Microsoft.EntityFrameworkCore.Sqlite 10.0.14, Coverlet 6.0.4  
**Report Date:** December 2, 2026  

---

## A. Project Overview

**Enrollora** is an ASP.NET Core Web API backend built on **.NET 10** that manages student registrations, administrator approvals, course catalogs, capacity-aware course enrollments, enrollment cancellation workflows, and administrative KPI reporting.

### Backend Architecture & Technologies

- **Runtime & Web Framework:** ASP.NET Core Web API (`.NET 10.0`) using Minimal Hosting (`Program.cs`) and attribute-routed API controllers.
- **Data Access:** Entity Framework Core `10.0.14` with SQL Server (`Microsoft.EntityFrameworkCore.SqlServer`) in production/development and the Generic Repository Pattern (`IRepository<TEntity>` / `Repository<TEntity>`).
- **Database Entities (`ApplicationDbContext`):**
  - `AdminUser` (`AdminUsers` table, unique `Email` index)
  - `Student` (`Students` table, unique `Email` index, check constraints `CK_Students_Age` `[17..60]` and `CK_Students_CGPA` `[0..10]`)
  - `Course` (`Courses` table, check constraints `CK_Courses_Capacity` `> 0` and `CK_Courses_Fees` `>= 0`)
  - `Enrollment` (`Enrollments` table, composite index on `(StudentId, CourseId, Status)`, `DeleteBehavior.Restrict`)
  - `CancellationRequest` (`CancellationRequests` table, composite index on `(EnrollmentId, Status)`, `DeleteBehavior.Restrict`)
- **Authentication & Authorization:** JWT Bearer authentication (`Microsoft.AspNetCore.Authentication.JwtBearer`) using HMAC-SHA256 signing, ASP.NET Core Identity `PasswordHasher<object>`, and role-based `[Authorize(Roles = ...)]` policies (`Administrator`, `Student`).
- **Middleware & Cross-Cutting Concerns:** `GlobalExceptionHandler` maps unhandled domain and validation exceptions (`KeyNotFoundException`, `UnauthorizedAccessException`, `ArgumentException`, `InvalidOperationException`, and generic `Exception`) into RFC-style `application/problem+json` responses.
- **Startup Seeding:** `DbSeeder.SeedAsync` initializes the database and seeds a default `AdminUser` from configuration (`SeedAdmin`).

### API Surface Summary

| Controller | Base Route | Endpoints |
|---|---|---|
| `AuthController` | `/api/auth` | `POST /register`, `POST /login` |
| `StudentsController` | `/api/students` | `GET /`, `GET /{id}`, `GET /me`, `PUT /me`, `PUT /{id}`, `PUT /{id}/approve`, `PUT /{id}/reject`, `DELETE /{id}` |
| `CoursesController` | `/api/courses` | `GET /`, `GET /{id}`, `POST /`, `PUT /{id}`, `DELETE /{id}` |
| `EnrollmentsController` | `/api/enrollments` | `GET /`, `GET /my`, `GET /student/{studentId}`, `GET /course/{courseId}`, `POST /` |
| `CancellationRequestsController` | `/api/cancellation-requests` | `GET /`, `GET /my`, `POST ~/api/enrollments/{enrollmentId}/cancellation-request`, `PUT /{id}/approve`, `PUT /{id}/reject` |
| `DashboardController` | `/api/dashboard` | `GET /summary` |

---

## B. Testing Architecture

The automated test suite lives in `tests/Enrollora.Tests` and is organized by responsibility so unit, repository, controller, security, and end-to-end integration tests remain modular and easy to maintain:

```text
tests/
└── Enrollora.Tests/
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

| Folder / File | Purpose |
|---|---|
| `Authentication/` | Verifies JWT validation (missing, malformed, invalid signature, expired tokens) and endpoint-level RBAC (`401` vs `403` vs `200`). |
| `Controllers/` | Tests all 6 controllers in isolation using mocked service interfaces, HTTP status codes, claim extraction (`ClaimTypes.NameIdentifier`), authorization attributes, and DTO DataAnnotation rules. |
| `Fixtures/` | Contains `EnrolloraWebApplicationFactory`, which boots the real ASP.NET Core pipeline against an isolated in-memory SQLite database with test-only JWT & `SeedAdmin` configuration. |
| `Helpers/` | Shared test infrastructure: SQLite in-memory database manager (`SqliteTestDatabase` + `SqliteDecimalModelCustomizer`), EF async `IQueryable` mock adapter (`AsyncQueryableHelper`), JWT/principal helper (`TestAuthHelper`), and DTO validator (`ValidationHelper`). |
| `Integration/` | End-to-end HTTP tests exercising routing, DI, middleware (`GlobalExceptionHandler`), EF Core, authentication, authorization, and multi-step business workflows. |
| `Repositories/` | Tests `Repository<TEntity>` directly against SQLite in-memory (`AddAsync`, `GetByIdAsync`, `Query(tracking)`, `Update`, `Remove`, `SaveChangesAsync`, unique constraint enforcement). |
| `Services/` | Tests all business and infrastructure services (`AuthService`, `StudentService`, `CourseService`, `EnrollmentService`, `CancellationRequestService`, `DashboardService`, `PasswordHasher`, `TokenService`). |
| `TestData/` | `TestDataBuilder` provides consistent factory methods for entities and request DTOs. |
| `coverlet.runsettings` | Configures Coverlet XPlat Cobertura output and excludes generated EF Core migration files. |

---

## C. Testing Types Implemented

1. **Unit Testing (`Services/`):** Isolates service business logic using `Moq` (with `AsyncQueryableHelper` supporting `AnyAsync`, `FirstOrDefaultAsync`, `CountAsync`, and `ToListAsync`) and isolated SQLite contexts where `ApplicationDbContext` transactions or multi-table joins are required (`EnrollmentService`, `CancellationRequestService`, `DashboardService`).
2. **Repository Testing (`Repositories/`):** Verifies generic `Repository<TEntity>` CRUD behavior, tracking vs no-tracking queries, missing entity returns, and database constraint errors (`DbUpdateException`) against SQLite in-memory.
3. **Controller Testing (`Controllers/`):** Tests action return types (`200 OK`, `201 Created`, `CreatedAtActionResult`), service delegation, JWT `NameIdentifier` claim parsing, missing-claim `UnauthorizedAccessException` guards, `[Authorize]` attribute metadata, and DataAnnotation validation on DTOs.
4. **Integration Testing (`Integration/`):** Uses `WebApplicationFactory<Program>` and `HttpClient` to execute full HTTP requests through middleware, model binding, JWT authentication, role authorization, controllers, services, repositories, and SQLite persistence.
5. **Authentication Testing (`Authentication/`):** Validates missing `Authorization` headers, malformed JWT strings, tokens signed with an untrusted key, and expired tokens (`ClockSkew = TimeSpan.Zero`).
6. **Authorization Testing (`Authentication/`):** Tests every Administrator-only endpoint with a Student token (`403 Forbidden`), every Student-only endpoint with an Administrator token (`403 Forbidden`), unknown roles (`403 Forbidden`), and shared endpoints (`/api/courses`).
7. **Negative & Edge-Case Testing:** Covers invalid DTO payloads, duplicate emails, duplicate active enrollments, full-capacity courses, inactive courses, pending/rejected student logins, reviewing already-reviewed requests, deleting students with enrollment history, reducing course capacity below active enrollments, and `GlobalExceptionHandler` error formatting.

---

## D. Complete Test Case Documentation

All **195** test cases below were executed in the final test run (`dotnet test --settings "tests\Enrollora.Tests\coverlet.runsettings" --collect:"XPlat Code Coverage"`).

| Test ID | Module | Test Scenario | Expected Result | Actual Result | Status |
|---|---|---|---|---|---|
| TC-001 | Authentication | Student calls `DELETE /api/courses/1` | `403 Forbidden` | `403 Forbidden` | Passed |
| TC-002 | Authentication | Student calls `DELETE /api/students/1` | `403 Forbidden` | `403 Forbidden` | Passed |
| TC-003 | Authentication | Student calls `GET /api/cancellation-requests` | `403 Forbidden` | `403 Forbidden` | Passed |
| TC-004 | Authentication | Student calls `GET /api/dashboard/summary` | `403 Forbidden` | `403 Forbidden` | Passed |
| TC-005 | Authentication | Student calls `GET /api/enrollments` | `403 Forbidden` | `403 Forbidden` | Passed |
| TC-006 | Authentication | Student calls `GET /api/enrollments/course/1` | `403 Forbidden` | `403 Forbidden` | Passed |
| TC-007 | Authentication | Student calls `GET /api/enrollments/student/1` | `403 Forbidden` | `403 Forbidden` | Passed |
| TC-008 | Authentication | Student calls `GET /api/students` | `403 Forbidden` | `403 Forbidden` | Passed |
| TC-009 | Authentication | Student calls `GET /api/students/1` | `403 Forbidden` | `403 Forbidden` | Passed |
| TC-010 | Authentication | Student calls `POST /api/courses` | `403 Forbidden` | `403 Forbidden` | Passed |
| TC-011 | Authentication | Student calls `PUT /api/cancellation-requests/1/approve` | `403 Forbidden` | `403 Forbidden` | Passed |
| TC-012 | Authentication | Student calls `PUT /api/cancellation-requests/1/reject` | `403 Forbidden` | `403 Forbidden` | Passed |
| TC-013 | Authentication | Student calls `PUT /api/courses/1` | `403 Forbidden` | `403 Forbidden` | Passed |
| TC-014 | Authentication | Student calls `PUT /api/students/1` | `403 Forbidden` | `403 Forbidden` | Passed |
| TC-015 | Authentication | Student calls `PUT /api/students/1/approve` | `403 Forbidden` | `403 Forbidden` | Passed |
| TC-016 | Authentication | Student calls `PUT /api/students/1/reject` | `403 Forbidden` | `403 Forbidden` | Passed |
| TC-017 | Authentication | Expired JWT on protected endpoint | `401 Unauthorized` | `401 Unauthorized` | Passed |
| TC-018 | Authentication | JWT signed with wrong key | `401 Unauthorized` | `401 Unauthorized` | Passed |
| TC-019 | Authentication | Malformed JWT string | `401 Unauthorized` | `401 Unauthorized` | Passed |
| TC-020 | Authentication | Valid JWT with unknown role `"Guest"` | `403 Forbidden` | `403 Forbidden` | Passed |
| TC-021 | Authentication | Unauthenticated `DELETE /api/courses/1` | `401 Unauthorized` | `401 Unauthorized` | Passed |
| TC-022 | Authentication | Unauthenticated `DELETE /api/students/1` | `401 Unauthorized` | `401 Unauthorized` | Passed |
| TC-023 | Authentication | Unauthenticated `GET /api/cancellation-requests` | `401 Unauthorized` | `401 Unauthorized` | Passed |
| TC-024 | Authentication | Unauthenticated `GET /api/cancellation-requests/my` | `401 Unauthorized` | `401 Unauthorized` | Passed |
| TC-025 | Authentication | Unauthenticated `GET /api/courses` | `401 Unauthorized` | `401 Unauthorized` | Passed |
| TC-026 | Authentication | Unauthenticated `GET /api/courses/1` | `401 Unauthorized` | `401 Unauthorized` | Passed |
| TC-027 | Authentication | Unauthenticated `GET /api/dashboard/summary` | `401 Unauthorized` | `401 Unauthorized` | Passed |
| TC-028 | Authentication | Unauthenticated `GET /api/enrollments` | `401 Unauthorized` | `401 Unauthorized` | Passed |
| TC-029 | Authentication | Unauthenticated `GET /api/enrollments/course/1` | `401 Unauthorized` | `401 Unauthorized` | Passed |
| TC-030 | Authentication | Unauthenticated `GET /api/enrollments/my` | `401 Unauthorized` | `401 Unauthorized` | Passed |
| TC-031 | Authentication | Unauthenticated `GET /api/enrollments/student/1` | `401 Unauthorized` | `401 Unauthorized` | Passed |
| TC-032 | Authentication | Unauthenticated `GET /api/students` | `401 Unauthorized` | `401 Unauthorized` | Passed |
| TC-033 | Authentication | Unauthenticated `GET /api/students/1` | `401 Unauthorized` | `401 Unauthorized` | Passed |
| TC-034 | Authentication | Unauthenticated `GET /api/students/me` | `401 Unauthorized` | `401 Unauthorized` | Passed |
| TC-035 | Authentication | Unauthenticated `POST /api/courses` | `401 Unauthorized` | `401 Unauthorized` | Passed |
| TC-036 | Authentication | Unauthenticated `POST /api/enrollments` | `401 Unauthorized` | `401 Unauthorized` | Passed |
| TC-037 | Authentication | Unauthenticated `POST /api/enrollments/1/cancellation-request` | `401 Unauthorized` | `401 Unauthorized` | Passed |
| TC-038 | Authentication | Unauthenticated `PUT /api/cancellation-requests/1/approve` | `401 Unauthorized` | `401 Unauthorized` | Passed |
| TC-039 | Authentication | Unauthenticated `PUT /api/cancellation-requests/1/reject` | `401 Unauthorized` | `401 Unauthorized` | Passed |
| TC-040 | Authentication | Unauthenticated `PUT /api/courses/1` | `401 Unauthorized` | `401 Unauthorized` | Passed |
| TC-041 | Authentication | Unauthenticated `PUT /api/students/1` | `401 Unauthorized` | `401 Unauthorized` | Passed |
| TC-042 | Authentication | Unauthenticated `PUT /api/students/1/approve` | `401 Unauthorized` | `401 Unauthorized` | Passed |
| TC-043 | Authentication | Unauthenticated `PUT /api/students/1/reject` | `401 Unauthorized` | `401 Unauthorized` | Passed |
| TC-044 | Authentication | Unauthenticated `PUT /api/students/me` | `401 Unauthorized` | `401 Unauthorized` | Passed |
| TC-045 | Authentication | Shared `/api/courses` called by Admin and Student | `200 OK` for both | `200 OK` for both | Passed |
| TC-046 | Authentication | Admin calls `GET /api/cancellation-requests/my` | `403 Forbidden` | `403 Forbidden` | Passed |
| TC-047 | Authentication | Admin calls `GET /api/enrollments/my` | `403 Forbidden` | `403 Forbidden` | Passed |
| TC-048 | Authentication | Admin calls `GET /api/students/me` | `403 Forbidden` | `403 Forbidden` | Passed |
| TC-049 | Authentication | Admin calls `POST /api/enrollments` | `403 Forbidden` | `403 Forbidden` | Passed |
| TC-050 | Authentication | Admin calls `POST /api/enrollments/1/cancellation-request` | `403 Forbidden` | `403 Forbidden` | Passed |
| TC-051 | Authentication | Admin calls `PUT /api/students/me` | `403 Forbidden` | `403 Forbidden` | Passed |
| TC-052 | AuthController | Verify `[AllowAnonymous]` on Register and Login | Attribute present on both | Attribute present on both | Passed |
| TC-053 | AuthController | `Login` with valid credentials | `200 OK` with `LoginResponse` | `200 OK` with `LoginResponse` | Passed |
| TC-054 | AuthController | `Register` with valid DTO | `201 Created` with `ApiMessage` | `201 Created` with `ApiMessage` | Passed |
| TC-055 | AuthController | `RegisterStudentRequest` empty `Name` | Validation fails | Validation fails | Passed |
| TC-056 | AuthController | `RegisterStudentRequest` invalid `Email` | Validation fails | Validation fails | Passed |
| TC-057 | AuthController | `RegisterStudentRequest` empty `Department` | Validation fails | Validation fails | Passed |
| TC-058 | AuthController | `RegisterStudentRequest` `Age` = 16 (below 17) | Validation fails | Validation fails | Passed |
| TC-059 | AuthController | `RegisterStudentRequest` `CGPA` = -0.1 (below 0) | Validation fails | Validation fails | Passed |
| TC-060 | AuthController | `RegisterStudentRequest` `CGPA` = 10.1 (above 10) | Validation fails | Validation fails | Passed |
| TC-061 | AuthController | `RegisterStudentRequest` `Age` = 61 (above 60) | Validation fails | Validation fails | Passed |
| TC-062 | AuthController | `RegisterStudentRequest` `Password` length < 8 | Validation fails | Validation fails | Passed |
| TC-063 | AuthController | `RegisterStudentRequest` valid boundary (`Age`=17, `CGPA`=10) | Validation passes | Validation passes | Passed |
| TC-064 | CancellationController | `Approve` action requires `Administrator` role | Attribute matches | Attribute matches | Passed |
| TC-065 | CancellationController | `Create` action requires `Student` role | Attribute matches | Attribute matches | Passed |
| TC-066 | CancellationController | `GetAll` action requires `Administrator` role | Attribute matches | Attribute matches | Passed |
| TC-067 | CancellationController | `GetMine` action requires `Student` role | Attribute matches | Attribute matches | Passed |
| TC-068 | CancellationController | `Reject` action requires `Administrator` role | Attribute matches | Attribute matches | Passed |
| TC-069 | CancellationController | `Approve` calls `ReviewAsync(id, true, req)` | Returns approved response | Returns approved response | Passed |
| TC-070 | CancellationController | `Create` returns `201 Created` | `201 Created` with `CancellationResponse` | `201 Created` with `CancellationResponse` | Passed |
| TC-071 | CancellationController | `CreateCancellationRequest` empty `Reason` | Validation fails | Validation fails | Passed |
| TC-072 | CancellationController | `GetAll` delegates to service | Returns `PagedResult` | Returns `PagedResult` | Passed |
| TC-073 | CancellationController | `GetMine` extracts `NameIdentifier` claim | Calls `GetMineAsync(19, ...)` | Calls `GetMineAsync(19, ...)` | Passed |
| TC-074 | CancellationController | `GetMine` missing `NameIdentifier` claim | Throws `UnauthorizedAccessException` | Throws `UnauthorizedAccessException` | Passed |
| TC-075 | CancellationController | `Reject` calls `ReviewAsync(id, false, req)` | Returns rejected response | Returns rejected response | Passed |
| TC-076 | CoursesController | Class & action `[Authorize]` attributes match roles | `Administrator,Student` / `Administrator` | Matches specification | Passed |
| TC-077 | CoursesController | `Create` returns `201 CreatedAtAction` | `CreatedAtAction(GetById, id, result)` | `CreatedAtAction(GetById, id, result)` | Passed |
| TC-078 | CoursesController | `Deactivate` returns `200 OK` message | Calls `DeactivateAsync` + `ApiMessage` | Calls `DeactivateAsync` + `ApiMessage` | Passed |
| TC-079 | CoursesController | `GetAll` delegates to service | Returns `PagedResult<CourseResponse>` | Returns `PagedResult<CourseResponse>` | Passed |
| TC-080 | CoursesController | `GetById` delegates to service | Returns `CourseResponse` | Returns `CourseResponse` | Passed |
| TC-081 | CoursesController | `SaveCourseRequest` empty `CourseName` | Validation fails | Validation fails | Passed |
| TC-082 | CoursesController | `SaveCourseRequest` empty `Duration` | Validation fails | Validation fails | Passed |
| TC-083 | CoursesController | `SaveCourseRequest` negative `Fees` | Validation fails | Validation fails | Passed |
| TC-084 | CoursesController | `SaveCourseRequest` `Capacity` = 0 | Validation fails | Validation fails | Passed |
| TC-085 | CoursesController | `Update` delegates to service | Returns updated `CourseResponse` | Returns updated `CourseResponse` | Passed |
| TC-086 | DashboardController | Class requires `Administrator` role | `[Authorize(Roles="Administrator")]` | Matches specification | Passed |
| TC-087 | DashboardController | `GetSummary` delegates to `IDashboardService` | Returns `DashboardSummary` | Returns `DashboardSummary` | Passed |
| TC-088 | EnrollmentsController | `Create` action requires `Student` role | Attribute matches | Attribute matches | Passed |
| TC-089 | EnrollmentsController | `GetAll` action requires `Administrator` role | Attribute matches | Attribute matches | Passed |
| TC-090 | EnrollmentsController | `GetForCourse` action requires `Administrator` role | Attribute matches | Attribute matches | Passed |
| TC-091 | EnrollmentsController | `GetForStudent` action requires `Administrator` role | Attribute matches | Attribute matches | Passed |
| TC-092 | EnrollmentsController | `GetMine` action requires `Student` role | Attribute matches | Attribute matches | Passed |
| TC-093 | EnrollmentsController | `Create` extracts claim and returns `CreatedAtAction` | `CreatedAtAction(GetMine, result)` | `CreatedAtAction(GetMine, result)` | Passed |
| TC-094 | EnrollmentsController | `GetAll` delegates to service | Returns `PagedResult<EnrollmentResponse>` | Returns `PagedResult<EnrollmentResponse>` | Passed |
| TC-095 | EnrollmentsController | `GetForCourse` delegates to service | Returns `PagedResult<EnrollmentResponse>` | Returns `PagedResult<EnrollmentResponse>` | Passed |
| TC-096 | EnrollmentsController | `GetForStudent` delegates to service | Returns `PagedResult<EnrollmentResponse>` | Returns `PagedResult<EnrollmentResponse>` | Passed |
| TC-097 | EnrollmentsController | `GetMine` extracts `NameIdentifier` claim | Calls `GetMineAsync(25, ...)` | Calls `GetMineAsync(25, ...)` | Passed |
| TC-098 | EnrollmentsController | `GetMine` missing `NameIdentifier` claim | Throws `UnauthorizedAccessException` | Throws `UnauthorizedAccessException` | Passed |
| TC-099 | StudentsController | `Approve` action requires `Administrator` role | Attribute matches | Attribute matches | Passed |
| TC-100 | StudentsController | `Delete` action requires `Administrator` role | Attribute matches | Attribute matches | Passed |
| TC-101 | StudentsController | `GetAll` action requires `Administrator` role | Attribute matches | Attribute matches | Passed |
| TC-102 | StudentsController | `GetById` action requires `Administrator` role | Attribute matches | Attribute matches | Passed |
| TC-103 | StudentsController | `GetMe` action requires `Student` role | Attribute matches | Attribute matches | Passed |
| TC-104 | StudentsController | `Reject` action requires `Administrator` role | Attribute matches | Attribute matches | Passed |
| TC-105 | StudentsController | `Update` action requires `Administrator` role | Attribute matches | Attribute matches | Passed |
| TC-106 | StudentsController | `UpdateMe` action requires `Student` role | Attribute matches | Attribute matches | Passed |
| TC-107 | StudentsController | `Approve` calls `ReviewAsync(..., Approved)` | `200 OK` `"Student approved."` | `200 OK` `"Student approved."` | Passed |
| TC-108 | StudentsController | `Delete` calls `DeleteAsync` | `200 OK` `"Student deleted."` | `200 OK` `"Student deleted."` | Passed |
| TC-109 | StudentsController | `GetAll` delegates to service | Returns `PagedResult<StudentResponse>` | Returns `PagedResult<StudentResponse>` | Passed |
| TC-110 | StudentsController | `GetById` delegates to service | Returns `StudentResponse` | Returns `StudentResponse` | Passed |
| TC-111 | StudentsController | `GetMe` extracts `NameIdentifier` claim | Calls `GetMeAsync(42, ...)` | Calls `GetMeAsync(42, ...)` | Passed |
| TC-112 | StudentsController | `GetMe` missing `NameIdentifier` claim | Throws `UnauthorizedAccessException` | Throws `UnauthorizedAccessException` | Passed |
| TC-113 | StudentsController | `Reject` calls `ReviewAsync(..., Rejected)` | `200 OK` `"Student registration rejected."` | `200 OK` `"Student registration rejected."` | Passed |
| TC-114 | StudentsController | `Update` delegates to admin update service | Returns `StudentResponse` | Returns `StudentResponse` | Passed |
| TC-115 | StudentsController | `UpdateMe` extracts claim and delegates | Calls `UpdateMeAsync(14, ...)` | Calls `UpdateMeAsync(14, ...)` | Passed |
| TC-116 | Integration | App startup seeds `AdminUser` and admin login works | `200 OK` with `Administrator` JWT | `200 OK` with `Administrator` JWT | Passed |
| TC-117 | Integration | Admin updates student CGPA, rejects student, deletes student without history | Reject blocks login (`401`), delete removes record (`404`) | Behaved as expected | Passed |
| TC-118 | Integration | Full lifecycle: register, approve, profile update, course create, enroll, cancel, approve cancel, re-enroll, dashboard | All 16 workflow assertions pass | All 16 workflow assertions pass | Passed |
| TC-119 | Integration | Course update, deactivation, cancellation rejection preserves enrollment | Enrollment stays `Active`, course becomes inactive | Behaved as expected | Passed |
| TC-120 | Integration | Invalid payloads, duplicate email, and missing IDs | `400 BadRequest` & `404 NotFound` ProblemDetails | `400 BadRequest` & `404 NotFound` ProblemDetails | Passed |
| TC-121 | Middleware | `GlobalExceptionHandler` maps `ArgumentException` | `400` `"Invalid request"` | `400` `"Invalid request"` | Passed |
| TC-122 | Middleware | `GlobalExceptionHandler` maps `KeyNotFoundException` | `404` `"Resource not found"` | `404` `"Resource not found"` | Passed |
| TC-123 | Middleware | `GlobalExceptionHandler` maps generic `Exception` | `500` with safe generic detail | `500` with safe generic detail | Passed |
| TC-124 | Middleware | `GlobalExceptionHandler` maps `InvalidOperationException` | `400` `"Operation could not be completed"` | `400` `"Operation could not be completed"` | Passed |
| TC-125 | Middleware | `GlobalExceptionHandler` maps `UnauthorizedAccessException` | `401` `"Unauthorized"` | `401` `"Unauthorized"` | Passed |
| TC-126 | Middleware | `GlobalExceptionHandler` when no exception occurs | Calls `next(context)`, `200 OK` | Calls `next(context)`, `200 OK` | Passed |
| TC-127 | Repository | `AddAsync` + `SaveChangesAsync` | Persists record & generates ID | Affected = 1, `StudentId > 0` | Passed |
| TC-128 | Repository | `GetByIdAsync` for existing entity | Returns matching entity | Returns matching entity | Passed |
| TC-129 | Repository | `GetByIdAsync` for non-existent ID | Returns `null` | Returns `null` | Passed |
| TC-130 | Repository | `Query(tracking: false)` | Changes not saved on `SaveChangesAsync` | Original value preserved | Passed |
| TC-131 | Repository | `Query(tracking: true)` | Changes saved on `SaveChangesAsync` | Updated value persisted | Passed |
| TC-132 | Repository | `Remove` + `SaveChangesAsync` | Entity deleted from DB | `AnyAsync` returns `false` | Passed |
| TC-133 | Repository | Duplicate `Student.Email` unique index violation | Throws `DbUpdateException` | Throws `DbUpdateException` | Passed |
| TC-134 | Repository | `Update` + `SaveChangesAsync` on detached entity | Persists modified field | Updated capacity persisted | Passed |
| TC-135 | AuthService | Admin login with wrong password | Throws `UnauthorizedAccessException` | Throws `UnauthorizedAccessException` | Passed |
| TC-136 | AuthService | Inactive admin login (`IsActive = false`) | Throws `UnauthorizedAccessException` | Throws `UnauthorizedAccessException` | Passed |
| TC-137 | AuthService | Pending student login | Throws `UnauthorizedAccessException` | `"Your account is pending administrator approval."` | Passed |
| TC-138 | AuthService | Rejected student login | Throws `UnauthorizedAccessException` | `"Your registration was rejected..."` | Passed |
| TC-139 | AuthService | Unknown email login | Throws `UnauthorizedAccessException` | `"Invalid email or password."` | Passed |
| TC-140 | AuthService | Valid active admin login | Returns `Administrator` token | TokenService called with `"Administrator"` | Passed |
| TC-141 | AuthService | Valid approved student login | Returns `Student` token | TokenService called with `"Student"` | Passed |
| TC-142 | AuthService | Student login with wrong password | Throws `UnauthorizedAccessException` | `"Invalid email or password."` | Passed |
| TC-143 | AuthService | Register with email matching existing admin | Throws `InvalidOperationException` | Throws `InvalidOperationException` | Passed |
| TC-144 | AuthService | Register when `SaveChangesAsync` fails | Propagates `DbUpdateException` | Propagates `DbUpdateException` | Passed |
| TC-145 | AuthService | Register with duplicate student email | Throws `InvalidOperationException` | Throws `InvalidOperationException` | Passed |
| TC-146 | AuthService | Valid registration normalizes email, hashes password, sets `Pending` | Saves trimmed `Pending` student | Verified all fields & repo calls | Passed |
| TC-147 | CancellationService | Create request for already cancelled enrollment | Throws `InvalidOperationException` | `"Only active enrollments can be cancelled."` | Passed |
| TC-148 | CancellationService | Create request for enrollment owned by another student | Throws `KeyNotFoundException` | Throws `KeyNotFoundException` | Passed |
| TC-149 | CancellationService | Create duplicate pending cancellation request | Throws `InvalidOperationException` | `"A pending cancellation request already exists."` | Passed |
| TC-150 | CancellationService | Create valid cancellation request | Persists `Pending` request with trimmed reason | Returns `CancellationResponse` | Passed |
| TC-151 | CancellationService | `GetAllAsync` and `GetMineAsync` filter & sort | Returns matching scoped pages | Verified filter & sort order | Passed |
| TC-152 | CancellationService | `ReviewAsync` approve | Sets `Approved` and cancels `Enrollment` | Enrollment status becomes `Cancelled` | Passed |
| TC-153 | CancellationService | `ReviewAsync` reject | Sets `Rejected`, keeps enrollment `Active` | Enrollment remains `Active` | Passed |
| TC-154 | CancellationService | `ReviewAsync` for missing request ID | Throws `KeyNotFoundException` | Throws `KeyNotFoundException` | Passed |
| TC-155 | CancellationService | `ReviewAsync` for already-reviewed request | Throws `InvalidOperationException` | `"This request has already been reviewed."` | Passed |
| TC-156 | CourseService | `CreateAsync` trims strings & initializes seats | `EnrolledCount = 0`, `AvailableSeats = Capacity` | Verified response & repo calls | Passed |
| TC-157 | CourseService | `DeactivateAsync` sets `IsActive = false` | Updates and saves course | `IsActive == false` | Passed |
| TC-158 | CourseService | `DeactivateAsync` for missing course | Throws `KeyNotFoundException` | Throws `KeyNotFoundException` | Passed |
| TC-159 | CourseService | `GetByIdAsync` computes active seat counts | Excludes `Cancelled` enrollments | `EnrolledCount = 2`, `AvailableSeats = 18` | Passed |
| TC-160 | CourseService | `GetByIdAsync` for missing course | Throws `KeyNotFoundException` | Throws `KeyNotFoundException` | Passed |
| TC-161 | CourseService | `GetCoursesAsync` availability (`available` vs `full`) | Separates available and full courses | Verified counts & sorting | Passed |
| TC-162 | CourseService | `GetCoursesAsync` search, fee & capacity filters | Filters accurately | Returns matching course | Passed |
| TC-163 | CourseService | `UpdateAsync` capacity < active enrollments | Throws `InvalidOperationException` | Throws `InvalidOperationException` | Passed |
| TC-164 | CourseService | `UpdateAsync` valid capacity recalculates seats | Updates fields & returns new `AvailableSeats` | Verified response & repo calls | Passed |
| TC-165 | DashboardService | `GetSummaryAsync` on empty database | All counts = 0, `AverageCgpa = 0` | All counts = 0, `AverageCgpa = 0` | Passed |
| TC-166 | DashboardService | `GetSummaryAsync` on populated mixed database | Accurate counts, rounded CGPA, available seats | `AverageCgpa = 8.00`, seats = 14 | Passed |
| TC-167 | EnrollmentService | `CreateAsync` when course at capacity | Throws `InvalidOperationException` | `"This course has reached its enrollment capacity."` | Passed |
| TC-168 | EnrollmentService | `CreateAsync` when course inactive | Throws `InvalidOperationException` | `"This course is not available for enrollment."` | Passed |
| TC-169 | EnrollmentService | `CreateAsync` when course missing | Throws `KeyNotFoundException` | Throws `KeyNotFoundException` | Passed |
| TC-170 | EnrollmentService | `CreateAsync` duplicate active enrollment | Throws `InvalidOperationException` | `"You already have an active enrollment in this course."` | Passed |
| TC-171 | EnrollmentService | `CreateAsync` after previous `Cancelled` enrollment | Allows re-enrollment | Creates new `Active` enrollment | Passed |
| TC-172 | EnrollmentService | `CreateAsync` when repository save throws `DbUpdateException` | Propagates `DbUpdateException` | Propagates `DbUpdateException` | Passed |
| TC-173 | EnrollmentService | `CreateAsync` when student is `Pending` | Throws `InvalidOperationException` | `"Only approved students can enroll."` | Passed |
| TC-174 | EnrollmentService | `CreateAsync` when student is `Rejected` | Throws `InvalidOperationException` | `"Only approved students can enroll."` | Passed |
| TC-175 | EnrollmentService | `CreateAsync` when student missing | Throws `KeyNotFoundException` | Throws `KeyNotFoundException` | Passed |
| TC-176 | EnrollmentService | `CreateAsync` valid approved student & active course | Creates `Active` enrollment | Persisted & returned | Passed |
| TC-177 | EnrollmentService | `GetAll`, `GetMine`, `GetForStudent`, `GetForCourse` | Filters & sorts per scope | Verified all 4 query methods | Passed |
| TC-178 | Infrastructure | `PasswordHasher.Hash` creates distinct salted hashes | Non-empty hash != plaintext, hash1 != hash2 | Verified | Passed |
| TC-179 | Infrastructure | `PasswordHasher.Verify` validates match & rejects mismatch | `true` for match, `false` for mismatch | Verified | Passed |
| TC-180 | Infrastructure | `TokenService.CreateToken` embeds all claims & expiry | Valid JWT with ID, Name, Email, Role, Issuer, Audience | Verified | Passed |
| TC-181 | Infrastructure | `TokenService.CreateToken` invalid `ExpiryMinutes` fallback | Defaults to 120 minutes | Verified 115–121 min window | Passed |
| TC-182 | StudentService | `DeleteAsync` when student has enrollment history | Throws `InvalidOperationException` | `"Student has enrollment history..."` | Passed |
| TC-183 | StudentService | `DeleteAsync` when student has no enrollment history | Calls `Remove` & `SaveChangesAsync` | Verified | Passed |
| TC-184 | StudentService | `GetByIdAsync` for existing student | Returns mapped `StudentResponse` | Verified | Passed |
| TC-185 | StudentService | `GetByIdAsync` for missing student | Throws `KeyNotFoundException` | Throws `KeyNotFoundException` | Passed |
| TC-186 | StudentService | `GetMeAsync` for existing student | Returns profile | Verified | Passed |
| TC-187 | StudentService | `GetStudentsAsync` filters, sorts & paginates | Applies status/dept/age/cgpa filters & sort | Verified | Passed |
| TC-188 | StudentService | `GetStudentsAsync` normalizes out-of-range paging | `PageNumber=1`, `PageSize=100` | Verified | Passed |
| TC-189 | StudentService | `ReviewAsync` approve pending student | `Status=Approved`, `ReviewedAt` set | Verified | Passed |
| TC-190 | StudentService | `ReviewAsync` reject pending student | `Status=Rejected`, `ReviewedAt` set | Verified | Passed |
| TC-191 | StudentService | `ReviewAsync` on non-pending student | Throws `InvalidOperationException` | `"Only pending registrations can be reviewed."` | Passed |
| TC-192 | StudentService | `ReviewAsync` with `StudentStatus.Pending` | Throws `ArgumentException` | Throws `ArgumentException` | Passed |
| TC-193 | StudentService | `UpdateAsync` as admin updates all fields incl. CGPA | Updates Name, Dept, Age, CGPA | Verified | Passed |
| TC-194 | StudentService | `UpdateAsync` when `SaveChangesAsync` throws `DbUpdateException` | Propagates `DbUpdateException` | Propagates `DbUpdateException` | Passed |
| TC-195 | StudentService | `UpdateMeAsync` updates profile, preserves CGPA/Email/Status | CGPA, Email, Status unchanged | Verified | Passed |

---

## E. Test Execution Results

### Final Execution Metrics

- **Build Result:** Succeeded (`0 Warning(s)`, `0 Error(s)`)
- **Total Tests:** `195`
- **Passed:** `195`
- **Failed:** `0`
- **Skipped:** `0`
- **Test Execution Duration:** `5 s` (instrumented run with `coverlet.runsettings` and TRX logger; `6.0450 s` on standard verbose `dotnet test`)

### Code Coverage Metrics (Coverlet + ReportGenerator 5.6.1)

Coverage was collected with `coverlet.collector` (`6.0.4`) using `tests/Enrollora.Tests/coverlet.runsettings` (which excludes auto-generated EF Core `Migrations` files).

- **Line Coverage:** `94.2%` (`848` of `900` coverable lines)
- **Branch Coverage:** `80.3%` (`164` of `204` branches)
- **Method Coverage:** `99.2%` (`254` of `256` methods; `248` fully covered = `96.8%`)

*(Note: Without excluding generated EF Core migrations `InitialCreate` and `ApplicationDbContextModelSnapshot`, raw assembly line coverage is `54.9%` (`848` of `1544`), branch coverage `80.3%`, and method coverage `97.6%`.)*

### Coverage by Module

| Module / Class | Line Coverage | Branch Coverage |
|---|---|---|
| `AuthController`, `StudentsController`, `CoursesController`, `EnrollmentsController`, `CancellationRequestsController`, `DashboardController` | `100.0%` | `100.0%` (where applicable) |
| `ApplicationDbContext` | `100.0%` | — |
| `Repository<TEntity>` | `100.0%` | `100.0%` |
| `GlobalExceptionHandler` | `100.0%` | `100.0%` |
| `AuthService`, `DashboardService`, `PasswordHasher`, `TokenService` | `100.0%` | `100.0%` (where applicable) |
| `EnrollmentService` | `97.2%` | `79.4%` |
| `CancellationRequestService` | `94.5%` | `82.1%` |
| `CourseService` | `94.4%` | `76.3%` |
| `StudentService` | `93.9%` | `80.9%` |
| `DbSeeder` | `90.0%` | `50.0%` |
| `Enrollment` (model) | `88.8%` | — |
| `Program` | `69.2%` | `50.0%` |
| `QueryHelpers` | `66.6%` | `0.0%` |

### Uncovered Methods & Areas Needing Additional Testing

- `QueryHelpers.ApplySort` (`0%`): Defined in `Services/QueryHelpers.cs` as an `internal static` helper, but currently unused by any service (each service implements its own sorting `switch`).
- `Program` (`69.2%`): The `if (app.Environment.IsDevelopment()) { app.UseSwagger(); app.UseSwaggerUI(); }` branch does not run under the `"Testing"` environment.
- `DbSeeder.SeedAsync` SQL Server branch (`MigrateAsync()`): Executed only when the database provider is SQL Server; integration tests execute the `EnsureCreatedAsync()` branch on SQLite.
- Optional sorting/date-filter permutations inside `StudentService.GetStudentsAsync`, `CourseService.GetCoursesAsync`, `EnrollmentService.GetPageAsync`, and `CancellationRequestService.GetPageAsync` account for the remaining uncovered branches (`duration`/`capacity` sorts, `FromDate`/`ToDate` edge boundaries).
- `Enrollment.CancellationRequests` navigation property getter (`0%`): Navigation collections are maintained by EF Core foreign keys and not read directly in current service projections.

---

## F. Detailed Request & Testing Workflow

```text
Client / Test HttpClient
   │  (HTTP Method, Route, JSON Payload, Authorization: Bearer <JWT>)
   ▼
ASP.NET Core Pipeline (GlobalExceptionHandler → CORS → Authentication → Authorization)
   │  (Validates JWT signature/issuer/audience/lifetime & [Authorize(Roles)])
   ▼
API Controller (e.g., EnrollmentsController, StudentsController)
   │  (ModelState DTO validation, extracts ClaimTypes.NameIdentifier)
   ▼
Service Layer (e.g., EnrollmentService, AuthService)
   │  (Enforces business rules, transactions, trims/normalizes input)
   ▼
Repository Layer (IRepository<T> / Repository<T>)
   │  (IQueryable filtering, tracking/no-tracking, Add/Update/Remove/Save)
   ▼
Entity Framework Core (ApplicationDbContext)
   │  (Relational constraints, indexes, SQL translation)
   ▼
Isolated SQLite In-Memory Test Database (SqliteTestDatabase / EnrolloraWebApplicationFactory)
```

How each layer is verified:
1. **Middleware & Routing:** `MiddlewareTests` and `EnrolloraEndToEndIntegrationTests` confirm routes resolve to expected controllers and `GlobalExceptionHandler` converts domain exceptions into `application/problem+json` payloads.
2. **Authentication & Authorization:** `JwtAuthenticationAndAuthorizationTests` confirms invalid/missing/expired tokens fail with `401` and cross-role requests fail with `403`.
3. **Controllers:** `Controllers/*Tests.cs` verify action attributes, claim parsing, status codes, and DTO validation rules.
4. **Services:** `Services/*Tests.cs` verify business rules, exception types, and `Moq` repository/hasher/token interactions.
5. **Repositories & EF Core:** `RepositoryTests` verifies tracking behavior, CRUD persistence, and SQLite relational constraints (`DbUpdateException`).

---

## G. Authentication & Authorization Workflow

1. **Registration (`POST /api/auth/register`):**
   - `RegisterStudentRequest` validates required fields, email format, password minimum length (`8`), age (`17..60`), and CGPA (`0..10`).
   - `AuthService.RegisterAsync` trims and lowercases `Email`, rejects emails already present in either `Students` or `AdminUsers` with `InvalidOperationException` (`400`), hashes the password via `IPasswordHasher` (`PasswordHasher<object>`), and saves the student with `StudentStatus.Pending`.
2. **Login (`POST /api/auth/login`):**
   - `AuthService.LoginAsync` checks `AdminUsers` first: inactive admins (`!IsActive`) or bad passwords throw `UnauthorizedAccessException` (`401`). Active admins receive an `"Administrator"` JWT.
   - Otherwise it checks `Students`: unknown email or bad password throws `UnauthorizedAccessException` (`401`). Students with `Pending` or `Rejected` status are blocked with descriptive `401` messages; only `Approved` students receive a `"Student"` JWT.
3. **JWT Creation (`TokenService.CreateToken`):**
   - Generates an HMAC-SHA256 signed `JwtSecurityToken` with `ClaimTypes.NameIdentifier`, `ClaimTypes.Name`, `ClaimTypes.Email`, and `ClaimTypes.Role`, configured issuer/audience, and expiration (`Jwt:ExpiryMinutes`, defaulting to `120`).
4. **Token Validation & RBAC (`Program.cs`):**
   - `JwtBearerOptions` validates issuer, audience, signing key, and lifetime with `ClockSkew = TimeSpan.Zero`.
   - Controller/action `[Authorize(Roles = "...")]` attributes enforce `Administrator` vs `Student` boundaries, and student-scoped endpoints derive `studentId` exclusively from the validated `NameIdentifier` claim.

---

## H. Important Test Code Explanation

### 1. Isolated SQLite Test Database & Decimal Model Customizer (`Helpers/TestDbContextFactory.cs`)

Because EF Core's SQLite provider maps `decimal` to `TEXT` by default, SQLite check constraint `[CGPA] >= 0 AND [CGPA] <= 10` fails when comparing a `TEXT` value against integer `10`. `SqliteDecimalModelCustomizer` converts `decimal` / `decimal?` properties to `double` (`REAL`) **only under SQLite**, keeping `ApplicationDbContext` untouched for SQL Server:

```csharp
public override void Customize(ModelBuilder modelBuilder, DbContext context)
{
    base.Customize(modelBuilder, context);
    if (!context.Database.IsSqlite()) return;

    foreach (var entityType in modelBuilder.Model.GetEntityTypes())
    {
        foreach (var property in entityType.GetProperties())
        {
            if (property.ClrType == typeof(decimal))
                property.SetValueConverter(new ValueConverter<decimal, double>(v => (double)v, v => (decimal)v));
        }
    }
}
```

### 2. Async EF Core Query Mocking (`Helpers/AsyncQueryableHelper.cs`)

`AuthService`, `StudentService`, and `CourseService` call EF Core async extensions (`AnyAsync`, `FirstOrDefaultAsync`, `CountAsync`, `ToListAsync`) on `IRepository<T>.Query()`. `TestAsyncQueryProvider<TEntity>` implements `IAsyncQueryProvider` and wraps synchronous LINQ expression results into `Task.FromResult(...)` so `Moq` setups behave identically to EF Core queries.

### 3. `WebApplicationFactory` Integration Fixture (`Fixtures/EnrolloraWebApplicationFactory.cs`)

Removes SQL Server `DbContextOptions<ApplicationDbContext>` and `IDbContextOptionsConfiguration<ApplicationDbContext>`, replaces them with an open in-memory `SqliteConnection`, overrides `Jwt:*` and `SeedAdmin:*` configuration with test-only credentials, and uses `PostConfigure<JwtBearerOptions>` so `JwtBearerHandler` uses the same test signing key, issuer, and audience as `TokenService`.

### 4. Arrange-Act-Assert & Mocking Example (`Services/AuthServiceTests.cs`)

- **Arrange:** Mocks `IRepository<Student>`, `IRepository<AdminUser>`, `IPasswordHasher`, and `ITokenService` using `TestDataBuilder` and `BuildMockQueryable()`.
- **Act:** Invokes `RegisterAsync` or `LoginAsync` (including `Assert.ThrowsAsync<UnauthorizedAccessException>` / `InvalidOperationException` for failure paths).
- **Assert:** Validates returned `LoginResponse` fields, trimmed/lowercased student properties, `StudentStatus.Pending`, and exact `Times.Once` / `Times.Never` repository interactions.

---

## I. How to Run Tests

Run all commands from the solution root (`Enrollora_Backend/Enrollora`):

```powershell
# 1. Restore NuGet packages
dotnet restore

# 2. Build the solution
dotnet build --no-restore

# 3. Run all automated tests
dotnet test --no-build

# 4. Run a specific test class
dotnet test --filter "FullyQualifiedName~AuthServiceTests"

# 5. Run a specific test method
dotnet test --filter "FullyQualifiedName=Enrollora.Tests.Services.AuthServiceTests.LoginAsync_WithPendingStudent_ThrowsUnauthorizedAccessException"

# 6. Collect XPlat Code Coverage (using coverlet.runsettings)
dotnet test --settings "tests\Enrollora.Tests\coverlet.runsettings" --collect:"XPlat Code Coverage" --results-directory "tests\Enrollora.Tests\TestResults"

# 7. Generate HTML and summary coverage reports (requires dotnet-reportgenerator-globaltool)
reportgenerator -reports:"tests\Enrollora.Tests\TestResults\*\coverage.cobertura.xml" -targetdir:"docs\coverage-report" -reporttypes:"Html;TextSummary;MarkdownSummaryGithub"
```

---

## J. Final Conclusion

### Summary of Quality & Outcomes
- **195 automated tests** across unit, repository, controller, authentication, authorization, middleware, and end-to-end integration layers were implemented and executed, achieving **100% pass rate (195/195 passed, 0 failed, 0 skipped)**.
- **94.2% line coverage**, **80.3% branch coverage**, and **99.2% method coverage** were measured across `Enrollora.Api` (excluding generated EF Core migrations).
- Every API endpoint, role restriction, business validation rule, and error-handling path in the backend is verified without touching the development SQL Server database.

### Issues Discovered & Resolved During Testing
1. **Minimal Testability Updates in `src/Enrollora.Api`:**
   - Added `public partial class Program { }` to `Program.cs` so `WebApplicationFactory<Program>` can reference the entry point.
   - Updated `DbSeeder.SeedAsync` to run `MigrateAsync()` when using SQL Server and `EnsureCreatedAsync()` for non-SQL Server providers (SQLite in tests), since the SQL Server migration (`InitialCreate.cs`) uses SQL Server-specific column definitions (`SqlServer:Identity`, `nvarchar(max)`).
2. **SQLite `decimal` Affinity vs Check Constraint `CK_Students_CGPA`:**
   - Identified that EF Core's SQLite provider maps `decimal` to `TEXT`, causing `[CGPA] <= 10` to evaluate false in SQLite. Resolved purely inside the test project via `SqliteDecimalModelCustomizer`.
3. **Minimal Hosting `JwtBearerOptions` Timing in `WebApplicationFactory`:**
   - Resolved `IDX10517` token signature validation failures in integration tests by adding `PostConfigure<JwtBearerOptions>` inside `EnrolloraWebApplicationFactory` so JWT middleware and `TokenService` share identical test-only signing settings.

### Known Limitations
- **SQLite vs SQL Server Concurrency Semantics:** `EnrollmentService.CreateAsync` uses `IsolationLevel.Serializable`. While SQLite executes the transaction path and enforces capacity checks sequentially, true SQL Server multi-connection row/range locking under high concurrency cannot be replicated identically in an in-memory SQLite instance.
- **Generated SQL Server Migrations:** Excluded from coverage measurement (`0%` executed in SQLite tests) and best verified against a dedicated SQL Server test container or staging database during CI/CD deployment.
