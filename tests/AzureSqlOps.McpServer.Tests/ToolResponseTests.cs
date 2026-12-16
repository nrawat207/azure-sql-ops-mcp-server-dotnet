using System.Text.Json;
using AzureSqlOps.McpServer.Models;
using AzureSqlOps.McpServer.Serialization;
using AzureSqlOps.McpServer.Services;
using AzureSqlOps.McpServer.Tools;

namespace AzureSqlOps.McpServer.Tests;

public class ToolResponseTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    [Fact]
    public void Serialize_uses_camelCase_and_omits_null_values()
    {
        var report = new FragmentationReport(Now, "db", 5, 100, [], Note: null);

        using var json = JsonDocument.Parse(McpJson.Serialize(report));
        var root = json.RootElement;

        Assert.Equal("db", root.GetProperty("databaseName").GetString());
        Assert.Equal(5, root.GetProperty("topN").GetInt32());
        Assert.Equal(JsonValueKind.Array, root.GetProperty("indexes").ValueKind);
        Assert.False(root.TryGetProperty("note", out _));
    }

    [Fact]
    public async Task GetSlowQueries_tool_returns_serialized_report_and_passes_arguments_through()
    {
        var service = new StubDiagnosticsService();
        var tools = new SqlDiagnosticTools(service);

        var result = await tools.GetSlowQueries(topN: 7, minElapsedMs: 250, orderBy: "total_cpu");

        Assert.Equal((7, 250L, "total_cpu"), service.SlowQueryArgs);
        using var json = JsonDocument.Parse(result);
        Assert.Equal("total_cpu", json.RootElement.GetProperty("orderBy").GetString());
        Assert.Equal(0, json.RootElement.GetProperty("cachedPlans").GetArrayLength());
    }

    [Fact]
    public void Tools_are_declared_read_only_and_non_destructive()
    {
        var methods = typeof(SqlDiagnosticTools).GetMethods()
            .Where(m => m.GetCustomAttributes(typeof(ModelContextProtocol.Server.McpServerToolAttribute), false).Length > 0)
            .ToList();

        Assert.Equal(3, methods.Count);
        Assert.All(methods, m =>
        {
            var attr = (ModelContextProtocol.Server.McpServerToolAttribute)m
                .GetCustomAttributes(typeof(ModelContextProtocol.Server.McpServerToolAttribute), false)[0];
            Assert.True(attr.ReadOnly);
            Assert.False(attr.Destructive);
        });
        Assert.Equal(
            ["check_index_fragmentation", "get_slow_queries", "inspect_resource_health"],
            methods.Select(m => ((ModelContextProtocol.Server.McpServerToolAttribute)m
                .GetCustomAttributes(typeof(ModelContextProtocol.Server.McpServerToolAttribute), false)[0]).Name).Order());
    }

    private sealed class StubDiagnosticsService : ISqlDiagnosticsService
    {
        public (int, long, string?)? SlowQueryArgs { get; private set; }

        public Task<SlowQueriesReport> GetSlowQueriesAsync(int topN, long minElapsedMs, string? orderBy, CancellationToken cancellationToken = default)
        {
            SlowQueryArgs = (topN, minElapsedMs, orderBy);
            return Task.FromResult(new SlowQueriesReport(Now, topN, minElapsedMs, orderBy!, [], [], null));
        }

        public Task<FragmentationReport> CheckIndexFragmentationAsync(int topN, long minPageCount, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ResourceHealthReport> InspectResourceHealthAsync(int sampleCount, int topWaits, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
