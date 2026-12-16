using System.Data;
using System.Data.Common;

namespace AzureSqlOps.McpServer.Data;

public sealed record QueryParameter(string Name, SqlDbType SqlType, object? Value);

public sealed record DiagnosticQuery(string Name, string Sql, IReadOnlyList<QueryParameter> Parameters);

public interface ISqlQueryExecutor
{
    Task<IReadOnlyList<T>> QueryAsync<T>(
        DiagnosticQuery query,
        Func<DbDataReader, T> map,
        CancellationToken cancellationToken = default);
}
