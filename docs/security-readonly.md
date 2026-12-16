# Security: Read-Only Threat Model

This document describes how `azure-sql-ops-mcp-server-dotnet` keeps Azure SQL access read-only, and what it does not protect against.

## Assets

- Azure SQL data and schema
- Entra ID credentials and tokens used to reach the database
- Performance and health metadata returned to the AI client

## Threats and controls

| # | Threat | Control | Evidence |
| --- | --- | --- | --- |
| T1 | A prompt or crafted input causes a write, DDL, or privilege change | `ReadOnlyQueryGuard.EnsureReadOnly` allows only a single `SELECT` or `WITH` statement and rejects forbidden keywords (`INSERT`, `UPDATE`, `DELETE`, `MERGE`, `ALTER`, `DROP`, `CREATE`, `TRUNCATE`, `EXEC`, `EXECUTE`, `KILL`, `GRANT`, `REVOKE`, `DENY`, `BACKUP`, `RESTORE`, `DBCC`, `SHUTDOWN`, `BULK`, `OPENROWSET`, `OPENQUERY`, `OPENDATASOURCE`, `WAITFOR`, `INTO`, `USE`, `SET`) | `tests/AzureSqlOps.McpServer.Tests/ReadOnlyQueryGuardTests.cs` |
| T2 | Stacked statements (`SELECT 1; DROP ...`) | The guard rejects a second statement after the first `;` | `ReadOnlyQueryGuardTests` |
| T3 | Keywords hidden in comments or string literals used to bypass checks | The guard strips comments and literals before keyword matching, so only real code is evaluated | `ReadOnlyQueryGuardTests` |
| T4 | SQL injection through tool arguments | Tool arguments are never concatenated into SQL. They are bound as `SqlParameter` with explicit `SqlDbType`. `orderBy` is an allow-list. | `DiagnosticBounds.NormalizeSlowQueryOrder`, `DiagnosticBoundsTests.cs`, `SqlDiagnosticsServiceTests.cs` |
| T5 | Resource exhaustion through large result sets | `topN`, sample counts, and page thresholds are clamped to documented maxima. Statement text is truncated to 2,000 characters. | `DiagnosticBounds.cs` |
| T6 | Credential leakage | No secrets in source or config. Auth uses `DefaultAzureCredential` tokens. The connection string is supplied through an environment variable or a VS Code `password` prompt input. Connection failures log only the SQL error number. | `SqlQueryExecutor.cs`, `.vscode/mcp.json` |
| T7 | Insecure transport | `Encrypt=Mandatory`, `TrustServerCertificate=false`, and `minimalTlsVersion: 1.2` on the logical server. Public access is disabled in UAT and prod, and private endpoints are provisioned by `infra/modules/network.bicep`. | `SqlQueryExecutor.cs`, `infra/modules/sql.bicep` |
| T8 | Stdout pollution corrupts MCP frames | All logging is routed to `stderr` | `Program.cs` |
| T9 | Over-privileged database identity | Least-privilege reader: `VIEW DATABASE STATE`, `VIEW DEFINITION`, `db_datareader`, `db_denydatawriter`. No `db_owner`. | `docs/setup-guide.md` |
| T10 | Accidental writes via `ApplicationIntent` misuse | Connections request `ApplicationIntent=ReadOnly`. This is a routing hint, not a permission. Database roles are the real enforcement. | `SqlQueryExecutor.cs` |

## Defense in depth

The server applies controls in layers. A failure at one layer does not grant write access, because the database identity itself cannot write.

1. **Database permissions (primary):** `db_denydatawriter` blocks writes even if SQL text reached the server.
2. **Query guard (secondary):** rejects non-SELECT SQL before a connection opens.
3. **Parameterization and bounds (input):** tool inputs can only change parameter values within allowed ranges.
4. **Read intent and encryption (transport):** read-only routing hint and mandatory TLS.

## Out of scope

- A compromised workstation with a valid token can read whatever the reader principal can read. Limit that principal's scope and use short-lived tokens.
- The guard is a defensive filter, not a SQL parser. The database role is the authoritative control. Do not rely on the guard alone.
- DMV contents can reveal query text and object names. Treat MCP output as sensitive and avoid pasting it into shared channels.
- Live DMV behavior has not been verified against a provisioned Azure SQL instance in this repository. Validate in a non-production environment first.

## Operational guidance

- Use a separate reader identity for each environment.
- Rotate nothing manually. Entra tokens are short-lived. Revoke access by removing the identity from the database.
- Review `db_denydatawriter` membership during access reviews.
- Keep Key Vault purge protection enabled in prod (enabled by [security.bicep](../infra/modules/security.bicep)).
