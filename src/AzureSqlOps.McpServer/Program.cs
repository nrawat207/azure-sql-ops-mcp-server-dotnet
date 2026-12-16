using AzureSqlOps.McpServer.Configuration;
using AzureSqlOps.McpServer.Data;
using AzureSqlOps.McpServer.Services;
using AzureSqlOps.McpServer.Tools;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;

var builder = Host.CreateApplicationBuilder(args);

// stdout carries the MCP JSON-RPC stream, so all logging goes to stderr.
builder.Logging.ClearProviders();
builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);

builder.Services.AddOptions<AzureSqlOptions>()
    .Configure(options => options.ConnectionString =
        builder.Configuration[AzureSqlOptions.ConnectionStringEnvironmentVariable]
        ?? builder.Configuration[$"{AzureSqlOptions.SectionName}:ConnectionString"])
    .Validate(
        options => !string.IsNullOrWhiteSpace(options.ConnectionString),
        $"Set the {AzureSqlOptions.ConnectionStringEnvironmentVariable} environment variable (or {AzureSqlOptions.SectionName}:ConnectionString) to an Azure SQL connection string.")
    .ValidateOnStart();

builder.Services.AddSingleton<ISqlQueryExecutor, SqlQueryExecutor>();
builder.Services.AddSingleton<ISqlDiagnosticsService, SqlDiagnosticsService>();

builder.Services
    .AddMcpServer(options =>
    {
        options.ServerInfo = new()
        {
            Name = "azure-sql-ops-mcp-server",
            Version = "1.0.0",
        };
    })
    .WithStdioServerTransport()
    .WithTools<SqlDiagnosticTools>();

await builder.Build().RunAsync();
