using System.Text.Json;
using Scribe.Server;

namespace Scribe.Server.Tests;

public class ComfyCloudJobLogicTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    [Theory]
    [InlineData("image", null, true)]
    [InlineData("video", null, true)]
    [InlineData("latent", "image/png", true)]
    [InlineData("latent", "video/mp4", true)]
    [InlineData("latent", "application/json", false)]
    [InlineData(null, null, false)]
    public void IsIngestibleOutput_FiltersByTypeOrMime(string? type, string? mime, bool expected)
    {
        Assert.Equal(expected, ComfyCloudJobLogic.IsIngestibleOutput(type, mime));
    }

    [Fact]
    public void NeedsEmptyOutputsRecovery_AllowsBriefSucceededWithoutOutputs()
    {
        var now = 1_000_000L;
        Assert.True(ComfyCloudJobLogic.NeedsEmptyOutputsRecovery(
            "succeeded",
            outputs: null,
            updatedAtMs: now - 1_000,
            nowMs: now));

        Assert.False(ComfyCloudJobLogic.NeedsEmptyOutputsRecovery(
            "succeeded",
            outputs: null,
            updatedAtMs: now - ComfyCloudJobLogic.EmptyOutputsRecoveryWindowMs - 1,
            nowMs: now));
    }

    [Fact]
    public void NeedsEmptyOutputsRecovery_StopsWhenOutputsPresent()
    {
        var outputs = new List<ComfyCloudOutputViewModel>
        {
            new() { Id = "out-1", Type = "image", ContentType = "image/png" }
        };

        Assert.False(ComfyCloudJobLogic.NeedsEmptyOutputsRecovery(
            "succeeded",
            outputs,
            updatedAtMs: 1,
            nowMs: 2));
    }

    [Fact]
    public void MergeIngestedOutputs_UpsertsByOutputId_PreservesOrder()
    {
        var merged = ComfyCloudJobLogic.MergeIngestedOutputs(
            [
                new ComfyCloudIngestedOutput { OutputId = "a", AssetId = 10 },
                new ComfyCloudIngestedOutput { OutputId = "b", AssetId = 20 }
            ],
            [
                new ComfyCloudIngestedOutput { OutputId = "b", AssetId = 22 },
                new ComfyCloudIngestedOutput { OutputId = "c", AssetId = 30 },
                new ComfyCloudIngestedOutput { OutputId = "", AssetId = 99 },
                new ComfyCloudIngestedOutput { OutputId = "d", AssetId = 0 }
            ]);

        Assert.Equal(3, merged.Length);
        Assert.Equal("a", merged[0].OutputId);
        Assert.Equal(10, merged[0].AssetId);
        Assert.Equal("b", merged[1].OutputId);
        Assert.Equal(22, merged[1].AssetId);
        Assert.Equal("c", merged[2].OutputId);
        Assert.Equal(30, merged[2].AssetId);
    }

    [Fact]
    public void AttachSavedAssetIds_JoinsIngestMapOntoOutputs()
    {
        var outputs = new List<ComfyCloudOutputViewModel>
        {
            new() { Id = "out-1", Name = "a.png", Type = "image" },
            new() { Id = "out-2", Name = "b.png", Type = "image" }
        };
        var ingested = new List<ComfyCloudIngestedOutput>
        {
            new() { OutputId = "out-2", AssetId = 55 }
        };

        var attached = ComfyCloudJobLogic.AttachSavedAssetIds(outputs, ingested)!;
        Assert.Null(attached[0].SavedAssetId);
        Assert.Equal(55, attached[1].SavedAssetId);
        Assert.Equal("b.png", attached[1].Name);
    }

    [Fact]
    public void TryFindStoredOutput_RequiresMembershipWhenOutputsKnown()
    {
        var json = JsonSerializer.Serialize(
            new[]
            {
                new ComfyCloudOutputViewModel { Id = "a", Type = "image" },
                new ComfyCloudOutputViewModel { Id = "b", Type = "video" }
            },
            JsonOptions);

        Assert.True(ComfyCloudJobLogic.TryFindStoredOutput(json, "b", JsonOptions, out var match));
        Assert.Equal("b", match!.Id);

        Assert.False(ComfyCloudJobLogic.TryFindStoredOutput(json, "missing", JsonOptions, out _));
        Assert.False(ComfyCloudJobLogic.TryFindStoredOutput(null, "a", JsonOptions, out _));
    }

    [Theory]
    [InlineData("succeeded", true)]
    [InlineData("failed", true)]
    [InlineData("canceled", true)]
    [InlineData("running", false)]
    [InlineData("queued", false)]
    public void IsTerminal_MatchesKnownStatuses(string status, bool expected)
    {
        Assert.Equal(expected, ComfyCloudJobLogic.IsTerminal(status));
    }
}
