using System.Text;
using Microsoft.Data.Sqlite;
using static Scribe.Server.DataConstants;

namespace Scribe.Server
{
    public sealed class ProjectQueries
    {
        private readonly string _connectionString;

        // Shared projection for list + detail (role/member counts stay consistent).
        private static readonly string ProjectSelectColumns = $"""
            p.{TProjects_Id},
                p.{TProjects_Name},
                p.{TProjects_Description},
                p.{TProjects_IsFinished},
                p.{TProjects_CreatedAt},
                p.{TProjects_UpdatedAt},
                (SELECT COUNT(*) FROM {TProjectAssets} AS pa
                    WHERE pa.{TProjectAssets_ProjectId} = p.{TProjects_Id}) AS AssetCount,
                (SELECT COUNT(*) FROM {TProjectAssets} AS pa
                    WHERE pa.{TProjectAssets_ProjectId} = p.{TProjects_Id}
                      AND pa.{TProjectAssets_Role} = '{ProjectAssetRole_Source}') AS SourceAssetCount,
                (SELECT COUNT(*) FROM {TProjectAssets} AS pa
                    WHERE pa.{TProjectAssets_ProjectId} = p.{TProjects_Id}
                      AND pa.{TProjectAssets_Role} = '{ProjectAssetRole_Output}') AS OutputAssetCount,
                (SELECT COUNT(*) FROM {TProjectWorkflows} AS pw
                    WHERE pw.{TProjectWorkflows_ProjectId} = p.{TProjects_Id}) AS WorkflowCount,
                (SELECT COUNT(*) FROM {TProjectPipelines} AS pp
                    WHERE pp.{TProjectPipelines_ProjectId} = p.{TProjects_Id}) AS PipelineCount,
                (SELECT COUNT(*) FROM {TProjectJobs} AS pj
                    WHERE pj.{TProjectJobs_ProjectId} = p.{TProjects_Id}) AS JobCount
            """;

        public ProjectQueries(ScribeDBOptions options)
        {
            _connectionString = SqliteHelper.BuildConnectionString(options.DatabasePath);
        }

        public async Task<PagedResponse<ProjectShortViewModel>> ListAsync(
            ProjectListRequest request,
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
                SELECT {ProjectSelectColumns},
                    COUNT(*) OVER() AS TotalCount
                FROM {TProjects} AS p
                """);

            var where = new List<string>();
            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                where.Add($"""
                    (p.{TProjects_Name} LIKE $likeSearch
                     OR IFNULL(p.{TProjects_Description}, '') LIKE $likeSearch)
                    """);
                read.Parameters.AddWithValue("$likeSearch", "%" + request.Search.Trim() + "%");
            }

            if (request.Finished is bool finished)
            {
                where.Add($"p.{TProjects_IsFinished} = $finished");
                read.Parameters.AddWithValue("$finished", finished ? 1 : 0);
            }

            if (where.Count > 0)
            {
                sql.Append(" WHERE ").Append(string.Join(" AND ", where));
            }

            sql.Append($"""
                 ORDER BY p.{TProjects_CreatedAt} DESC, p.{TProjects_Id} DESC
                LIMIT $pageSize OFFSET $offset
                """);
            read.Parameters.AddWithValue("$pageSize", pageSize);
            read.Parameters.AddWithValue("$offset", offset);
            read.CommandText = sql.ToString();

            var items = new List<ProjectShortViewModel>();
            var totalCount = 0;
            await using var reader = await read.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                items.Add(MapShort(reader));
                totalCount = reader.GetInt32(12);
            }

            return new PagedResponse<ProjectShortViewModel>
            {
                Items = items,
                TotalCount = totalCount
            };
        }

        public async Task<ProjectViewModel> GetByIdAsync(long id, CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "Project id is invalid.",
                    StatusCodes.Status400BadRequest);
            }

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();
            // ProjectSelectColumns / table names are DataConstants only (not user input).
            var sql = new StringBuilder();
            sql.Append("SELECT ").Append(ProjectSelectColumns)
                .Append(" FROM ").Append(TProjects).Append(" AS p")
                .Append(" WHERE p.").Append(TProjects_Id).Append(" = $id");
            read.CommandText = sql.ToString();
            read.Parameters.AddWithValue("$id", id);

            await using var reader = await read.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                throw new ServerException(
                    ErrorCode.ProjectNotFound,
                    "Project is not found.",
                    StatusCodes.Status404NotFound);
            }

            return MapDetail(reader);
        }

        private static ProjectShortViewModel MapShort(SqliteDataReader reader)
        {
            return new ProjectShortViewModel
            {
                Id = reader.GetInt64(0),
                Name = reader.GetString(1),
                Description = reader.IsDBNull(2) ? null : reader.GetString(2),
                IsFinished = reader.GetInt16(3) > 0,
                CreatedAt = reader.GetInt64(4),
                UpdatedAt = reader.GetInt64(5),
                AssetCount = reader.GetInt32(6),
                SourceAssetCount = reader.GetInt32(7),
                OutputAssetCount = reader.GetInt32(8),
                WorkflowCount = reader.GetInt32(9),
                PipelineCount = reader.GetInt32(10),
                JobCount = reader.GetInt32(11)
            };
        }

        private static ProjectViewModel MapDetail(SqliteDataReader reader)
        {
            var shortVm = MapShort(reader);
            return new ProjectViewModel
            {
                Id = shortVm.Id,
                Name = shortVm.Name,
                Description = shortVm.Description,
                IsFinished = shortVm.IsFinished,
                CreatedAt = shortVm.CreatedAt,
                UpdatedAt = shortVm.UpdatedAt,
                AssetCount = shortVm.AssetCount,
                SourceAssetCount = shortVm.SourceAssetCount,
                OutputAssetCount = shortVm.OutputAssetCount,
                WorkflowCount = shortVm.WorkflowCount,
                PipelineCount = shortVm.PipelineCount,
                JobCount = shortVm.JobCount
            };
        }
    }
}
