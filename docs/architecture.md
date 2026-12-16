# Architecture

## Overview

`azure-sql-ops-mcp-server-dotnet` is a local Model Context Protocol (MCP) server written in C# on .NET 10. VS Code GitHub Copilot launches it as a child process and talks to it over stdio. It exposes three read-only diagnostic tools that query Azure SQL dynamic management views (DMVs).

```mermaid
flowchart LR
    Dev([Developer in VS Code]) --> Copilot[GitHub Copilot Agent]
    Copilot -- "JSON-RPC over stdio" --> MCP[AzureSqlOps.McpServer]
    MCP -- "Tool dispatch" --> Tools[SqlDiagnosticTools]
    Tools --> Svc[SqlDiagnosticsService]
    Svc --> Guard[ReadOnlyQueryGuard]
    Guard --> Exec[SqlQueryExecutor]
    Exec -- "TDS, TLS 1.2+, Entra token" --> SQL[(Azure SQL Database)]
    MCP -. "stderr logs" .-> Logs[VS Code Output / Log Analytics]
```

## Components

| Layer | Folder | Responsibility |
| --- | --- | --- |
| Host and DI | `src/AzureSqlOps.McpServer/Program.cs` | Builds the generic host, binds options, validates config at startup, registers MCP stdio transport |
| Tools | `Tools/SqlDiagnosticTools.cs` | MCP tool endpoints with read-only, idempotent, and non-destructive annotations |
| Services | `Services/` | Diagnostic logic, DMV query definitions, threshold warnings, and index action recommendations |
| Validation | `Validation/DiagnosticBounds.cs` | Clamps numeric inputs to safe ranges and allow-lists `orderBy` values |
| Security | `Security/ReadOnlyQueryGuard.cs` | Rejects any SQL that is not a single read-only `SELECT` or `WITH` statement |
| Data access | `Data/` | Hardened connection creation, Entra ID token acquisition, and SQL error mapping |
| Models | `Models/DiagnosticModels.cs` | Strongly typed report records serialized to JSON for the client |

## Request flow

1. Copilot sends `tools/call` for one of the three tools over stdin.
2. The MCP SDK binds JSON arguments to the tool method parameters.
3. The tool calls `SqlDiagnosticsService`, which clamps every numeric input through `DiagnosticBounds` before it touches SQL.
4. Each DMV query is built from a constant SQL string. User input is only ever passed as `SqlParameter` values with an explicit `SqlDbType`.
5. `SqlQueryExecutor` runs `ReadOnlyQueryGuard.EnsureReadOnly` on the SQL text. The guard throws `ReadOnlyViolationException` before any connection is opened if the text fails.
6. The connection uses `ApplicationIntent=ReadOnly`, `Encrypt=Mandatory`, and `TrustServerCertificate=False`. If no SQL credentials are supplied, the executor acquires a token for `https://database.windows.net/.default` from `DefaultAzureCredential`.
7. The result is serialized with `McpJson` (camelCase, indented, nulls omitted) and returned as tool content.

## DMV query boundaries

| Tool | DMVs and catalog views | Bounds |
| --- | --- | --- |
| `get_slow_queries` | `sys.dm_exec_query_stats`, `sys.dm_exec_sql_text`, `sys.dm_exec_requests` | `topN` 1–50 (default 10); `minElapsedMs` 0–86,400,000; `orderBy` allow-list: `total_elapsed`, `avg_elapsed`, `total_cpu`; statement text truncated to 2,000 characters |
| `check_index_fragmentation` | `sys.dm_db_index_physical_stats` (LIMITED mode), `sys.indexes`, `sys.tables`, `sys.schemas` | `topN` 1–100 (default 20); `minPageCount` 0–1,000,000; a recommendation of REORGANIZE at 5% or more and REBUILD above 30% |
| `inspect_resource_health` | `sys.dm_db_resource_stats`, `sys.dm_os_wait_stats`, `sys.dm_exec_requests`, `sys.dm_exec_sessions`, `sys.databases` | sample count 1–240 (default 12); top waits 1–25 (default 10); warnings at 80% (CPU, data IO, log write, workers, sessions) and 90% (memory), plus any blocked request |

## Transport and logging

- **Transport:** stdio only. `stdout` carries JSON-RPC frames exclusively.
- **Logging:** all logs go to `stderr` through the console logger, so they never corrupt the protocol stream.
- **Startup validation:** options are bound with `ValidateOnStart`, so a missing connection string fails before the client connects.

## Observability

- Local: VS Code shows `stderr` output in the MCP server output channel.
- Azure: the Bicep deployment creates a Log Analytics workspace and a workspace-based Application Insights instance. The SQL database sends `allLogs` and basic metrics to Log Analytics through diagnostic settings.
- Query telemetry: the executor logs only the SQL error number when a DMV query fails, so connection strings and statement text stay out of logs.

## Deployment topology

```mermaid
flowchart TB
    subgraph Local["Developer workstation"]
        VSC[VS Code + Copilot] --> EXE[MCP server binary]
    end
    subgraph Azure["Azure resource group (per environment)"]
        SQL[(Azure SQL logical server + database)]
        KV[Key Vault]
        LAW[Log Analytics]
        AI[Application Insights]
    end
    EXE -- "Entra ID (az login / managed identity)" --> SQL
    SQL -- "Diagnostic settings" --> LAW
    AI --> LAW
```

The server runs on the developer machine or a build agent. It is not hosted as a web service, so `azure.yaml` provisions infrastructure only. See [README.md](../README.md#7-deployment) for the deployment flow.
