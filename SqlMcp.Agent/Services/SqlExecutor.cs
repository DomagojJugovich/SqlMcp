using System.Data;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using SqlMcp.Agent.Models;

namespace SqlMcp.Agent.Services;

public class SqlExecutor(IConfiguration config, ILogger<SqlExecutor> logger)
{
    private readonly string _connectionString =
        config.GetConnectionString("SqlServer")
        ?? throw new InvalidOperationException("ConnectionStrings:SqlServer must be configured.");

    public async Task<SqlResult> ExecuteAsync(SqlRequest request, CancellationToken ct)
    {
        logger.LogInformation("Executing SQL (correlation: {Id}): {Query}", request.CorrelationId, request.Query);

        try
        {
            await using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync(ct);

            await using var cmd = new SqlCommand(request.Query, conn)
            {
                CommandTimeout = request.TimeoutSeconds
            };

            await using var reader = await cmd.ExecuteReaderAsync(CommandBehavior.Default, ct);

            var data = await FormatResultAsync(reader, ct);
            return new SqlResult(request.CorrelationId, true, data, null);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "SQL execution failed (correlation: {Id})", request.CorrelationId);
            return new SqlResult(request.CorrelationId, false, null, ex.Message);
        }
    }

    private static async Task<string> FormatResultAsync(SqlDataReader reader, CancellationToken ct)
    {
        var resultSets = new List<object>();

        do
        {
            var columns = Enumerable.Range(0, reader.FieldCount)
                .Select(i => reader.GetName(i))
                .ToList();

            var rows = new List<Dictionary<string, object?>>();

            while (await reader.ReadAsync(ct))
            {
                var row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < reader.FieldCount; i++)
                    row[columns[i]] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                rows.Add(row);
            }

            if (reader.RecordsAffected >= 0 && rows.Count == 0)
                resultSets.Add(new { rowsAffected = reader.RecordsAffected });
            else
                resultSets.Add(new { columns, rows });

        } while (await reader.NextResultAsync(ct));

        return resultSets.Count == 1
            ? JsonSerializer.Serialize(resultSets[0], JsonOptions)
            : JsonSerializer.Serialize(resultSets, JsonOptions);
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };
}
