using System.Globalization;
using System.Text;
using ComfyUI.Scribe.Server.Media;
using Microsoft.Data.Sqlite;

namespace ComfyUI.Scribe.Server.Data;

public sealed partial class ScribeDatabase
{
    private const string LoraSelect = """
        SELECT Id, DisplayName, Filename, Prompt, BaseModel, Nsfw, ThumbnailContentType, Thumbnail, DownloadUrl, Comment, CivitAIModelId, CivitAIVersionId, CivitAIVersionName, VersionGroupId
        FROM Loras
        """;

    private const string ModelSelect = """
        SELECT Id, DisplayName, Filename, BaseModel, ThumbnailContentType, Thumbnail, DownloadUrl, Comment, Nsfw, CivitAIModelId, CivitAIVersionId, CivitAIVersionName, VersionGroupId
        FROM Models
        """;

    private readonly record struct RecipeGroup(long Key, long SelectedId, bool EntityNsfw);

    private sealed record RecipeGroupPage(IReadOnlyList<RecipeGroup> Groups, int Page, long Total);

    public async Task<bool> CivitaiModelTakenAsync(string table, long modelId, CancellationToken cancellationToken)
    {
        RequireRecipeTable(table);
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1 FROM " + table + " WHERE CivitAIModelId = $id LIMIT 1";
        command.Parameters.AddWithValue("$id", modelId);
        return await command.ExecuteScalarAsync(cancellationToken) is not null;
    }

    public async Task<bool> CivitaiVersionTakenAsync(string table, long versionId, CancellationToken cancellationToken)
    {
        RequireRecipeTable(table);
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1 FROM " + table + " WHERE CivitAIVersionId = $id LIMIT 1";
        command.Parameters.AddWithValue("$id", versionId);
        return await command.ExecuteScalarAsync(cancellationToken) is not null;
    }

    public async Task<RecipeBatchResult> InsertLoraBatchAsync(
        long civitaiModelId,
        IReadOnlyList<RecipeVersionWrite> versions,
        CancellationToken cancellationToken)
    {
        return await InsertBatchAsync("Loras", civitaiModelId, versions, cancellationToken);
    }

    public async Task<RecipeBatchResult> InsertModelBatchAsync(
        long civitaiModelId,
        IReadOnlyList<RecipeVersionWrite> versions,
        CancellationToken cancellationToken)
    {
        return await InsertBatchAsync("Models", civitaiModelId, versions, cancellationToken);
    }

    public async Task<LoraWriteResult> InsertLoraVersionAsync(
        long sourceId,
        string displayName,
        string filename,
        string prompt,
        string comment,
        string baseModel,
        string downloadUrl,
        string versionName,
        bool nsfw,
        long? civitaiVersionId,
        CancellationToken cancellationToken)
    {
        return await InsertVersionAsync(
            "Loras",
            sourceId,
            displayName,
            filename,
            prompt,
            comment,
            baseModel,
            downloadUrl,
            versionName,
            nsfw,
            civitaiVersionId,
            [],
            cancellationToken);
    }

    public async Task<LoraWriteResult> InsertModelVersionAsync(
        long sourceId,
        string displayName,
        string filename,
        string baseModel,
        string downloadUrl,
        string comment,
        string versionName,
        bool nsfw,
        long? civitaiVersionId,
        CancellationToken cancellationToken)
    {
        return await InsertVersionAsync(
            "Models",
            sourceId,
            displayName,
            filename,
            "",
            comment,
            baseModel,
            downloadUrl,
            versionName,
            nsfw,
            civitaiVersionId,
            null,
            cancellationToken);
    }

    private async Task<RecipeGroupPage> PageGroupsAsync(
        SqliteConnection connection,
        string table,
        string? search,
        bool hideNsfw,
        int page,
        CancellationToken cancellationToken)
    {
        var parameters = new List<(string Name, object Value)>();
        var source = GroupSource(table, search, hideNsfw, parameters);
        await using var count = connection.CreateCommand();
        count.CommandText = "SELECT COUNT(*) FROM (" + source + ") AS listed";
        Bind(count, parameters);
        var total = (long)(await count.ExecuteScalarAsync(cancellationToken))!;
        var (resolved, offset) = ResolvePage(page, total);

        var pageParameters = new List<(string Name, object Value)>(parameters)
        {
            ("$limit", PageSize),
            ("$offset", offset)
        };
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT listed.GKey, listed.EntityNsfw FROM (" + source + ") AS listed ORDER BY listed.Newest DESC LIMIT $limit OFFSET $offset";
        Bind(command, pageParameters);
        var keys = new List<(long Key, bool EntityNsfw)>();
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
                keys.Add((reader.GetInt64(0), !reader.IsDBNull(1) && reader.GetInt64(1) != 0));
        }

