using AzureSqlOps.McpServer.Security;

namespace AzureSqlOps.McpServer.Tests;

public class ReadOnlyQueryGuardTests
{
    [Fact]
    public void Accepts_select_when_forbidden_keyword_appears_only_inside_string_literal()
    {
        ReadOnlyQueryGuard.EnsureReadOnly("SELECT 'DROP TABLE x' AS note");
    }

    [Theory]
    [InlineData("SELECT 1; DROP TABLE t")]
    [InlineData("UPDATE t SET a = 1")]
    [InlineData("SELECT * INTO #tmp FROM t")]
    [InlineData("WITH c AS (SELECT 1 AS a) DELETE FROM t")]
    public void Rejects_statements_that_are_not_read_only(string sql)
    {
        Assert.Throws<ReadOnlyViolationException>(() => ReadOnlyQueryGuard.EnsureReadOnly(sql));
    }
}
