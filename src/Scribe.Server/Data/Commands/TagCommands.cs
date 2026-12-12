using System.Globalization;
using Microsoft.Data.Sqlite;
using static Scribe.Server.DataConstants;

namespace Scribe.Server
{
    public sealed class TagCommands
    {
        private readonly string _connectionString;

        public TagCommands(ScribeDBOptions options)
        {
            _connectionString = SqliteHelper.BuildConnectionString(options.DatabasePath);
        }

        public async Task<TagViewModel[]> InsertManyTagsAsync(
           string[] tagNames, CancellationToken cancellationToken)
        {
            if (tagNames.Length == 0)
            {
                throw new ServerException(ErrorCode.TagAddRequestBodyIsNull, "Tags collection is null.");
            }

            await using var connection = new SqliteConnection(_connectionString);

            await connection.OpenAsync(cancellationToken);

            await using var insert = connection.CreateCommand();

            var sql = new System.Text.StringBuilder();
            sql.Append("INSERT OR IGNORE INTO ").Append(TTags)
                .Append(" (").Append(TTags_Name).Append(", ").Append(TTags_Color).Append(") VALUES ");

            for (int i = 0; i < tagNames.Length; i++)
            {
                if (i > 0)
                {
                    sql.Append(", ");
                }

                sql.Append("($name_").Append(i).Append(", $color_").Append(i).Append(')');
                insert.Parameters.AddWithValue($"$name_{i}", tagNames[i]);
                insert.Parameters.AddWithValue($"$color_{i}", RandomColor());
            }

            sql.Append(" ON CONFLICT(").Append(TTags_Name).Append(") DO NOTHING; SELECT ")
                .Append(TTags_Id).Append(", ").Append(TTags_Name).Append(", ").Append(TTags_Color)
                .Append(" FROM ").Append(TTags).Append(" WHERE ");

            for (int i = 0; i < tagNames.Length; i++)
            {
                if (i > 0)
                {
                    sql.Append(" OR ");
                }

                sql.Append(TTags_Name).Append(" = $name_").Append(i);
            }

            insert.CommandText = sql.ToString();

            await using var reader = await insert.ExecuteReaderAsync(cancellationToken);
            var tags = new List<TagViewModel>(tagNames.Length);

            while (await reader.ReadAsync(cancellationToken))
            {
                tags.Add(new TagViewModel
                {
                    Id = reader.GetInt64(0),
                    Name = reader.GetString(1),
                    Color = reader.GetString(2)
                });
            }

            return tags.ToArray();
        }

        public async Task<TagViewModel> InsertTagAsync(string tagName, CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);

            await connection.OpenAsync(cancellationToken);

            await using var insert = connection.CreateCommand();

            var color = RandomColor();

            insert.CommandText = $"""
                INSERT INTO {TTags} ({TTags_Name}, {TTags_Color})
                VALUES ($name, $color)
                ON CONFLICT({TTags_Name}) DO NOTHING
                RETURNING {TTags_Id};
            """;

            insert.Parameters.AddWithValue("$name", tagName);
            insert.Parameters.AddWithValue("$color", color);

            var reader = await insert.ExecuteReaderAsync(cancellationToken);

            while (!await reader.ReadAsync(cancellationToken))
            {
                throw new ServerException(ErrorCode.TagNameIsOccupied, "Name is already occupied.", StatusCodes.Status409Conflict);
            }

            return new TagViewModel
            {
                Id = reader.GetInt64(0),
                Name = tagName!,
                Color = color
            };
        }

        public async Task UpdateTagAsync(long id, string tagName, CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);

            await connection.OpenAsync(cancellationToken);

            await using var update = connection.CreateCommand();

            // Plain UPDATE (not OR IGNORE) so unique-name conflicts raise SQLITE_CONSTRAINT
            // and map to 409; missing id still yields 0 rows → 404.
            update.CommandText = $"""
                UPDATE {TTags}
                SET {TTags_Name} = $name
                WHERE {TTags_Id} = $id
            """;

            update.Parameters.AddWithValue("$name", tagName);
            update.Parameters.AddWithValue("$id", id);

