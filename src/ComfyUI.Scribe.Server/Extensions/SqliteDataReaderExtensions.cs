using Microsoft.Data.Sqlite;

namespace ComfyUI.Scribe.Server
{
    public static class SqliteDataReaderExtensions
    {
        public static string GetCSharpString(this SqliteDataReader reader, int ordinal)
        {
            return reader.IsDBNull(ordinal)
                ? string.Empty
                : reader.GetString(ordinal);
        }
    }
}