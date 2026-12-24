using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Data.Sqlite;
using EarbudBatteryTray.Models;

namespace EarbudBatteryTray.Persistence;

public sealed class SqliteReadingHistory : IReadingHistory
{
    private static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "EarbudBatteryTray", "history.db");

    private readonly string _connectionString;

    public SqliteReadingHistory(string? databasePath = null)
    {
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath ?? DefaultPath,
            Mode = SqliteOpenMode.ReadWriteCreate
        }.ToString();
        Initialize();
    }

    public void Append(IReadOnlyList<Reading> readings, DateTime when)
    {
        try
        {
            using var connection = Open();
            using var transaction = connection.BeginTransaction();
            foreach (var reading in readings)
            {
                if (reading.Stale || reading.Percent < 0) continue;
                using var command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = "INSERT INTO readings (device_name, percent, charging, recorded_at) VALUES ($name, $percent, $charging, $when)";
                command.Parameters.AddWithValue("$name", reading.Name);
                command.Parameters.AddWithValue("$percent", reading.Percent);
                command.Parameters.AddWithValue("$charging", reading.Charging ? 1 : 0);
                command.Parameters.AddWithValue("$when", when.ToUniversalTime().ToString("O"));
                command.ExecuteNonQuery();
            }
            using var cleanup = connection.CreateCommand();
            cleanup.Transaction = transaction;
            cleanup.CommandText = "DELETE FROM readings WHERE recorded_at < $cutoff";
            cleanup.Parameters.AddWithValue("$cutoff", DateTime.UtcNow.AddDays(-90).ToString("O"));
            cleanup.ExecuteNonQuery();
            transaction.Commit();
        }
        catch
        {
        }
    }

    public IReadOnlyList<HistoryPoint> Query(string deviceName, DateTime since)
    {
        var points = new List<HistoryPoint>();
        try
        {
            using var connection = Open();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT device_name, percent, charging, recorded_at FROM readings WHERE device_name = $name AND recorded_at >= $since ORDER BY recorded_at";
            command.Parameters.AddWithValue("$name", deviceName);
            command.Parameters.AddWithValue("$since", since.ToUniversalTime().ToString("O"));
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                points.Add(new HistoryPoint(
                    reader.GetString(0),
                    reader.GetInt32(1),
                    DateTime.Parse(reader.GetString(3)).ToLocalTime(),
                    reader.GetInt32(2) != 0));
            }
        }
        catch
        {
        }
        return points;
    }

    private void Initialize()
    {
        try
        {
            using var connection = Open();
            using var command = connection.CreateCommand();
            command.CommandText = "CREATE TABLE IF NOT EXISTS readings (device_name TEXT NOT NULL, percent INTEGER NOT NULL, charging INTEGER NOT NULL, recorded_at TEXT NOT NULL); CREATE INDEX IF NOT EXISTS ix_readings_device_time ON readings (device_name, recorded_at);";
            command.ExecuteNonQuery();
        }
        catch
        {
        }
    }

    private SqliteConnection Open()
    {
        var builder = new SqliteConnectionStringBuilder(_connectionString);
        if (builder.DataSource != ":memory:")
            Directory.CreateDirectory(Path.GetDirectoryName(builder.DataSource)!);
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }
}
