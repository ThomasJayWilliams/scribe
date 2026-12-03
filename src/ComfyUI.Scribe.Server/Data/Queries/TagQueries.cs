using Microsoft.Data.Sqlite;
using System.Text;
using static ComfyUI.Scribe.Server.DataConstants;

namespace ComfyUI.Scribe.Server
{
    public sealed class TagQueries
    {
        private readonly string _connectionString;

        public TagQueries(ScribeDBOptions options)
        {
            _connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = options.DatabasePath,
                Mode = SqliteOpenMode.ReadWriteCreate,
                ForeignKeys = true
            }.ConnectionString;
        }

        public async Task<PagedResponse<TagViewModel>> GetAsync(TagGetRequest request, CancellationToken token)
        {
            await using var connection = new SqliteConnection(_connectionString);

            await connection.OpenAsync(token);

            await using var fetch = connection.CreateCommand();

            var queryBuilder = new StringBuilder();

            queryBuilder.Append("SELECT " + TTags_Id + ", " + TTags_Name + ", " + TTags_Color + " ");
            queryBuilder.Append(", (SELECT COUNT(1) FROM " + TTags + ") AS TotalCount ");
            queryBuilder.Append("FROM " + TTags + " ");

            if (!string.IsNullOrWhiteSpace(request.Name))
            {
                queryBuilder.Append("WHERE " + TTags_Name + " COLLATE NOCASE LIKE $name ESCAPE '\\' ");
                fetch.Parameters.AddWithValue("$name", $"%{request.Name}%");
            }

            queryBuilder.Append("ORDER BY " + TTags_Name + " ");
            queryBuilder.Append("LIMIT " + request.PageSize + " ");
            queryBuilder.Append("OFFSET $offset");

            fetch.CommandText = queryBuilder.ToString();

            var offset = request.PageSize * (request.PageNumber - 1);
            fetch.Parameters.AddWithValue("$offset", offset);

            var items = new List<TagViewModel>();
            var totalCount = 0;
            var reader = await fetch.ExecuteReaderAsync(token);

            while (await reader.ReadAsync(token))
            {
                items.Add(new TagViewModel
                {
                    Id = reader.GetInt64(0),
                    Name = reader.GetCSharpString(1),
                    Color = reader.GetCSharpString(2)
                });
                totalCount = reader.GetInt32(3);
            }

            return new PagedResponse<TagViewModel>
            {
                Items = items,
                TotalCount = totalCount
            };
        }
    }
}
