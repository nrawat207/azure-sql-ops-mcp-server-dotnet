---
agent: agent
description: Autonomously build the complete azure-sql-ops-mcp-server-dotnet repository (C# .NET 10 MCP server, tests, Bicep IaC, Azure DevOps YAML, docs, and client-ready README).
---

Build the complete `azure-sql-ops-mcp-server-dotnet` repository from start to finish without stopping for intermediate confirmation.

Execute these steps in order:
1. Create `.gitignore`, `azure-sql-ops-mcp-server-dotnet.sln`, `src/AzureSqlOps.McpServer/AzureSqlOps.McpServer.csproj` (targeting `net10.0` with MCP C# SDK and `Microsoft.Data.SqlClient` / `Azure.Identity`), and `tests/AzureSqlOps.McpServer.Tests/AzureSqlOps.McpServer.Tests.csproj`.
2. Implement clean, strongly typed diagnostic services and MCP tool handlers in `src/AzureSqlOps.McpServer/` for:
   - `get_slow_queries`
   - `check_index_fragmentation`
   - `inspect_resource_health`
   Ensure strict read-only queries, parameter validation/clamping, error handling, and zero write operations.
3. Add unit/integration tests in `tests/AzureSqlOps.McpServer.Tests/` verifying parameter clamping, read-only guards, and diagnostic serialization.
4. Add `.vscode/mcp.json` and step-by-step VS Code GitHub Copilot setup instructions.
5. Create modular Bicep files in `infra/` (`main.bicep`, `modules/sql.bicep`, `modules/monitoring.bicep`, `modules/security.bicep`, `main.bicepparam`) and `azure.yaml`.
6. Create multi-stage Azure DevOps CI/CD pipelines in `.azuredevops/azure-pipelines-ci.yml` and `.azuredevops/azure-pipelines-cd.yml`.
7. Create documentation in `docs/`:
   - `docs/setup-guide.md` (local .NET 10 setup, Azure SQL read-only user/RBAC setup, VS Code Copilot MCP configuration, and verification steps)
   - `docs/architecture.md` (system design, MCP stdio transport flow, DMV query boundaries, observability)
   - `docs/security-readonly.md` (read-only threat model, least privilege, SQL injection prevention, secret handling)
   - `docs/adr/0001-readonly-mcp-design.md` (ADR for read-only MCP diagnostics in C#)
8. Generate `README.md` strictly using the Client-Ready README Structure below, populating accurate details for `azure-sql-ops-mcp-server-dotnet` and linking directly to the `docs/` files.

---Follow this as reference Read Me structure:
# Azure SQL Ops MCP Server (.NET 10 + VS Code Copilot)

[![Deploy to Azure](https://aka.ms/deploytoazurebutton)](https://portal.azure.com/)
![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4)
![IaC](https://img.shields.io/badge/IaC-Bicep-0078D4)
![Security](https://img.shields.io/badge/Security-Read--Only-success)

> **Executive Summary:** Delivers a read-only C# MCP server that lets engineering teams diagnose slow queries, index fragmentation, and Azure SQL health directly inside VS Code GitHub Copilot, cutting incident triage time while enforcing zero write access.

---

## 1. Business Problem & Use Cases
- **The Challenge:** Engineers and on-call developers often switch between SSMS, Azure Portal, and VS Code during latency incidents—or risk accidental data/schema changes when running ad-hoc diagnostic scripts against shared environments.
- **Ideal For:** Platform engineering teams, FinTech/BFSI backend teams, and .NET engineering organizations standardizing safe database troubleshooting inside VS Code GitHub Copilot.
- **Key Outcomes:**
  - **Zero Write Operations:** Exposes only three read-only diagnostic tools (`get_slow_queries`, `check_index_fragmentation`, `inspect_resource_health`) backed by least-privilege read access.
  - **Repeatable Environments:** Provisions Azure SQL and observability resources consistently via modular Bicep and Azure DevOps pipelines.

---

## 2. Solution Architecture

```mermaid
flowchart LR
    Dev([Developer in VS Code]) -->|MCP stdio| Copilot[GitHub Copilot Agent]
    Copilot -->|Tool Call| MCP[C# .NET 10 MCP Server]
    MCP -->|Read-Only Query / Entra ID| SQL[(Azure SQL Database)]
    MCP -.->|Telemetry| MON[Azure Monitor / Log Analytics]
---


After writing all files, run `dotnet restore` and `dotnet test` (or inspect and fix any compiler/test issues until clean).