using System.Data;
using System.Data.Common;
using AzureSqlOps.McpServer.Data;
using AzureSqlOps.McpServer.Models;
using AzureSqlOps.McpServer.Validation;

namespace AzureSqlOps.McpServer.Services;

/// <summary>
/// Read-only diagnostics over Azure SQL DMVs. Every SQL statement is a fixed constant; caller input only
/// reaches SQL as typed, clamped parameters, or as an allow-listed ORDER BY expression.
/// </summary>
public sealed class SqlDiagnosticsService(ISqlQueryExecutor executor) : ISqlDiagnosticsService
{
    private const string OrderByPlaceholder = "__ORDER_BY__";
    private const int ResourceStatsMissingObjectError = 208;

    private const string SlowQueriesSql = """
        SELECT TOP (@topN)
            ISNULL(OBJECT_SCHEMA_NAME(st.objectid, st.dbid) + '.' + OBJECT_NAME(st.objectid, st.dbid), '(ad hoc)') AS database_object,
            qs.execution_count,
            qs.total_elapsed_time / 1000.0 AS total_elapsed_ms,
            qs.total_elapsed_time / NULLIF(qs.execution_count, 0) / 1000.0 AS avg_elapsed_ms,
            qs.total_worker_time / 1000.0 AS total_cpu_ms,
            qs.last_execution_time,
            SUBSTRING(st.text, (qs.statement_start_offset / 2) + 1,
                ((CASE qs.statement_end_offset WHEN -1 THEN DATALENGTH(st.text) ELSE qs.statement_end_offset END
                    - qs.statement_start_offset) / 2) + 1) AS statement_text
        FROM sys.dm_exec_query_stats AS qs
        CROSS APPLY sys.dm_exec_sql_text(qs.sql_handle) AS st
        WHERE qs.total_elapsed_time / 1000 >= @minElapsedMs
        ORDER BY __ORDER_BY__ DESC;
        """;

    private const string LongRunningRequestsSql = """
        SELECT TOP (@topN)
            r.session_id,
            r.status,
            r.command,
            r.total_elapsed_time AS elapsed_ms,
            r.cpu_time AS cpu_time_ms,
            r.wait_type,
            r.wait_time AS wait_time_ms,
            NULLIF(r.blocking_session_id, 0) AS blocking_session_id,
            SUBSTRING(t.text, (r.statement_start_offset / 2) + 1,
                ((CASE r.statement_end_offset WHEN -1 THEN DATALENGTH(t.text) ELSE r.statement_end_offset END
                    - r.statement_start_offset) / 2) + 1) AS statement_text
        FROM sys.dm_exec_requests AS r
        OUTER APPLY sys.dm_exec_sql_text(r.sql_handle) AS t
        WHERE r.session_id <> @@SPID
          AND r.total_elapsed_time >= @minElapsedMs
        ORDER BY r.total_elapsed_time DESC;
        """;

    private const string FragmentationSql = """
        SELECT TOP (@topN)
            s.name AS schema_name,
            t.name AS table_name,
            i.name AS index_name,
            i.type_desc AS index_type,
            ps.avg_fragmentation_in_percent,
            ps.page_count
        FROM sys.dm_db_index_physical_stats(DB_ID(), NULL, NULL, NULL, 'LIMITED') AS ps
        INNER JOIN sys.indexes AS i ON i.object_id = ps.object_id AND i.index_id = ps.index_id
        INNER JOIN sys.tables AS t ON t.object_id = ps.object_id
        INNER JOIN sys.schemas AS s ON s.schema_id = t.schema_id
        WHERE ps.index_id > 0
          AND ps.alloc_unit_type_desc = 'IN_ROW_DATA'
          AND ps.page_count >= @minPageCount
        ORDER BY ps.avg_fragmentation_in_percent DESC;
        """;

    private const string DatabaseInfoSql = """
        SELECT
            DB_NAME() AS database_name,
            CONVERT(nvarchar(128), DATABASEPROPERTYEX(DB_NAME(), 'Edition')) AS edition,
            CONVERT(nvarchar(128), DATABASEPROPERTYEX(DB_NAME(), 'ServiceObjective')) AS service_objective;
        """;

