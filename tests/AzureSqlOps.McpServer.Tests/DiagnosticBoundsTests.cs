using AzureSqlOps.McpServer.Validation;

namespace AzureSqlOps.McpServer.Tests;

public class DiagnosticBoundsTests
{
    [Fact]
    public void Clamp_bounds_values_to_the_allowed_range()
    {
        Assert.Equal(DiagnosticBounds.SlowQueryTopNMin, DiagnosticBounds.Clamp(-5, DiagnosticBounds.SlowQueryTopNMin, DiagnosticBounds.SlowQueryTopNMax));
        Assert.Equal(DiagnosticBounds.SlowQueryTopNMax, DiagnosticBounds.Clamp(10_000, DiagnosticBounds.SlowQueryTopNMin, DiagnosticBounds.SlowQueryTopNMax));
    }

    [Fact]
    public void NormalizeSlowQueryOrder_rejects_unknown_order_keys()
    {
        Assert.Throws<ArgumentException>(() => DiagnosticBounds.NormalizeSlowQueryOrder("1; DROP TABLE t"));
    }
}
