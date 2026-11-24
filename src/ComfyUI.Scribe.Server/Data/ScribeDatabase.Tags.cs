using Microsoft.Data.Sqlite;

namespace ComfyUI.Scribe.Server.Data;

public sealed partial class ScribeDatabase
{
    public async Task<IReadOnlyList<TagRecord>> ListTagsAsync(string? search, CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        var sql = "SELECT Id, Name, Color FROM Tags";
        var term = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        if (term is not null)
        {
            sql += " WHERE Name COLLATE NOCASE LIKE $search ESCAPE '\\'";
            command.Parameters.AddWithValue("$search", "%" + EscapeLike(term) + "%");
        }

        sql += " ORDER BY Name COLLATE NOCASE";
        command.CommandText = sql;
        var items = new List<TagRecord>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            items.Add(new TagRecord(reader.GetInt64(0), ReadText(reader, 1), ReadText(reader, 2)));

        return items;
    }

    public async Task<IReadOnlyList<TagUsageRecord>> ListTagUsageAsync(string? search, CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        var sql = """
            SELECT tag.Id, tag.Name, tag.Color,
                   (SELECT COUNT(*) FROM FileTags WHERE TagId = tag.Id)
            FROM Tags AS tag
            """;
        var term = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        if (term is not null)
        {
            sql += " WHERE tag.Name COLLATE NOCASE LIKE $search ESCAPE '\\'";
            command.Parameters.AddWithValue("$search", "%" + EscapeLike(term) + "%");
        }

        sql += " ORDER BY tag.Name COLLATE NOCASE";
        command.CommandText = sql;
        var items = new List<TagUsageRecord>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(new TagUsageRecord(
                reader.GetInt64(0),
                ReadText(reader, 1),
                ReadText(reader, 2),
                Convert.ToInt32(reader.GetInt64(3))));
        }

