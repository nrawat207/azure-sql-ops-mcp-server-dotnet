using System.ComponentModel;
using AzureSqlOps.McpServer.Serialization;
using AzureSqlOps.McpServer.Services;
using AzureSqlOps.McpServer.Validation;
using ModelContextProtocol.Server;

namespace AzureSqlOps.McpServer.Tools;

[McpServerToolType]
public sealed class SqlDiagnosticTools(ISqlDiagnosticsService diagnostics)
{
    [McpServerTool(Name = "get_slow_queries", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [Description("Returns the top cached slow queries from sys.dm_exec_query_stats and currently long-running requests from sys.dm_exec_requests. Read-only.")]
    public async Task<string> GetSlowQueries(
        [Description("Number of rows to return, clamped to 1-50. Defaults to 10.")]
        int topN = DiagnosticBounds.SlowQueryTopNDefault,
        [Description("Minimum total elapsed time in milliseconds, clamped to 0-86400000. Defaults to 1000.")]
        long minElapsedMs = DiagnosticBounds.MinElapsedMsDefault,
        [Description("Sort order: total_elapsed, avg_elapsed, or total_cpu. Defaults to total_elapsed.")]
        string? orderBy = null,
        CancellationToken cancellationToken = default)
    {
        var report = await diagnostics.GetSlowQueriesAsync(topN, minElapsedMs, orderBy, cancellationToken);
        return McpJson.Serialize(report);
    }

    [McpServerTool(Name = "check_index_fragmentation", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [Description("Reports index fragmentation from sys.dm_db_index_physical_stats (LIMITED mode) with recommended REORGANIZE or REBUILD actions. Read-only; never runs maintenance.")]
    public async Task<string> CheckIndexFragmentation(
        [Description("Number of indexes to return, clamped to 1-100. Defaults to 20.")]
        int topN = DiagnosticBounds.FragmentationTopNDefault,
        [Description("Minimum page count for an index to be considered, clamped to 0-1000000. Defaults to 1000.")]
        long minPageCount = DiagnosticBounds.MinPageCountDefault,
        CancellationToken cancellationToken = default)
    {
        var report = await diagnostics.CheckIndexFragmentationAsync(topN, minPageCount, cancellationToken);
        return McpJson.Serialize(report);
    }

    [McpServerTool(Name = "inspect_resource_health", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [Description("Summarizes Azure SQL health: DTU/vCore utilization from sys.dm_db_resource_stats, top waits from sys.dm_os_wait_stats, session and blocking counts, and threshold warnings. Read-only.")]
    public async Task<string> InspectResourceHealth(
        [Description("Number of resource samples (5-minute intervals), clamped to 1-240. Defaults to 12.")]
        int sampleCount = DiagnosticBounds.ResourceSamplesDefault,
        [Description("Number of top wait types to return, clamped to 1-25. Defaults to 10.")]
        int topWaits = DiagnosticBounds.TopWaitsDefault,
        CancellationToken cancellationToken = default)
    {
        var report = await diagnostics.InspectResourceHealthAsync(sampleCount, topWaits, cancellationToken);
        return McpJson.Serialize(report);
    }
}
