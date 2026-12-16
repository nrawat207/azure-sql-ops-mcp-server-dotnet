---
name: azure-sql-mcp-builder
description: Builds and verifies a read-only C# .NET 10 MCP server for Azure SQL diagnostics (get_slow_queries, check_index_fragmentation, inspect_resource_health), VS Code Copilot setup, Bicep IaC, Azure DevOps YAML pipelines, ADRs, and a client-ready README.
---

# Azure SQL Ops MCP Server Builder Skill

Use this skill when building or extending `azure-sql-ops-mcp-server-dotnet`.

## Workflow Checklist
1. **Scaffold Solution & Projects:** Create `azure-sql-ops-mcp-server-dotnet.sln`, `src/AzureSqlOps.McpServer` (.NET 10 console/worker MCP server over stdio), and `tests/AzureSqlOps.McpServer.Tests`.
2. **Implement the 3 Read-Only Tools:**
   - `get_slow_queries`: Query top slow queries by average/total elapsed or CPU time with safe parameter clamping (`top` 1–50, `minElapsedMs` >= 0).
   - `check_index_fragmentation`: Query index fragmentation (`avg_fragmentation_in_percent`, `page_count`) filtered safely (`minFragmentationPct` 0–100, `minPageCount` >= 0, `top` 1–100).
   - `inspect_resource_health`: Query wait statistics, active requests/blocking counts, and database/resource health indicators.
3. **Configure VS Code Copilot:** Add `.vscode/mcp.json` (and/or workspace guidance) showing how to run the C# MCP server via `dotnet run` or published binary with environment variables (`AZURE_SQL_CONNECTION_STRING` or Entra SQL auth settings).
4. **Add Bicep + Azure DevOps Pipelines:** Create modular Bicep files under `infra/` and CI/CD pipelines under `.azuredevops/`.
5. **Write Documentation & Client-Ready README:** Create architecture/setup/security docs under `docs/` (including `docs/architecture.md`, `docs/setup-guide.md`, `docs/security-readonly.md`, and `docs/adr/0001-readonly-mcp-design.md`) and generate `README.md` strictly matching the required client-ready structure with working links to `docs/`.