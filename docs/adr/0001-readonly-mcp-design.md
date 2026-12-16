# ADR 0001: Read-Only MCP Diagnostics Server in C#

- **Status:** Accepted
- **Deciders:** Platform engineering

## Context

Engineers troubleshoot Azure SQL latency incidents by running ad-hoc diagnostic queries. These queries are often copied from wikis into shared environments, which risks accidental writes. VS Code GitHub Copilot can call tools through the Model Context Protocol (MCP), so a safe, typed set of diagnostic tools can replace free-form SQL for common tasks.

## Decision

Build a local stdio MCP server in C# on .NET 10 that exposes exactly three read-only diagnostic tools:

1. `get_slow_queries`
2. `check_index_fragmentation`
3. `inspect_resource_health`

Design rules:

- **No free-form SQL.** Each tool runs a fixed DMV query. Only bounded parameters can change.
- **Read-only at three layers:** database role (`db_denydatawriter`), query guard, and read-intent connection string.
- **Entra ID only.** Authentication uses `DefaultAzureCredential` tokens. No SQL logins or stored passwords.
- **stdio transport.** The server runs as a child process of VS Code, so no inbound network port is opened.
- **Official MCP C# SDK** (`ModelContextProtocol`) with `WithStdioServerTransport` and attribute-based tools.

## Alternatives considered

| Option | Reason not chosen |
| --- | --- |
| Expose a generic `run_query` tool with a read-only filter | Filtering SQL text is not sufficient on its own. Free-form SQL widens the attack surface and makes results harder to bound. |
| Use the Azure MCP `sql` tools | Broader surface area, and they are not restricted to diagnostic DMVs. |
| Host the server as an HTTP MCP service in Azure | Adds network exposure and identity plumbing. Local stdio fits the developer-workstation use case. |
| Use Python or TypeScript | The team standardizes on .NET for backend tooling, and the Microsoft.Data.SqlClient and Azure.Identity libraries are first-class in .NET. |

## Consequences

- **Positive:** the write surface is zero by design. Inputs are bounded and typed. Azure resources can be provisioned repeatably with Bicep.
- **Negative:** each new diagnostic requires a code change and review, not a free-form query. The query guard is a keyword-based filter, so it has to stay conservative and be covered by tests.
- **Risk:** DMV queries are unverified against a live Azure SQL instance in this repository. Validate against a non-production database before relying on them.
- **Follow-up:** developer machines need VPN or VNet connectivity to reach the UAT and prod private endpoints; that network path is not provisioned here.
