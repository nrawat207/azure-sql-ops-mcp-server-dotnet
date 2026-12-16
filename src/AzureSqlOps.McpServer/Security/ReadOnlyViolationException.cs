namespace AzureSqlOps.McpServer.Security;

public sealed class ReadOnlyViolationException(string message) : InvalidOperationException(message);
