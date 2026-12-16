# GitHub Copilot Instructions — `azure-sql-ops-mcp-server-dotnet`

## Project Objective
Build a production-grade, **strictly read-only** Model Context Protocol (MCP) server in **C# / .NET 10** for **Azure SQL** diagnostics in **VS Code GitHub Copilot**.
Expose **only** three safe, parameterized diagnostic tools:
1. `get_slow_queries` — Reads top slow queries from DMVs (`sys.dm_exec_query_stats`, `sys.dm_exec_sql_text`, `sys.dm_exec_requests`) with bounded top-N and minimum duration filters.
2. `check_index_fragmentation` — Reads index fragmentation from `sys.dm_db_index_physical_stats` and index metadata with bounded page-count and fragmentation thresholds.
3. `inspect_resource_health` — Reads Azure SQL resource/database health, wait stats (`sys.dm_os_wait_stats`), active sessions/blocking summary, and DTU/vCore resource utilization metrics.

## Non-Negotiable Safety & Security Rules
- **Read-Only Enforcement:** Never generate `INSERT`, `UPDATE`, `DELETE`, `MERGE`, `ALTER`, `DROP`, `CREATE`, `EXEC` on DDL/DML, `KILL`, or database state-mutating statements. Enforce read-only intent at SQL query level, connection/session level (`ApplicationIntent=ReadOnly` where applicable and read-only SQL user/Managed Identity), and tool validation.
- **SQL Injection Prevention:** Always use parameterized SQL (`SqlParameter` with explicit `SqlDbType`) and strict allow-listed/clamped integer bounds (e.g., `topN` clamped between `1` and `100`). Never concatenate user strings into SQL.
- **Zero Hardcoded Secrets:** Authenticate to Azure SQL using `DefaultAzureCredential` / Entra ID Managed Identity where possible, or configuration/Key Vault references in local/dev mode. Never hardcode connection strings, passwords, or keys.
- **Autonomous Execution Behavior:** When executing a build prompt or multi-file task, keep creating and updating files end-to-end across `src/`, `tests/`, `infra/`, `.azuredevops/`, `docs/`, and `README.md` until all deliverables are complete and verified. Do not stop halfway to ask permission unless a destructive action or external credential is required.