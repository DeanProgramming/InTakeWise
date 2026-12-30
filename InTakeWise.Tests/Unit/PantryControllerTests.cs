using System.Security.Claims;
using InTakeWise.Controllers;
using InTakeWise.Data;
using InTakeWise.Services;
using InTakeWise.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace InTakeWise.Tests.Unit;

public sealed class PantryControllerTests
{
    [Theory]
    [InlineData(null)]
    [InlineData(-1L)]
    public async Task SavePantryInfo_RejectsMissingOrNegativeVersion(
        long? version)
    {
        // Arrange
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .Options;

        await using var db = new ApplicationDbContext(options);

        var services = new ServiceCollection();

        services.AddIdentityCore<IdentityUser>();

        services.AddScoped<IUserStore<IdentityUser>>(
            _ => new StubUserStore(db));

        await using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var users = scope.ServiceProvider
            .GetRequiredService<UserManager<IdentityUser>>();

        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, "user-1")
            ],
            "Test");

        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(identity)
        };

        var context = new ControllerContext
        {
            HttpContext = http,
            RouteData = new RouteData()
        };

        using var controller = new PantryController(
            NullLogger<PantryController>.Instance,
            users,
            db,
            options,
            new PantryUnitService())
        {
            ControllerContext = context,
            Url = new UrlHelper(context),
            TempData = new TempDataDictionary(
                http,
                new EmptyTempDataProvider())
        };

        var model = new PantryViewModel
        {
            PantryVersion = version,
            Items =
            [
                new()
                {
                    Name = "Chicken",
                    Quantity = 1m,
                    Unit = "kg"
                }
            ]
        };

        // Act
        var result = await controller.SavePantryInfo(model);

        // Assert
        var redirect = Assert.IsType<RedirectToActionResult>(result);

        Assert.Equal(
            nameof(PantryController.Index),
            redirect.ActionName);

        Assert.Contains(
            "version",
            Assert.IsType<string>(
                controller.TempData["PantryConflict"]));

        Assert.False(
            controller.TempData.ContainsKey("PantrySaved"));
    }

    private sealed class StubUserStore(ApplicationDbContext db)
        : UserStore<IdentityUser>(db)
    {
        public override Task<IdentityUser?> FindByIdAsync(
            string userId,
            CancellationToken cancellationToken)
        {
            return Task.FromResult<IdentityUser?>(
                new IdentityUser
                {
                    Id = userId
                });
        }
    }

    private sealed class EmptyTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(
            HttpContext context)
        {
            return new Dictionary<string, object>();
        }

        public void SaveTempData(
            HttpContext context,
            IDictionary<string, object> values)
        {
        }
    }
}