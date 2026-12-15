using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Scribe.Server.Tests;

public sealed class UtilityCoverageTests
{
    [Fact]
    public async Task FormFileBytes_ReadsExactLength()
    {
        var payload = new byte[] { 1, 2, 3, 4, 5 };
        var form = new FormFile(new MemoryStream(payload), 0, payload.Length, "f", "a.bin");
        var bytes = await FormFileBytes.ReadAllAsync(form, CancellationToken.None);
        Assert.Equal(payload, bytes);
    }

    [Fact]
    public async Task FormFileBytes_Empty_ReturnsEmpty()
    {
        var form = new FormFile(new MemoryStream(), 0, 0, "f", "a.bin");
        Assert.Empty(await FormFileBytes.ReadAllAsync(form, CancellationToken.None));
    }

    [Fact]
    public void StorageKeyNaming_BuildKey_ContainsMarker()
    {
        var key = StorageKeyNaming.BuildKey("assets", 42, "t");
        Assert.StartsWith("assets/42/", key);
        Assert.Contains("_t_", key);
    }

    [Fact]
    public void ExceptionExtensions_MapsServerAndUnknown()
    {
        var server = new ServerException(ErrorCode.SeaweedFilerUnavailable, "down", 503);
        Assert.Equal(ErrorCode.SeaweedFilerUnavailable, server.ToJsonError().Code);
        Assert.Equal(ErrorCode.Unknown, new InvalidOperationException("x").ToJsonError().Code);
    }

    [Fact]
    public void GlobalExceptionFilter_HandlesServerException()
    {
        var filter = new GlobalExceptionFilter();
        var http = new DefaultHttpContext();
        var context = new ExceptionContext(
            new ActionContext(http, new Microsoft.AspNetCore.Routing.RouteData(), new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor()),
            [])
        {
            Exception = new ServerException(ErrorCode.AssetNotFound, "missing", 404)
        };

        filter.OnException(context);
        Assert.True(context.ExceptionHandled);
        Assert.Equal(404, http.Response.StatusCode);
        Assert.IsType<ObjectResult>(context.Result);
    }

    [Fact]
    public void GlobalExceptionFilter_IgnoresOtherExceptions()
    {
        var filter = new GlobalExceptionFilter();
        var http = new DefaultHttpContext();
        var context = new ExceptionContext(
            new ActionContext(http, new Microsoft.AspNetCore.Routing.RouteData(), new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor()),
            [])
        {
            Exception = new InvalidOperationException("nope")
        };

        filter.OnException(context);
        Assert.False(context.ExceptionHandled);
    }

    [Fact]
    public void GeneralConstants_SupportedSet_ContainsPng()
    {
        Assert.Contains("png", GeneralConstants.SupportedMediaTypeSet);
        Assert.True(GeneralConstants.MaxUploadBytes > 0);
        Assert.True(GeneralConstants.MaxBatchUploadFiles > 0);
    }

    [Fact]
    public void ScribeProcessRegistry_WriteReadClear()
    {
        var root = Path.Combine(Path.GetTempPath(), $"scribe-reg-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            ScribeProcessRegistry.Write(root);
            Assert.True(ScribeProcessRegistry.TryReadPid(root, out var pid));
            Assert.Equal(Environment.ProcessId, pid);
            Assert.True(ScribeProcessRegistry.IsRegisteredProcessAlive(root));
            ScribeProcessRegistry.Clear(root);
            Assert.False(ScribeProcessRegistry.TryReadPid(root, out _));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ScribeProcessRegistry_BadJson_ReturnsFalse()
    {
        var root = Path.Combine(Path.GetTempPath(), $"scribe-reg-bad-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            File.WriteAllText(ScribeProcessRegistry.ResolvePath(root), "{not-json");
            Assert.False(ScribeProcessRegistry.TryReadPid(root, out _));
            Assert.False(ScribeProcessRegistry.IsRegisteredProcessAlive(root));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
