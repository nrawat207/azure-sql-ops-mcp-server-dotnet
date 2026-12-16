---
applyTo: "src/**/*.cs,tests/**/*.cs"
---
- Target `.NET 10` (`net10.0`) with nullable reference types enabled (`<Nullable>enable</Nullable>`).
- Keep MCP tools deterministic, structured (JSON-serializable result records), well-documented with clear tool descriptions and parameter schemas for VS Code Copilot, and safe against large result sets.
- Log diagnostics via `ILogger` without leaking sensitive query text parameters or connection strings.
- Include xUnit integration/unit tests in `tests/` covering input clamping/validation, read-only SQL query guards, and tool response shaping.