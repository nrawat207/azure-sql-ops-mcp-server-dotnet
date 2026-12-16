namespace AzureSqlOps.McpServer.Models;

public sealed record SlowQueriesReport(
    DateTimeOffset GeneratedAtUtc,
    int TopN,
    long MinElapsedMs,
    string OrderBy,
    IReadOnlyList<SlowQueryRecord> CachedPlans,
    IReadOnlyList<ActiveRequestRecord> LongRunningRequests,
    string? Note);

public sealed record SlowQueryRecord(
    string DatabaseObject,
    long ExecutionCount,
    double TotalElapsedMs,
    double AverageElapsedMs,
    double TotalCpuMs,
    DateTime? LastExecutionTimeUtc,
    string StatementText);

public sealed record ActiveRequestRecord(
    int SessionId,
    string Status,
    string? Command,
    long ElapsedMs,
    long CpuTimeMs,
    string? WaitType,
    long WaitTimeMs,
    int? BlockingSessionId,
    string StatementText);

public sealed record FragmentationReport(
    DateTimeOffset GeneratedAtUtc,
    string DatabaseName,
    int TopN,
    long MinPageCount,
    IReadOnlyList<IndexFragmentationRecord> Indexes,
    string? Note);

public sealed record IndexFragmentationRecord(
    string SchemaName,
    string TableName,
    string IndexName,
    string IndexType,
    double AvgFragmentationPercent,
    long PageCount,
    string RecommendedAction);

public sealed record ResourceHealthReport(
    DateTimeOffset GeneratedAtUtc,
    string DatabaseName,
    string? ServiceObjective,
    string? Edition,
    int SampleCount,
    IReadOnlyList<ResourceSample> Samples,
    ResourceSample? PeakSample,
    IReadOnlyList<WaitStatRecord> TopWaits,
    SessionSummary Sessions,
    IReadOnlyList<string> Warnings,
    string? Note);

public sealed record ResourceSample(
    DateTimeOffset EndTimeUtc,
    double? AvgCpuPercent,
    double? AvgDataIoPercent,
    double? AvgLogWritePercent,
    double? AvgMemoryPercent,
    double? MaxWorkerPercent,
    double? MaxSessionPercent,
    string? Error);

public sealed record WaitStatRecord(
    string WaitType,
    long WaitingTasksCount,
    long WaitTimeMs,
    long SignalWaitTimeMs,
    double WaitPercent);

public sealed record SessionSummary(
    int UserSessions,
    int ActiveRequests,
    int BlockedRequests);
