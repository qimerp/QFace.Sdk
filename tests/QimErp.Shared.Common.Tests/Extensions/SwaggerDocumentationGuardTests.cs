using System.IO;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using QimErp.Shared.Common.Extensions;
using Xunit;

namespace QimErp.Shared.Common.Tests.Extensions;

public class SwaggerDocumentationGuardTests
{
    [Theory]
    [InlineData("Development", null, true)]
    [InlineData("Development", "false", true)]
    [InlineData("Staging", null, false)]
    [InlineData("Staging", "false", false)]
    [InlineData("Staging", "true", true)]
    [InlineData("Production", null, false)]
    [InlineData("Production", "false", false)]
    [InlineData("Production", "true", true)]
    public void ShouldEnableSwaggerDocumentation_RespectsEnvironmentAndConfig(
        string environmentName,
        string? swaggerEnabledValue,
        bool expected)
    {
        var env = new StubHostEnvironment { EnvironmentName = environmentName };
        var configValues = new Dictionary<string, string?>();
        if (swaggerEnabledValue is not null)
        {
            configValues["Swagger:Enabled"] = swaggerEnabledValue;
        }

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(configValues)
            .Build();

        SharedServiceCollectionExtensions.ShouldEnableSwaggerDocumentation(env, config)
            .Should().Be(expected);
    }

    [Fact]
    public async Task UseSwaggerDocumentation_InProductionByDefault_DoesNotMapSwaggerEndpoints()
    {
        var (jsonStatus, uiStatus) = await InvokeSwaggerEndpointsAsync(Environments.Production, swaggerEnabled: null);

        jsonStatus.Should().Be(StatusCodes.Status404NotFound);
        uiStatus.Should().Be(StatusCodes.Status404NotFound);
    }

    [Fact]
    public async Task UseSwaggerDocumentation_InStagingByDefault_DoesNotMapSwaggerEndpoints()
    {
        var (jsonStatus, uiStatus) = await InvokeSwaggerEndpointsAsync(Environments.Staging, swaggerEnabled: null);

        jsonStatus.Should().Be(StatusCodes.Status404NotFound);
        uiStatus.Should().Be(StatusCodes.Status404NotFound);
    }

    [Fact]
    public async Task UseSwaggerDocumentation_InProductionWithConfigEnabled_MapsSwaggerEndpoints()
    {
        var (jsonStatus, uiStatus) = await InvokeSwaggerEndpointsAsync(Environments.Production, swaggerEnabled: "true");

        jsonStatus.Should().Be(StatusCodes.Status200OK);
        uiStatus.Should().Be(StatusCodes.Status200OK);
    }

    [Fact]
    public async Task UseSwaggerDocumentation_InDevelopment_MapsSwaggerEndpoints()
    {
        var (jsonStatus, uiStatus) = await InvokeSwaggerEndpointsAsync(Environments.Development, swaggerEnabled: null);

        jsonStatus.Should().Be(StatusCodes.Status200OK);
        uiStatus.Should().Be(StatusCodes.Status200OK);
    }

    private static async Task<(int JsonStatus, int UiStatus)> InvokeSwaggerEndpointsAsync(
        string environmentName,
        string? swaggerEnabled)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = environmentName,
        });

        if (swaggerEnabled is not null)
        {
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Swagger:Enabled"] = swaggerEnabled,
            });
        }

        builder.Services.AddSwaggerDocumentation(typeof(SwaggerDocumentationGuardTests).Assembly, "Test API");

        await using var app = builder.Build();
        app.UseSwaggerDocumentation("Test API");

        var pipeline = ((IApplicationBuilder)app).Build();

        var jsonContext = CreateContext(app.Services, "/swagger/v1/swagger.json");
        await pipeline(jsonContext);

        var uiContext = CreateContext(app.Services, "/swagger/index.html");
        await pipeline(uiContext);

        return (jsonContext.Response.StatusCode, uiContext.Response.StatusCode);
    }

    private static DefaultHttpContext CreateContext(IServiceProvider services, string path) =>
        new()
        {
            RequestServices = services,
            Request =
            {
                Method = HttpMethods.Get,
                Scheme = "https",
                Host = new HostString("api.example.com"),
                Path = path,
            },
            Response =
            {
                Body = new MemoryStream(),
            },
        };

    private sealed class StubHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = "TestApp";
        public string ContentRootPath { get; set; } = string.Empty;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}
