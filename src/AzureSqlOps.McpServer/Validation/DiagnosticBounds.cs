namespace AzureSqlOps.McpServer.Validation;

/// <summary>Allow-listed and clamped input bounds. Every tool parameter passes through these before reaching SQL.</summary>
public static class DiagnosticBounds
{
    public const int SlowQueryTopNMin = 1;
    public const int SlowQueryTopNMax = 50;
    public const int SlowQueryTopNDefault = 10;

    public const int MinElapsedMsMin = 0;
    public const int MinElapsedMsMax = 86_400_000; // 24 hours
    public const int MinElapsedMsDefault = 1000;

    public const int FragmentationTopNMin = 1;
    public const int FragmentationTopNMax = 100;
    public const int FragmentationTopNDefault = 20;

    public const int MinPageCountMin = 0;
    public const int MinPageCountMax = 1_000_000;
    public const int MinPageCountDefault = 1000;

    public const int ResourceSamplesMin = 1;
    public const int ResourceSamplesMax = 240;
    public const int ResourceSamplesDefault = 12;

    public const int TopWaitsMin = 1;
    public const int TopWaitsMax = 25;
    public const int TopWaitsDefault = 10;

    public const int MaxStatementTextLength = 2000;

    public const string DefaultSlowQueryOrderBy = "total_elapsed";

    private static readonly IReadOnlyDictionary<string, string> SlowQueryOrderColumns =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["total_elapsed"] = "qs.total_elapsed_time",
            ["avg_elapsed"] = "qs.total_elapsed_time / NULLIF(qs.execution_count, 0)",
            ["total_cpu"] = "qs.total_worker_time",
        };

    public static int Clamp(int value, int min, int max) => Math.Clamp(value, min, max);

    public static long Clamp(long value, long min, long max) => Math.Clamp(value, min, max);

    /// <summary>Maps an allow-listed orderBy name to a fixed SQL expression. Never returns caller-supplied text.</summary>
    public static string NormalizeSlowQueryOrder(string? orderBy)
    {
        var key = string.IsNullOrWhiteSpace(orderBy) ? DefaultSlowQueryOrderBy : orderBy.Trim();
        if (!SlowQueryOrderColumns.TryGetValue(key, out var expression))
        {
            throw new ArgumentException(
                $"Unsupported orderBy '{orderBy}'. Allowed values: {string.Join(", ", SlowQueryOrderColumns.Keys)}.",
                nameof(orderBy));
        }

        return expression;
    }

    public static string TruncateStatement(string? text) =>
        text is null || text.Length <= MaxStatementTextLength
            ? text ?? string.Empty
            : text[..MaxStatementTextLength] + "...";
}
