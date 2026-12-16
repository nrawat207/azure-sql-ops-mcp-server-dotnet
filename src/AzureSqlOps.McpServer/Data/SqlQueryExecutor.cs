using System.Data;
using System.Data.Common;
using Azure.Core;
using Azure.Identity;
using AzureSqlOps.McpServer.Configuration;
using AzureSqlOps.McpServer.Security;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AzureSqlOps.McpServer.Data;

public sealed class SqlQueryExecutor : ISqlQueryExecutor
{
    private readonly AzureSqlOptions _options;
    private readonly ILogger<SqlQueryExecutor> _logger;
    private readonly TokenCredential _credential;

    public SqlQueryExecutor(IOptions<AzureSqlOptions> options, ILogger<SqlQueryExecutor> logger)
    {
        _options = options.Value;
        _logger = logger;
        _credential = new DefaultAzureCredential();
    }

    public async Task<IReadOnlyList<T>> QueryAsync<T>(
        DiagnosticQuery query,
        Func<DbDataReader, T> map,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(map);
        ReadOnlyQueryGuard.EnsureReadOnly(query.Sql);

        var builder = new SqlConnectionStringBuilder(_options.ConnectionString)
        {
            ApplicationIntent = ApplicationIntent.ReadOnly,
            Encrypt = SqlConnectionEncryptOption.Mandatory,
            TrustServerCertificate = false,
            ConnectTimeout = _options.ConnectTimeoutSeconds,
        };

        await using var connection = new SqlConnection(builder.ConnectionString);
        if (UsesEntraIdToken(builder))
        {
            var token = await _credential.GetTokenAsync(
                new TokenRequestContext([_options.TokenScope]), cancellationToken);
            connection.AccessToken = token.Token;
        }

        try
        {
            await connection.OpenAsync(cancellationToken);

            await using var command = connection.CreateCommand();
            command.CommandText = query.Sql;
            command.CommandTimeout = _options.CommandTimeoutSeconds;
            command.CommandType = CommandType.Text;

            foreach (var parameter in query.Parameters)
            {
                command.Parameters.Add(new SqlParameter(parameter.Name, parameter.SqlType) { Value = parameter.Value ?? DBNull.Value });
            }

            var results = new List<T>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                results.Add(map(reader));
            }

            return results;
        }
        catch (SqlException ex)
        {
            // Log only the error number; the message may echo server or object names.
            _logger.LogWarning("Diagnostic query {QueryName} failed with SQL error {SqlErrorNumber}.", query.Name, ex.Number);
            throw new DiagnosticQueryException(query.Name, ex.Number, ex);
        }
    }

    /// <summary>True when no SQL authentication or integrated security is configured, so an Entra ID token must be supplied.</summary>
    internal static bool UsesEntraIdToken(SqlConnectionStringBuilder builder)
    {
        if (!string.IsNullOrEmpty(builder.UserID) || !string.IsNullOrEmpty(builder.Password))
        {
            return false;
        }

        if (builder.IntegratedSecurity)
        {
            return false;
        }

        return builder.Authentication == SqlAuthenticationMethod.NotSpecified;
    }
}

public sealed class DiagnosticQueryException(string queryName, int sqlErrorNumber, Exception inner)
    : Exception($"Diagnostic query '{queryName}' failed (SQL error {sqlErrorNumber}).", inner)
{
    public string QueryName { get; } = queryName;

    public int SqlErrorNumber { get; } = sqlErrorNumber;
}
