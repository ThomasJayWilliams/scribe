using System.Text;
using Microsoft.Data.Sqlite;

namespace Scribe.Server
{
    /// <summary>
    /// Shared SQLite connection-string and parameter helpers for Dapper-free command paths.
    /// </summary>
    public static class SqliteHelper
    {
        /// <summary>
        /// Cap IN-clause size so caller-supplied id lists cannot expand SQL unboundedly
        /// (SQLite default variable limit is commonly 999).
        /// </summary>
        public const int MaxInClauseParameters = 999;

        public static string BuildConnectionString(string databasePath)
        {
            return new SqliteConnectionStringBuilder
            {
                DataSource = databasePath,
                Mode = SqliteOpenMode.ReadWriteCreate,
                ForeignKeys = true,
                // Shared cache + pooling reduces open cost on hot asset/tag paths.
                Cache = SqliteCacheMode.Shared,
                Pooling = true,
                DefaultTimeout = 30
            }.ConnectionString;
        }

        /// <summary>
        /// Appends <c>column IN ($p0, $p1, …)</c> and binds each id. Returns false when
        /// <paramref name="ids"/> is empty (caller should short-circuit).
        /// </summary>
        public static bool AppendInClause(
            StringBuilder sql,
            SqliteParameterCollection parameters,
            string columnSql,
            IReadOnlyList<long> ids,
            string parameterPrefix = "$id_")
        {
            if (ids.Count == 0)
            {
                return false;
            }

            if (ids.Count > MaxInClauseParameters)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(ids),
                    ids.Count,
                    $"IN clause supports at most {MaxInClauseParameters} ids.");
            }

            sql.Append(columnSql).Append(" IN (");
            for (var i = 0; i < ids.Count; i++)
            {
                if (i > 0)
                {
                    sql.Append(", ");
                }

                var name = parameterPrefix + i.ToString();
                sql.Append(name);
                parameters.AddWithValue(name, ids[i]);
            }

            sql.Append(')');
            return true;
        }

        public static object DbNullIfWhiteSpace(string? value)
            => string.IsNullOrWhiteSpace(value) ? DBNull.Value : value;

        public static object DbNullIfNull<T>(T? value) where T : struct
            => value.HasValue ? value.Value : DBNull.Value;
    }
}
