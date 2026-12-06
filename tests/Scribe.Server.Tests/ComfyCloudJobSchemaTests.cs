using Microsoft.Data.Sqlite;
using Scribe.Server;
using static Scribe.Server.DataConstants;

namespace Scribe.Server.Tests;

/// <summary>
/// Temp-SQLite checks for nullable SourceAssetId (SET NULL) and slim Jobs list payload.
/// </summary>
public class ComfyCloudJobSchemaTests : IDisposable
{
    private readonly string _dbPath;
    private readonly ScribeDBOptions _options;

    public ComfyCloudJobSchemaTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"scribe-job-schema-{Guid.NewGuid():N}.db");
        _options = new ScribeDBOptions { DatabasePath = _dbPath };
        new ScribeDBContext(_options).Initialize();
    }

    public void Dispose()
    {
        try
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(_dbPath))
            {
                File.Delete(_dbPath);
            }
        }
        catch
        {
            // best-effort cleanup
        }
    }

    [Fact]
    public async Task DeleteSourceAsset_SetsJobSourceAssetIdNull_KeepsJobRow()
    {
        var assetId = await InsertMinimalAssetAsync("cascade-src.png", "hash-cascade-1");
        var commands = new ComfyCloudJobCommands(_options);
        var jobId = await commands.InsertAsync(
            cloudJobId: "cloud-cascade-1",
            sourceAssetId: assetId,
            status: "succeeded",
            ingestMetaJson: """{"tags":["t"],"isNsfw":false}""",
            promptJson: """{"1":{"class_type":"X","inputs":{}}}""",
            cancellationToken: CancellationToken.None);

        await using (var connection = Open())
        {
            await using var delete = connection.CreateCommand();
            delete.CommandText = $"DELETE FROM {TAssets} WHERE {TAssets_Id} = $id";
            delete.Parameters.AddWithValue("$id", assetId);
            Assert.Equal(1, await delete.ExecuteNonQueryAsync());
        }

        var queries = new ComfyCloudJobQueries(_options);
        var job = await queries.GetByIdAsync(jobId, CancellationToken.None);
        Assert.Null(job.SourceAssetId);
        Assert.Equal("succeeded", job.Status);
        Assert.Equal("cloud-cascade-1", job.CloudJobId);
        Assert.Null(job.Outputs);
        Assert.True(job.HasPrompt);
    }

    [Fact]
    public async Task ListRecent_OmitsOutputsAndIngestMeta_DetailIncludesThem()
    {
        var assetId = await InsertMinimalAssetAsync("list-src.png", "hash-list-1");
        var commands = new ComfyCloudJobCommands(_options);
        var jobId = await commands.InsertAsync(
            cloudJobId: "cloud-list-1",
            sourceAssetId: assetId,
            status: "succeeded",
            ingestMetaJson: """{"tags":["alpha"],"isNsfw":true,"comment":"c"}""",
            promptJson: """{"1":{"class_type":"X","inputs":{"seed":1}}}""",
            cancellationToken: CancellationToken.None);

        await using (var connection = Open())
        {
            await using var update = connection.CreateCommand();
            update.CommandText = $"""
                UPDATE {TComfyCloudJobs} SET
                    {TComfyCloudJobs_OutputsJson} = $outputs,
                    {TComfyCloudJobs_IngestedOutputs} = $ingested
                WHERE {TComfyCloudJobs_Id} = $id
                """;
            update.Parameters.AddWithValue(
                "$outputs",
                """[{"id":"out-1","name":"a.png","type":"image","contentType":"image/png"},{"id":"out-2","name":"b.png","type":"image","contentType":"image/png"}]""");
            update.Parameters.AddWithValue(
                "$ingested",
                """[{"outputId":"out-1","assetId":42}]""");
            update.Parameters.AddWithValue("$id", jobId);
            Assert.Equal(1, await update.ExecuteNonQueryAsync());
        }

        var queries = new ComfyCloudJobQueries(_options);
        var list = await queries.ListRecentAsync(50, CancellationToken.None);
        var listed = Assert.Single(list);
        Assert.Equal(jobId, listed.Id);
        Assert.Equal(assetId, listed.SourceAssetId);
        Assert.Null(listed.Outputs);
        Assert.Null(listed.IngestMeta);
        Assert.NotNull(listed.IngestedOutputs);
        var listedIngest = Assert.Single(listed.IngestedOutputs!);
        Assert.Equal("out-1", listedIngest.OutputId);
        Assert.Equal(42, listedIngest.AssetId);
        Assert.True(listed.HasPrompt);

        var detail = await queries.GetByIdAsync(jobId, CancellationToken.None);
        Assert.NotNull(detail.Outputs);
        Assert.Equal(2, detail.Outputs!.Count);
        Assert.Equal("out-1", detail.Outputs[0].Id);
        Assert.Equal("a.png", detail.Outputs[0].Name);
        Assert.Equal(42, detail.Outputs[0].SavedAssetId);
        Assert.Equal("out-2", detail.Outputs[1].Id);
        Assert.Equal("b.png", detail.Outputs[1].Name);
        Assert.Null(detail.Outputs[1].SavedAssetId);
        Assert.NotNull(detail.IngestMeta);
        Assert.True(detail.IngestMeta!.IsNsfw);
        Assert.Equal("alpha", Assert.Single(detail.IngestMeta.Tags));
    }

    [Fact]
    public async Task MarkIngested_MapsOutputIdToAsset_AndFindLatestResolves()
    {
        var sourceId = await InsertMinimalAssetAsync("mark-src.png", "hash-mark-src");
        var savedId = await InsertMinimalAssetAsync("mark-out.png", "hash-mark-out");
        var commands = new ComfyCloudJobCommands(_options);
        var jobId = await commands.InsertAsync(
            cloudJobId: "cloud-mark-1",
            sourceAssetId: sourceId,
            status: "succeeded",
            ingestMetaJson: null,
            promptJson: null,
            cancellationToken: CancellationToken.None);

        await using (var connection = Open())
        {
            await using var update = connection.CreateCommand();
            update.CommandText = $"""
                UPDATE {TComfyCloudJobs} SET
                    {TComfyCloudJobs_OutputsJson} = $outputs
                WHERE {TComfyCloudJobs_Id} = $id
                """;
            update.Parameters.AddWithValue(
                "$outputs",
                """[{"id":"multi-a","name":"alpha.png","type":"image"},{"id":"multi-b","name":"beta.png","type":"image"}]""");
            update.Parameters.AddWithValue("$id", jobId);
            Assert.Equal(1, await update.ExecuteNonQueryAsync());
        }

        await commands.MarkIngestedAsync(jobId, "multi-b", savedId, CancellationToken.None);

        var queries = new ComfyCloudJobQueries(_options);
        var detail = await queries.GetByIdAsync(jobId, CancellationToken.None);
        Assert.Equal(2, detail.Outputs!.Count);
        Assert.Null(detail.Outputs[0].SavedAssetId);
        Assert.Equal(savedId, detail.Outputs[1].SavedAssetId);
        Assert.Equal("beta.png", detail.Outputs[1].Name);

        var found = await queries.FindLatestForAssetAsync(savedId, CancellationToken.None);
        Assert.NotNull(found);
        Assert.Equal(jobId, found!.Id);
    }

    [Fact]
    public async Task Insert_AllowsNullSourceAssetId()
    {
        var commands = new ComfyCloudJobCommands(_options);
        var jobId = await commands.InsertAsync(
            cloudJobId: "cloud-nosource-1",
            sourceAssetId: null,
            status: "queued",
            ingestMetaJson: null,
            promptJson: null,
            cancellationToken: CancellationToken.None);

        var queries = new ComfyCloudJobQueries(_options);
        var job = await queries.GetByIdAsync(jobId, CancellationToken.None);
        Assert.Null(job.SourceAssetId);
        Assert.Equal("queued", job.Status);
    }

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(SqliteHelper.BuildConnectionString(_dbPath));
        connection.Open();
        using var pragma = connection.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys=ON;";
        pragma.ExecuteNonQuery();
        return connection;
    }

    private async Task<long> InsertMinimalAssetAsync(string fileName, string hash)
    {
        await using var connection = Open();
        await using var insert = connection.CreateCommand();
        insert.CommandText = $"""
            INSERT INTO {TAssets} (
                {TAssets_FileName},
                {TAssets_FileType},
                {TAssets_MIMEType},
                {TAssets_ContentHash},
                {TAssets_IsNSFW},
                {TAssets_SizeBytes},
                {TAssets_AssetStorageKey},
                {TAssets_ThumbnailStorageKey},
                {TAssets_PixelWidth},
                {TAssets_PixelHeight},
                {TAssets_UploadDate},
                {TAssets_HasWorkflow},
                {TAssets_HasPrompt}
            ) VALUES (
                $fileName, 'image', 'image/png', $hash, 0, 10,
                'assets/' || $hash, 'thumbs/' || $hash,
                1, 1, $upload, 0, 0
            )
            RETURNING {TAssets_Id}
            """;
        insert.Parameters.AddWithValue("$fileName", fileName);
        insert.Parameters.AddWithValue("$hash", hash);
        insert.Parameters.AddWithValue("$upload", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        var id = await insert.ExecuteScalarAsync();
        return Convert.ToInt64(id);
    }
}
