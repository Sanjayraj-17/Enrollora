using Enrollora.Tests.Helpers;
using Enrollora.Tests.TestData;
using Microsoft.AspNetCore.Authorization;

namespace Enrollora.Tests.Controllers;

public class AuthControllerTests
{
    private readonly Mock<IAuthService> _authService = new();

    private AuthController CreateSut() => new(_authService.Object);

    [Fact]
    public async Task Register_WithValidRequest_Returns201CreatedWithApiMessage()
    {
        var request = TestDataBuilder.CreateRegisterRequest();
        _authService.Setup(s => s.RegisterAsync(request, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var result = await CreateSut().Register(request, CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status201Created, objectResult.StatusCode);
        var message = Assert.IsType<ApiMessage>(objectResult.Value);
        Assert.Equal("Registration submitted. Wait for administrator approval.", message.Message);
        _authService.Verify(s => s.RegisterAsync(request, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Login_WithValidCredentials_Returns200OkWithLoginResponse()
    {
        var request = new LoginRequest { Email = "student@test.edu", Password = "Password@123" };
        var expected = new LoginResponse("jwt-token", "Student", "Aarav", "student@test.edu", DateTime.UtcNow.AddHours(2));
        _authService.Setup(s => s.LoginAsync(request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var result = await CreateSut().Login(request, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status200OK, ok.StatusCode);
        Assert.Equal(expected, ok.Value);
    }

    [Fact]
    public void AuthController_EndpointsAllowAnonymous()
    {
        var registerAllowAnon = typeof(AuthController).GetMethod(nameof(AuthController.Register))!
            .GetCustomAttributes(typeof(AllowAnonymousAttribute), true);
        var loginAllowAnon = typeof(AuthController).GetMethod(nameof(AuthController.Login))!
            .GetCustomAttributes(typeof(AllowAnonymousAttribute), true);

        Assert.NotEmpty(registerAllowAnon);
        Assert.NotEmpty(loginAllowAnon);
    }

    [Theory]
    [InlineData("", "valid@test.edu", "Password@1", "CS", 20, 8.0)]
    [InlineData("Name", "not-an-email", "Password@1", "CS", 20, 8.0)]
    [InlineData("Name", "valid@test.edu", "short", "CS", 20, 8.0)]
    [InlineData("Name", "valid@test.edu", "Password@1", "", 20, 8.0)]
    [InlineData("Name", "valid@test.edu", "Password@1", "CS", 16, 8.0)]
    [InlineData("Name", "valid@test.edu", "Password@1", "CS", 61, 8.0)]
    [InlineData("Name", "valid@test.edu", "Password@1", "CS", 20, -0.1)]
    [InlineData("Name", "valid@test.edu", "Password@1", "CS", 20, 10.1)]
    public void RegisterStudentRequest_InvalidInputs_FailDataAnnotationValidation(
        string name, string email, string password, string dept, int age, double cgpa)
    {
        var dto = new RegisterStudentRequest
        {
            Name = name,
            Email = email,
            Password = password,
            Department = dept,
            Age = age,
            CGPA = (decimal)cgpa
        };

        var errors = ValidationHelper.ValidateModel(dto);

        Assert.NotEmpty(errors);
    }

    [Fact]
    public void RegisterStudentRequest_ValidBoundaryValues_PassesValidation()
    {
        var dto = TestDataBuilder.CreateRegisterRequest(age: 17, cgpa: 10.0m);

        var errors = ValidationHelper.ValidateModel(dto);

        Assert.Empty(errors);
    }
}
