using System.Text.RegularExpressions;

namespace AzureSqlOps.McpServer.Security;

/// <summary>
/// Defense-in-depth check that every SQL statement issued by this server is a single read-only SELECT/WITH statement.
/// The primary control is the database principal (db_datareader, deny writer); this guard prevents accidental mutation at code level.
/// </summary>
public static partial class ReadOnlyQueryGuard
{
    private static readonly string[] ForbiddenKeywords =
    [
        "INSERT", "UPDATE", "DELETE", "MERGE", "ALTER", "DROP", "CREATE", "TRUNCATE",
        "EXEC", "EXECUTE", "KILL", "GRANT", "REVOKE", "DENY", "BACKUP", "RESTORE", "DBCC",
        "SHUTDOWN", "BULK", "OPENROWSET", "OPENQUERY", "OPENDATASOURCE", "WAITFOR", "INTO", "USE", "SET",
    ];

    [GeneratedRegex(@"'(?:[^']|'')*'", RegexOptions.CultureInvariant)]
    private static partial Regex StringLiteral();

    [GeneratedRegex(@"\[(?:[^\]]|\]\])*\]", RegexOptions.CultureInvariant)]
    private static partial Regex BracketedIdentifier();

    [GeneratedRegex(@"--[^\r\n]*|/\*[\s\S]*?\*/", RegexOptions.CultureInvariant)]
    private static partial Regex Comment();

    [GeneratedRegex(@"\b(?<kw>[A-Za-z_]+)\b", RegexOptions.CultureInvariant)]
    private static partial Regex Word();

    [GeneratedRegex(@"^\s*(SELECT|WITH)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AllowedLeadingKeyword();

    /// <summary>Throws <see cref="ReadOnlyViolationException"/> when the statement is not a single read-only query.</summary>
    public static void EnsureReadOnly(string sql)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);

        // Remove literals, quoted identifiers and comments so keywords inside them do not trigger false positives.
        var stripped = Comment().Replace(sql, " ");
        stripped = StringLiteral().Replace(stripped, "''");
        stripped = BracketedIdentifier().Replace(stripped, "[x]");

        // A single trailing terminator is allowed; any other separator means multiple statements.
        stripped = stripped.TrimEnd().TrimEnd(';');

        if (stripped.Contains(';'))
        {
            throw new ReadOnlyViolationException("Multiple statements are not allowed; statement separators (;) are rejected.");
        }

        if (!AllowedLeadingKeyword().IsMatch(stripped))
        {
            throw new ReadOnlyViolationException("Only SELECT or WITH (CTE) statements are permitted.");
        }

        foreach (Match match in Word().Matches(stripped))
        {
            var word = match.Groups["kw"].Value;
            if (Array.Exists(ForbiddenKeywords, k => string.Equals(k, word, StringComparison.OrdinalIgnoreCase)))
            {
                throw new ReadOnlyViolationException($"Forbidden keyword detected: {word.ToUpperInvariant()}.");
            }
        }
    }
}
