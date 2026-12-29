using System.Collections.Concurrent;
using System.Globalization;
using System.Threading.Channels;
using Microsoft.Data.Sqlite;

namespace FFXIVMomoTalk.Chat;

internal readonly record struct SqliteMigration(
    int FromVersion,
    int ToVersion,
    string Step,
    Action<SqliteConnection, SqliteTransaction> Apply,
    bool BackupBeforeMigrate = false
);

internal abstract class CharacterSqliteStore : IAsyncDisposable
{
    private readonly string charactersDirectory;
    private readonly string fileName;
    private readonly string storeName;
    private readonly int schemaVersion;
    private readonly string schemaSql;
    private readonly string? indexSql;
    private readonly IReadOnlyList<SqliteMigration> migrations;
    private readonly Action<string>? onInfo;
    private readonly Channel<Action> requests = Channel.CreateUnbounded<Action>(
        new UnboundedChannelOptions { SingleReader = true }
    );

    internal enum OwnerHealthKind
    {
        TransientFailure,
        MigrationFailed,
        Incompatible,
    }

    internal readonly record struct OwnerHealth(OwnerHealthKind Kind, string? Error = null);

    private readonly Task worker;
    private readonly ConcurrentDictionary<ulong, OwnerHealth> ownerHealth = new();
    private SqliteConnection? database;
    private ulong openedCharacter;

    protected CharacterSqliteStore(
        string charactersDirectory,
        string fileName,
        string storeName,
        int schemaVersion,
        string schemaSql,
        string? indexSql = null,
        IReadOnlyList<SqliteMigration>? migrations = null,
        Action<string>? onInfo = null
    )
    {
        this.charactersDirectory = charactersDirectory;
        this.fileName = fileName;
        this.storeName = storeName;
        this.schemaVersion = schemaVersion;
        this.schemaSql = schemaSql;
        this.indexSql = indexSql;
        this.migrations = migrations ?? [];
        this.onInfo = onInfo;
        worker = Task.Run(ProcessRequestsAsync);
    }

    public string FileName => fileName;

    public bool IsIncompatibleFor(ulong owner) =>
        ownerHealth.TryGetValue(owner, out var health) && health.Kind == OwnerHealthKind.Incompatible;

    public bool HasMigrationFailure(ulong owner) =>
        ownerHealth.TryGetValue(owner, out var health) && health.Kind == OwnerHealthKind.MigrationFailed;

    public bool IsFailedFor(ulong owner) => ownerHealth.ContainsKey(owner);

    public bool CanRetryFor(ulong owner) =>
        ownerHealth.TryGetValue(owner, out var health) && health.Kind != OwnerHealthKind.Incompatible;

    public Task RetryMigrationAsync(ulong owner) => EnqueueCore(owner, allowMigrationRetry: true, static connection =>
        {
            using var check = connection.CreateCommand();
            check.CommandText = "SELECT 1;";
            _ = check.ExecuteScalar();
            return true;
        });

    public async ValueTask DisposeAsync()
    {
        requests.Writer.TryComplete();
        await worker.ConfigureAwait(false);
    }

    protected Task<T> Enqueue<T>(ulong owner, Func<SqliteConnection, T> operation) =>
        EnqueueCore(owner, allowMigrationRetry: false, operation);

    private Task<T> EnqueueCore<T>(ulong owner, bool allowMigrationRetry, Func<SqliteConnection, T> operation)
    {
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (
            !requests.Writer.TryWrite(() =>
            {
                try
                {
                    var result = operation(OpenDatabase(owner, allowMigrationRetry));
                    ownerHealth.TryRemove(owner, out _);
                    completion.SetResult(result);
                }
                catch (Exception exception)
                {
                    ownerHealth.TryAdd(owner, new(OwnerHealthKind.TransientFailure));
                    completion.SetException(exception);
                }
            })
        )
        {
            completion.SetException(new ObjectDisposedException(GetType().Name));
        }

        return completion.Task;
    }

    protected static void BindConversationKey(SqliteCommand command, ConversationKey key)
    {
        command.Parameters.AddWithValue("$kind", (int)key.Kind);
        command.Parameters.AddWithValue("$stableKey", key.StableKey);
    }

    protected static void BindContentId(SqliteCommand command, string name, ulong contentId) =>
        command.Parameters.AddWithValue(name, unchecked((long)contentId));

    protected static ulong ReadContentId(SqliteDataReader reader, int ordinal) =>
        unchecked((ulong)reader.GetInt64(ordinal));

    protected virtual void OnDatabaseOpened(ulong owner) => _ = owner;

    private async Task ProcessRequestsAsync()
    {
        try
        {
            await foreach (var request in requests.Reader.ReadAllAsync().ConfigureAwait(false))
                request();
        }
        finally
        {
            database?.Dispose();
            database = null;
            openedCharacter = 0;
        }
    }

