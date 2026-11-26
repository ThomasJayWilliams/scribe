using ComfyUI.Scribe.Server.Data;
using Microsoft.Data.Sqlite;
using static ComfyUI.Scribe.Server.DataConstants;

namespace ComfyUI.Scribe.Server
{
    public sealed class TagCommands
    {
        private readonly string _connectionString;

        public TagCommands(ScribeDBOptions options)
        {
            _connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = options.DatabasePath,
                Mode = SqliteOpenMode.ReadWriteCreate,
                ForeignKeys = true
            }.ConnectionString;
        }

        public async Task<IEnumerable<TagViewModel>> InsertManyTagsAsync(TagBatchAddRequest request, CancellationToken cancellationToken)
        {
            if (request.Tags is null)
            {
                throw new ServerException(ErrorCode.TagAddRequestBodyIsNull, "Tags collection is null.");
            }

            await using var connection = new SqliteConnection(_connectionString);

            await connection.OpenAsync(cancellationToken);

            await using var insert = connection.CreateCommand();

            insert.CommandText = $"""
                INSERT INTO {TTags} ({TTags_CName}, {TTags_CColor})
                VALUES 
            """;

            for (int i = 0; i < request.Tags.Length; i++)
            {
                insert.CommandText += $"""
                    ('$name{i}', '$color{i}'), 
                """;

                insert.Parameters.AddWithValue($"$name{i}", request.Tags[i].Name);
                insert.Parameters.AddWithValue($"$color{i}", TagRules.RandomColor());
            }

            insert.CommandText += $"""
                ON CONFLICT({TTags_CName}) DO NOTHING
                RETURNING {TTags_CId}, {TTags_CName}, {TTags_CColor};
            """;

            var reader = await insert.ExecuteReaderAsync(cancellationToken);
            var tags = new List<TagViewModel>();

            while (await reader.ReadAsync(cancellationToken))
            {
                tags.Add(new TagViewModel(reader.GetInt64(0), reader.GetString(1), reader.GetString(2)));
            }

            return tags;
        }

        public async Task<TagViewModel> InsertTagAsync(TagAddUpdateRequest request, CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);

            await connection.OpenAsync(cancellationToken);

            await using var insert = connection.CreateCommand();

            var color = TagRules.RandomColor();

            insert.CommandText = $"""
                INSERT INTO {TTags} ({TTags_CName}, {TTags_CColor})
                VALUES ($name, $color)
                ON CONFLICT({TTags_CName}) DO NOTHING
                RETURNING {TTags_CId};
            """;

            insert.Parameters.AddWithValue("$name", request.Name);
            insert.Parameters.AddWithValue("$color", color);

            var reader = await insert.ExecuteReaderAsync(cancellationToken);

            while (!await reader.ReadAsync(cancellationToken))
            {
                throw new ServerException(ErrorCode.TagNameIsOccupied, "Name is already occuopied.", StatusCodes.Status409Conflict);
            }

            return new TagViewModel(reader.GetInt64(0), request.Name!, color);
        }

        public async Task UpdateTagAsync(long id, TagAddUpdateRequest request, CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);

            await connection.OpenAsync(cancellationToken);

            await using var update = connection.CreateCommand();

            update.CommandText = $"""
                UPDATE {TTags}
                SET {TTags_CName} = $name
                WHERE {TTags_CId} = $id
                ON CONFLICT({TTags_CName}) DO NOTHING
            """;

            update.Parameters.AddWithValue("$name", request.Name);
            update.Parameters.AddWithValue("id", id);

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
                    throw new ServerException(ErrorCode.TagNameIsOccupied, e.Message, StatusCodes.Status409Conflict);
                }

                else
                {
                    throw new ServerException(ErrorCode.Unknown, e.Message);
                }
            }
        }

        public async Task DeleteTagAsync(long id, CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);

            await connection.OpenAsync(cancellationToken);

            await using var delete = connection.CreateCommand();

            delete.CommandText = $"""
                DELETE FROM {TTags}
                WHERE {TTags_CId} = $id
            """;

            delete.Parameters.AddWithValue("id", id);

            var result = await delete.ExecuteNonQueryAsync(cancellationToken);

            if (result == 0)
            {
                throw new ServerException(ErrorCode.TagDoesNotExist, "Tag is not found.", StatusCodes.Status404NotFound);
            }
        }
    }
}
