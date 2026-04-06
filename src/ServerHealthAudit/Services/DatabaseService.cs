using System.IO;
using Microsoft.Data.Sqlite;
using ServerHealthAudit.Models;

namespace ServerHealthAudit.Services;

/// <summary>
/// Persists metric snapshots to a local SQLite database using raw ADO.NET.
/// </summary>
public sealed class DatabaseService : IDatabaseService
{
    private readonly string _connectionString;
    private bool _initialized;

    public DatabaseService(string? dbPath = null)
    {
        var path = dbPath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ServerHealthAudit",
            "metrics.db");

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        _connectionString = $"Data Source={path};Cache=Shared;";
    }

    public async Task InitializeAsync()
    {
        if (_initialized) return;
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync();

        const string ddl = """
            CREATE TABLE IF NOT EXISTS MetricRecords (
                Id              INTEGER PRIMARY KEY AUTOINCREMENT,
                Timestamp       TEXT    NOT NULL,
                CpuUsage        REAL    NOT NULL,
                RamUsage        REAL    NOT NULL,
                UsedRamBytes    INTEGER NOT NULL,
                TotalRamBytes   INTEGER NOT NULL,
                HealthScore     INTEGER NOT NULL
            );
            CREATE INDEX IF NOT EXISTS idx_timestamp ON MetricRecords(Timestamp);
            """;

        await using var cmd = new SqliteCommand(ddl, conn);
        await cmd.ExecuteNonQueryAsync();
        _initialized = true;
    }

    public async Task SaveMetricAsync(SystemMetrics metrics)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
            INSERT INTO MetricRecords
                (Timestamp, CpuUsage, RamUsage, UsedRamBytes, TotalRamBytes, HealthScore)
            VALUES
                (@ts, @cpu, @ram, @used, @total, @health)
            """;

        await using var cmd = new SqliteCommand(sql, conn);
        cmd.Parameters.AddWithValue("@ts", metrics.Timestamp.ToString("O"));
        cmd.Parameters.AddWithValue("@cpu", metrics.CpuUsagePercent);
        cmd.Parameters.AddWithValue("@ram", metrics.RamUsagePercent);
        cmd.Parameters.AddWithValue("@used", metrics.UsedRamBytes);
        cmd.Parameters.AddWithValue("@total", metrics.TotalRamBytes);
        cmd.Parameters.AddWithValue("@health", metrics.HealthScore);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<IReadOnlyList<MetricRecord>> GetHistoryAsync(DateTime from, DateTime to)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
            SELECT Id, Timestamp, CpuUsage, RamUsage, UsedRamBytes, TotalRamBytes, HealthScore
            FROM MetricRecords
            WHERE Timestamp BETWEEN @from AND @to
            ORDER BY Timestamp ASC
            """;

        await using var cmd = new SqliteCommand(sql, conn);
        cmd.Parameters.AddWithValue("@from", from.ToString("O"));
        cmd.Parameters.AddWithValue("@to", to.ToString("O"));

        return await ReadRecordsAsync(cmd);
    }

    public async Task<IReadOnlyList<MetricRecord>> GetRecentAsync(int count)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
            SELECT Id, Timestamp, CpuUsage, RamUsage, UsedRamBytes, TotalRamBytes, HealthScore
            FROM MetricRecords
            ORDER BY Timestamp DESC
            LIMIT @count
            """;

        await using var cmd = new SqliteCommand(sql, conn);
        cmd.Parameters.AddWithValue("@count", count);

        var records = await ReadRecordsAsync(cmd);
        return records.Reverse().ToList().AsReadOnly();
    }

    private static async Task<IReadOnlyList<MetricRecord>> ReadRecordsAsync(SqliteCommand cmd)
    {
        var result = new List<MetricRecord>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            result.Add(new MetricRecord
            {
                Id = reader.GetInt64(0),
                Timestamp = DateTime.Parse(reader.GetString(1), null, System.Globalization.DateTimeStyles.RoundtripKind),
                CpuUsagePercent = reader.GetDouble(2),
                RamUsagePercent = reader.GetDouble(3),
                UsedRamBytes = reader.GetInt64(4),
                TotalRamBytes = reader.GetInt64(5),
                HealthScore = reader.GetInt32(6)
            });
        }
        return result.AsReadOnly();
    }

    public void Dispose() { /* connections are closed per operation */ }
}
