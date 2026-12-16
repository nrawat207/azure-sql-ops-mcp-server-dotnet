using AzureSqlOps.McpServer.Models;

namespace AzureSqlOps.McpServer.Services;

public static class HealthWarnings
{
    private const double HighThresholdPercent = 80;
    private const double MemoryThresholdPercent = 90;

    public static IReadOnlyList<string> Evaluate(IReadOnlyList<ResourceSample> samples, SessionSummary sessions)
    {
        var warnings = new List<string>();

        if (samples.Count > 0)
        {
            Check(warnings, "CPU", samples.Max(s => s.AvgCpuPercent), HighThresholdPercent);
            Check(warnings, "Data IO", samples.Max(s => s.AvgDataIoPercent), HighThresholdPercent);
            Check(warnings, "Log write", samples.Max(s => s.AvgLogWritePercent), HighThresholdPercent);
            Check(warnings, "Memory", samples.Max(s => s.AvgMemoryPercent), MemoryThresholdPercent);
            Check(warnings, "Worker", samples.Max(s => s.MaxWorkerPercent), HighThresholdPercent);
            Check(warnings, "Session", samples.Max(s => s.MaxSessionPercent), HighThresholdPercent);
        }

        if (sessions.BlockedRequests > 0)
        {
            warnings.Add($"{sessions.BlockedRequests} request(s) are currently blocked.");
        }

        return warnings;
    }

    private static void Check(List<string> warnings, string metric, double? peak, double threshold)
    {
        if (peak is { } value && value >= threshold)
        {
            warnings.Add($"{metric} peaked at {value:0.0}% (threshold {threshold:0}%).");
        }
    }
}
