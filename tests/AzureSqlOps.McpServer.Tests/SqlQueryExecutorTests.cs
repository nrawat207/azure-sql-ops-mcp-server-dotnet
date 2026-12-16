using Microsoft.Data.SqlClient;

namespace AzureSqlOps.McpServer.Tests;

public class SqlQueryExecutorTests
{
    [Fact]
    public void UsesEntraIdToken_is_false_for_sql_authentication()
    {
        var builder = new SqlConnectionStringBuilder("Server=x.database.windows.net;Database=d;User ID=u;Password=p");

        Assert.False(AzureSqlOps.McpServer.Data.SqlQueryExecutor.UsesEntraIdToken(builder));
    }

    [Fact]
    public void UsesEntraIdToken_is_true_when_no_credentials_are_supplied()
    {
        var builder = new SqlConnectionStringBuilder("Server=x.database.windows.net;Database=d");

        Assert.True(AzureSqlOps.McpServer.Data.SqlQueryExecutor.UsesEntraIdToken(builder));
    }
}