        var groups = new List<RecipeGroup>(keys.Count);
        foreach (var key in keys)
        {
            var selected = await SelectedIdAsync(connection, table, key.Key, search, cancellationToken);
            groups.Add(new RecipeGroup(key.Key, selected, key.EntityNsfw));
        }

        return new RecipeGroupPage(groups, resolved, total);
    }

    private async Task<NeighborPlace?> PlaceRecipeAsync(
        string table,
        long id,
        string? search,
        bool hideNsfw,
        CancellationToken cancellationToken)
    {
        RequireRecipeTable(table);
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        var located = await LocateGroupAsync(connection, table, id, cancellationToken);
        if (located is null)
            return null;

        var parameters = new List<(string Name, object Value)>();
        var source = GroupSource(table, search, hideNsfw, parameters);
        var total = await ScalarAsync(connection, "SELECT COUNT(*) FROM (" + source + ") AS listed", parameters, cancellationToken) ?? 0;
        var memberParameters = new List<(string Name, object Value)>(parameters) { ("$key", located.Value.Key) };
        var member = await ScalarAsync(connection, "SELECT 1 FROM (" + source + ") AS listed WHERE listed.GKey = $key", memberParameters, cancellationToken);
        if (member is null)
            return new NeighborPlace(null, total, null, null);

        var newerParameters = new List<(string Name, object Value)>(parameters) { ("$newest", located.Value.Newest) };
        var higher = await ScalarAsync(connection, "SELECT COUNT(*) FROM (" + source + ") AS listed WHERE listed.Newest > $newest", newerParameters, cancellationToken) ?? 0;
        var previousKey = await ScalarAsync(
            connection,
            "SELECT listed.GKey FROM (" + source + ") AS listed WHERE listed.Newest > $newest ORDER BY listed.Newest ASC LIMIT 1",
            newerParameters,
            cancellationToken);
        var nextKey = await ScalarAsync(
            connection,
            "SELECT listed.GKey FROM (" + source + ") AS listed WHERE listed.Newest < $newest ORDER BY listed.Newest DESC LIMIT 1",
            newerParameters,
            cancellationToken);
        long? previous = previousKey is null ? null : await SelectedIdAsync(connection, table, previousKey.Value, search, cancellationToken);
        long? next = nextKey is null ? null : await SelectedIdAsync(connection, table, nextKey.Value, search, cancellationToken);
        return new NeighborPlace(higher + 1, total, previous, next);
    }

    private async Task<IReadOnlyList<long>> DeleteRecipeGroupAsync(string table, long id, CancellationToken cancellationToken)
    {
        RequireRecipeTable(table);
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        var ids = new List<long>();
        await using (var list = connection.CreateCommand())
        {
            list.CommandText = """
                SELECT Id
                FROM 
                """ + table + """
                 AS member
                WHERE COALESCE(member.VersionGroupId, member.Id) = (
                    SELECT COALESCE(VersionGroupId, Id) FROM 
                """ + table + """
                 WHERE Id = $id
                )
                """;
            list.Parameters.AddWithValue("$id", id);
            await using var reader = await list.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
                ids.Add(reader.GetInt64(0));
        }

        if (ids.Count == 0)
            return ids;

        await using var delete = connection.CreateCommand();
        delete.CommandText = "DELETE FROM " + table + " WHERE COALESCE(VersionGroupId, Id) = (SELECT COALESCE(VersionGroupId, Id) FROM " + table + " WHERE Id = $id)";
        delete.Parameters.AddWithValue("$id", id);
        await delete.ExecuteNonQueryAsync(cancellationToken);
        return ids;
    }

    private async Task<LoraRecord?> ReadLoraOnAsync(SqliteConnection connection, long id, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = LoraSelect + " WHERE Id = $id";
        command.Parameters.AddWithValue("$id", id);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
            return null;

        return ReadLoraRecord(reader);
    }

    private async Task<LoraRecord> WithLoraVersionsAsync(
        SqliteConnection connection,
        LoraRecord record,
        bool? entityNsfw,
        string? search,
        CancellationToken cancellationToken)
    {
        var chips = await ReadChipsAsync(connection, "Loras", record.GroupId, search, cancellationToken);
        var entity = entityNsfw ?? chips.Any(chip => chip.Nsfw);
        return record with { Versions = chips, EntityNsfw = entity };
    }

    private async Task<ModelRecord?> ReadModelOnAsync(SqliteConnection connection, long id, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = ModelSelect + " WHERE Id = $id";
        command.Parameters.AddWithValue("$id", id);
        ModelRecord? record;
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            if (!await reader.ReadAsync(cancellationToken))
                return null;

            record = ReadModelRecord(reader, []);
        }

        var resolutions = await ReadResolutionsAsync(connection, null, [id], cancellationToken);
        var withResolutions = record with
        {
            Resolutions = resolutions.TryGetValue(id, out var pairs) ? pairs : []
        };
        return withResolutions;
    }

    private async Task<ModelRecord> WithModelVersionsAsync(
        SqliteConnection connection,
        ModelRecord record,
        bool? entityNsfw,
        string? search,
        CancellationToken cancellationToken)
    {
        var chips = await ReadChipsAsync(connection, "Models", record.GroupId, search, cancellationToken);
        var entity = entityNsfw ?? chips.Any(chip => chip.Nsfw);
        return record with { Versions = chips, EntityNsfw = entity };
    }

    private static async Task<IReadOnlyList<VersionChip>> ReadChipsAsync(
        SqliteConnection connection,
        string table,
        long groupId,
        string? search,
        CancellationToken cancellationToken)
    {
        var parameters = new List<(string Name, object Value)> { ("$group", groupId) };
        var matched = "0";
        if (!string.IsNullOrWhiteSpace(search))
        {
            AddSearchParameters(table, search, parameters);
            matched = "CASE WHEN (" + RowMatch(table) + ") THEN 1 ELSE 0 END";
        }

        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT v.Id, IFNULL(v.CivitAIVersionName, ''), v.Nsfw, "
            + matched
            + " FROM "
            + table
            + " AS v WHERE COALESCE(v.VersionGroupId, v.Id) = $group ORDER BY v.Id";
        Bind(command, parameters);
        var chips = new List<VersionChip>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            chips.Add(new VersionChip(
                reader.GetInt64(0),
                ReadText(reader, 1),
                !reader.IsDBNull(2) && reader.GetInt64(2) != 0,
                !reader.IsDBNull(3) && reader.GetInt64(3) != 0));
        }

        return chips;
    }

    private async Task<long> SelectedIdAsync(
        SqliteConnection connection,
        string table,
        long groupId,
        string? search,
        CancellationToken cancellationToken)
    {
        var parameters = new List<(string Name, object Value)> { ("$key", groupId) };
        var match = "";
        var order = "v.Id ASC";
        if (!string.IsNullOrWhiteSpace(search))
        {
            AddSearchParameters(table, search, parameters);
            match = " AND (" + RowMatch(table) + ")";
            order = "(" + MatchScore(table) + ") DESC, v.Id ASC";
        }

        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT v.Id FROM " + table + " AS v WHERE COALESCE(v.VersionGroupId, v.Id) = $key" + match + " ORDER BY " + order + " LIMIT 1";
        Bind(command, parameters);
        var value = await command.ExecuteScalarAsync(cancellationToken);
        return value is null or DBNull ? groupId : Convert.ToInt64(value);
    }

    private static async Task<(long Key, long Newest)?> LocateGroupAsync(
        SqliteConnection connection,
        string table,
        long id,
        CancellationToken cancellationToken)
    {
        await using var keyCommand = connection.CreateCommand();
        keyCommand.CommandText = "SELECT COALESCE(VersionGroupId, Id) FROM " + table + " WHERE Id = $id";
        keyCommand.Parameters.AddWithValue("$id", id);
        var keyValue = await keyCommand.ExecuteScalarAsync(cancellationToken);
        if (keyValue is null or DBNull)
            return null;

        var key = Convert.ToInt64(keyValue);
        await using var newestCommand = connection.CreateCommand();
        newestCommand.CommandText = "SELECT MAX(Id) FROM " + table + " WHERE COALESCE(VersionGroupId, Id) = $key";
        newestCommand.Parameters.AddWithValue("$key", key);
        var newestValue = await newestCommand.ExecuteScalarAsync(cancellationToken);
        var newest = newestValue is null or DBNull ? key : Convert.ToInt64(newestValue);
        return (key, newest);
    }

    private async Task<RecipeBatchResult> InsertBatchAsync(
        string table,
        long civitaiModelId,
        IReadOnlyList<RecipeVersionWrite> versions,
        CancellationToken cancellationToken)
    {
        RequireRecipeTable(table);
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        if (await ScalarTakenAsync(connection, transaction, "SELECT 1 FROM " + table + " WHERE CivitAIModelId = $id LIMIT 1", civitaiModelId, cancellationToken))
            return new RecipeBatchResult(LoraWriteStatus.DuplicateModel, []);

        var seenVersions = new HashSet<long>();
        var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var version in versions)
        {
            if (!seenVersions.Add(version.CivitaiVersionId))
                return new RecipeBatchResult(LoraWriteStatus.RepeatedVersion, []);
            if (await VersionIdTakenAsync(connection, transaction, table, version.CivitaiVersionId, cancellationToken))
                return new RecipeBatchResult(LoraWriteStatus.DuplicateVersion, []);

            if (!seenNames.Add(version.Filename))
                return new RecipeBatchResult(LoraWriteStatus.RepeatedFilename, []);
            if (await NameTakenAsync(connection, transaction, table, version.Filename, 0, cancellationToken))
                return new RecipeBatchResult(LoraWriteStatus.DuplicateName, []);
        }

        var ids = new List<long>(versions.Count);
        foreach (var version in versions)
        {
            var id = await InsertRecipeRowAsync(connection, transaction, table, version, civitaiModelId, version.CivitaiVersionId, null, cancellationToken);
            ids.Add(id);
            if (table == "Models")
                await InsertResolutionsAsync(connection, transaction, id, version.Resolutions, cancellationToken);
        }

        if (ids.Count > 0)
        {
            await using var group = connection.CreateCommand();
            group.Transaction = transaction;
            group.CommandText = "UPDATE " + table + " SET VersionGroupId = $group WHERE Id = $id";
            foreach (var id in ids)
            {
                group.Parameters.Clear();
                group.Parameters.AddWithValue("$group", ids[0]);
                group.Parameters.AddWithValue("$id", id);
                await group.ExecuteNonQueryAsync(cancellationToken);
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return new RecipeBatchResult(LoraWriteStatus.Saved, ids);
    }

    private async Task<LoraWriteResult> InsertVersionAsync(
        string table,
        long sourceId,
        string displayName,
        string filename,
        string prompt,
        string comment,
        string baseModel,
        string downloadUrl,
        string versionName,
        bool nsfw,
        long? civitaiVersionId,
        IReadOnlyList<ModelResolution>? resolutions,
        CancellationToken cancellationToken)
    {
        RequireRecipeTable(table);
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        long? civitaiModelId = null;
        long groupId = sourceId;
        byte[]? thumbnail = null;
        string? contentType = null;
        await using (var source = connection.CreateCommand())
        {
            source.Transaction = transaction;
            source.CommandText = "SELECT CivitAIModelId, COALESCE(VersionGroupId, Id), ThumbnailContentType, Thumbnail FROM " + table + " WHERE Id = $id";
            source.Parameters.AddWithValue("$id", sourceId);
            await using var reader = await source.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
                return new LoraWriteResult(LoraWriteStatus.NotFound, sourceId);

            civitaiModelId = reader.IsDBNull(0) ? null : reader.GetInt64(0);
            groupId = reader.GetInt64(1);
            contentType = reader.IsDBNull(2) ? null : reader.GetString(2);
            thumbnail = reader.IsDBNull(3) ? null : (byte[])reader.GetValue(3);
        }

        if (civitaiModelId is not null)
            return new LoraWriteResult(LoraWriteStatus.NotManual, sourceId);

        if (civitaiVersionId is long versionId && await VersionIdTakenAsync(connection, transaction, table, versionId, cancellationToken))
            return new LoraWriteResult(LoraWriteStatus.DuplicateVersion, sourceId);

        if (await NameTakenAsync(connection, transaction, table, filename, 0, cancellationToken))
            return new LoraWriteResult(LoraWriteStatus.DuplicateName, sourceId);

        var write = new RecipeVersionWrite(
            displayName,
            filename,
            prompt,
            comment,
            baseModel,
            downloadUrl,
            versionName,
            civitaiVersionId ?? 0,
            nsfw,
            thumbnail,
            contentType,
            resolutions ?? []);
        var id = await InsertRecipeRowAsync(connection, transaction, table, write, null, civitaiVersionId, groupId, cancellationToken);
        if (table == "Models")
        {
            if (resolutions is null)
            {
                await using var copy = connection.CreateCommand();
                copy.Transaction = transaction;
                copy.CommandText = """
                    INSERT INTO ModelResolutions (ModelId, Width, Height, SortOrder)
                    SELECT $id, Width, Height, SortOrder
                    FROM ModelResolutions
                    WHERE ModelId = $source
                    """;
                copy.Parameters.AddWithValue("$id", id);
                copy.Parameters.AddWithValue("$source", sourceId);
                await copy.ExecuteNonQueryAsync(cancellationToken);
            }
            else
            {
                await InsertResolutionsAsync(connection, transaction, id, resolutions, cancellationToken);
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return new LoraWriteResult(LoraWriteStatus.Saved, id);
    }

    private static async Task<long> InsertRecipeRowAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string table,
        RecipeVersionWrite version,
        long? civitaiModelId,
        long? civitaiVersionId,
        long? groupId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        if (table == "Loras")
        {
            command.CommandText = """
                INSERT INTO Loras (
                    DisplayName, Filename, Thumbnail, ThumbnailContentType, Prompt, Comment, BaseModel, DownloadUrl, Nsfw,
                    CivitAIModelId, CivitAIVersionId, CivitAIVersionName, VersionGroupId)
                VALUES (
                    $displayName, $filename, $thumbnail, $contentType, $prompt, $comment, $baseModel, $downloadUrl, $nsfw,
                    $modelId, $versionId, $versionName, $groupId);
                """;
            command.Parameters.AddWithValue("$prompt", version.Prompt);
        }
        else
        {
            command.CommandText = """
                INSERT INTO Models (
                    DisplayName, Filename, BaseModel, DownloadUrl, Comment, Thumbnail, ThumbnailContentType, Nsfw,
                    CivitAIModelId, CivitAIVersionId, CivitAIVersionName, VersionGroupId)
                VALUES (
                    $displayName, $filename, $baseModel, $downloadUrl, $comment, $thumbnail, $contentType, $nsfw,
                    $modelId, $versionId, $versionName, $groupId);
                """;
        }

        command.Parameters.AddWithValue("$displayName", version.DisplayName);
        command.Parameters.AddWithValue("$filename", version.Filename);
        command.Parameters.AddWithValue("$comment", version.Comment);
        command.Parameters.AddWithValue("$baseModel", version.BaseModel);
        command.Parameters.AddWithValue("$downloadUrl", version.DownloadUrl);
        command.Parameters.AddWithValue("$nsfw", version.Nsfw ? 1 : 0);
        command.Parameters.AddWithValue("$modelId", civitaiModelId.HasValue ? civitaiModelId.Value : DBNull.Value);
        command.Parameters.AddWithValue("$versionId", civitaiVersionId.HasValue ? civitaiVersionId.Value : DBNull.Value);
        command.Parameters.AddWithValue("$versionName", string.IsNullOrWhiteSpace(version.VersionName) ? DBNull.Value : version.VersionName);
        command.Parameters.AddWithValue("$groupId", groupId.HasValue ? groupId.Value : DBNull.Value);
        var hasThumbnail = version.Thumbnail is { Length: > 0 } && !string.IsNullOrWhiteSpace(version.ThumbnailContentType);
        var blob = command.Parameters.Add("$thumbnail", SqliteType.Blob);
        blob.Value = hasThumbnail ? version.Thumbnail : DBNull.Value;
        command.Parameters.AddWithValue("$contentType", hasThumbnail ? version.ThumbnailContentType : DBNull.Value);
        await command.ExecuteNonQueryAsync(cancellationToken);
        command.Parameters.Clear();
        command.CommandText = "SELECT last_insert_rowid();";
        return (long)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    private static async Task<bool> VersionIdTakenAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string table,
        long versionId,
        CancellationToken cancellationToken)
    {
        return await ScalarTakenAsync(
            connection,
            transaction,
            "SELECT 1 FROM " + table + " WHERE CivitAIVersionId = $id LIMIT 1",
            versionId,
            cancellationToken);
    }

    private static async Task<bool> NameTakenAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string table,
        string filename,
        long exceptId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT 1 FROM " + table + " WHERE Filename = $name COLLATE NOCASE AND Id <> $exceptId";
        command.Parameters.AddWithValue("$name", filename);
        command.Parameters.AddWithValue("$exceptId", exceptId);
        return await command.ExecuteScalarAsync(cancellationToken) is not null;
    }

    private static async Task<bool> ScalarTakenAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string sql,
        long id,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.Parameters.AddWithValue("$id", id);
        return await command.ExecuteScalarAsync(cancellationToken) is not null;
    }

    private async Task<TabTotals> CountRecipeAsync(string table, bool hideNsfw, CancellationToken cancellationToken)
    {
        RequireRecipeTable(table);
        var hide = hideNsfw ? 1 : 0;
        var values = await ReadNumbersAsync("""
            SELECT
                COALESCE(SUM(CASE WHEN 
            """ + hide.ToString(CultureInfo.InvariantCulture) + """
             = 0 OR EntityNsfw = 0 THEN 1 ELSE 0 END), 0),
                COALESCE(SUM(CASE WHEN EntityNsfw != 0 THEN 1 ELSE 0 END), 0),
                COALESCE(SUM(CASE WHEN 
            """ + hide.ToString(CultureInfo.InvariantCulture) + """
             = 0 OR EntityNsfw = 0 THEN ThumbBytes ELSE 0 END), 0)
            FROM (
                SELECT MAX(Nsfw) AS EntityNsfw,
                       SUM(IFNULL(length(Thumbnail), 0)) AS ThumbBytes
                FROM 
            """ + table + """
 
                GROUP BY COALESCE(VersionGroupId, Id)
            )
            """, cancellationToken);
        return new TabTotals(values[0], values[1], 0, 0, values[2]);
    }

    private static string GroupSource(string table, string? search, bool hideNsfw, List<(string Name, object Value)> parameters)
    {
        var where = new StringBuilder(" WHERE 1 = 1");
        if (hideNsfw)
            where.Append(" AND g.EntityNsfw = 0");
        if (!string.IsNullOrWhiteSpace(search))
        {
            AddSearchParameters(table, search, parameters);
            where.Append(" AND EXISTS (SELECT 1 FROM ");
            where.Append(table);
            where.Append(" AS v WHERE COALESCE(v.VersionGroupId, v.Id) = g.GKey AND (");
            where.Append(RowMatch(table));
            where.Append("))");
        }

        return """
            SELECT g.GKey, g.Newest, g.EntityNsfw
            FROM (
                SELECT COALESCE(VersionGroupId, Id) AS GKey,
                       MAX(Id) AS Newest,
                       MAX(Nsfw) AS EntityNsfw
                FROM 
            """ + table + """

                GROUP BY COALESCE(VersionGroupId, Id)
            ) AS g
            """ + where;
    }

    private static void AddSearchParameters(string table, string search, List<(string Name, object Value)> parameters)
    {
        var term = search.Trim();
        parameters.Add(("$search", "%" + EscapeLike(term) + "%"));
        parameters.Add(("$needle", term));
        if (table == "Models")
        {
            var compact = term.Replace(" ", "", StringComparison.Ordinal).Replace("×", "x", StringComparison.Ordinal);
            parameters.Add(("$resolution", "%" + EscapeLike(compact) + "%"));
            parameters.Add(("$compact", compact));
        }
    }

    private static string MatchScore(string table)
    {
        var parts = new List<string>
        {
            Occurrence("ifnull(v.DisplayName, '')", "$needle"),
            Occurrence("ifnull(v.Filename, '')", "$needle"),
            Occurrence("ifnull(v.Comment, '')", "$needle"),
            Occurrence("ifnull(v.BaseModel, '')", "$needle"),
            Occurrence("ifnull(v.DownloadUrl, '')", "$needle"),
            Occurrence("ifnull(v.CivitAIVersionName, '')", "$needle"),
            "CASE WHEN v.Nsfw = 1 THEN " + Occurrence("'NSFW'", "$needle") + " ELSE 0 END"
        };
        if (table == "Loras")
            parts.Add(Occurrence("ifnull(v.Prompt, '')", "$needle"));
        else
            parts.Add(ResolutionScore());

        return string.Join(" + ", parts);
    }

    private static string Occurrence(string expression, string needle)
    {
        return "(length(lower(" + expression + ")) - length(replace(lower(" + expression + "), lower(" + needle + "), ''))) / length(" + needle + ")";
    }

    private static string ResolutionScore()
    {
        var hits = Occurrence("pair", "$compact");
        return "CASE WHEN length($compact) = 0 THEN 0 ELSE COALESCE((SELECT SUM("
            + hits
            + ") FROM (SELECT CAST(resolution.Width AS TEXT) || 'x' || CAST(resolution.Height AS TEXT) AS pair FROM ModelResolutions AS resolution WHERE resolution.ModelId = v.Id) AS sized), 0) END";
    }

    private static string RowMatch(string table)
    {
        var sql = """
            v.DisplayName COLLATE NOCASE LIKE $search ESCAPE '\'
                OR v.Filename COLLATE NOCASE LIKE $search ESCAPE '\'
                OR v.Comment COLLATE NOCASE LIKE $search ESCAPE '\'
                OR v.BaseModel COLLATE NOCASE LIKE $search ESCAPE '\'
                OR v.DownloadUrl COLLATE NOCASE LIKE $search ESCAPE '\'
                OR IFNULL(v.CivitAIVersionName, '') COLLATE NOCASE LIKE $search ESCAPE '\'
                OR (v.Nsfw = 1 AND 'NSFW' LIKE $search ESCAPE '\')
            """;
        if (table == "Loras")
        {
            sql += """
                 OR v.Prompt COLLATE NOCASE LIKE $search ESCAPE '\'
                """;
        }
        else
        {
            sql += """
                 OR EXISTS (
                    SELECT 1
                    FROM ModelResolutions AS resolution
                    WHERE resolution.ModelId = v.Id
                      AND (CAST(resolution.Width AS TEXT) || 'x' || CAST(resolution.Height AS TEXT)) LIKE $resolution ESCAPE '\'
                )
                """;
        }

        return sql;
    }

    private static void AddRecipeVersionSchema(SqliteConnection connection)
    {
        AddColumnIfMissing(connection, "Loras", "CivitAIModelId", "ALTER TABLE Loras ADD COLUMN CivitAIModelId INTEGER NULL");
        AddColumnIfMissing(connection, "Loras", "CivitAIVersionId", "ALTER TABLE Loras ADD COLUMN CivitAIVersionId INTEGER NULL");
        AddColumnIfMissing(connection, "Loras", "CivitAIVersionName", "ALTER TABLE Loras ADD COLUMN CivitAIVersionName TEXT NULL");
        AddColumnIfMissing(connection, "Loras", "VersionGroupId", "ALTER TABLE Loras ADD COLUMN VersionGroupId INTEGER NULL");
        AddColumnIfMissing(connection, "Models", "Nsfw", "ALTER TABLE Models ADD COLUMN Nsfw INTEGER NOT NULL DEFAULT 0");
        AddColumnIfMissing(connection, "Models", "CivitAIModelId", "ALTER TABLE Models ADD COLUMN CivitAIModelId INTEGER NULL");
        AddColumnIfMissing(connection, "Models", "CivitAIVersionId", "ALTER TABLE Models ADD COLUMN CivitAIVersionId INTEGER NULL");
        AddColumnIfMissing(connection, "Models", "CivitAIVersionName", "ALTER TABLE Models ADD COLUMN CivitAIVersionName TEXT NULL");
        AddColumnIfMissing(connection, "Models", "VersionGroupId", "ALTER TABLE Models ADD COLUMN VersionGroupId INTEGER NULL");
        BackfillRecipeLinks(connection, "Loras");
        BackfillRecipeLinks(connection, "Models");
        AssignRecipeGroups(connection, "Loras");
        AssignRecipeGroups(connection, "Models");
        CreateRecipeIndexes(connection, "Loras");
        CreateRecipeIndexes(connection, "Models");
    }

    private static void BackfillRecipeLinks(SqliteConnection connection, string table)
    {
        var rows = new List<(long Id, string Url)>();
        using (var list = connection.CreateCommand())
        {
            list.CommandText = "SELECT Id, DownloadUrl FROM " + table + " WHERE CivitAIModelId IS NULL AND CivitAIVersionId IS NULL AND DownloadUrl <> ''";
            using var reader = list.ExecuteReader();
            while (reader.Read())
                rows.Add((reader.GetInt64(0), reader.IsDBNull(1) ? "" : reader.GetString(1)));
        }

        using var update = connection.CreateCommand();
        update.CommandText = "UPDATE " + table + " SET CivitAIModelId = $modelId, CivitAIVersionId = $versionId WHERE Id = $id";
        foreach (var row in rows)
        {
            if (!CivitaiClient.TryReadStoredIds(row.Url, out var modelId, out var versionId))
                continue;

            update.Parameters.Clear();
            update.Parameters.AddWithValue("$modelId", modelId.HasValue ? modelId.Value : DBNull.Value);
            update.Parameters.AddWithValue("$versionId", versionId.HasValue ? versionId.Value : DBNull.Value);
            update.Parameters.AddWithValue("$id", row.Id);
            update.ExecuteNonQuery();
        }
    }

    private static void AssignRecipeGroups(SqliteConnection connection, string table)
    {
        using (var own = connection.CreateCommand())
        {
            own.CommandText = "UPDATE " + table + " SET VersionGroupId = Id WHERE VersionGroupId IS NULL";
            own.ExecuteNonQuery();
        }

        using var collapse = connection.CreateCommand();
        collapse.CommandText = "UPDATE " + table + " SET VersionGroupId = (SELECT MIN(other.VersionGroupId) FROM " + table + " AS other WHERE other.CivitAIModelId = " + table + ".CivitAIModelId) WHERE CivitAIModelId IS NOT NULL";
        collapse.ExecuteNonQuery();
    }

    private static void CreateRecipeIndexes(SqliteConnection connection, string table)
    {
        using var version = connection.CreateCommand();
        version.CommandText = "CREATE UNIQUE INDEX IF NOT EXISTS IX_" + table + "_CivitAIVersionId ON " + table + "(CivitAIVersionId) WHERE CivitAIVersionId IS NOT NULL";
        version.ExecuteNonQuery();
        using var model = connection.CreateCommand();
        model.CommandText = "CREATE INDEX IF NOT EXISTS IX_" + table + "_CivitAIModelId ON " + table + "(CivitAIModelId)";
        model.ExecuteNonQuery();
        using var group = connection.CreateCommand();
        group.CommandText = "CREATE INDEX IF NOT EXISTS IX_" + table + "_VersionGroupId ON " + table + "(VersionGroupId)";
        group.ExecuteNonQuery();
    }

    private static ModelRecord ReadModelRecord(SqliteDataReader reader, IReadOnlyList<ModelResolution> resolutions)
    {
        var id = reader.GetInt64(0);
        return new ModelRecord(
            id,
            ReadText(reader, 1),
            ReadText(reader, 2),
            ReadText(reader, 3),
            ReadText(reader, 6),
            ReadText(reader, 7),
            resolutions,
            ReadOptionalText(reader, 4),
            ReadBlob(reader, 5),
            !reader.IsDBNull(8) && reader.GetInt64(8) != 0,
            reader.IsDBNull(9) ? null : reader.GetInt64(9),
            reader.IsDBNull(10) ? null : reader.GetInt64(10),
            reader.IsDBNull(11) ? "" : reader.GetString(11),
            reader.IsDBNull(12) ? id : reader.GetInt64(12),
            !reader.IsDBNull(8) && reader.GetInt64(8) != 0,
            []);
    }

    private static void RequireRecipeTable(string table)
    {
        if (table is not ("Loras" or "Models"))
            throw new ArgumentOutOfRangeException(nameof(table));
    }
}
