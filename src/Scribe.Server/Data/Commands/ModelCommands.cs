using Microsoft.Data.Sqlite;
using SixLabors.ImageSharp;
using static Scribe.Server.DataConstants;

namespace Scribe.Server
{
    public sealed class ModelCommands
    {
        public const string ModelImageDirName = "model-images";
        public const string ModelThumbnailDirName = "model-thumbnails";
        public const byte MaxFilesPerDir = AssetCommands.MaxFilesPerDir;

        private readonly string _connectionString;
        private readonly SeaweedFSClient _seaweedFSClient;
        private readonly ThumbnailGenerator _thumbnailGenerator;
        private readonly ModelQueries _queries;
        private readonly TagCommands _tagCommands;
        private readonly ILogger<ModelCommands> _logger;

        private readonly SemaphoreSlim _storageDirLock = new(1, 1);
        private long _cachedModelImageDir;
        private long _cachedModelThumbDir;
        private int _cachedModelImageCount = -1;
        private int _cachedModelThumbCount = -1;

        public ModelCommands(
            ScribeDBOptions options,
            SeaweedFSClient seaweedFSClient,
            ThumbnailGenerator thumbnailGenerator,
            ModelQueries queries,
            TagCommands tagCommands,
            ILogger<ModelCommands> logger)
        {
            _connectionString = SqliteHelper.BuildConnectionString(options.DatabasePath);
            _seaweedFSClient = seaweedFSClient;
            _thumbnailGenerator = thumbnailGenerator;
            _queries = queries;
            _tagCommands = tagCommands;
            _logger = logger;
        }

        public async Task<ModelViewModel> CreateAsync(
            ModelCreateRequest? request,
            CancellationToken cancellationToken)
        {
            if (request is null)
            {
                throw new ServerException(
                    ErrorCode.ModelAddRequestBodyIsNull,
                    "Request body is null.",
                    StatusCodes.Status400BadRequest);
            }

            var name = ValidateModelName(request.Name);
            var description = NormalizeOptionalText(request.Description);
            var civitUrl = NormalizeOptionalText(request.CivitAIURL);
            var civitId = NormalizeOptionalId(request.CivitAIId);
            var civitPayload = NormalizeOptionalText(request.CivitAIPayload);

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await EnsureModelNameAvailableAsync(connection, name, excludeId: null, cancellationToken);
            await EnsureModelCivitIdAvailableAsync(connection, civitId, excludeId: null, cancellationToken);

            await using var insert = connection.CreateCommand();
            insert.CommandText = $"""
                INSERT INTO {TModels} (
                    {TModels_Name},
                    {TModels_IsNSFW},
                    {TModels_Description},
                    {TModels_CivitAIId},
                    {TModels_CivitAIURL},
                    {TModels_CivitAIPayload}
                ) VALUES ($name, $isNsfw, $description, $civitId, $civitUrl, $civitPayload)
                RETURNING {TModels_Id}
                """;
            insert.Parameters.AddWithValue("$name", name);
            insert.Parameters.AddWithValue("$isNsfw", request.IsNSFW == true ? 1 : 0);
            insert.Parameters.AddWithValue("$description", SqliteHelper.DbNullIfWhiteSpace(description));
            insert.Parameters.AddWithValue("$civitId", SqliteHelper.DbNullIfNull(civitId));
            insert.Parameters.AddWithValue("$civitUrl", SqliteHelper.DbNullIfWhiteSpace(civitUrl));
            insert.Parameters.AddWithValue("$civitPayload", SqliteHelper.DbNullIfWhiteSpace(civitPayload));

            long id;
            try
            {
                id = Convert.ToInt64(await insert.ExecuteScalarAsync(cancellationToken));
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
            {
                // Race after pre-check: map UNIQUE(Name) / UNIQUE(CivitAIId) to 409.
                if (civitId is not null
                    && ex.Message.Contains(TModels_CivitAIId, StringComparison.OrdinalIgnoreCase))
                {
                    throw new ServerException(
                        ErrorCode.ModelCivitAiIdOccupied,
                        "A model with that CivitAI id already exists.",
                        StatusCodes.Status409Conflict);
                }

                throw new ServerException(
                    ErrorCode.ModelNameOccupied,
                    "A model with that name already exists.",
                    StatusCodes.Status409Conflict);
            }

            await AttachTagsAsync(id, request.Tags, cancellationToken);
            return await _queries.GetByIdAsync(id, cancellationToken);
        }

        public async Task UpdateAsync(
            long id,
            ModelUpdateRequest? request,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "Model id is invalid.",
                    StatusCodes.Status400BadRequest);
            }

            if (request is null)
            {
                throw new ServerException(
                    ErrorCode.ModelAddRequestBodyIsNull,
                    "Request body is null.",
                    StatusCodes.Status400BadRequest);
            }

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await EnsureModelExistsAsync(connection, id, cancellationToken);
            var linkedCivitId = await ReadModelCivitIdAsync(connection, id, cancellationToken);

