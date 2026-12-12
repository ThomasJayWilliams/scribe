using System.Text;
using Microsoft.Data.Sqlite;
using static Scribe.Server.DataConstants;

namespace Scribe.Server
{
    public sealed class ModelQueries
    {
        private readonly string _connectionString;

        public ModelQueries(ScribeDBOptions options)
        {
            _connectionString = SqliteHelper.BuildConnectionString(options.DatabasePath);
        }

        public async Task<PagedResponse<ModelShortViewModel>> ListAsync(
            ModelListRequest request,
            CancellationToken cancellationToken)
        {
            var pageSize = request.PageSize <= 0 ? 50 : Math.Clamp(request.PageSize, 1, 200);
            var pageNumber = request.PageNumber <= 0 ? 1 : request.PageNumber;
            var offset = pageSize * (pageNumber - 1);

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();
            var sql = new StringBuilder();
            sql.Append($"""
                WITH LatestVersion AS (
                    SELECT
                        v.{TModelVersions_ModelId} AS ModelId,
                        v.{TModelVersions_Id} AS VersionId,
                        v.{TModelVersions_Name} AS VersionName,
                        v.{TModelVersions_ModelType} AS ModelType,
                        v.{TModelVersions_ThumbnailStorageKey} AS ThumbnailStorageKey,
                        ROW_NUMBER() OVER (
                            PARTITION BY v.{TModelVersions_ModelId}
                            ORDER BY
                                CASE WHEN v.{TModelVersions_ReleaseDate} IS NULL OR trim(v.{TModelVersions_ReleaseDate}) = '' THEN 1 ELSE 0 END,
                                v.{TModelVersions_ReleaseDate} DESC,
                                v.{TModelVersions_Id} DESC
                        ) AS rn
                    FROM {TModelVersions} AS v
                )
                SELECT
                    m.{TModels_Id},
                    m.{TModels_Name},
                    m.{TModels_IsNSFW},
                    lv.ThumbnailStorageKey,
                    lv.VersionName,
                    lv.ModelType,
                    lv.VersionId,
                    COUNT(*) OVER() AS TotalCount
                FROM {TModels} AS m
                LEFT JOIN LatestVersion AS lv
                    ON lv.ModelId = m.{TModels_Id} AND lv.rn = 1
                """);

            var where = new List<string>();
            if (request.HideNSFW)
            {
                where.Add($"m.{TModels_IsNSFW} = 0");
            }

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                // Name/description/ids/type/triggers/filename + tag names + CivitAI payload JSON text.
                where.Add($"""
                    (
                        m.{TModels_Name} LIKE $like
                        OR IFNULL(m.{TModels_Description}, '') LIKE $like
                        OR IFNULL(m.{TModels_CivitAIURL}, '') LIKE $like
                        OR IFNULL(m.{TModels_CivitAIPayload}, '') LIKE $like
                        OR CAST(m.{TModels_CivitAIId} AS TEXT) LIKE $like
                        OR EXISTS (
                            SELECT 1 FROM {TModelVersions} AS sv
                            WHERE sv.{TModelVersions_ModelId} = m.{TModels_Id}
                              AND (
                                  sv.{TModelVersions_Name} LIKE $like
                                  OR sv.{TModelVersions_Filename} LIKE $like
                                  OR sv.{TModelVersions_ModelType} LIKE $like
                                  OR IFNULL(sv.{TModelVersions_TriggerWords}, '') LIKE $like
                                  OR IFNULL(sv.{TModelVersions_CivitAIURL}, '') LIKE $like
                                  OR IFNULL(sv.{TModelVersions_CivitAIPayload}, '') LIKE $like
                                  OR CAST(sv.{TModelVersions_CivitAIId} AS TEXT) LIKE $like
                              )
                        )
                        OR EXISTS (
                            SELECT 1 FROM {TModelTags} AS mt
                            JOIN {TTags} AS t ON t.{TTags_Id} = mt.{TModelTags_TagId}
                            WHERE mt.{TModelTags_ModelId} = m.{TModels_Id}
                              AND t.{TTags_Name} LIKE $like
                        )
                    )
                    """);
                read.Parameters.AddWithValue("$like", "%" + request.Search.Trim() + "%");
            }

            if (request.TagId is > 0)
            {
                where.Add($"""
                    EXISTS (
                        SELECT 1 FROM {TModelTags} AS mt
                        WHERE mt.{TModelTags_ModelId} = m.{TModels_Id}
                          AND mt.{TModelTags_TagId} = $tagId)
                    """);
                read.Parameters.AddWithValue("$tagId", request.TagId.Value);
            }