    private const string ResourceStatsSql = """
        SELECT TOP (@sampleCount)
            end_time,
            avg_cpu_percent,
            avg_data_io_percent,
            avg_log_write_percent,
            avg_memory_usage_percent,
            max_worker_percent,
            max_session_percent
        FROM sys.dm_db_resource_stats
        ORDER BY end_time DESC;
        """;

    private const string WaitStatsSql = """
        SELECT TOP (@topWaits)
            wait_type,
            waiting_tasks_count,
            wait_time_ms,
            signal_wait_time_ms,
            CAST(100.0 * wait_time_ms / NULLIF(SUM(wait_time_ms) OVER (), 0) AS float) AS wait_percent
        FROM sys.dm_os_wait_stats
        WHERE wait_type NOT IN (SELECT value FROM STRING_SPLIT(
                'BROKER_EVENTHANDLER,BROKER_RECEIVE_WAITFOR,BROKER_TASK_STOP,BROKER_TO_FLUSH,BROKER_TRANSMITTER,
                 CHECKPOINT_QUEUE,CHKPT,CLR_AUTO_EVENT,CLR_MANUAL_EVENT,CLR_SEMAPHORE,DIRTY_PAGE_POLL,
                 DISPATCHER_QUEUE_SEMAPHORE,FT_IFTS_SCHEDULER_IDLE_WAIT,HADR_FILESTREAM_IOMGR_IOCOMPLETION,
                 LAZYWRITER_SLEEP,LOGMGR_QUEUE,ONDEMAND_TASK_QUEUE,REQUEST_FOR_DEADLOCK_SEARCH,
                 RESOURCE_QUEUE,SERVER_IDLE_CHECK,SLEEP_BPOOL_FLUSH,SLEEP_DBSTARTUP,SLEEP_DCOMSTARTUP,
                 SLEEP_MASTERDBREADY,SLEEP_MASTERMDREADY,SLEEP_MASTERUPGRADED,SLEEP_MSDBSTARTUP,SLEEP_SYSTEMTASK,
                 SLEEP_TASK,SLEEP_TEMPDBSTARTUP,SNI_HTTP_ACCEPT,SP_SERVER_DIAGNOSTICS_SLEEP,SQLTRACE_BUFFER_FLUSH,
                 SQLTRACE_INCREMENTAL_FLUSH_SLEEP,SQLTRACE_WAIT_ENTRIES,WAIT_FOR_RESULTS,WAITFOR,WAITFOR_TASKSHUTDOWN,
                 WAIT_XTP_RECOVERY,WAIT_XTP_HOST_WAIT,WAIT_XTP_OFFLINE_CKPT_NEW_LOG,WAIT_XTP_CKPT_CLOSE,
                 XE_DISPATCHER_JOIN,XE_DISPATCHER_WAIT,XE_TIMER_EVENT', ','))
        ORDER BY wait_time_ms DESC;
        """;

    private const string SessionSummarySql = """
        SELECT
            (SELECT COUNT(*) FROM sys.dm_exec_sessions WHERE is_user_process = 1) AS user_sessions,
            (SELECT COUNT(*) FROM sys.dm_exec_requests WHERE session_id <> @@SPID) AS active_requests,
            (SELECT COUNT(*) FROM sys.dm_exec_requests WHERE blocking_session_id <> 0) AS blocked_requests;
        """;

