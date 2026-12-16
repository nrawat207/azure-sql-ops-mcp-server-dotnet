using AzureSqlOps.McpServer.Models;
using AzureSqlOps.McpServer.Services;

namespace AzureSqlOps.McpServer.Tests;

public class HealthAndRecommendationTests
{
    private static readonly SessionSummary NoBlocking = new(UserSessions: 1, ActiveRequests: 0, BlockedRequests: 0);

    [Fact]
    public void HealthWarnings_flags_cpu_at_threshold_and_memory_only_at_its_higher_threshold()
    {
        var samples = new[]
        {
            new ResourceSample(DateTimeOffset.UtcNow, 80, 10, 10, 89.9, 10, 10, null),
        };

        var warnings = HealthWarnings.Evaluate(samples, NoBlocking);

        Assert.Single(warnings);
        Assert.StartsWith("CPU peaked", warnings[0]);
    }

    [Fact]
    public void HealthWarnings_reports_blocked_requests()
    {
        var warnings = HealthWarnings.Evaluate([], new SessionSummary(1, 2, 3));

        Assert.Single(warnings);
        Assert.Contains("3 request(s)", warnings[0]);
    }

    [Theory]
    [InlineData(30.01, "REBUILD")]
    [InlineData(30.0, "REORGANIZE")]
    [InlineData(5.0, "REORGANIZE")]
    [InlineData(4.99, "NONE")]
    public void RecommendAction_uses_the_documented_fragmentation_thresholds(double fragmentation, string expected)
    {
        Assert.Equal(expected, SqlDiagnosticsService.RecommendAction(fragmentation));
    }
}
