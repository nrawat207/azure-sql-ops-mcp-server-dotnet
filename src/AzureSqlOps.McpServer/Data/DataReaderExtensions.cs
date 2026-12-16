using System.Data.Common;

namespace AzureSqlOps.McpServer.Data;

internal static class DataReaderExtensions
{
    public static string? GetNullableString(this DbDataReader reader, string column) =>
        reader.IsDBNull(reader.GetOrdinal(column)) ? null : Convert.ToString(reader.GetValue(reader.GetOrdinal(column)));

    public static long GetInt64OrZero(this DbDataReader reader, string column) =>
        reader.IsDBNull(reader.GetOrdinal(column)) ? 0 : Convert.ToInt64(reader.GetValue(reader.GetOrdinal(column)));

    public static long? GetNullableInt64(this DbDataReader reader, string column) =>
        reader.IsDBNull(reader.GetOrdinal(column)) ? null : Convert.ToInt64(reader.GetValue(reader.GetOrdinal(column)));

    public static double GetDoubleOrZero(this DbDataReader reader, string column) =>
        reader.IsDBNull(reader.GetOrdinal(column)) ? 0 : Convert.ToDouble(reader.GetValue(reader.GetOrdinal(column)));

    public static double? GetNullableDouble(this DbDataReader reader, string column) =>
        reader.IsDBNull(reader.GetOrdinal(column)) ? null : Convert.ToDouble(reader.GetValue(reader.GetOrdinal(column)));

    public static DateTime? GetNullableDateTime(this DbDataReader reader, string column) =>
        reader.IsDBNull(reader.GetOrdinal(column)) ? null : Convert.ToDateTime(reader.GetValue(reader.GetOrdinal(column)));
}