    public async Task<SlowQueriesReport> GetSlowQueriesAsync(
        int topN,
        long minElapsedMs,
        string? orderBy,
        CancellationToken cancellationToken = default)
    {
        topN = DiagnosticBounds.Clamp(topN, DiagnosticBounds.SlowQueryTopNMin, DiagnosticBounds.SlowQueryTopNMax);
        minElapsedMs = DiagnosticBounds.Clamp(minElapsedMs, DiagnosticBounds.MinElapsedMsMin, DiagnosticBounds.MinElapsedMsMax);
        var orderExpression = DiagnosticBounds.NormalizeSlowQueryOrder(orderBy);
        var normalizedOrder = string.IsNullOrWhiteSpace(orderBy) ? DiagnosticBounds.DefaultSlowQueryOrderBy : orderBy.Trim().ToLowerInvariant();

        var parameters = new[]
        {
            new QueryParameter("@topN", SqlDbType.Int, topN),
            new QueryParameter("@minElapsedMs", SqlDbType.BigInt, minElapsedMs),
        };

        var plans = await executor.QueryAsync(
            new DiagnosticQuery("get_slow_queries", SlowQueriesSql.Replace(OrderByPlaceholder, orderExpression), parameters),
            reader => new SlowQueryRecord(
                reader.GetString(reader.GetOrdinal("database_object")),
                reader.GetInt64OrZero("execution_count"),
                reader.GetDoubleOrZero("total_elapsed_ms"),
                reader.GetDoubleOrZero("avg_elapsed_ms"),
                reader.GetDoubleOrZero("total_cpu_ms"),
                reader.GetNullableDateTime("last_execution_time"),
                DiagnosticBounds.TruncateStatement(reader.GetNullableString("statement_text"))),
            cancellationToken);

        var requests = await executor.QueryAsync(
            new DiagnosticQuery("get_long_running_requests", LongRunningRequestsSql, parameters),
            reader => new ActiveRequestRecord(
                Convert.ToInt32(reader.GetValue(reader.GetOrdinal("session_id"))),
                reader.GetNullableString("status") ?? string.Empty,
                reader.GetNullableString("command"),
                reader.GetInt64OrZero("elapsed_ms"),
                reader.GetInt64OrZero("cpu_time_ms"),
                reader.GetNullableString("wait_type"),
                reader.GetInt64OrZero("wait_time_ms"),
                reader.GetNullableInt64("blocking_session_id") is { } blockingSpid ? (int)blockingSpid : null,
                DiagnosticBounds.TruncateStatement(reader.GetNullableString("statement_text"))),
            cancellationToken);

        return new SlowQueriesReport(
            DateTimeOffset.UtcNow,
            topN,
            minElapsedMs,
            normalizedOrder,
            plans,
            requests,
            Note: "Plan cache statistics reset on restart or eviction; values reflect only what is currently cached.");
    }

    public async Task<FragmentationReport> CheckIndexFragmentationAsync(
        int topN,
        long minPageCount,
        CancellationToken cancellationToken = default)
    {
        topN = DiagnosticBounds.Clamp(topN, DiagnosticBounds.FragmentationTopNMin, DiagnosticBounds.FragmentationTopNMax);
        minPageCount = DiagnosticBounds.Clamp(minPageCount, DiagnosticBounds.MinPageCountMin, DiagnosticBounds.MinPageCountMax);

        var databaseName = await GetDatabaseNameAsync(cancellationToken);

        var indexes = await executor.QueryAsync(
            new DiagnosticQuery(
                "check_index_fragmentation",
                FragmentationSql,
                [
                    new QueryParameter("@topN", SqlDbType.Int, topN),
                    new QueryParameter("@minPageCount", SqlDbType.BigInt, minPageCount),
                ]),
            reader =>
            {
                var fragmentation = reader.GetDoubleOrZero("avg_fragmentation_in_percent");
                return new IndexFragmentationRecord(
                    reader.GetString(reader.GetOrdinal("schema_name")),
                    reader.GetString(reader.GetOrdinal("table_name")),
                    reader.GetNullableString("index_name") ?? "(heap)",
                    reader.GetNullableString("index_type") ?? string.Empty,
                    fragmentation,
                    reader.GetInt64OrZero("page_count"),
                    RecommendAction(fragmentation));
            },
            cancellationToken);

        return new FragmentationReport(
            DateTimeOffset.UtcNow,
            databaseName,
            topN,
            minPageCount,
            indexes,
            Note: "Uses LIMITED scan mode for low overhead. Rebuild or reorganize only during maintenance windows; this server never executes them.");
    }

