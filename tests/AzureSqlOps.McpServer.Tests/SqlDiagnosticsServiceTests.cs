using System.Data;
using System.Data.Common;
using AzureSqlOps.McpServer.Data;
using AzureSqlOps.McpServer.Security;
using AzureSqlOps.McpServer.Services;
using AzureSqlOps.McpServer.Validation;

namespace AzureSqlOps.McpServer.Tests;

public class SqlDiagnosticsServiceTests
{
    [Fact]
    public async Task GetSlowQueriesAsync_clamps_topN_and_rejects_invalid_order_before_querying()
    {
        var executor = new RecordingExecutor();
        var service = new SqlDiagnosticsService(executor);

        await service.GetSlowQueriesAsync(topN: 10_000, minElapsedMs: 0, orderBy: "total_elapsed", CancellationToken.None);

        var top = executor.Queries[0].Parameters.Single(p => p.Name == "@topN");
        Assert.Equal(DiagnosticBounds.SlowQueryTopNMax, top.Value);

        var before = executor.Queries.Count;
        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.GetSlowQueriesAsync(topN: 5, minElapsedMs: 0, orderBy: "bogus", CancellationToken.None));
        Assert.Equal(before, executor.Queries.Count);
    }

    [Fact]
    public async Task All_issued_sql_passes_the_read_only_guard()
    {
        var executor = new RecordingExecutor();
        var service = new SqlDiagnosticsService(executor);

        await service.GetSlowQueriesAsync(5, 0, "avg_elapsed", CancellationToken.None);
        await service.CheckIndexFragmentationAsync(5, 100, CancellationToken.None);

        Assert.All(executor.Queries, q => ReadOnlyQueryGuard.EnsureReadOnly(q.Sql));
    }

    private sealed class RecordingExecutor : ISqlQueryExecutor
    {
        public List<DiagnosticQuery> Queries { get; } = [];

        public Task<IReadOnlyList<T>> QueryAsync<T>(
            DiagnosticQuery query,
            Func<DbDataReader, T> map,
            CancellationToken cancellationToken = default)
        {
            Queries.Add(query);
            IReadOnlyList<T> empty = [];
            return Task.FromResult(empty);
        }
    }
}