        return items;
    }

    public async Task<TagMutation> InsertTagAsync(string name, CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using (var insert = connection.CreateCommand())
        {
            insert.CommandText = """
                INSERT INTO Tags (Name, Color)
                VALUES ($name, $color)
                ON CONFLICT(Name) DO NOTHING
                """;
            insert.Parameters.AddWithValue("$name", name);
            insert.Parameters.AddWithValue("$color", TagRules.RandomColor());
            var written = await insert.ExecuteNonQueryAsync(cancellationToken);
            if (written == 0)
                return new TagMutation(null, true);
        }

        var created = await ReadTagByNameAsync(connection, name, cancellationToken);
        return created is null ? new TagMutation(null, true) : new TagMutation(created, false);
    }

    public async Task<TagMutation> RenameTagAsync(long id, string name, CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        try
        {
            await using var update = connection.CreateCommand();
            update.CommandText = "UPDATE Tags SET Name = $name WHERE Id = $id";
            update.Parameters.AddWithValue("$name", name);
            update.Parameters.AddWithValue("$id", id);
            var written = await update.ExecuteNonQueryAsync(cancellationToken);
            if (written == 0)
                return new TagMutation(null, false);
        }
        catch (SqliteException exception) when (exception.SqliteErrorCode == 19)
        {
            return new TagMutation(null, true);
        }

        var renamed = await ReadTagByIdAsync(connection, id, cancellationToken);
        return new TagMutation(renamed, false);
    }

    public async Task<bool> DeleteTagAsync(long id, CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Tags WHERE Id = $id";
        command.Parameters.AddWithValue("$id", id);
        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    private static async Task<TagRecord?> ReadTagByNameAsync(
        SqliteConnection connection,
        string name,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, Name, Color FROM Tags WHERE Name = $name COLLATE NOCASE";
        command.Parameters.AddWithValue("$name", name);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
            return null;

        return new TagRecord(reader.GetInt64(0), ReadText(reader, 1), ReadText(reader, 2));
    }

    private static async Task<TagRecord?> ReadTagByIdAsync(
        SqliteConnection connection,
        long id,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, Name, Color FROM Tags WHERE Id = $id";
        command.Parameters.AddWithValue("$id", id);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
            return null;

        return new TagRecord(reader.GetInt64(0), ReadText(reader, 1), ReadText(reader, 2));
    }

    public Task<IReadOnlyDictionary<long, IReadOnlyList<TagRecord>>> ListFileTagsAsync(
        IReadOnlyCollection<long> ids,
        CancellationToken cancellationToken)
    {
        return ListOwnerTagsAsync("FileTags", "FileId", ids, cancellationToken);
    }

    public Task ReplaceFileTagsAsync(long id, IReadOnlyList<TagAssignment> tags, CancellationToken cancellationToken)
    {
        return ReplaceTagsAsync("FileTags", "FileId", id, tags, cancellationToken);
    }

    private static void CreateTagTables(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS Tags (
                Id INTEGER PRIMARY KEY,
                Name TEXT NOT NULL COLLATE NOCASE UNIQUE,
                Color TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS FileTags (
                FileId INTEGER NOT NULL REFERENCES Files(Id) ON DELETE CASCADE,
                TagId INTEGER NOT NULL REFERENCES Tags(Id) ON DELETE CASCADE,
                SortOrder INTEGER NOT NULL,
                PRIMARY KEY (FileId, TagId)
            );
            """;
        command.ExecuteNonQuery();
    }

    private static void DropRecipeTagTables(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            DROP TABLE IF EXISTS LoraTags;
            DROP TABLE IF EXISTS ModelTags;
            """;
        command.ExecuteNonQuery();
    }

    private async Task<IReadOnlyDictionary<long, IReadOnlyList<TagRecord>>> ListOwnerTagsAsync(
        string table,
        string ownerColumn,
        IReadOnlyCollection<long> ids,
        CancellationToken cancellationToken)
    {
        var map = new Dictionary<long, List<TagRecord>>();
        if (ids.Count == 0)
            return map.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<TagRecord>)pair.Value);

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        var names = new string[ids.Count];
        var index = 0;
        foreach (var id in ids)
        {
            var name = "$owner" + index;
            names[index] = name;
            command.Parameters.AddWithValue(name, id);
            index++;
        }

        command.CommandText = $"""
            SELECT link.{ownerColumn}, tag.Id, tag.Name, tag.Color
            FROM {table} AS link
            JOIN Tags AS tag ON tag.Id = link.TagId
            WHERE link.{ownerColumn} IN ({string.Join(", ", names)})
            ORDER BY link.SortOrder, tag.Name COLLATE NOCASE
            """;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var ownerId = reader.GetInt64(0);
            if (!map.TryGetValue(ownerId, out var list))
            {
                list = [];
                map[ownerId] = list;
            }

            list.Add(new TagRecord(reader.GetInt64(1), ReadText(reader, 2), ReadText(reader, 3)));
        }

        return map.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<TagRecord>)pair.Value);
    }

    private async Task ReplaceTagsAsync(
        string table,
        string ownerColumn,
        long ownerId,
        IReadOnlyList<TagAssignment> tags,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        await using (var clear = connection.CreateCommand())
        {
            clear.Transaction = transaction;
            clear.CommandText = $"DELETE FROM {table} WHERE {ownerColumn} = $owner";
            clear.Parameters.AddWithValue("$owner", ownerId);
            await clear.ExecuteNonQueryAsync(cancellationToken);
        }

        for (var index = 0; index < tags.Count; index++)
        {
            var tagId = await EnsureTagAsync(connection, transaction, tags[index], cancellationToken);
            await using var link = connection.CreateCommand();
            link.Transaction = transaction;
            link.CommandText = $"""
                INSERT INTO {table} ({ownerColumn}, TagId, SortOrder)
                VALUES ($owner, $tag, $sort)
                """;
            link.Parameters.AddWithValue("$owner", ownerId);
            link.Parameters.AddWithValue("$tag", tagId);
            link.Parameters.AddWithValue("$sort", index);
            await link.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task<long> EnsureTagAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        TagAssignment tag,
        CancellationToken cancellationToken)
    {
        var color = tag.Color is not null && TagRules.IsColor(tag.Color)
            ? tag.Color.ToLowerInvariant()
            : TagRules.RandomColor();
        await using (var insert = connection.CreateCommand())
        {
            insert.Transaction = transaction;
            insert.CommandText = """
                INSERT INTO Tags (Name, Color)
                VALUES ($name, $color)
                ON CONFLICT(Name) DO NOTHING
                """;
            insert.Parameters.AddWithValue("$name", tag.Name);
            insert.Parameters.AddWithValue("$color", color);
            await insert.ExecuteNonQueryAsync(cancellationToken);
        }

        await using var lookup = connection.CreateCommand();
        lookup.Transaction = transaction;
        lookup.CommandText = "SELECT Id FROM Tags WHERE Name = $name COLLATE NOCASE";
        lookup.Parameters.AddWithValue("$name", tag.Name);
        var id = await lookup.ExecuteScalarAsync(cancellationToken);
        return (long)id!;
    }
}
