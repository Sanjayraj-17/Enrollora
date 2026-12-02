using System.Text.Json;
using Enrollora.Api.Middleware;
using Microsoft.Extensions.Logging.Abstractions;

namespace Enrollora.Tests.Integration;

public class MiddlewareTests
{
    [Theory]
    [InlineData(typeof(KeyNotFoundException), StatusCodes.Status404NotFound, "Resource not found", "Missing entity")]
    [InlineData(typeof(UnauthorizedAccessException), StatusCodes.Status401Unauthorized, "Unauthorized", "Access denied")]
    [InlineData(typeof(ArgumentException), StatusCodes.Status400BadRequest, "Invalid request", "Bad argument")]
    [InlineData(typeof(InvalidOperationException), StatusCodes.Status400BadRequest, "Operation could not be completed", "Invalid state")]
    [InlineData(typeof(Exception), StatusCodes.Status500InternalServerError, "An unexpected error occurred", "Sensitive internal detail")]
    public async Task GlobalExceptionHandler_MapsExceptionToExpectedProblemDetails(
        Type exceptionType, int expectedStatus, string expectedTitle, string exceptionMessage)
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        context.TraceIdentifier = "trace-123";

        var exception = (Exception)Activator.CreateInstance(exceptionType, exceptionMessage)!;
        var middleware = new GlobalExceptionHandler(
            _ => Task.FromException(exception),
            NullLogger<GlobalExceptionHandler>.Instance);

        await middleware.InvokeAsync(context);

        Assert.Equal(expectedStatus, context.Response.StatusCode);
        Assert.StartsWith("application/problem+json", context.Response.ContentType);

        context.Response.Body.Seek(0, SeekOrigin.Begin);
        using var doc = await JsonDocument.ParseAsync(context.Response.Body);
        var root = doc.RootElement;

        Assert.Equal(expectedStatus, root.GetProperty("status").GetInt32());
        Assert.Equal(expectedTitle, root.GetProperty("title").GetString());
        Assert.Equal("trace-123", root.GetProperty("traceId").GetString());

        var expectedDetail = expectedStatus == StatusCodes.Status500InternalServerError
            ? "Please contact the system administrator."
            : exceptionMessage;
        Assert.Equal(expectedDetail, root.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task GlobalExceptionHandler_WhenNoException_CallsNextMiddleware()
    {
        var context = new DefaultHttpContext();
        var called = false;
        var middleware = new GlobalExceptionHandler(
            _ =>
            {
                called = true;
                return Task.CompletedTask;
            },
            NullLogger<GlobalExceptionHandler>.Instance);

        await middleware.InvokeAsync(context);

        Assert.True(called);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
    }
}