            try
            {
                var result = await update.ExecuteNonQueryAsync(cancellationToken);

                if (result == 0)
                {
                    throw new ServerException(ErrorCode.TagDoesNotExist, "Tag is not found.", StatusCodes.Status404NotFound);
                }
            }
            catch (SqliteException e)
            {
                if (e.SqliteErrorCode == 19)
                {
                    throw new ServerException(ErrorCode.TagNameIsOccupied,
                        "Name is already occupied.", StatusCodes.Status409Conflict);
                }

                throw new ServerException(ErrorCode.Unknown, e.Message);
            }
        }

        public async Task DeleteTagAsync(long id, CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);

            await connection.OpenAsync(cancellationToken);

            await using var delete = connection.CreateCommand();

            delete.CommandText = $"""
                DELETE FROM {TTags}
                WHERE {TTags_Id} = $id
            """;

            delete.Parameters.AddWithValue("$id", id);

            var result = await delete.ExecuteNonQueryAsync(cancellationToken);

            if (result == 0)
            {
                throw new ServerException(ErrorCode.TagDoesNotExist, "Tag is not found.", StatusCodes.Status404NotFound);
            }
        }

        public async Task UpdateAssetTagsAsync(long assetId, long[]? ids,
            CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);

            await connection.OpenAsync(cancellationToken);

            await using var insert = connection.CreateCommand();

            insert.CommandText = $"""
                DELETE FROM {TAssetTags}
                WHERE {TAssetTags_AssetId} = $assetId;
            """;

            insert.Parameters.AddWithValue($"$assetId", assetId);

            if (ids is not null && ids.Length > 0)
            {
                insert.CommandText += $"""
                    INSERT INTO {TAssetTags} (
                        {TAssetTags_AssetId}, {TAssetTags_TagId}
                    ) VALUES 
                """;
                
                var values = new System.Text.StringBuilder();
                for (int i = 0; i < ids.Length; i++)
                {
                    if (i > 0)
                    {
                        values.Append(", ");
                    }

                    values.Append("($assetId, $tagId_").Append(i).Append(')');
                    insert.Parameters.AddWithValue($"$tagId_{i}", ids[i]);
                }

                insert.CommandText += values.ToString();
            }

            _ = await insert.ExecuteNonQueryAsync(cancellationToken);
        }

        public async Task UpdateWorkflowTagsAsync(long workflowId, long[]? ids,
            CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);

            await connection.OpenAsync(cancellationToken);

            await using var insert = connection.CreateCommand();

            insert.CommandText = $"""
                DELETE FROM {TWorkflowTags}
                WHERE {TWorkflowTags_WorkflowId} = $workflowId;
            """;

            insert.Parameters.AddWithValue("$workflowId", workflowId);

            if (ids is not null && ids.Length > 0)
            {
                insert.CommandText += $"""
                    INSERT INTO {TWorkflowTags} (
                        {TWorkflowTags_WorkflowId}, {TWorkflowTags_TagId}
                    ) VALUES 
                """;

                var values = new System.Text.StringBuilder();
                for (int i = 0; i < ids.Length; i++)
                {
                    if (i > 0)
                    {
                        values.Append(", ");
                    }

                    values.Append("($workflowId, $tagId_").Append(i).Append(')');
                    insert.Parameters.AddWithValue($"$tagId_{i}", ids[i]);
                }

                insert.CommandText += values.ToString();
            }

            _ = await insert.ExecuteNonQueryAsync(cancellationToken);
        }

        public async Task UpdateModelTagsAsync(long modelId, long[]? ids,
            CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);

            await connection.OpenAsync(cancellationToken);

            await using var insert = connection.CreateCommand();

            insert.CommandText = $"""
                DELETE FROM {TModelTags}
                WHERE {TModelTags_ModelId} = $modelId;
            """;

            insert.Parameters.AddWithValue("$modelId", modelId);

            if (ids is not null && ids.Length > 0)
            {
                insert.CommandText += $"""
                    INSERT INTO {TModelTags} (
                        {TModelTags_ModelId}, {TModelTags_TagId}
                    ) VALUES 
                """;

                var values = new System.Text.StringBuilder();
                for (int i = 0; i < ids.Length; i++)
                {
                    if (i > 0)
                    {
                        values.Append(", ");
                    }

                    values.Append("($modelId, $tagId_").Append(i).Append(')');
                    insert.Parameters.AddWithValue($"$tagId_{i}", ids[i]);
                }

                insert.CommandText += values.ToString();
            }

            _ = await insert.ExecuteNonQueryAsync(cancellationToken);
        }

        public static string RandomColor()
        {
            return HslToHex(Random.Shared.Next(360), 0.64, 0.62);
        }

        private static string HslToHex(int hue, double saturation, double lightness)
        {
            double Channel(int offset)
            {
                var k = (offset + hue / 30.0) % 12;
                var amount = saturation * Math.Min(lightness, 1 - lightness);
                return lightness - amount * Math.Max(-1, Math.Min(k - 3, Math.Min(9 - k, 1)));
            }

            static string Hex(double channel)
            {
                var value = Math.Clamp((int)Math.Round(channel * 255), 0, 255);
                return value.ToString("x2", CultureInfo.InvariantCulture);
            }

            return "#" + Hex(Channel(0)) + Hex(Channel(8)) + Hex(Channel(4));
        }
    }
}
