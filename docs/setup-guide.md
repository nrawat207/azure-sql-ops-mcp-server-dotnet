# Setup Guide

This guide covers local setup of the read-only Azure SQL diagnostics MCP server, least-privilege database access, VS Code GitHub Copilot configuration, and verification.

## 1. Prerequisites

| Requirement | Version / notes |
| --- | --- |
| .NET SDK | 10.0 (`dotnet --version` should report `10.x`) |
| VS Code | Latest stable, with GitHub Copilot and Copilot Chat |
| Azure CLI | Current release (`az login` for local development) |
| Azure SQL Database | Single database with Entra ID authentication enabled |
| Entra ID identity | A user or group that can create users in the target database |

## 2. Build the server

```powershell
dotnet restore azure-sql-ops-mcp-server-dotnet.sln
dotnet build azure-sql-ops-mcp-server-dotnet.sln -c Release
dotnet test azure-sql-ops-mcp-server-dotnet.sln
```

The MCP server binary is written to `src/AzureSqlOps.McpServer/bin/Release/net10.0/AzureSqlOps.McpServer.dll`.

## 3. Create a least-privilege database user

Run the following as the Entra ID administrator of the database. Replace `<reader-principal>` with the Entra ID user, group, or managed identity that the MCP server will run as.

```sql
CREATE USER [<reader-principal>] FROM EXTERNAL PROVIDER;

-- Required for DMV access (sys.dm_exec_*, sys.dm_db_index_physical_stats, sys.dm_os_wait_stats, sys.dm_db_resource_stats)
GRANT VIEW DATABASE STATE TO [<reader-principal>];
GRANT VIEW DEFINITION TO [<reader-principal>];

-- Read-only access to user tables, with an explicit deny on writes
ALTER ROLE db_datareader ADD MEMBER [<reader-principal>];
ALTER ROLE db_denydatawriter ADD MEMBER [<reader-principal>];
```

Do not grant `db_owner`, `db_datawriter`, `CONTROL`, or server-level roles. See [security-readonly.md](./security-readonly.md) for the threat model.

## 4. Configure the connection

The server authenticates with Entra ID tokens from `DefaultAzureCredential`, so the connection string must not contain a username, password, or `Authentication=` keyword.

```text
Server=tcp:<server>.database.windows.net,1433;Database=<database>;Encrypt=True;TrustServerCertificate=False;
```

For local development, sign in with `az login` first. `DefaultAzureCredential` then uses your Azure CLI identity, which must be the reader principal created in step 3 (or be a member of it).

Set the connection string through an environment variable. Do not commit it.

```powershell
$env:AZURE_SQL_CONNECTION_STRING = "Server=tcp:<server>.database.windows.net,1433;Database=<database>;Encrypt=True;TrustServerCertificate=False;"
dotnet src/AzureSqlOps.McpServer/bin/Release/net10.0/AzureSqlOps.McpServer.dll
```

The server reads only stdio, so it appears to hang without input. Press `Ctrl+C` to stop it.

## 5. Configure VS Code GitHub Copilot

The repository includes [.vscode/mcp.json](../.vscode/mcp.json), which registers the server as a stdio MCP server named `azure-sql-ops`.

1. Open the repository folder in VS Code.
2. Build the Release binary (step 2).
3. Run **MCP: Open Workspace Folder Configuration** or open `.vscode/mcp.json`. VS Code shows a **Start** button above the `azure-sql-ops` entry.
4. When prompted for `azureSqlConnectionString`, paste the connection string from step 4. The input is marked as a password, so VS Code stores it securely and does not write it to the repository.
5. Click **Start**. Confirm the server shows as running with three tools.
6. Open Copilot Chat in **Agent** mode, click the tools icon, and enable `get_slow_queries`, `check_index_fragmentation`, and `inspect_resource_health`.

Example prompts:

- "Show the top 10 slow queries over 2 seconds from the last snapshot."
- "Check index fragmentation for indexes with more than 1000 pages and 15% fragmentation."
- "Inspect resource health and tell me if CPU or blocking is a risk."

## 6. Verify the setup

Use this check to confirm the MCP protocol works without a Copilot client. It sends `initialize` and `tools/list` over stdio.

```python
import json, subprocess, time, os

dll = r"src/AzureSqlOps.McpServer/bin/Release/net10.0/AzureSqlOps.McpServer.dll"
p = subprocess.Popen(["dotnet", dll], stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True)
msgs = [
    {"jsonrpc": "2.0", "id": 1, "method": "initialize", "params": {"protocolVersion": "2025-06-18", "capabilities": {}, "clientInfo": {"name": "verify", "version": "1"}}},
    {"jsonrpc": "2.0", "method": "notifications/initialized"},
    {"jsonrpc": "2.0", "id": 2, "method": "tools/list", "params": {}},
]
for m in msgs:
    p.stdin.write(json.dumps(m) + "\n")
p.stdin.flush()
time.sleep(4)
p.stdin.close()
print(p.stdout.read())
```

Expected: an `initialize` result with `serverInfo.name` set to `azure-sql-ops-mcp-server`, and a `tools/list` result with the three tools. Each tool reports `readOnlyHint: true`.

## 7. Troubleshooting

| Symptom | Cause | Fix |
| --- | --- | --- |
| Server exits at startup with a configuration error | `AZURE_SQL_CONNECTION_STRING` is missing | Set the variable or `AzureSql:ConnectionString` |
| Login failed for user (error 18456) | Reader principal not created, or wrong identity signed in | Repeat step 3 and check `az account show` |
| `VIEW SERVER STATE` or `VIEW DATABASE STATE` permission errors | Missing grant | Re-run the `GRANT` statements in step 3 |
| `inspect_resource_health` returns no DTU/vCore samples | `sys.dm_db_resource_stats` only covers the last hour, or the database is idle | Retry after some workload |
| Copilot shows no tools | Server not started, or tools not enabled in the Copilot tools picker | Restart it from `mcp.json` and enable tools |
