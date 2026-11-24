using Microsoft.Data.Sqlite;

namespace ComfyUI.Scribe.Server.Data;

public sealed record NeighborPlace(long? Index, long Total, long? PreviousId, long? NextId);

public sealed partial class ScribeDatabase
{
    public async Task<NeighborPlace?> PlaceFileAsync(
        long id,
        string? type,
        string? search,
        int? width,
        int? height,
        string? loraName,
        string? modelName,
        string? tagName,
        bool hideNsfw,
        CancellationToken cancellationToken)
    {
        var filters = new System.Text.StringBuilder();
        var parameters = new List<(string Name, object Value)>();
        AppendFileFilters(filters, parameters, type, search, width, height, loraName, modelName, tagName, hideNsfw);
        var narrowed = filters.ToString();
        return await PlaceAsync(
            id,
            "SELECT Id FROM Files WHERE Id = $id",
            "SELECT COUNT(*) FROM Files f WHERE 1 = 1" + narrowed,
            "SELECT COUNT(*) FROM Files f WHERE f.Id = $id" + narrowed,
            "SELECT COUNT(*) FROM Files f WHERE f.Id > $id" + narrowed,
            "SELECT f.Id FROM Files f WHERE f.Id > $id" + narrowed + " ORDER BY f.Id ASC LIMIT 1",
            "SELECT f.Id FROM Files f WHERE f.Id < $id" + narrowed + " ORDER BY f.Id DESC LIMIT 1",
            parameters,
            cancellationToken);
    }

    public Task<NeighborPlace?> PlaceLoraAsync(long id, string? search, bool hideNsfw, CancellationToken cancellationToken)
    {
        return PlaceRecipeAsync("Loras", id, search, hideNsfw, cancellationToken);
    }

    public Task<NeighborPlace?> PlaceModelAsync(long id, string? search, bool hideNsfw, CancellationToken cancellationToken)
    {
        return PlaceRecipeAsync("Models", id, search, hideNsfw, cancellationToken);
    }

    private async Task<NeighborPlace?> PlaceAsync(
        long id,
        string existsSql,
        string countSql,
        string memberSql,
        string higherSql,
        string previousSql,
        string nextSql,
        List<(string Name, object Value)> parameters,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        if (await ScalarAsync(connection, existsSql, new List<(string Name, object Value)> { ("$id", id) }, cancellationToken) is null)
            return null;

        var total = await ScalarAsync(connection, countSql, parameters, cancellationToken) ?? 0;
        var narrowed = new List<(string Name, object Value)>(parameters) { ("$id", id) };
        if ((await ScalarAsync(connection, memberSql, narrowed, cancellationToken) ?? 0) == 0)
            return new NeighborPlace(null, total, null, null);

        var higher = await ScalarAsync(connection, higherSql, narrowed, cancellationToken) ?? 0;
        var previous = await ScalarAsync(connection, previousSql, narrowed, cancellationToken);
        var next = await ScalarAsync(connection, nextSql, narrowed, cancellationToken);
        return new NeighborPlace(higher + 1, total, previous, next);
    }

    private static async Task<long?> ScalarAsync(
        SqliteConnection connection,
        string sql,
        IReadOnlyList<(string Name, object Value)> parameters,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        Bind(command, parameters);
        var value = await command.ExecuteScalarAsync(cancellationToken);
        if (value is null or DBNull)
            return null;

        return Convert.ToInt64(value);
    }
}
