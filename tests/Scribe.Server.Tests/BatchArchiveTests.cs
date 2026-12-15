using Scribe.Server.Storage;

namespace Scribe.Server.Tests;

public sealed class BatchArchiveTests
{
    [Fact]
    public void TryNormalize_RejectsEmpty_Invalid_AndOverCap()
    {
        Assert.False(BatchArchive.TryNormalize(null, out _, out var errNull));
        Assert.Contains("at least one", errNull, StringComparison.OrdinalIgnoreCase);

        Assert.False(BatchArchive.TryNormalize([], out _, out var errEmpty));
        Assert.Contains("at least one", errEmpty, StringComparison.OrdinalIgnoreCase);

        Assert.False(BatchArchive.TryNormalize([0, 2], out _, out var errBad));
        Assert.Contains("saved asset", errBad, StringComparison.OrdinalIgnoreCase);

        var tooMany = Enumerable.Range(1, BatchArchive.MaxIds + 1).Select(i => (long)i).ToArray();
        Assert.False(BatchArchive.TryNormalize(tooMany, out _, out var errCap));
        Assert.Contains("50", errCap);

        Assert.True(BatchArchive.TryNormalize([3, 1, 3, 2], out var ordered, out var okErr));
        Assert.Null(okErr);
        Assert.Equal(new long[] { 3, 1, 2 }, ordered);
    }

    [Fact]
    public async Task Open_Add_Finish_WritesZipWithDedupedNames()
    {
        await using var stream = new MemoryStream();
        await using (var archive = BatchArchive.Open(stream))
        {
            var bytes = new byte[] { 1, 2, 3, 4 };
            await archive.AddAsync("shot.png", bytes, CancellationToken.None);
            await archive.AddAsync("shot.png", bytes, CancellationToken.None);
            await archive.FinishAsync(CancellationToken.None);
        }

        Assert.True(stream.Length > 0);
        var text = System.Text.Encoding.UTF8.GetString(stream.ToArray());
        Assert.Contains("shot.png", text, StringComparison.Ordinal);
        Assert.Contains("shot (2).png", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Checksum_EmptyIsZero_OtherwiseStable()
    {
        Assert.Equal(0, BatchArchive.Checksum([]));
        var payload = new byte[] { 1, 2, 3, 4, 5 };
        var crc = BatchArchive.Checksum(payload);
        Assert.NotEqual(0, crc);
        Assert.Equal(crc, BatchArchive.Checksum(payload));
    }
}