    public async Task<ResourceHealthReport> InspectResourceHealthAsync(
        int sampleCount,
        int topWaits,
        CancellationToken cancellationToken = default)
    {
        sampleCount = DiagnosticBounds.Clamp(sampleCount, DiagnosticBounds.ResourceSamplesMin, DiagnosticBounds.ResourceSamplesMax);
        topWaits = DiagnosticBounds.Clamp(topWaits, DiagnosticBounds.TopWaitsMin, DiagnosticBounds.TopWaitsMax);

        var databaseInfo = (await executor.QueryAsync(
            new DiagnosticQuery("inspect_resource_health_database", DatabaseInfoSql, []),
            reader => (
                Name: reader.GetNullableString("database_name") ?? string.Empty,
                Edition: reader.GetNullableString("edition"),
                ServiceObjective: reader.GetNullableString("service_objective")),
            cancellationToken)).Single();

        string? note = null;
        IReadOnlyList<ResourceSample> samples = [];
        try
        {
            samples = await executor.QueryAsync(
                new DiagnosticQuery(
                    "inspect_resource_health_samples",
                    ResourceStatsSql,
                    [new QueryParameter("@sampleCount", SqlDbType.Int, sampleCount)]),
                reader => new ResourceSample(
                    reader.GetDateTime(reader.GetOrdinal("end_time")),
                    reader.GetNullableDouble("avg_cpu_percent"),
                    reader.GetNullableDouble("avg_data_io_percent"),
                    reader.GetNullableDouble("avg_log_write_percent"),
                    reader.GetNullableDouble("avg_memory_usage_percent"),
                    reader.GetNullableDouble("max_worker_percent"),
                    reader.GetNullableDouble("max_session_percent"),
                    null),
                cancellationToken);
        }
        catch (DiagnosticQueryException ex) when (ex.SqlErrorNumber == ResourceStatsMissingObjectError)
        {
            note = "sys.dm_db_resource_stats is unavailable for this database; resource utilization samples were skipped.";
        }

        var waits = await executor.QueryAsync(
            new DiagnosticQuery(
                "inspect_resource_health_waits",
                WaitStatsSql,
                [new QueryParameter("@topWaits", SqlDbType.Int, topWaits)]),
            reader => new WaitStatRecord(
                reader.GetString(reader.GetOrdinal("wait_type")),
                reader.GetInt64OrZero("waiting_tasks_count"),
                reader.GetInt64OrZero("wait_time_ms"),
                reader.GetInt64OrZero("signal_wait_time_ms"),
                reader.GetDoubleOrZero("wait_percent")),
            cancellationToken);

        var sessions = (await executor.QueryAsync(
            new DiagnosticQuery("inspect_resource_health_sessions", SessionSummarySql, []),
            reader => new SessionSummary(
                reader.GetInt32(reader.GetOrdinal("user_sessions")),
                reader.GetInt32(reader.GetOrdinal("active_requests")),
                reader.GetInt32(reader.GetOrdinal("blocked_requests"))),
            cancellationToken)).Single();

        var peak = samples.Count == 0
            ? null
            : samples.MaxBy(s => Math.Max(
                s.AvgCpuPercent ?? 0,
                Math.Max(s.AvgDataIoPercent ?? 0, Math.Max(s.AvgLogWritePercent ?? 0, s.AvgMemoryPercent ?? 0))));

        return new ResourceHealthReport(
            DateTimeOffset.UtcNow,
            databaseInfo.Name,
            databaseInfo.ServiceObjective,
            databaseInfo.Edition,
            samples.Count,
            samples,
            peak,
            waits,
            sessions,
            HealthWarnings.Evaluate(samples, sessions),
            note);
    }

    /// <summary>Maps fragmentation percentage to the standard SQL Server guidance: REBUILD above 30%, REORGANIZE from 5%.</summary>
    public static string RecommendAction(double avgFragmentationPercent) => avgFragmentationPercent switch
    {
        > 30.0 => "REBUILD",
        >= 5.0 => "REORGANIZE",
        _ => "NONE",
    };

    private async Task<string> GetDatabaseNameAsync(CancellationToken cancellationToken)
    {
        var names = await executor.QueryAsync(
            new DiagnosticQuery("database_name", "SELECT DB_NAME() AS database_name;", []),
            reader => reader.GetNullableString("database_name") ?? string.Empty,
            cancellationToken);

        return names.FirstOrDefault() ?? string.Empty;
    }
}