    private SqliteConnection OpenDatabase(ulong owner, bool allowMigrationRetry)
    {
        var hadHealth = ownerHealth.TryGetValue(owner, out var health);
        if (hadHealth && health.Kind == OwnerHealthKind.Incompatible)
            throw new InvalidDataException(health.Error);

        if (!allowMigrationRetry && hadHealth && health.Kind == OwnerHealthKind.MigrationFailed)
        {
            throw new InvalidOperationException(
                $"{health.Error} Automatic migration retries are paused for this character until retried or the plugin is reloaded."
            );
        }

        if (
            database is not null
            && openedCharacter == owner
            && (!hadHealth || health.Kind != OwnerHealthKind.MigrationFailed)
        )
            return database;

        database?.Dispose();
        database = null;
        openedCharacter = 0;
        var characterDir = Path.Combine(charactersDirectory, $"{owner:X16}");
        Directory.CreateDirectory(characterDir);
        var path = Path.Combine(characterDir, fileName);
        var existed = File.Exists(path) && new FileInfo(path).Length > 0;
        var options = new SqliteConnectionStringBuilder { DataSource = path, Pooling = false };
        var next = new SqliteConnection(options.ToString());
        try
        {
            next.Open();
            using (var pragmas = next.CreateCommand())
            {
                pragmas.CommandText = "PRAGMA foreign_keys = ON; PRAGMA busy_timeout = 5000;";
                pragmas.ExecuteNonQuery();
            }

            if (existed)
            {
                using var versionCmd = next.CreateCommand();
                versionCmd.CommandText = "PRAGMA user_version;";
                var version = Convert.ToInt32(versionCmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                if (version < 1 || version > schemaVersion)
                {
                    var message =
                        $"Unrecognized {storeName} database schema version {version} at '{path}' (expected {schemaVersion}). Existing file was preserved.";
                    ownerHealth[owner] = new(OwnerHealthKind.Incompatible, message);
                    throw new InvalidDataException(message);
                }

                while (version < schemaVersion)
                {
                    var step = FindMigration(version);
                    if (step is not { } migration)
                    {
                        var message =
                            $"Unrecognized {storeName} database schema version {version} at '{path}' (expected {schemaVersion}). Existing file was preserved.";
                        ownerHealth[owner] = new(OwnerHealthKind.Incompatible, message);
                        throw new InvalidDataException(message);
                    }

                    string? backupPath = null;
                    if (migration.BackupBeforeMigrate)
                    {
                        try
                        {
                            backupPath = BackupDatabase(next, path, migration);
                        }
                        catch (Exception exception)
                        {
                            ownerHealth[owner] = new(OwnerHealthKind.MigrationFailed, exception.Message);
                            throw;
                        }
                    }

                    try
                    {
                        using var transaction = next.BeginTransaction();
                        migration.Apply(next, transaction);
                        using var updateVersion = next.CreateCommand();
                        updateVersion.Transaction = transaction;
                        updateVersion.CommandText = $"PRAGMA user_version = {migration.ToVersion};";
                        updateVersion.ExecuteNonQuery();
                        transaction.Commit();
                        version = migration.ToVersion;
                    }
                    catch (Exception exception)
                    {
                        var backupNote = backupPath is not null ? $" Backup path: '{backupPath}'." : string.Empty;
                        var message =
                            $"Failed to migrate {storeName} database at '{path}' from v{migration.FromVersion} to v{migration.ToVersion} during '{migration.Step}'. Existing file was preserved at v{version}.{backupNote}";
                        ownerHealth[owner] = new(OwnerHealthKind.MigrationFailed, message);
                        throw new InvalidOperationException(message, exception);
                    }
                }

                if (indexSql is not null)
                {
                    using var indexes = next.CreateCommand();
                    indexes.CommandText = indexSql;
                    indexes.ExecuteNonQuery();
                }
            }
            else
            {
                using var transaction = next.BeginTransaction();
                using var command = next.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = $"{schemaSql}\n{indexSql}\nPRAGMA user_version = {schemaVersion};";
                command.ExecuteNonQuery();
                transaction.Commit();
            }

            using (var wal = next.CreateCommand())
            {
                wal.CommandText = "PRAGMA journal_mode = WAL; PRAGMA synchronous = NORMAL;";
                wal.ExecuteNonQuery();
            }

            openedCharacter = owner;
            database = next;
            OnDatabaseOpened(owner);
            if (
                allowMigrationRetry
                && ownerHealth.TryGetValue(owner, out var previous)
                && previous.Kind == OwnerHealthKind.MigrationFailed
            )
            {
                ownerHealth.TryRemove(owner, out _);
            }
            return next;
        }
        catch
        {
            next.Dispose();
            throw;
        }
    }

    private string BackupDatabase(SqliteConnection source, string path, SqliteMigration migration)
    {
        var backupBase = $"{path}.v{migration.FromVersion}.bak";
        var backupPath = backupBase;
        for (var copy = 1; File.Exists(backupPath); copy++)
            backupPath = $"{backupBase}.{copy}";

        string? tempPath = $"{backupPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            var backupOptions = new SqliteConnectionStringBuilder { DataSource = tempPath, Pooling = false };
            using (var destination = new SqliteConnection(backupOptions.ToString()))
            {
                destination.Open();
                source.BackupDatabase(destination);
                using var resetMode = destination.CreateCommand();
                resetMode.CommandText = "PRAGMA journal_mode = DELETE;";
                resetMode.ExecuteNonQuery();
            }

            File.Move(tempPath, backupPath, overwrite: false);
            tempPath = null;
            onInfo?.Invoke(
                $"{storeName} v{migration.FromVersion} backup created at '{backupPath}'. To roll back, close the game, delete any '{path}-wal' and '{path}-shm' files if present, and replace '{path}' with a copy of this backup."
            );
            return backupPath;
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException(
                $"Failed to migrate {storeName} database at '{path}' from v{migration.FromVersion} to v{migration.ToVersion} during 'back up v{migration.FromVersion} database'. Existing file was preserved at v{migration.FromVersion}.",
                exception
            );
        }
        finally
        {
            if (tempPath is not null)
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
            }
        }
    }

    private SqliteMigration? FindMigration(int version)
    {
        foreach (var step in migrations)
        {
            if (step.FromVersion == version && step.ToVersion > version && step.ToVersion <= schemaVersion)
                return step;
        }

        return null;
    }
}
