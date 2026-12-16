# Azure SQL Ops MCP Server (.NET 10 + VS Code Copilot)

[![Deploy to Azure](https://aka.ms/deploytoazurebutton)](https://portal.azure.com/)
![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4)
![IaC](https://img.shields.io/badge/IaC-Bicep-0078D4)
![Security](https://img.shields.io/badge/Security-Read--Only-success)

> **Executive Summary:** Delivers a read-only C# MCP server that lets engineering teams diagnose slow queries, index fragmentation, and Azure SQL health directly inside VS Code GitHub Copilot, cutting incident triage time while enforcing zero write access.

---

## 1. Business Problem & Use Cases
- **The Challenge:** Engineers and on-call developers often switch between SSMS, Azure Portal, and VS Code during latency incidents, or risk accidental data/schema changes when running ad-hoc diagnostic scripts against shared environments.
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
    MCP -.->|Logs / diagnostics| MON[Azure Monitor / Log Analytics]
```

See [docs/architecture.md](./docs/architecture.md) for the request flow and DMV boundaries.

---

## 3. Diagnostic Tools

| Tool | Purpose | Key parameters (bounds) |
| --- | --- | --- |
| `get_slow_queries` | Top cached slow queries from `sys.dm_exec_query_stats` plus long-running requests | `topN` (1–50, default 10), `minElapsedMs` (0–86,400,000, default 1000), `orderBy` (`total_elapsed`, `avg_elapsed`, `total_cpu`) |
| `check_index_fragmentation` | Index fragmentation from `sys.dm_db_index_physical_stats` (LIMITED mode) with REORGANIZE or REBUILD guidance | `topN` (1–100, default 20), `minPageCount` (0–1,000,000, default 1000) |
| `inspect_resource_health` | DTU/vCore utilization, top waits, sessions, blocking, and threshold warnings | `sampleCount` (1–240, default 12), `topWaits` (1–25, default 10) |

All three tools are annotated `readOnlyHint: true`, `destructiveHint: false`, and `idempotentHint: true`. Inputs are clamped server-side, and all SQL is parameterized.

---

## 4. Quick Start

1. Install the [.NET 10 SDK](https://dotnet.microsoft.com/download) and the Azure CLI, then run `az login`.
2. Build the server:
   ```powershell
   dotnet build azure-sql-ops-mcp-server-dotnet.sln -c Release
   ```
3. Create a least-privilege reader in your Azure SQL database (see [docs/setup-guide.md](./docs/setup-guide.md#3-create-a-least-privilege-database-user)).
4. Open this folder in VS Code, start the `azure-sql-ops` server from [.vscode/mcp.json](./.vscode/mcp.json), enter the connection string when prompted, and enable the tools in Copilot Chat (Agent mode).

Full instructions, including verification and troubleshooting, are in [docs/setup-guide.md](./docs/setup-guide.md).

---

## 5. Repository Layout

```text
src/AzureSqlOps.McpServer/   MCP server (Program, Tools, Services, Security, Data, Validation, Models)
tests/AzureSqlOps.McpServer.Tests/   xUnit tests for guard, bounds, services, and executor
infra/                       Bicep: main.bicep, modules/{sql,monitoring,security,network}.bicep, parameters
.azuredevops/                CI (build, test, lint, publish) and CD (dev → uat → prod) pipelines
.vscode/mcp.json             VS Code MCP server registration (stdio)
docs/                        Setup guide, architecture, read-only security model, ADR
azure.yaml                   azd project definition (infrastructure only)
```

---

## 6. Security

- **Read-only by design:** a query guard rejects any SQL that is not a single `SELECT` or `WITH` statement, and the database user is granted `db_denydatawriter`.
- **Entra ID only:** tokens come from `DefaultAzureCredential`. No passwords or keys are stored in code, config, or pipelines.
- **Hardened transport:** `Encrypt=Mandatory`, `TrustServerCertificate=false`, and TLS 1.2 minimum on the logical server.

See [docs/security-readonly.md](./docs/security-readonly.md) for the threat model and controls.

---

## 7. Deployment

Infrastructure is defined in Bicep under `infra/` and deployed per environment with `environmentName` set to `dev`, `uat`, or `prod`.

| Environment | SQL SKU | Network access | Log retention | Key Vault purge protection |
| --- | --- | --- | --- | --- |
| dev | Basic (5 DTU) | Public (optional dev client IP firewall rule) | 30 days | Off |
| uat | Standard S1 (20 DTU) | Private endpoints only | 30 days | Off |
| prod | General Purpose GP_Gen5_2 | Private endpoints only | 90 days | On |

**Local what-if with azd:**

```powershell
azd env new dev
azd env set AZURE_LOCATION eastus2
azd env set AZURE_RESOURCE_GROUP rg-azure-sql-ops-dev
azd env set AZURE_SQL_ADMIN_OBJECT_ID <entra-group-object-id>
azd env set AZURE_SQL_ADMIN_NAME <entra-group-name>
azd provision --preview
```

The azd environment name must be `dev`, `uat`, or `prod`, because it feeds `environmentName`. The resource group must already exist. To use plain Azure CLI instead:

```powershell
az deployment group create --resource-group rg-azure-sql-ops-dev --template-file infra/main.bicep --parameters environmentName=dev sqlAdminObjectId=<id> sqlAdminName=<name> --what-if
```

**Pipelines:** [azure-pipelines-ci.yml](./.azuredevops/azure-pipelines-ci.yml) builds, tests, lints Bicep, and publishes the server artifact. [azure-pipelines-cd.yml](./.azuredevops/azure-pipelines-cd.yml) deploys infrastructure through dev, uat, and prod environment gates. It needs the `sc-azure-sql-ops` service connection and the `SQL_ADMIN_OBJECT_ID` and `SQL_ADMIN_NAME` pipeline variables.

**Private access:** UAT and prod disable public network access. [network.bicep](./infra/modules/network.bicep) creates a VNet with private endpoints and private DNS zones for SQL and Key Vault. Run the MCP server from a machine that can reach that VNet (VPN, peered network, or a VNet-attached build agent).

---

## 8. Documentation

- [Setup guide](./docs/setup-guide.md): build, database user, connection, VS Code configuration, verification
- [Architecture](./docs/architecture.md): components, request flow, DMV boundaries, observability
- [Read-only security model](./docs/security-readonly.md): threat model and controls
- [ADR 0001: Read-only MCP design](./docs/adr/0001-readonly-mcp-design.md): why C#, stdio, and a fixed tool set

---

## 9. Status and Limitations

- Unit tests cover the query guard, parameter clamping, SQL text passed to the guard, JSON serialization and tool response shaping, health threshold logic, and token selection.
- The DMV queries have not been run against a live Azure SQL instance in this repository. Validate in a non-production database first.
- The Bicep templates pass `az bicep build`. They have not been deployed in this repository.

