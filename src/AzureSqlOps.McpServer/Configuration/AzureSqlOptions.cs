namespace AzureSqlOps.McpServer.Configuration;

public sealed class AzureSqlOptions
{
    public const string SectionName = "AzureSql";
    public const string ConnectionStringEnvironmentVariable = "AZURE_SQL_CONNECTION_STRING";

    /// <summary>Azure SQL connection string. Must not contain credentials when using Entra ID (Managed Identity or developer credential).</summary>
    public string? ConnectionString { get; set; }

    /// <summary>OAuth scope used when acquiring an Entra ID access token for Azure SQL.</summary>
    public string TokenScope { get; set; } = "https://database.windows.net/.default";

    public int ConnectTimeoutSeconds { get; set; } = 30;

    public int CommandTimeoutSeconds { get; set; } = 60;
}
