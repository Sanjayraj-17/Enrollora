using Enrollora.Tests.Helpers;
using Enrollora.Tests.TestData;

namespace Enrollora.Tests.Repositories;

public class RepositoryTests
{
    [Fact]
    public async Task AddAsync_And_SaveChangesAsync_PersistsEntityAndGeneratesId()
    {
        await using var testDb = new SqliteTestDatabase();
        await using var context = testDb.CreateContext();
        var repo = new Repository<Student>(context);
        var student = TestDataBuilder.CreateStudent(email: "repo.add@test.edu");

        await repo.AddAsync(student);
        var affected = await repo.SaveChangesAsync();

        Assert.Equal(1, affected);
        Assert.True(student.StudentId > 0);
    }

    [Fact]
    public async Task GetByIdAsync_WhenRecordExists_ReturnsEntity()
    {
        await using var testDb = new SqliteTestDatabase();
        await using var seedContext = testDb.CreateContext();
        var course = TestDataBuilder.CreateCourse(courseName: "Clean Architecture");
        seedContext.Courses.Add(course);
        await seedContext.SaveChangesAsync();

        await using var readContext = testDb.CreateContext();
        var repo = new Repository<Course>(readContext);

        var found = await repo.GetByIdAsync(course.CourseId);

        Assert.NotNull(found);
        Assert.Equal("Clean Architecture", found!.CourseName);
    }

    [Fact]
    public async Task GetByIdAsync_WhenRecordMissing_ReturnsNull()
    {
        await using var testDb = new SqliteTestDatabase();
        await using var context = testDb.CreateContext();
        var repo = new Repository<Course>(context);

        var found = await repo.GetByIdAsync(9999);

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
        Assert.Equal("Original Name", persisted!.Name);
    }

    [Fact]
    public async Task Query_WithTrackingTrue_PersistsModificationsOnSaveChanges()
    {
        await using var testDb = new SqliteTestDatabase();
        await using var seedContext = testDb.CreateContext();
        var student = TestDataBuilder.CreateStudent(email: "tracked@test.edu", name: "Initial Name");
        seedContext.Students.Add(student);
        await seedContext.SaveChangesAsync();

        await using var editContext = testDb.CreateContext();
        var repo = new Repository<Student>(editContext);

        var fetched = await repo.Query(tracking: true)
            .FirstOrDefaultAsync(x => x.StudentId == student.StudentId);
        fetched!.Name = "Updated Name";
        await repo.SaveChangesAsync();

        await using var verifyContext = testDb.CreateContext();
        var persisted = await verifyContext.Students.FindAsync(student.StudentId);
        Assert.Equal("Updated Name", persisted!.Name);
    }

    [Fact]
    public async Task Update_PersistsModifiedEntityChanges()
    {
        await using var testDb = new SqliteTestDatabase();
        await using var seedContext = testDb.CreateContext();
        var course = TestDataBuilder.CreateCourse(courseName: "Algorithms", capacity: 20);
        seedContext.Courses.Add(course);
        await seedContext.SaveChangesAsync();

        await using var updateContext = testDb.CreateContext();
        var repo = new Repository<Course>(updateContext);
        var detached = await repo.Query(tracking: false).FirstAsync(x => x.CourseId == course.CourseId);
        detached.Capacity = 45;

        repo.Update(detached);
        await repo.SaveChangesAsync();

        await using var verifyContext = testDb.CreateContext();
        var persisted = await verifyContext.Courses.FindAsync(course.CourseId);
        Assert.Equal(45, persisted!.Capacity);
    }

    [Fact]
    public async Task Remove_DeletesEntityFromDatabase()
    {
        await using var testDb = new SqliteTestDatabase();
        await using var context = testDb.CreateContext();
        var repo = new Repository<AdminUser>(context);
        var admin = TestDataBuilder.CreateAdmin(email: "remove.admin@test.edu");
        await repo.AddAsync(admin);
        await repo.SaveChangesAsync();

        repo.Remove(admin);
        await repo.SaveChangesAsync();

        var exists = await repo.Query().AnyAsync(x => x.AdminUserId == admin.AdminUserId);
        Assert.False(exists);
    }

    [Fact]
    public async Task SaveChangesAsync_WhenDuplicateStudentEmail_ThrowsDbUpdateException()
    {
        await using var testDb = new SqliteTestDatabase();
        await using var context = testDb.CreateContext();
        var repo = new Repository<Student>(context);

        await repo.AddAsync(TestDataBuilder.CreateStudent(email: "dup@test.edu"));
        await repo.SaveChangesAsync();

        await repo.AddAsync(TestDataBuilder.CreateStudent(email: "dup@test.edu"));
        await Assert.ThrowsAsync<DbUpdateException>(() => repo.SaveChangesAsync());
    }
}