            if (linkedCivitId is not null)
            {
                await using var updateLocked = connection.CreateCommand();
                updateLocked.CommandText = $"""
                    UPDATE {TModels}
                    SET {TModels_IsNSFW} = $isNsfw
                    WHERE {TModels_Id} = $id
                    """;
                updateLocked.Parameters.AddWithValue("$isNsfw", request.IsNSFW ? 1 : 0);
                updateLocked.Parameters.AddWithValue("$id", id);
                await updateLocked.ExecuteNonQueryAsync(cancellationToken);
            }
            else
            {
                var name = ValidateModelName(request.Name);
                var description = NormalizeOptionalText(request.Description);
                var civitUrl = NormalizeOptionalText(request.CivitAIURL);
                var civitId = NormalizeOptionalId(request.CivitAIId);

                await EnsureModelNameAvailableAsync(connection, name, excludeId: id, cancellationToken);
                await EnsureModelCivitIdAvailableAsync(connection, civitId, excludeId: id, cancellationToken);

                await using var update = connection.CreateCommand();
                update.CommandText = $"""
                    UPDATE {TModels}
                    SET {TModels_Name} = $name,
                        {TModels_IsNSFW} = $isNsfw,
                        {TModels_Description} = $description,
                        {TModels_CivitAIId} = $civitId,
                        {TModels_CivitAIURL} = $civitUrl
                    WHERE {TModels_Id} = $id
                    """;
                update.Parameters.AddWithValue("$name", name);
                update.Parameters.AddWithValue("$isNsfw", request.IsNSFW ? 1 : 0);
                update.Parameters.AddWithValue("$description", SqliteHelper.DbNullIfWhiteSpace(description));
                update.Parameters.AddWithValue("$civitId", SqliteHelper.DbNullIfNull(civitId));
                update.Parameters.AddWithValue("$civitUrl", SqliteHelper.DbNullIfWhiteSpace(civitUrl));
                update.Parameters.AddWithValue("$id", id);
                await update.ExecuteNonQueryAsync(cancellationToken);
            }

            // Tags omitted → clear (same clearing semantics as assets/workflows).
            await AttachTagsAsync(id, request.Tags, cancellationToken);
        }

        private async Task AttachTagsAsync(
            long modelId,
            string[]? tags,
            CancellationToken cancellationToken)
        {
            long[]? ids = null;
            if (tags is { Length: > 0 })
            {
                var created = await _tagCommands.InsertManyTagsAsync(tags, cancellationToken);
                ids = created.Select(t => t.Id).ToArray();
            }

            await _tagCommands.UpdateModelTagsAsync(modelId, ids, cancellationToken);
        }

