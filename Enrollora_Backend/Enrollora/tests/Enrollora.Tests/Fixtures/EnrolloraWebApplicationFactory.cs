using System.Text;
using Enrollora.Tests.Helpers;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;

namespace Enrollora.Tests.Fixtures;

/// <summary>
/// Isolated WebApplicationFactory that replaces SQL Server with a dedicated in-memory SQLite database
/// and overrides JWT and SeedAdmin configuration with test-only credentials.
/// </summary>
public sealed class EnrolloraWebApplicationFactory : WebApplicationFactory<Program>
{
    public const string SeedAdminEmail = "admin@enrollora.test";
    public const string SeedAdminPassword = "TestAdmin@1234";
    public const string SeedAdminName = "Test System Administrator";

    private readonly SqliteConnection _connection;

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

    public async Task<TResult> ExecuteDbAsync<TResult>(Func<ApplicationDbContext, Task<TResult>> action)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await action(db);
    }

    public async Task ExecuteDbAsync(Func<ApplicationDbContext, Task> action)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await action(db);
    }

    public async Task ResetDatabaseAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        await db.CancellationRequests.ExecuteDeleteAsync();
        await db.Enrollments.ExecuteDeleteAsync();
        await db.Courses.ExecuteDeleteAsync();
        await db.Students.ExecuteDeleteAsync();
        await db.AdminUsers.ExecuteDeleteAsync();

        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        await DbSeeder.SeedAsync(scope.ServiceProvider, config);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _connection.Dispose();
        }
    }
}
