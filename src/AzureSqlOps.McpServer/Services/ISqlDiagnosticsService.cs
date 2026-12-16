using AzureSqlOps.McpServer.Models;

namespace AzureSqlOps.McpServer.Services;

public interface ISqlDiagnosticsService
{
    Task<SlowQueriesReport> GetSlowQueriesAsync(
        int topN,
        long minElapsedMs,
        string? orderBy,
        CancellationToken cancellationToken = default);

    Task<FragmentationReport> CheckIndexFragmentationAsync(
        int topN,
        long minPageCount,
        CancellationToken cancellationToken = default);

    Task<ResourceHealthReport> InspectResourceHealthAsync(
        int sampleCount,
        int topWaits,
        CancellationToken cancellationToken = default);
}