        public async Task DeleteAsync(long id, CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "Model id is invalid.",
                    StatusCodes.Status400BadRequest);
            }

            await DeleteBatchAsync([id], cancellationToken);
        }

        public async Task DeleteBatchAsync(long[] ids, CancellationToken cancellationToken)
        {
            var unique = ids.Where(CommonValidator.IsIdValid).Distinct().ToArray();
            if (unique.Length == 0)
            {
                return;
            }

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            var storageKeys = new List<string>();
            await using (var read = connection.CreateCommand())
            {
                var sql = new System.Text.StringBuilder();
                sql.Append($"""
                    SELECT {TModelVersions_ImageStorageKey}, {TModelVersions_ThumbnailStorageKey}
                    FROM {TModelVersions}
                    WHERE 
                    """);
                if (!SqliteHelper.AppendInClause(sql, read.Parameters, TModelVersions_ModelId, unique))
                {
                    return;
                }

                read.CommandText = sql.ToString();
                await using var reader = await read.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    if (!reader.IsDBNull(0))
                    {
                        var key = reader.GetString(0);
                        if (!string.IsNullOrWhiteSpace(key))
                        {
                            storageKeys.Add(key);
                        }
                    }

                    if (!reader.IsDBNull(1))
                    {
                        var key = reader.GetString(1);
                        if (!string.IsNullOrWhiteSpace(key))
                        {
                            storageKeys.Add(key);
                        }
                    }
                }
            }

            await using (var delete = connection.CreateCommand())
            {
                var sql = new System.Text.StringBuilder();
                sql.Append($"DELETE FROM {TModels} WHERE ");
                if (!SqliteHelper.AppendInClause(sql, delete.Parameters, TModels_Id, unique))
                {
                    return;
                }

                delete.CommandText = sql.ToString();
                await delete.ExecuteNonQueryAsync(cancellationToken);
            }

            await DeleteSeaweedKeysBestEffortAsync(storageKeys, cancellationToken);
        }

        public async Task<ModelVersionViewModel> CreateVersionAsync(
            long modelId,
            ModelVersionCreateRequest? request,
            CancellationToken cancellationToken,
            bool allowCivitAiImport = false)
        {
            if (!CommonValidator.IsIdValid(modelId))
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "Model id is invalid.",
                    StatusCodes.Status400BadRequest);
            }

            if (request is null)
            {
                throw new ServerException(
                    ErrorCode.ModelAddRequestBodyIsNull,
                    "Request body is null.",
                    StatusCodes.Status400BadRequest);
            }

            var name = ValidateVersionName(request.Name);
            var modelType = CivitAiModelTypes.NormalizeOrThrow(request.ModelType);
            var filename = ValidateFilename(request.Filename);
            var triggerWords = NormalizeOptionalText(request.TriggerWords);
            var civitUrl = NormalizeOptionalText(request.CivitAIURL);
            var civitId = NormalizeOptionalId(request.CivitAIId);
            var civitPayload = NormalizeOptionalText(request.CivitAIPayload);
            var releaseDate = NormalizeReleaseDate(request.ReleaseDate);

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await EnsureModelExistsAsync(connection, modelId, cancellationToken);
            if (!allowCivitAiImport)
            {
                await EnsureManualModelAsync(connection, modelId, cancellationToken);
            }

            await EnsureVersionCivitIdAvailableAsync(connection, civitId, excludeId: null, cancellationToken);
            await EnsureFilenameAvailableAsync(connection, filename, excludeId: null, cancellationToken);

            await using var insert = connection.CreateCommand();
            insert.CommandText = $"""
                INSERT INTO {TModelVersions} (
                    {TModelVersions_Name},
                    {TModelVersions_ModelId},
                    {TModelVersions_ImageStorageKey},
                    {TModelVersions_ThumbnailStorageKey},
                    {TModelVersions_ModelType},
                    {TModelVersions_TriggerWords},
                    {TModelVersions_Filename},
                    {TModelVersions_CivitAIId},
                    {TModelVersions_CivitAIURL},
                    {TModelVersions_ReleaseDate},
                    {TModelVersions_CivitAIPayload}
                ) VALUES (
                    $name, $modelId, NULL, NULL, $modelType, $triggerWords, $filename,
                    $civitId, $civitUrl, $releaseDate, $civitPayload
                )
                RETURNING {TModelVersions_Id}
                """;
            insert.Parameters.AddWithValue("$name", name);
            insert.Parameters.AddWithValue("$modelId", modelId);
            insert.Parameters.AddWithValue("$modelType", modelType);
            insert.Parameters.AddWithValue("$triggerWords", SqliteHelper.DbNullIfWhiteSpace(triggerWords));
            insert.Parameters.AddWithValue("$filename", filename);
            insert.Parameters.AddWithValue("$civitId", SqliteHelper.DbNullIfNull(civitId));
            insert.Parameters.AddWithValue("$civitUrl", SqliteHelper.DbNullIfWhiteSpace(civitUrl));
            insert.Parameters.AddWithValue("$releaseDate", SqliteHelper.DbNullIfWhiteSpace(releaseDate));
            insert.Parameters.AddWithValue("$civitPayload", SqliteHelper.DbNullIfWhiteSpace(civitPayload));

            long versionId;
            try
            {
                versionId = Convert.ToInt64(await insert.ExecuteScalarAsync(cancellationToken));
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
            {
                throw new ServerException(
                    ErrorCode.ModelVersionFilenameOccupied,
                    "Another model version already uses that filename.",
                    StatusCodes.Status409Conflict);
            }

            return await _queries.GetVersionAsync(modelId, versionId, cancellationToken);
        }

        public async Task UpdateVersionAsync(
            long modelId,
            long versionId,
            ModelVersionUpdateRequest? request,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(modelId) || !CommonValidator.IsIdValid(versionId))
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "Model or version id is invalid.",
                    StatusCodes.Status400BadRequest);
            }

            if (request is null)
            {
                throw new ServerException(
                    ErrorCode.ModelAddRequestBodyIsNull,
                    "Request body is null.",
                    StatusCodes.Status400BadRequest);
            }

            var name = ValidateVersionName(request.Name);
            var modelType = CivitAiModelTypes.NormalizeOrThrow(request.ModelType);
            var filename = ValidateFilename(request.Filename);
            var triggerWords = NormalizeOptionalText(request.TriggerWords);
            var civitUrl = NormalizeOptionalText(request.CivitAIURL);
            var civitId = NormalizeOptionalId(request.CivitAIId);
            var releaseDate = NormalizeReleaseDate(request.ReleaseDate);

            var clearImage = request.ClearImage == true || request.ClearThumbnail == true;

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await EnsureManualModelAsync(connection, modelId, cancellationToken);

            string? oldImage = null;
            string? oldThumb = null;
            await using (var read = connection.CreateCommand())
            {
                read.CommandText = $"""
                    SELECT {TModelVersions_ImageStorageKey}, {TModelVersions_ThumbnailStorageKey}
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

                if (!reader.IsDBNull(0))
                {
                    var key = reader.GetString(0);
                    if (!string.IsNullOrWhiteSpace(key))
                    {
                        oldImage = key;
                    }
                }

                if (!reader.IsDBNull(1))
                {
                    var key = reader.GetString(1);
                    if (!string.IsNullOrWhiteSpace(key))
                    {
                        oldThumb = key;
                    }
                }
            }

            await EnsureVersionCivitIdAvailableAsync(connection, civitId, excludeId: versionId, cancellationToken);
            await EnsureFilenameAvailableAsync(connection, filename, excludeId: versionId, cancellationToken);

            await using var update = connection.CreateCommand();
            if (clearImage)
            {
                update.CommandText = $"""
                    UPDATE {TModelVersions}
                    SET {TModelVersions_Name} = $name,
                        {TModelVersions_ModelType} = $modelType,
                        {TModelVersions_TriggerWords} = $triggerWords,
                        {TModelVersions_Filename} = $filename,
                        {TModelVersions_CivitAIId} = $civitId,
                        {TModelVersions_CivitAIURL} = $civitUrl,
                        {TModelVersions_ReleaseDate} = $releaseDate,
                        {TModelVersions_ImageStorageKey} = NULL,
                        {TModelVersions_ThumbnailStorageKey} = NULL
                    WHERE {TModelVersions_Id} = $versionId
                      AND {TModelVersions_ModelId} = $modelId
                    """;
            }
            else
            {
                update.CommandText = $"""
                    UPDATE {TModelVersions}
                    SET {TModelVersions_Name} = $name,
                        {TModelVersions_ModelType} = $modelType,
                        {TModelVersions_TriggerWords} = $triggerWords,
                        {TModelVersions_Filename} = $filename,
                        {TModelVersions_CivitAIId} = $civitId,
                        {TModelVersions_CivitAIURL} = $civitUrl,
                        {TModelVersions_ReleaseDate} = $releaseDate
                    WHERE {TModelVersions_Id} = $versionId
                      AND {TModelVersions_ModelId} = $modelId
                    """;
            }

            update.Parameters.AddWithValue("$name", name);
            update.Parameters.AddWithValue("$modelType", modelType);
            update.Parameters.AddWithValue("$triggerWords", SqliteHelper.DbNullIfWhiteSpace(triggerWords));
            update.Parameters.AddWithValue("$filename", filename);
            update.Parameters.AddWithValue("$civitId", SqliteHelper.DbNullIfNull(civitId));
            update.Parameters.AddWithValue("$civitUrl", SqliteHelper.DbNullIfWhiteSpace(civitUrl));
            update.Parameters.AddWithValue("$releaseDate", SqliteHelper.DbNullIfWhiteSpace(releaseDate));
            update.Parameters.AddWithValue("$versionId", versionId);
            update.Parameters.AddWithValue("$modelId", modelId);
            try
            {
                await update.ExecuteNonQueryAsync(cancellationToken);
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
            {
                throw new ServerException(
                    ErrorCode.ModelVersionFilenameOccupied,
                    "Another model version already uses that filename.",
                    StatusCodes.Status409Conflict);
            }

            if (clearImage)
            {
                var keysToDelete = new List<string>(2);
                if (!string.IsNullOrWhiteSpace(oldImage))
                {
                    keysToDelete.Add(oldImage);
                }

                if (!string.IsNullOrWhiteSpace(oldThumb))
                {
                    keysToDelete.Add(oldThumb);
                }

                await DeleteSeaweedKeysBestEffortAsync(keysToDelete, cancellationToken);
            }
        }

        public async Task DeleteVersionAsync(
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

            await EnsureManualModelAsync(connection, modelId, cancellationToken);

            string? imageKey = null;
            string? thumbKey = null;
            await using (var read = connection.CreateCommand())
            {
                read.CommandText = $"""
                    SELECT {TModelVersions_ImageStorageKey}, {TModelVersions_ThumbnailStorageKey}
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

                if (!reader.IsDBNull(0))
                {
                    var key = reader.GetString(0);
                    if (!string.IsNullOrWhiteSpace(key))
                    {
                        imageKey = key;
                    }
                }

                if (!reader.IsDBNull(1))
                {
                    var key = reader.GetString(1);
                    if (!string.IsNullOrWhiteSpace(key))
                    {
                        thumbKey = key;
                    }
                }
            }

            await using (var delete = connection.CreateCommand())
            {
                delete.CommandText = $"""
                    DELETE FROM {TModelVersions}
                    WHERE {TModelVersions_Id} = $versionId
                      AND {TModelVersions_ModelId} = $modelId
                    """;
                delete.Parameters.AddWithValue("$versionId", versionId);
                delete.Parameters.AddWithValue("$modelId", modelId);
                await delete.ExecuteNonQueryAsync(cancellationToken);
            }

            var keysToDelete = new List<string>(2);
            if (!string.IsNullOrWhiteSpace(imageKey))
            {
                keysToDelete.Add(imageKey);
            }

            if (!string.IsNullOrWhiteSpace(thumbKey))
            {
                keysToDelete.Add(thumbKey);
            }

            await DeleteSeaweedKeysBestEffortAsync(keysToDelete, cancellationToken);
        }

        public Task<ModelVersionViewModel> UploadVersionThumbnailAsync(
            long modelId,
            long versionId,
            IFormFile? file,
            CancellationToken cancellationToken)
            => UploadVersionImageAsync(modelId, versionId, file, cancellationToken);

        public async Task<ModelVersionViewModel> UploadVersionImageAsync(
            long modelId,
            long versionId,
            IFormFile? file,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(modelId) || !CommonValidator.IsIdValid(versionId))
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "Model or version id is invalid.",
                    StatusCodes.Status400BadRequest);
            }

            if (file is null || file.Length <= 0)
            {
                throw new ServerException(
                    ErrorCode.ModelImageInvalid,
                    "An image file is required.",
                    StatusCodes.Status400BadRequest);
            }

            var contentType = (file.ContentType ?? string.Empty).Trim().ToLowerInvariant();
            if (!contentType.StartsWith("image/", StringComparison.Ordinal))
            {
                throw new ServerException(
                    ErrorCode.ModelImageInvalid,
                    "Model version images must be image content types.",
                    StatusCodes.Status400BadRequest);
            }

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);
            await EnsureManualModelAsync(connection, modelId, cancellationToken);

            await using var source = file.OpenReadStream();
            await StoreVersionImageFromStreamCoreAsync(
                connection,
                modelId,
                versionId,
                source,
                cancellationToken);

            return await _queries.GetVersionAsync(modelId, versionId, cancellationToken);
        }

        /// <summary>
        /// Store an image stream as the version image + WebP thumbnail in SeaweedFS.
        /// Non-image bytes are rejected. Failures after identify throw; caller may leave keys null.
        /// </summary>
        public async Task SetVersionImageFromStreamAsync(
            long modelId,
            long versionId,
            Stream imageStream,
            CancellationToken cancellationToken,
            bool allowCivitAiImport = false)
        {
            if (!CommonValidator.IsIdValid(modelId) || !CommonValidator.IsIdValid(versionId))
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "Model or version id is invalid.",
                    StatusCodes.Status400BadRequest);
            }

            if (imageStream is null || !imageStream.CanRead)
            {
                throw new ServerException(
                    ErrorCode.ModelImageInvalid,
                    "Image stream is required.",
                    StatusCodes.Status400BadRequest);
            }

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);
            if (!allowCivitAiImport)
            {
                await EnsureManualModelAsync(connection, modelId, cancellationToken);
            }

            await StoreVersionImageFromStreamCoreAsync(
                connection,
                modelId,
                versionId,
                imageStream,
                cancellationToken);
        }

        public Task SetVersionThumbnailFromStreamAsync(
            long modelId,
            long versionId,
            Stream imageStream,
            CancellationToken cancellationToken)
            => SetVersionImageFromStreamAsync(modelId, versionId, imageStream, cancellationToken);

        private readonly record struct ModelImageKeyPair(string ImageKey, string ThumbnailKey);

        private async Task StoreVersionImageFromStreamCoreAsync(
            SqliteConnection connection,
            long modelId,
            long versionId,
            Stream imageStream,
            CancellationToken cancellationToken)
        {
            string? oldImage = null;
            string? oldThumb = null;
            await using (var read = connection.CreateCommand())
            {
                read.CommandText = $"""
                    SELECT {TModelVersions_ImageStorageKey}, {TModelVersions_ThumbnailStorageKey}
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

                if (!reader.IsDBNull(0))
                {
                    var key = reader.GetString(0);
                    if (!string.IsNullOrWhiteSpace(key))
                    {
                        oldImage = key;
                    }
                }

                if (!reader.IsDBNull(1))
                {
                    var key = reader.GetString(1);
                    if (!string.IsNullOrWhiteSpace(key))
                    {
                        oldThumb = key;
                    }
                }
            }

            if (imageStream.CanSeek)
            {
                imageStream.Position = 0;
            }

            ImageInfo info;
            try
            {
                info = await Image.IdentifyAsync(imageStream, cancellationToken)
                    ?? throw new ServerException(
                        ErrorCode.ModelImageInvalid,
                        "Could not read the model version image.",
                        StatusCodes.Status400BadRequest);
            }
            catch (ServerException)
            {
                throw;
            }
            catch (Exception)
            {
                throw new ServerException(
                    ErrorCode.ModelImageInvalid,
                    "Model version image must be a valid image file.",
                    StatusCodes.Status400BadRequest);
            }

            if (imageStream.CanSeek)
            {
                imageStream.Position = 0;
            }

            await using var thumbnail = await _thumbnailGenerator.GenerateThumbnailForImageAsync(
                imageStream,
                info.Width,
                info.Height,
                cancellationToken);

            if (imageStream.CanSeek)
            {
                imageStream.Position = 0;
            }

            var storageKeys = await BuildModelImageKeysAsync(cancellationToken);

            await _seaweedFSClient.UploadAsync(imageStream, storageKeys.ImageKey, cancellationToken);
            thumbnail.Position = 0;
            await _seaweedFSClient.UploadAsync(thumbnail, storageKeys.ThumbnailKey, cancellationToken);

            await using (var update = connection.CreateCommand())
            {
                update.CommandText = $"""
                    UPDATE {TModelVersions}
                    SET {TModelVersions_ImageStorageKey} = $image,
                        {TModelVersions_ThumbnailStorageKey} = $thumb
                    WHERE {TModelVersions_Id} = $versionId
                      AND {TModelVersions_ModelId} = $modelId
                    """;
                update.Parameters.AddWithValue("$image", storageKeys.ImageKey);
                update.Parameters.AddWithValue("$thumb", storageKeys.ThumbnailKey);
                update.Parameters.AddWithValue("$versionId", versionId);
                update.Parameters.AddWithValue("$modelId", modelId);
                await update.ExecuteNonQueryAsync(cancellationToken);
            }

            var keysToDelete = new List<string>(2);
            if (!string.IsNullOrWhiteSpace(oldImage)
                && !string.Equals(oldImage, storageKeys.ImageKey, StringComparison.Ordinal))
            {
                keysToDelete.Add(oldImage);
            }

            if (!string.IsNullOrWhiteSpace(oldThumb)
                && !string.Equals(oldThumb, storageKeys.ThumbnailKey, StringComparison.Ordinal))
            {
                keysToDelete.Add(oldThumb);
            }

            await DeleteSeaweedKeysBestEffortAsync(keysToDelete, cancellationToken);
        }

        private async Task<ModelImageKeyPair> BuildModelImageKeysAsync(CancellationToken cancellationToken)
        {
            await _storageDirLock.WaitAsync(cancellationToken);
            try
            {
                if (_cachedModelImageCount < 0 || _cachedModelThumbCount < 0)
                {
                    await RefreshModelDirCacheAsync(cancellationToken);
                }

                var imageActiveDir = _cachedModelImageDir;
                var thumbnailActiveDir = _cachedModelThumbDir;
                var dirNamesChanged = false;

                if (_cachedModelImageCount > MaxFilesPerDir)
                {
                    imageActiveDir = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    _cachedModelImageDir = imageActiveDir;
                    _cachedModelImageCount = 0;
                    dirNamesChanged = true;
                }

                if (_cachedModelThumbCount > MaxFilesPerDir)
                {
                    thumbnailActiveDir = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    _cachedModelThumbDir = thumbnailActiveDir;
                    _cachedModelThumbCount = 0;
                    dirNamesChanged = true;
                }

                if (dirNamesChanged)
                {
                    await PersistModelDirectoriesAsync(imageActiveDir, thumbnailActiveDir, cancellationToken);
                }

                _cachedModelImageCount++;
                _cachedModelThumbCount++;

                return new ModelImageKeyPair(
                    StorageKeyNaming.BuildKey(ModelImageDirName, imageActiveDir, "a"),
                    StorageKeyNaming.BuildKey(ModelThumbnailDirName, thumbnailActiveDir, "t"));
            }
            finally
            {
                _storageDirLock.Release();
            }
        }

        private async Task RefreshModelDirCacheAsync(CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT {TSeaweedFS_ActiveModelImageDirectory}, {TSeaweedFS_ActiveModelThumbnailDirectory}
                FROM {TSeaweedFS}
                WHERE {TSeaweedFS_Id} = 1
                """;

            await using var reader = await read.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                throw new ServerException(
                    ErrorCode.SeaweedFilerUnavailable,
                    "Seaweed model image directory state is missing.",
                    StatusCodes.Status503ServiceUnavailable);
            }

            var imageActiveDir = reader.GetInt64(0);
            var thumbnailActiveDir = reader.GetInt64(1);
            await reader.CloseAsync();

            var imageCountTask = _seaweedFSClient.GetFileCountAsync(
                $"{ModelImageDirName}/{imageActiveDir}",
                cancellationToken);
            var thumbCountTask = _seaweedFSClient.GetFileCountAsync(
                $"{ModelThumbnailDirName}/{thumbnailActiveDir}",
                cancellationToken);

            _cachedModelImageDir = imageActiveDir;
            _cachedModelThumbDir = thumbnailActiveDir;
            _cachedModelImageCount = await imageCountTask;
            _cachedModelThumbCount = await thumbCountTask;
        }

        private async Task PersistModelDirectoriesAsync(
            long imageActiveDir,
            long thumbnailActiveDir,
            CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var update = connection.CreateCommand();
            update.CommandText = $"""
                UPDATE {TSeaweedFS}
                SET {TSeaweedFS_ActiveModelImageDirectory} = $imageDir,
                    {TSeaweedFS_ActiveModelThumbnailDirectory} = $thumbnailDir
                WHERE {TSeaweedFS_Id} = 1
                """;
            update.Parameters.AddWithValue("$imageDir", imageActiveDir);
            update.Parameters.AddWithValue("$thumbnailDir", thumbnailActiveDir);
            await update.ExecuteNonQueryAsync(cancellationToken);
        }

        private async Task DeleteSeaweedKeysBestEffortAsync(
            IEnumerable<string> keys,
            CancellationToken cancellationToken)
        {
            var tasks = keys
                .Where(k => !string.IsNullOrWhiteSpace(k))
                .Select(k => TryDeleteSeaweedKeyAsync(k, cancellationToken))
                .ToList();
            if (tasks.Count > 0)
            {
                await Task.WhenAll(tasks);
            }
        }

        private async Task TryDeleteSeaweedKeyAsync(string storageKey, CancellationToken cancellationToken)
        {
            try
            {
                var deleted = await _seaweedFSClient.DeleteAsync(storageKey, cancellationToken);
                if (!deleted)
                {
                    _logger.LogWarning(
                        "Seaweed filer did not confirm delete for model thumb {StorageKey}.",
                        storageKey);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Failed to delete Seaweed model thumb {StorageKey} after DB delete succeeded.",
                    storageKey);
            }
        }

        private static void ThrowIfCivitAiLocked(long? civitAiId)
        {
            if (civitAiId is not null)
            {
                throw new ServerException(
                    ErrorCode.ModelCivitAiLocked,
                    "This model was imported from CivitAI; version edits are locked.",
                    StatusCodes.Status400BadRequest);
            }
        }

        private static async Task EnsureManualModelAsync(
            SqliteConnection connection,
            long modelId,
            CancellationToken cancellationToken)
        {
            var civitId = await ReadModelCivitIdAsync(connection, modelId, cancellationToken);
            ThrowIfCivitAiLocked(civitId);
        }

        private static async Task<long?> ReadModelCivitIdAsync(
            SqliteConnection connection,
            long modelId,
            CancellationToken cancellationToken)
        {
            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT {TModels_CivitAIId}
                FROM {TModels}
                WHERE {TModels_Id} = $id
                """;
            read.Parameters.AddWithValue("$id", modelId);
            var value = await read.ExecuteScalarAsync(cancellationToken);
            if (value is null || value is DBNull)
            {
                return null;
            }

            return Convert.ToInt64(value);
        }

        private static async Task EnsureModelExistsAsync(
            SqliteConnection connection,
            long id,
            CancellationToken cancellationToken)
        {
            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT 1 FROM {TModels} WHERE {TModels_Id} = $id
                """;
            read.Parameters.AddWithValue("$id", id);
            var found = await read.ExecuteScalarAsync(cancellationToken);
            if (found is null || found is DBNull)
            {
                throw new ServerException(
                    ErrorCode.ModelNotFound,
                    "Model is not found.",
                    StatusCodes.Status404NotFound);
            }
        }

        private static async Task EnsureModelNameAvailableAsync(
            SqliteConnection connection,
            string name,
            long? excludeId,
            CancellationToken cancellationToken)
        {
            await using var read = connection.CreateCommand();
            read.CommandText = excludeId is null
                ? $"""
                    SELECT {TModels_Id} FROM {TModels}
                    WHERE {TModels_Name} = $name COLLATE NOCASE
                    LIMIT 1
                    """
                : $"""
                    SELECT {TModels_Id} FROM {TModels}
                    WHERE {TModels_Name} = $name COLLATE NOCASE
                      AND {TModels_Id} <> $excludeId
                    LIMIT 1
                    """;
            read.Parameters.AddWithValue("$name", name);
            if (excludeId is not null)
            {
                read.Parameters.AddWithValue("$excludeId", excludeId.Value);
            }

            var occupied = await read.ExecuteScalarAsync(cancellationToken);
            if (occupied is not null && occupied is not DBNull)
            {
                throw new ServerException(
                    ErrorCode.ModelNameOccupied,
                    "A model with that name already exists.",
                    StatusCodes.Status409Conflict);
            }
        }

        private static async Task EnsureModelCivitIdAvailableAsync(
            SqliteConnection connection,
            long? civitId,
            long? excludeId,
            CancellationToken cancellationToken)
        {
            if (civitId is null)
            {
                return;
            }

            await using var read = connection.CreateCommand();
            read.CommandText = excludeId is null
                ? $"""
                    SELECT {TModels_Id} FROM {TModels}
                    WHERE {TModels_CivitAIId} = $civitId
                    LIMIT 1
                    """
                : $"""
                    SELECT {TModels_Id} FROM {TModels}
                    WHERE {TModels_CivitAIId} = $civitId
                      AND {TModels_Id} <> $excludeId
                    LIMIT 1
                    """;
            read.Parameters.AddWithValue("$civitId", civitId.Value);
            if (excludeId is not null)
            {
                read.Parameters.AddWithValue("$excludeId", excludeId.Value);
            }

            var occupied = await read.ExecuteScalarAsync(cancellationToken);
            if (occupied is not null && occupied is not DBNull)
            {
                throw new ServerException(
                    ErrorCode.ModelCivitAiIdOccupied,
                    "Another model already uses that CivitAI id.",
                    StatusCodes.Status409Conflict);
            }
        }

        private static async Task EnsureVersionCivitIdAvailableAsync(
            SqliteConnection connection,
            long? civitId,
            long? excludeId,
            CancellationToken cancellationToken)
        {
            if (civitId is null)
            {
                return;
            }

            await using var read = connection.CreateCommand();
            read.CommandText = excludeId is null
                ? $"""
                    SELECT {TModelVersions_Id} FROM {TModelVersions}
                    WHERE {TModelVersions_CivitAIId} = $civitId
                    LIMIT 1
                    """
                : $"""
                    SELECT {TModelVersions_Id} FROM {TModelVersions}
                    WHERE {TModelVersions_CivitAIId} = $civitId
                      AND {TModelVersions_Id} <> $excludeId
                    LIMIT 1
                    """;
            read.Parameters.AddWithValue("$civitId", civitId.Value);
            if (excludeId is not null)
            {
                read.Parameters.AddWithValue("$excludeId", excludeId.Value);
            }

            var occupied = await read.ExecuteScalarAsync(cancellationToken);
            if (occupied is not null && occupied is not DBNull)
            {
                throw new ServerException(
                    ErrorCode.ModelVersionCivitAiIdOccupied,
                    "Another model version already uses that CivitAI id.",
                    StatusCodes.Status409Conflict);
            }
        }

        private static async Task EnsureFilenameAvailableAsync(
            SqliteConnection connection,
            string filename,
            long? excludeId,
            CancellationToken cancellationToken)
        {
            await using var read = connection.CreateCommand();
            read.CommandText = excludeId is null
                ? $"""
                    SELECT {TModelVersions_Id} FROM {TModelVersions}
                    WHERE {TModelVersions_Filename} = $filename COLLATE NOCASE
                    LIMIT 1
                    """
                : $"""
                    SELECT {TModelVersions_Id} FROM {TModelVersions}
                    WHERE {TModelVersions_Filename} = $filename COLLATE NOCASE
                      AND {TModelVersions_Id} <> $excludeId
                    LIMIT 1
                    """;
            read.Parameters.AddWithValue("$filename", filename);
            if (excludeId is not null)
            {
                read.Parameters.AddWithValue("$excludeId", excludeId.Value);
            }

            var occupied = await read.ExecuteScalarAsync(cancellationToken);
            if (occupied is not null && occupied is not DBNull)
            {
                throw new ServerException(
                    ErrorCode.ModelVersionFilenameOccupied,
                    "Another model version already uses that filename.",
                    StatusCodes.Status409Conflict);
            }
        }

        private static string ValidateModelName(string? name)
        {
            var trimmed = (name ?? string.Empty).Trim();
            if (trimmed.Length is < 1 or > 200)
            {
                throw new ServerException(
                    ErrorCode.ModelNameInvalid,
                    "Model name must be 1–200 characters.",
                    StatusCodes.Status400BadRequest);
            }

            return trimmed;
        }

        private static string ValidateVersionName(string? name)
        {
            var trimmed = (name ?? string.Empty).Trim();
            if (trimmed.Length is < 1 or > 200)
            {
                throw new ServerException(
                    ErrorCode.ModelVersionNameInvalid,
                    "Version name must be 1–200 characters.",
                    StatusCodes.Status400BadRequest);
            }

            return trimmed;
        }

        private static string ValidateFilename(string? filename)
        {
            var trimmed = (filename ?? string.Empty).Trim();
            if (trimmed.Length is < 1 or > 500)
            {
                throw new ServerException(
                    ErrorCode.ModelVersionFilenameInvalid,
                    "Filename is required (metadata only, 1–500 characters).",
                    StatusCodes.Status400BadRequest);
            }

            return trimmed;
        }

        private static string? NormalizeOptionalText(string? value)
        {
            var trimmed = value?.Trim();
            return string.IsNullOrWhiteSpace(trimmed) ? null : trimmed;
        }

        private static long? NormalizeOptionalId(long? value)
            => value is > 0 ? value : null;

        private static string? NormalizeReleaseDate(string? value)
        {
            var trimmed = value?.Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                return null;
            }

            if (DateTimeOffset.TryParse(
                    trimmed,
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal,
                    out var dto))
            {
                return dto.UtcDateTime.ToString("o", System.Globalization.CultureInfo.InvariantCulture);
            }

            // Allow storing opaque strings from future CivitAI fields if parse fails?
            // Prefer strict ISO for sortability.
            throw new ServerException(
                ErrorCode.ModelVersionReleaseDateInvalid,
                "ReleaseDate must be a valid date/time (ISO-8601 preferred).",
                StatusCodes.Status400BadRequest);
        }
    }
}
