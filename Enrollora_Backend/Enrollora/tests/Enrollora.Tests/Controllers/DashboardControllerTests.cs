using Microsoft.AspNetCore.Authorization;

namespace Enrollora.Tests.Controllers;

public class DashboardControllerTests
{
    [Fact]
    public async Task GetSummary_DelegatesToDashboardService()
    {
        var serviceMock = new Mock<IDashboardService>();
        var expected = new DashboardSummary(10, 2, 7, 1, 4, 3, 12, 2, 1, 8.45m, 40);
        serviceMock.Setup(s => s.GetSummaryAsync(It.IsAny<CancellationToken>())).ReturnsAsync(expected);

        var controller = new DashboardController(serviceMock.Object);
        var result = await controller.GetSummary(CancellationToken.None);

        Assert.Equal(expected, result);
        serviceMock.Verify(s => s.GetSummaryAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void DashboardController_RequiresAdministratorRole()
    {
        var attr = Assert.Single(typeof(DashboardController).GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>());
        Assert.Equal("Administrator", attr.Roles);
    }
}