            if (where.Count > 0)
            {
                sql.Append(" WHERE ").Append(string.Join(" AND ", where));
            }

            sql.Append($"""
                 ORDER BY m.{TModels_Id} DESC
                LIMIT $pageSize OFFSET $offset
                """);
            read.Parameters.AddWithValue("$pageSize", pageSize);
            read.Parameters.AddWithValue("$offset", offset);
            read.CommandText = sql.ToString();

            var rows = new List<(ModelShortViewModel Item, long Id)>();
            var totalCount = 0;
            await using (var reader = await read.ExecuteReaderAsync(cancellationToken))
            {
                while (await reader.ReadAsync(cancellationToken))
                {
                    var id = reader.GetInt64(0);
                    rows.Add((new ModelShortViewModel
                    {
                        Id = id,
                        Name = reader.GetString(1),
                        IsNSFW = reader.GetInt16(2) > 0,
                        ThumbnailStorageKey = reader.IsDBNull(3) ? null : reader.GetString(3),
                        LatestVersionName = reader.IsDBNull(4) ? null : reader.GetString(4),
                        LatestModelType = reader.IsDBNull(5) ? null : reader.GetString(5),
                        LatestVersionId = reader.IsDBNull(6) ? null : reader.GetInt64(6),
                        Tags = []
                    }, id));
                    totalCount = reader.GetInt32(7);
                }
            }

            if (rows.Count > 0)
            {
                var tagsByModel = await ReadTagsForIdsAsync(
                    connection,
                    rows.Select(r => r.Id).ToArray(),
                    cancellationToken);
                foreach (var (item, id) in rows)
                {
                    item.Tags = tagsByModel.TryGetValue(id, out var tags) ? tags : [];
                }
            }

            return new PagedResponse<ModelShortViewModel>
            {
                Items = rows.Select(r => r.Item).ToList(),
                TotalCount = totalCount
            };
        }

