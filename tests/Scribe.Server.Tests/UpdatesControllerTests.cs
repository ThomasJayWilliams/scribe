using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System.Net;
using System.Net.Http;
using System.Text;

namespace Scribe.Server.Tests;

[Collection(AppUpdateTestCollection.Name)]
public sealed class UpdatesControllerTests : IDisposable
{
    public UpdatesControllerTests()
    {
        AppUpdatePlatform.IsSupportedOverride = () => false;
    }

    public void Dispose()
    {
        AppUpdatePlatform.IsSupportedOverride = null;
    }

    [Fact]
    public async Task Status_ForbiddenWhenNotLoopback()
    {
        var controller = CreateController();
        controller.ControllerContext = NonLoopbackContext();
        var result = await controller.Status(CancellationToken.None);
        Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status403Forbidden, ((ObjectResult)result).StatusCode);
    }

    [Fact]
    public async Task Status_ReturnsDisabledOnLoopbackInDebugDefault()
    {
        var controller = CreateController();
        controller.ControllerContext = LoopbackContext();
        var result = await controller.Status(CancellationToken.None);
        var ok = Assert.IsType<OkObjectResult>(result);
        var body = Assert.IsType<UpdateStatusResponse>(ok.Value);
        Assert.Equal("disabled", body.State);
    }

    [Fact]
    public async Task Apply_ForbiddenWhenNotLoopback()
    {
        var controller = CreateController();
        controller.ControllerContext = NonLoopbackContext();
        var result = await controller.Apply(CancellationToken.None);
        Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status403Forbidden, ((ObjectResult)result).StatusCode);
    }

    [Fact]
    public async Task Apply_BadRequestWhenDisabled()
    {
        var controller = CreateController();
        controller.ControllerContext = LoopbackContext();
        var result = await controller.Apply(CancellationToken.None);
        Assert.IsType<BadRequestObjectResult>(result);
    }

    private static UpdatesController CreateController()
    {
        var http = new HttpClient(new StubHandler()) { BaseAddress = new Uri("https://api.github.com/") };
        var service = new AppUpdateService(
            http,
            Options.Create(new UpdateOptions()),
            new NoopLifetime(),
            new NoopEnv(),
            NullLogger<AppUpdateService>.Instance);
        return new UpdatesController(service);
    }

    private static ControllerContext LoopbackContext()
    {
        var http = new DefaultHttpContext();
        http.Connection.RemoteIpAddress = IPAddress.Loopback;
        return new ControllerContext { HttpContext = http };
    }

    private static ControllerContext NonLoopbackContext()
    {
        var http = new DefaultHttpContext();
        http.Connection.RemoteIpAddress = IPAddress.Parse("8.8.8.8");
        return new ControllerContext { HttpContext = http };
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{}", Encoding.UTF8, "application/json")
            });
    }

    private sealed class NoopLifetime : IHostApplicationLifetime
    {
        public CancellationToken ApplicationStarted => CancellationToken.None;
        public CancellationToken ApplicationStopped => CancellationToken.None;
        public CancellationToken ApplicationStopping => CancellationToken.None;
        public void StopApplication() { }
    }

    private sealed class NoopEnv : Microsoft.AspNetCore.Hosting.IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "tests";
        public Microsoft.Extensions.FileProviders.IFileProvider WebRootFileProvider { get; set; } = null!;
        public string WebRootPath { get; set; } = "";
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}
