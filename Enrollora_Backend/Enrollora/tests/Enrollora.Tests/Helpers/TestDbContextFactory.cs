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
        }
    }
}