        public async Task<ModelViewModel> GetByIdAsync(long id, CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "Model id is invalid.",
                    StatusCodes.Status400BadRequest);
            }

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT {TModels_Id}, {TModels_Name}, {TModels_IsNSFW}, {TModels_Description},
                    {TModels_CivitAIId}, {TModels_CivitAIURL}, {TModels_CivitAIPayload}
                FROM {TModels}
                WHERE {TModels_Id} = $id
                """;
            read.Parameters.AddWithValue("$id", id);

            await using var reader = await read.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                throw new ServerException(
                    ErrorCode.ModelNotFound,
                    "Model is not found.",
                    StatusCodes.Status404NotFound);
            }

            var model = new ModelViewModel
            {
                Id = reader.GetInt64(0),
                Name = reader.GetString(1),
                IsNSFW = reader.GetInt16(2) > 0,
                Description = reader.IsDBNull(3) ? null : reader.GetString(3),
                CivitAIId = reader.IsDBNull(4) ? null : reader.GetInt64(4),
                CivitAIURL = reader.IsDBNull(5) ? null : reader.GetString(5),
                CivitAIPayload = reader.IsDBNull(6) ? null : reader.GetString(6)
            };
            await reader.CloseAsync();

            var versions = await ListVersionsAsync(connection, id, cancellationToken);
            var latest = PickLatest(versions);
            var tags = await ReadTagsAsync(connection, id, cancellationToken);
            return model with
            {
                Tags = tags,
                Versions = versions,
                ThumbnailStorageKey = latest?.ThumbnailStorageKey,
                ImageStorageKey = latest?.ImageStorageKey,
                LatestVersionId = latest?.Id
            };
        }

        private static async Task<IReadOnlyList<TagViewModel>> ReadTagsAsync(
            SqliteConnection connection,
            long modelId,
            CancellationToken cancellationToken)
        {
            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT t.{TTags_Id}, t.{TTags_Name}, t.{TTags_Color}
                FROM {TModelTags} AS mt
                JOIN {TTags} AS t ON t.{TTags_Id} = mt.{TModelTags_TagId}
                WHERE mt.{TModelTags_ModelId} = $id
                ORDER BY t.{TTags_Name} COLLATE NOCASE
                """;
            read.Parameters.AddWithValue("$id", modelId);

            var tags = new List<TagViewModel>();
            await using var reader = await read.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                tags.Add(new TagViewModel
                {
                    Id = reader.GetInt64(0),
                    Name = reader.GetString(1),
                    Color = reader.GetString(2)
                });
            }

            return tags;
        }

        private static async Task<Dictionary<long, List<TagViewModel>>> ReadTagsForIdsAsync(
            SqliteConnection connection,
            long[] modelIds,
            CancellationToken cancellationToken)
        {
            var map = modelIds.ToDictionary(id => id, _ => new List<TagViewModel>());
            if (modelIds.Length == 0)
            {
                return map;
            }

            await using var read = connection.CreateCommand();
            var sql = new StringBuilder();
            sql.Append($"""
                SELECT mt.{TModelTags_ModelId}, t.{TTags_Id}, t.{TTags_Name}, t.{TTags_Color}
                FROM {TModelTags} AS mt
                JOIN {TTags} AS t ON t.{TTags_Id} = mt.{TModelTags_TagId}
                WHERE mt.{TModelTags_ModelId} IN (
                """);
            for (var i = 0; i < modelIds.Length; i++)
            {
                if (i > 0)
                {
                    sql.Append(", ");
                }

                var key = "$id_" + i;
                sql.Append(key);
                read.Parameters.AddWithValue(key, modelIds[i]);
            }

            sql.Append($") ORDER BY t.{TTags_Name} COLLATE NOCASE");
            read.CommandText = sql.ToString();

            await using var reader = await read.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var modelId = reader.GetInt64(0);
                if (!map.TryGetValue(modelId, out var list))
                {
                    continue;
                }

                list.Add(new TagViewModel
                {
                    Id = reader.GetInt64(1),
                    Name = reader.GetString(2),
                    Color = reader.GetString(3)
                });
            }

            return map;
        }

        /// <summary>
        /// Match library versions by Filename (NOCASE). Inputs may be paths; matching uses
        /// basenames (exact IN for the index) plus path-suffix LIKE for stored paths.
        /// Dedupes by version id. Cap 100 distinct basenames.
        /// </summary>
        public async Task<IReadOnlyList<ModelFilenameMatchViewModel>> FindByFilenamesAsync(
            IReadOnlyList<string>? filenames,
            CancellationToken cancellationToken)
        {
            var basenames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var raw in filenames ?? Array.Empty<string>())
            {
                var trimmed = (raw ?? string.Empty).Trim();
                if (trimmed.Length == 0)
                {
                    continue;
                }

                var baseName = Basename(trimmed);
                if (string.IsNullOrWhiteSpace(baseName))
                {
                    continue;
                }

                basenames.Add(baseName);
                if (basenames.Count >= 100)
                {
                    break;
                }
            }

            if (basenames.Count == 0)
            {
                return [];
            }

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();
            var sql = new StringBuilder();
            sql.Append($"""
                SELECT
                    m.{TModels_Id},
                    m.{TModels_Name},
                    v.{TModelVersions_Id},
                    v.{TModelVersions_Name},
                    v.{TModelVersions_Filename},
                    v.{TModelVersions_ModelType},
                    m.{TModels_IsNSFW}
                FROM {TModelVersions} AS v
                INNER JOIN {TModels} AS m ON m.{TModels_Id} = v.{TModelVersions_ModelId}
                WHERE (
                """);

            var names = basenames.ToList();
            // Exact IN uses IX_ModelVersions_Filename; LIKE covers stored path forms.
            sql.Append($"v.{TModelVersions_Filename} IN (");
            for (var i = 0; i < names.Count; i++)
            {
                if (i > 0)
                {
                    sql.Append(", ");
                }

                var p = "$fn" + i.ToString();
                sql.Append(p);
                read.Parameters.AddWithValue(p, names[i]);
            }

            sql.Append(')');
            for (var i = 0; i < names.Count; i++)
            {
                var p = "$fn" + i.ToString();
                sql.Append(" OR v.").Append(TModelVersions_Filename)
                    .Append(" LIKE '%/' || ").Append(p);
                sql.Append(" OR v.").Append(TModelVersions_Filename)
                    .Append(" LIKE '%\\' || ").Append(p);
            }

            sql.Append(") ORDER BY m.").Append(TModels_Name)
                .Append(" COLLATE NOCASE, v.").Append(TModelVersions_Name)
                .Append(" COLLATE NOCASE");
            read.CommandText = sql.ToString();

            var matches = new List<ModelFilenameMatchViewModel>();
            var seenVersions = new HashSet<long>();
            await using var reader = await read.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var versionId = reader.GetInt64(2);
                if (!seenVersions.Add(versionId))
                {
                    continue;
                }

                matches.Add(new ModelFilenameMatchViewModel
                {
                    ModelId = reader.GetInt64(0),
                    ModelName = reader.GetString(1),
                    VersionId = versionId,
                    VersionName = reader.GetString(3),
                    Filename = reader.GetString(4),
                    ModelType = reader.GetString(5),
                    IsNSFW = reader.GetInt64(6) != 0
                });
            }

            return matches;
        }

        private static string Basename(string path)
        {
            var normalized = path.Replace('\\', '/');
            var slash = normalized.LastIndexOf('/');
            return slash < 0 ? normalized : normalized[(slash + 1)..];
        }

        public async Task<ModelVersionViewModel> GetVersionAsync(
            long modelId,
            long versionId,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(modelId) || !CommonValidator.IsIdValid(versionId))
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "Model or version id is invalid.",
                    StatusCodes.Status400BadRequest);
            }

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT {TModelVersions_Id}, {TModelVersions_ModelId}, {TModelVersions_Name},
                    {TModelVersions_ImageStorageKey}, {TModelVersions_ThumbnailStorageKey},
                    {TModelVersions_ModelType}, {TModelVersions_TriggerWords}, {TModelVersions_Filename},
                    {TModelVersions_CivitAIId}, {TModelVersions_CivitAIURL},
                    {TModelVersions_ReleaseDate}, {TModelVersions_CivitAIPayload}
                FROM {TModelVersions}
                WHERE {TModelVersions_Id} = $versionId
                  AND {TModelVersions_ModelId} = $modelId
                """;
            read.Parameters.AddWithValue("$versionId", versionId);
            read.Parameters.AddWithValue("$modelId", modelId);

            await using var reader = await read.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                throw new ServerException(
                    ErrorCode.ModelVersionNotFound,
                    "Model version is not found.",
                    StatusCodes.Status404NotFound);
            }

            return ReadVersion(reader);
        }

        internal static async Task<List<ModelVersionViewModel>> ListVersionsAsync(
            SqliteConnection connection,
            long modelId,
            CancellationToken cancellationToken)
        {
            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT {TModelVersions_Id}, {TModelVersions_ModelId}, {TModelVersions_Name},
                    {TModelVersions_ImageStorageKey}, {TModelVersions_ThumbnailStorageKey},
                    {TModelVersions_ModelType}, {TModelVersions_TriggerWords}, {TModelVersions_Filename},
                    {TModelVersions_CivitAIId}, {TModelVersions_CivitAIURL},
                    {TModelVersions_ReleaseDate}, {TModelVersions_CivitAIPayload}
                FROM {TModelVersions}
                WHERE {TModelVersions_ModelId} = $modelId
                ORDER BY
                    CASE WHEN {TModelVersions_ReleaseDate} IS NULL OR trim({TModelVersions_ReleaseDate}) = '' THEN 1 ELSE 0 END,
                    {TModelVersions_ReleaseDate} DESC,
                    {TModelVersions_Id} DESC
                """;
            read.Parameters.AddWithValue("$modelId", modelId);

            var versions = new List<ModelVersionViewModel>();
            await using var reader = await read.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                versions.Add(ReadVersion(reader));
            }

            return versions;
        }

        internal static ModelVersionViewModel? PickLatest(IReadOnlyList<ModelVersionViewModel> versions)
            => versions.Count == 0 ? null : versions[0];

        internal static ModelVersionViewModel ReadVersion(SqliteDataReader reader)
        {
            return new ModelVersionViewModel
            {
                Id = reader.GetInt64(0),
                ModelId = reader.GetInt64(1),
                Name = reader.GetString(2),
                ImageStorageKey = reader.IsDBNull(3) ? null : reader.GetString(3),
                ThumbnailStorageKey = reader.IsDBNull(4) ? null : reader.GetString(4),
                ModelType = reader.GetString(5),
                TriggerWords = reader.IsDBNull(6) ? null : reader.GetString(6),
                Filename = reader.GetString(7),
                CivitAIId = reader.IsDBNull(8) ? null : reader.GetInt64(8),
                CivitAIURL = reader.IsDBNull(9) ? null : reader.GetString(9),
                ReleaseDate = reader.IsDBNull(10) ? null : reader.GetString(10),
                CivitAIPayload = reader.IsDBNull(11) ? null : reader.GetString(11)
            };
        }

    }
}
