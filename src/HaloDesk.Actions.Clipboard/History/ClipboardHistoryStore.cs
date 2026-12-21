using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;

namespace HaloDesk.Actions.Clipboard.History;

/// <summary>One clipboard history entry.</summary>
/// <param name="Id">Row id.</param>
/// <param name="Text">The copied text. Never log it.</param>
/// <param name="Pinned">Whether the entry is pinned (exempt from limits and clearing).</param>
/// <param name="LastUsedUtc">When it was last copied or pasted.</param>
public sealed record ClipboardEntry(long Id, string Text, bool Pinned, DateTimeOffset LastUsedUtc);

/// <summary>
/// Local SQLite store for clipboard history (<c>%LocalAppData%\HaloDesk\clipboard.db</c>). Identical text is stored once and
/// moved to the top when copied again. Thread-safe; every call uses its own pooled connection.
/// </summary>
public sealed class ClipboardHistoryStore
{
    private readonly string _connectionString;
    private readonly TimeProvider _time;

    /// <summary>Initializes a new instance of the <see cref="ClipboardHistoryStore"/> class.</summary>
    /// <param name="databasePath">Database file path.</param>
    /// <param name="time">Clock (tests pass a fake one).</param>
    public ClipboardHistoryStore(string databasePath, TimeProvider? time = null)
    {
        DatabasePath = databasePath;
        _time = time ?? TimeProvider.System;
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Private,
            Pooling = true,
        }.ToString();
    }

    /// <summary>Gets the database file path.</summary>
    public string DatabasePath { get; }

    /// <summary>Creates the database and schema if needed.</summary>
    public void Initialize()
    {
        var directory = Path.GetDirectoryName(DatabasePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        Execute("""
            PRAGMA journal_mode = WAL;
            CREATE TABLE IF NOT EXISTS entries (
                id          INTEGER PRIMARY KEY AUTOINCREMENT,
                text        TEXT    NOT NULL,
                hash        TEXT    NOT NULL UNIQUE,
                created_utc INTEGER NOT NULL,
                used_utc    INTEGER NOT NULL,
                pinned      INTEGER NOT NULL DEFAULT 0
            );
            CREATE INDEX IF NOT EXISTS ix_entries_used ON entries (pinned DESC, used_utc DESC);
            """);
    }

    /// <summary>Adds text, or moves an identical existing entry to the top.</summary>
    /// <param name="text">Copied text.</param>
    /// <returns>The entry id.</returns>
    public long Add(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var now = _time.GetUtcNow().ToUnixTimeMilliseconds();
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO entries (text, hash, created_utc, used_utc) VALUES ($text, $hash, $now, $now)
            ON CONFLICT (hash) DO UPDATE SET used_utc = excluded.used_utc;
            SELECT id FROM entries WHERE hash = $hash;
            """;
        command.Parameters.AddWithValue("$text", text);
        command.Parameters.AddWithValue("$hash", Hash(text));
        command.Parameters.AddWithValue("$now", now);
        return (long)command.ExecuteScalar()!;
    }

    /// <summary>Returns entries for the ring: pinned first, then most recently used.</summary>
    /// <param name="count">Maximum number of entries.</param>
    /// <returns>The entries.</returns>
    public IReadOnlyList<ClipboardEntry> GetRecent(int count)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, text, pinned, used_utc FROM entries ORDER BY pinned DESC, used_utc DESC, id DESC LIMIT $count;";
        command.Parameters.AddWithValue("$count", count);
        return Read(command);
    }

    /// <summary>Gets one entry.</summary>
    /// <param name="id">Entry id.</param>
    /// <returns>The entry, or <see langword="null"/>.</returns>
    public ClipboardEntry? Get(long id)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, text, pinned, used_utc FROM entries WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id);
        return Read(command).FirstOrDefault();
    }

    /// <summary>Pins or unpins an entry.</summary>
    /// <param name="id">Entry id.</param>
    /// <param name="pinned">New state.</param>
    /// <returns><see langword="true"/> if the entry exists.</returns>
    public bool SetPinned(long id, bool pinned) =>
        Execute("UPDATE entries SET pinned = $pinned WHERE id = $id;", ("$pinned", pinned ? 1 : 0), ("$id", id)) > 0;

    /// <summary>Deletes unpinned entries beyond <paramref name="limit"/> or older than <paramref name="maxAge"/>.</summary>
    /// <param name="limit">Most unpinned entries kept.</param>
    /// <param name="maxAge">Oldest unpinned entry kept.</param>
    /// <returns>Number of deleted entries.</returns>
    public int Prune(int limit, TimeSpan maxAge)
    {
        var cutoff = (_time.GetUtcNow() - maxAge).ToUnixTimeMilliseconds();
        return Execute(
            """
            DELETE FROM entries WHERE pinned = 0 AND (
                used_utc < $cutoff
                OR id NOT IN (SELECT id FROM entries WHERE pinned = 0 ORDER BY used_utc DESC, id DESC LIMIT $limit));
            """,
            ("$cutoff", cutoff),
            ("$limit", limit));
    }

    /// <summary>Deletes every unpinned entry.</summary>
    /// <param name="includePinned">Also delete pinned entries.</param>
    /// <returns>Number of deleted entries.</returns>
    public int Clear(bool includePinned = false)
    {
        var deleted = Execute(includePinned ? "DELETE FROM entries;" : "DELETE FROM entries WHERE pinned = 0;");
        Execute("PRAGMA wal_checkpoint(TRUNCATE); VACUUM;");
        return deleted;
    }

    /// <summary>Counts entries.</summary>
    /// <returns>The number of entries.</returns>
    public long Count()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM entries;";
        return (long)command.ExecuteScalar()!;
    }

    private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    private static List<ClipboardEntry> Read(SqliteCommand command)
    {
        var entries = new List<ClipboardEntry>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            entries.Add(new ClipboardEntry(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetInt64(2) != 0,
                DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(3))));
        }

        return entries;
    }

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    private int Execute(string sql, params (string Name, object Value)[] parameters)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        return command.ExecuteNonQuery();
    }
}
