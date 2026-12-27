#!/usr/bin/env dotnet
// dotnet run --file tests/FriendProfileAndCacheMigration.cs
#:property PublishAot=false
#:package Microsoft.Data.Sqlite@10.0.8
#:package SQLitePCLRaw.bundle_e_sqlite3@3.0.3
#:include ../src/FFXIVMomoTalk/Chat/ChatModels.cs
#:include ../src/FFXIVMomoTalk/Chat/CharacterSqliteStore.cs
#:include ../src/FFXIVMomoTalk/Migrations/Cache/V1ToV2.cs
#:include ../src/FFXIVMomoTalk/Migrations/Cache/V2ToV3.cs
#:include ../src/FFXIVMomoTalk/Migrations/Cache/V3ToV4.cs
#:include ../src/FFXIVMomoTalk/Migrations/Cache/V4ToV5.cs
#:include ../src/FFXIVMomoTalk/Chat/CacheStore.cs
#:include ../src/FFXIVMomoTalk/Chat/FriendProfileStore.cs

using System.Globalization;
using FFXIVMomoTalk.Chat;
using Microsoft.Data.Sqlite;

var directory = Directory.CreateTempSubdirectory("momotalk-friend-profile-");
try
{
    await VerifyFreshCacheStoreAsync(directory.FullName);
    await VerifyV1ToV5CacheMigrationAsync(directory.FullName);
    await VerifyV2ToV5CacheMigrationAsync(directory.FullName);
    await VerifyV3ToV5CacheMigrationAsync(directory.FullName);
    await VerifyV4ToV5MigrationRollbackRetryAndRestoreAsync(directory.FullName);
    await VerifyWalBackupUsesDeleteModeAndRollbackClearsSidecarsAsync(directory.FullName);
    await VerifyUnknownVersionPreservedAsync(directory.FullName);
    await VerifyFailedMigrationRollbackAndRetryAsync(directory.FullName);
    await VerifyFailedBackupMigrationRollbackAndRetryAsync(directory.FullName);
    await VerifyFriendProfileStoreAndParsingAsync(directory.FullName);

    Console.WriteLine(
        "CacheStore v1-v4->v5 migrations, player_track_notes CRUD, rollback/retry, backup restore, version guard, and FriendProfileStore checks passed."
    );
}
finally
{
    directory.Delete(recursive: true);
}

static async Task VerifyFreshCacheStoreAsync(string root)
{
    const ulong owner = 0x1001UL;
    var storeRoot = Path.Combine(root, "fresh");
    await using var cache = new CacheStore(storeRoot);
    var friend1 = new CachedFriend(new PlayerIdentity(101, "Alpha", 21, "Phoenix"), 1_700_000_000L);
    var friend2 = new CachedFriend(new PlayerIdentity(102, "Beta", 22, "Shiva"), 0L);

    await cache.SyncFriendsAsync(owner, [friend1, friend2]);
    var read = await cache.ReadCachedFriendsAsync(owner);
    if (read is null || read.Count != 2)
        throw new InvalidOperationException("Fresh CacheStore did not return synced friends.");

    var byId = read.ToDictionary(item => item.Player.ContentId);
    if (byId[101].AddedAt != 1_700_000_000L || byId[102].AddedAt != 0L || byId[101].Player.Name != "Alpha")
        throw new InvalidOperationException("Fresh CacheStore did not preserve friend AddedAt values.");

    var friendPin = new PinKey(PinScope.Friend, ConversationKey.Tell(101));
    var chatPin = new PinKey(PinScope.Chat, ConversationKey.Tell(101));
    var groupPin = new PinKey(PinScope.Group, ConversationKey.FreeCompany(10));
    await cache.PinItemAsync(owner, friendPin);
    await cache.PinItemAsync(owner, chatPin);
    await cache.PinItemAsync(owner, groupPin);
    var pinned = await cache.ReadPinnedItemsAsync(owner);
    if (pinned.Count != 3 || !pinned.Contains(friendPin) || !pinned.Contains(chatPin) || !pinned.Contains(groupPin))
        throw new InvalidOperationException("Fresh CacheStore did not persist scoped pinned items.");

    await cache.UnpinItemAsync(owner, friendPin);
    pinned = await cache.ReadPinnedItemsAsync(owner);
    if (pinned.Count != 2 || pinned.Contains(friendPin) || !pinned.Contains(chatPin))
        throw new InvalidOperationException("Unpinning a scoped item affected other scopes.");

    using (
        var check = new SqliteConnection(
            $"Data Source={Path.Combine(storeRoot, $"{owner:X16}", "cache.sqlite3")};Pooling=False"
        )
    )
    {
        check.Open();
        using var ver = check.CreateCommand();
        ver.CommandText = "PRAGMA user_version;";
        if (Convert.ToInt32(ver.ExecuteScalar(), CultureInfo.InvariantCulture) != 5)
            throw new InvalidOperationException("Fresh CacheStore must initialize at schema version 5.");
    }

    const ulong otherOwner = 0x1002UL;
    await cache.SavePlayerTrackNotesAsync(
        owner,
        [new(101UL, "Line 1\r\n\r\nLine 3 😀"), new(102UL, "  temp note  "), new(103UL, "   \r\n ")]
    );
    await cache.SavePlayerTrackNotesAsync(otherOwner, [new(101UL, "Other owner note")]);

    var ownerNotes = await cache.ReadPlayerTrackNotesAsync(owner);
    var otherNotes = await cache.ReadPlayerTrackNotesAsync(otherOwner);
    if (
        ownerNotes.Count != 2
        || ownerNotes[101UL] != "Line 1\n\nLine 3 😀"
        || ownerNotes[102UL] != "temp note"
        || otherNotes.Count != 1
        || otherNotes[101UL] != "Other owner note"
    )
    {
        throw new InvalidOperationException("PlayerTrack note batch persistence or character isolation failed.");
    }

    await cache.SyncFriendsAsync(owner, [friend1]);
    ownerNotes = await cache.ReadPlayerTrackNotesAsync(owner);
    if (ownerNotes.Count != 2 || ownerNotes[101UL] != "Line 1\n\nLine 3 😀")
        throw new InvalidOperationException("SyncFriendsAsync must not overwrite or wipe player_track_notes.");

    await cache.SavePlayerTrackNotesAsync(owner, [new(102UL, null)]);
    ownerNotes = await cache.ReadPlayerTrackNotesAsync(owner);
    if (ownerNotes.Count != 1 || ownerNotes.ContainsKey(102UL) || !ownerNotes.ContainsKey(101UL))
        throw new InvalidOperationException(
            "SavePlayerTrackNotesAsync(null) did not delete only the target friend note."
        );

    await cache.SavePlayerTrackNotesAsync(owner, [new(101UL, " \n ")]);
    ownerNotes = await cache.ReadPlayerTrackNotesAsync(owner);
    if (ownerNotes.Count != 0)
        throw new InvalidOperationException("Saving blank PlayerTrack note in batch did not delete the entry.");
}

static async Task VerifyV1ToV5CacheMigrationAsync(string root)
{
    const ulong owner = 0x2002UL;
    var storeRoot = Path.Combine(root, "migrate");
    var charDir = Path.Combine(storeRoot, $"{owner:X16}");
    Directory.CreateDirectory(charDir);
    var dbPath = Path.Combine(charDir, "cache.sqlite3");

    using (var seed = new SqliteConnection($"Data Source={dbPath};Pooling=False"))
    {
        seed.Open();
        using var cmd = seed.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE cached_friends (
                content_id INTEGER PRIMARY KEY,
                display_name TEXT NOT NULL,
                world_id INTEGER NOT NULL,
                world_name TEXT NOT NULL
            );
            CREATE TABLE cached_channels (
                kind INTEGER NOT NULL,
                slot INTEGER NOT NULL,
                stable_key TEXT NOT NULL,
                display_name TEXT NOT NULL,
                has_real_name INTEGER NOT NULL,
                PRIMARY KEY (kind, slot)
            );
            CREATE TABLE hidden_conversations (
                kind INTEGER NOT NULL,
                stable_key TEXT NOT NULL,
                PRIMARY KEY (kind, stable_key)
            );
            CREATE TABLE store_meta (
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL
            );
            INSERT INTO cached_friends (content_id, display_name, world_id, world_name)
            VALUES (5001, 'Legacy Friend', 33, 'Twintania');
            INSERT INTO cached_channels (kind, slot, stable_key, display_name, has_real_name)
            VALUES (1, 0, 'FC01', 'Legacy FC', 1);
            INSERT INTO hidden_conversations (kind, stable_key)
            VALUES (0, '0000000000001389');
            INSERT INTO store_meta (key, value) VALUES ('friends_cached_at', '1700000000000');
            INSERT INTO store_meta (key, value) VALUES ('fc_cached_at', '1700000000000');
            PRAGMA user_version = 1;
            """;
        cmd.ExecuteNonQuery();
    }

    await using var cache = new CacheStore(storeRoot);
    var friends = await cache.ReadCachedFriendsAsync(owner);
    if (
        friends
        is not [{ Player: { ContentId: 5001, Name: "Legacy Friend", WorldId: 33, World: "Twintania" }, AddedAt: 0L }]
    )
        throw new InvalidOperationException("V1 cache friends were not preserved after v1->v2 migration.");

    var channels = await cache.ReadCachedChannelsAsync(owner);
    if (!channels.HasFreeCompany || channels.FreeCompany?.Name != "Legacy FC")
        throw new InvalidOperationException("V1 cached channels were not preserved after migration.");

    var hidden = await cache.ReadHiddenConversationsAsync(owner);
    if (!hidden.ContainsKey(ConversationKey.Tell(5001)))
        throw new InvalidOperationException("V1 hidden conversations were not preserved after migration.");

    using (var check = new SqliteConnection($"Data Source={dbPath};Pooling=False"))
    {
        check.Open();
        using var ver = check.CreateCommand();
        ver.CommandText = "PRAGMA user_version;";
        var version = Convert.ToInt32(ver.ExecuteScalar(), CultureInfo.InvariantCulture);
        if (version != 5)
            throw new InvalidOperationException($"Expected migrated cache.sqlite3 user_version 5, got {version}.");
    }

    var emptyNotes = await cache.ReadPlayerTrackNotesAsync(owner);
    if (emptyNotes.Count != 0)
        throw new InvalidOperationException("Migrated v1->v5 player_track_notes table must start empty.");

    await cache.SyncFriendsAsync(
        owner,
        [new CachedFriend(new PlayerIdentity(5001, "Legacy Friend", 33, "Twintania"), 1_710_000_000L)]
    );
    var updated = await cache.ReadCachedFriendsAsync(owner);
    if (updated is not [{ AddedAt: 1_710_000_000L }])
        throw new InvalidOperationException("Migrated CacheStore failed to persist updated AddedAt.");
}

static async Task VerifyV2ToV5CacheMigrationAsync(string root)
{
    const ulong owner = 0x2003UL;
    var storeRoot = Path.Combine(root, "migrate-v2");
    var charDir = Path.Combine(storeRoot, $"{owner:X16}");
    Directory.CreateDirectory(charDir);
    var dbPath = Path.Combine(charDir, "cache.sqlite3");

    using (var seed = new SqliteConnection($"Data Source={dbPath};Pooling=False"))
    {
        seed.Open();
        using var cmd = seed.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE cached_friends (
                content_id INTEGER PRIMARY KEY,
                display_name TEXT NOT NULL,
                world_id INTEGER NOT NULL,
                world_name TEXT NOT NULL,
                added_at INTEGER NOT NULL DEFAULT 0
            );
            CREATE TABLE cached_channels (
                kind INTEGER NOT NULL,
                slot INTEGER NOT NULL,
                stable_key TEXT NOT NULL,
                display_name TEXT NOT NULL,
                has_real_name INTEGER NOT NULL,
                PRIMARY KEY (kind, slot)
            );
            CREATE TABLE hidden_conversations (
                kind INTEGER NOT NULL,
                stable_key TEXT NOT NULL,
                PRIMARY KEY (kind, stable_key)
            );
            CREATE TABLE store_meta (
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL
            );
            INSERT INTO cached_friends (content_id, display_name, world_id, world_name, added_at)
            VALUES (5002, 'V2 Friend', 34, 'Lich', 1701234567);
            INSERT INTO hidden_conversations (kind, stable_key) VALUES (0, '000000000000138A');
            INSERT INTO store_meta (key, value) VALUES ('friends_cached_at', '1701234567000');
            PRAGMA user_version = 2;
            """;
        cmd.ExecuteNonQuery();
    }

    await using var cache = new CacheStore(storeRoot);
    var friends = await cache.ReadCachedFriendsAsync(owner);
    if (friends is not [{ Player.ContentId: 5002, AddedAt: 1_701_234_567L }])
        throw new InvalidOperationException("V2->v5 migration lost friend data or AddedAt.");

    var hidden = await cache.ReadHiddenConversationsAsync(owner);
    if (!hidden.TryGetValue(ConversationKey.Tell(5002), out var hiddenAt) || hiddenAt != 0L)
        throw new InvalidOperationException(
            "V2->v5 migration lost hidden conversation or defaulted hidden_at wrongly."
        );

    if (
        (await cache.ReadPinnedItemsAsync(owner)).Count != 0
        || (await cache.ReadPlayerTrackNotesAsync(owner)).Count != 0
    )
        throw new InvalidOperationException(
            "V2->v5 migration should initialize empty pinned_items and player_track_notes."
        );

    using var check = new SqliteConnection($"Data Source={dbPath};Pooling=False");
    check.Open();
    using var ver = check.CreateCommand();
    ver.CommandText = "PRAGMA user_version;";
    if (Convert.ToInt32(ver.ExecuteScalar(), CultureInfo.InvariantCulture) != 5)
        throw new InvalidOperationException("V2 cache did not migrate to user_version 5.");
}

static async Task VerifyV3ToV5CacheMigrationAsync(string root)
{
    const ulong owner = 0x2004UL;
    var storeRoot = Path.Combine(root, "migrate-v3");
    var charDir = Path.Combine(storeRoot, $"{owner:X16}");
    Directory.CreateDirectory(charDir);
    var dbPath = Path.Combine(charDir, "cache.sqlite3");

    using (var seed = new SqliteConnection($"Data Source={dbPath};Pooling=False"))
    {
        seed.Open();
        using var cmd = seed.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE cached_friends (
                content_id INTEGER PRIMARY KEY,
                display_name TEXT NOT NULL,
                world_id INTEGER NOT NULL,
                world_name TEXT NOT NULL,
                added_at INTEGER NOT NULL DEFAULT 0
            );
            CREATE TABLE cached_channels (
                kind INTEGER NOT NULL,
                slot INTEGER NOT NULL,
                stable_key TEXT NOT NULL,
                display_name TEXT NOT NULL,
                has_real_name INTEGER NOT NULL,
                PRIMARY KEY (kind, slot)
            );
            CREATE TABLE hidden_conversations (
                kind INTEGER NOT NULL,
                stable_key TEXT NOT NULL,
                PRIMARY KEY (kind, stable_key)
            );
            CREATE TABLE pinned_items (
                scope INTEGER NOT NULL,
                kind INTEGER NOT NULL,
                stable_key TEXT NOT NULL,
                PRIMARY KEY (scope, kind, stable_key)
            );
            CREATE TABLE store_meta (
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL
            );
            INSERT INTO cached_friends (content_id, display_name, world_id, world_name, added_at)
            VALUES (5003, 'V3 Friend', 35, 'Odin', 1702345678);
            INSERT INTO pinned_items (scope, kind, stable_key) VALUES (0, 0, '000000000000138B');
            INSERT INTO store_meta (key, value) VALUES ('friends_cached_at', '1702345678000');
            PRAGMA user_version = 3;
            """;
        cmd.ExecuteNonQuery();
    }

    await using var cache = new CacheStore(storeRoot);
    var friends = await cache.ReadCachedFriendsAsync(owner);
    var pinned = await cache.ReadPinnedItemsAsync(owner);
    if (
        friends is not [{ Player.ContentId: 5003, AddedAt: 1_702_345_678L }]
        || !pinned.Contains(new PinKey(PinScope.Friend, ConversationKey.Tell(5003)))
        || (await cache.ReadPlayerTrackNotesAsync(owner)).Count != 0
    )
    {
        throw new InvalidOperationException("V3->v5 migration did not preserve v3 data and initialize empty notes.");
    }

    using var check = new SqliteConnection($"Data Source={dbPath};Pooling=False");
    check.Open();
    using var ver = check.CreateCommand();
    ver.CommandText = "PRAGMA user_version;";
    if (Convert.ToInt32(ver.ExecuteScalar(), CultureInfo.InvariantCulture) != 5)
        throw new InvalidOperationException("V3 cache did not migrate to user_version 5.");
}

static async Task VerifyV4ToV5MigrationRollbackRetryAndRestoreAsync(string root)
{
    const ulong owner = 0x2005UL;
    var storeRoot = Path.Combine(root, "migrate-v4");
    var charDir = Path.Combine(storeRoot, $"{owner:X16}");
    Directory.CreateDirectory(charDir);
    var dbPath = Path.Combine(charDir, "cache.sqlite3");
    var backupPath = dbPath + ".v4.bak";

    using (var seed = new SqliteConnection($"Data Source={dbPath};Pooling=False"))
    {
        seed.Open();
        using var cmd = seed.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE cached_friends (
                content_id INTEGER PRIMARY KEY,
                display_name TEXT NOT NULL,
                world_id INTEGER NOT NULL,
                world_name TEXT NOT NULL,
                added_at INTEGER NOT NULL DEFAULT 0
            );
            CREATE TABLE cached_channels (
                kind INTEGER NOT NULL,
                slot INTEGER NOT NULL,
                stable_key TEXT NOT NULL,
                display_name TEXT NOT NULL,
                has_real_name INTEGER NOT NULL,
                PRIMARY KEY (kind, slot)
            );
            CREATE TABLE hidden_conversations (
                hidden_at INTEGER NOT NULL DEFAULT 0,
                kind INTEGER NOT NULL,
                stable_key TEXT NOT NULL,
                PRIMARY KEY (kind, stable_key)
            );
            CREATE TABLE pinned_items (
                scope INTEGER NOT NULL,
                kind INTEGER NOT NULL,
                stable_key TEXT NOT NULL,
                PRIMARY KEY (scope, kind, stable_key)
            );
            CREATE TABLE store_meta (
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL
            );
            CREATE TABLE player_track_notes (
                broken_col INTEGER PRIMARY KEY
            );
            INSERT INTO cached_friends (content_id, display_name, world_id, world_name, added_at)
            VALUES (5004, 'V4 Friend', 36, 'Zodiark', 1703456789);
            INSERT INTO cached_channels (kind, slot, stable_key, display_name, has_real_name)
            VALUES (1, 0, 'FC04', 'V4 FC', 1);
            INSERT INTO hidden_conversations (hidden_at, kind, stable_key) VALUES (1703456790000, 0, '000000000000138C');
            INSERT INTO pinned_items (scope, kind, stable_key) VALUES (2, 0, '000000000000138C');
            INSERT INTO store_meta (key, value) VALUES ('friends_cached_at', '1703456789000');
            INSERT INTO store_meta (key, value) VALUES ('fc_cached_at', '1703456789000');
            PRAGMA user_version = 4;
            """;
        cmd.ExecuteNonQuery();
    }

    var infoLogs = new List<string>();
    await using (var cache = new CacheStore(storeRoot, msg => infoLogs.Add(msg)))
    {
        try
        {
            await cache.ReadPlayerTrackNotesAsync(owner);
            throw new InvalidOperationException(
                "Expected conflicting player_track_notes table to fail v4->v5 migration."
            );
        }
        catch (InvalidOperationException ex)
        {
            if (
                cache.IsIncompatibleFor(owner)
                || !cache.HasMigrationFailure(owner)
                || !ex.Message.Contains("cache", StringComparison.Ordinal)
                || !ex.Message.Contains("v4", StringComparison.Ordinal)
                || !ex.Message.Contains("v5", StringComparison.Ordinal)
                || !ex.Message.Contains("player_track_notes", StringComparison.Ordinal)
                || !ex.Message.Contains("Backup path:", StringComparison.Ordinal)
            )
            {
                throw new InvalidOperationException($"Unexpected v4->v5 failure details: {ex.Message}");
            }
        }

        if (!File.Exists(backupPath) || infoLogs.Count != 1)
            throw new InvalidOperationException("v4->v5 migration did not create a v4 backup before applying.");

        using (var midCheck = new SqliteConnection($"Data Source={dbPath};Pooling=False"))
        {
            midCheck.Open();
            using var ver = midCheck.CreateCommand();
            ver.CommandText = "PRAGMA user_version;";
            if (Convert.ToInt32(ver.ExecuteScalar(), CultureInfo.InvariantCulture) != 4)
                throw new InvalidOperationException("Failed v4->v5 migration did not stay at version 4.");
        }

        try
        {
            await cache.ReadCachedFriendsAsync(owner);
            throw new InvalidOperationException("Automatic v4->v5 retry should stay paused after failure.");
        }
        catch (InvalidOperationException) { }

        using (var fix = new SqliteConnection($"Data Source={dbPath};Pooling=False"))
        {
            fix.Open();
            using var drop = fix.CreateCommand();
            drop.CommandText = "DROP TABLE player_track_notes;";
            drop.ExecuteNonQuery();
        }

        await cache.RetryMigrationAsync(owner);
        if (cache.HasMigrationFailure(owner))
            throw new InvalidOperationException("RetryMigrationAsync did not clear v4->v5 failure state.");

        var friends = await cache.ReadCachedFriendsAsync(owner);
        var channels = await cache.ReadCachedChannelsAsync(owner);
        var hidden = await cache.ReadHiddenConversationsAsync(owner);
        var pinned = await cache.ReadPinnedItemsAsync(owner);
        var ptNotes = await cache.ReadPlayerTrackNotesAsync(owner);
        if (
            friends is not [{ Player: { ContentId: 5004, Name: "V4 Friend" }, AddedAt: 1_703_456_789L }]
            || channels.FreeCompany?.Name != "V4 FC"
            || hidden[ConversationKey.Tell(5004)] != 1_703_456_790_000L
            || !pinned.Contains(new PinKey(PinScope.Chat, ConversationKey.Tell(5004)))
            || ptNotes.Count != 0
        )
        {
            throw new InvalidOperationException("Retried v4->v5 migration did not preserve all v4 data.");
        }
    }

    var savedV5 = dbPath + ".v5.saved";
    File.Copy(dbPath, savedV5, overwrite: true);
    File.Copy(backupPath, dbPath, overwrite: true);
    using (var restored = new SqliteConnection($"Data Source={dbPath};Pooling=False"))
    {
        restored.Open();
        using var ver = restored.CreateCommand();
        ver.CommandText = "PRAGMA user_version;";
        if (Convert.ToInt32(ver.ExecuteScalar(), CultureInfo.InvariantCulture) != 4)
            throw new InvalidOperationException("Restoring v4 backup did not recover schema version 4.");

        using var friendCount = restored.CreateCommand();
        friendCount.CommandText = "SELECT COUNT(*) FROM cached_friends WHERE content_id = 5004;";
        if (Convert.ToInt64(friendCount.ExecuteScalar(), CultureInfo.InvariantCulture) != 1L)
            throw new InvalidOperationException("Restored v4 backup lost cached friend data.");
    }

    if (!File.Exists(savedV5))
        throw new InvalidOperationException("Preserved v5 file copy went missing during rollback check.");
}

static async Task VerifyWalBackupUsesDeleteModeAndRollbackClearsSidecarsAsync(string root)
{
    const ulong owner = 0x2006UL;
    var storeRoot = Path.Combine(root, "migrate-v4-wal");
    var charDir = Path.Combine(storeRoot, $"{owner:X16}");
    Directory.CreateDirectory(charDir);
    var dbPath = Path.Combine(charDir, "cache.sqlite3");
    var backupPath = dbPath + ".v4.bak";

    using (var seed = new SqliteConnection($"Data Source={dbPath};Pooling=False"))
    {
        seed.Open();
        using var cmd = seed.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE cached_friends (
                content_id INTEGER PRIMARY KEY,
                display_name TEXT NOT NULL,
                world_id INTEGER NOT NULL,
                world_name TEXT NOT NULL,
                added_at INTEGER NOT NULL DEFAULT 0
            );
            CREATE TABLE cached_channels (
                kind INTEGER NOT NULL,
                slot INTEGER NOT NULL,
                stable_key TEXT NOT NULL,
                display_name TEXT NOT NULL,
                has_real_name INTEGER NOT NULL,
                PRIMARY KEY (kind, slot)
            );
            CREATE TABLE hidden_conversations (
                hidden_at INTEGER NOT NULL DEFAULT 0,
                kind INTEGER NOT NULL,
                stable_key TEXT NOT NULL,
                PRIMARY KEY (kind, stable_key)
            );
            CREATE TABLE pinned_items (
                scope INTEGER NOT NULL,
                kind INTEGER NOT NULL,
                stable_key TEXT NOT NULL,
                PRIMARY KEY (scope, kind, stable_key)
            );
            CREATE TABLE store_meta (
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL
            );
            INSERT INTO cached_friends (content_id, display_name, world_id, world_name, added_at)
            VALUES (5006, 'WAL Friend', 36, 'Zodiark', 1703456789);
            INSERT INTO store_meta (key, value) VALUES ('friends_cached_at', '1703456789000');
            PRAGMA user_version = 4;
            PRAGMA journal_mode = WAL;
            """;
        cmd.ExecuteNonQuery();
    }

    var infoLogs = new List<string>();
    var walCrashCopy = dbPath + "-wal.crash";
    var shmCrashCopy = dbPath + "-shm.crash";
    await using (var cache = new CacheStore(storeRoot, msg => infoLogs.Add(msg)))
    {
        await cache.SavePlayerTrackNotesAsync(owner, [new KeyValuePair<ulong, string?>(5006UL, "v5-wal-note")]);

        if (!File.Exists(backupPath))
            throw new InvalidOperationException("WAL v4->v5 migration did not create a v4 backup.");

        if (
            infoLogs.Count != 1
            || !infoLogs[0].Contains("-wal", StringComparison.Ordinal)
            || !infoLogs[0].Contains("-shm", StringComparison.Ordinal)
        )
            throw new InvalidOperationException("Backup rollback log must instruct deleting -wal and -shm sidecars.");

        var bakHeader = new byte[100];
        using (var fs = File.OpenRead(backupPath))
            fs.ReadExactly(bakHeader);
        if (bakHeader[18] != 1 || bakHeader[19] != 1)
            throw new InvalidOperationException(
                $"WAL backup must be reset to rollback DELETE mode (got header bytes {bakHeader[18]}, {bakHeader[19]})."
            );

        if (File.Exists(dbPath + "-wal"))
            File.Copy(dbPath + "-wal", walCrashCopy, overwrite: true);
        if (File.Exists(dbPath + "-shm"))
            File.Copy(dbPath + "-shm", shmCrashCopy, overwrite: true);
    }

    // Simulate crash leaving stale sidecars, then follow documented rollback: remove -wal/-shm and restore backup.
    if (File.Exists(walCrashCopy))
        File.Copy(walCrashCopy, dbPath + "-wal", overwrite: true);
    if (File.Exists(shmCrashCopy))
        File.Copy(shmCrashCopy, dbPath + "-shm", overwrite: true);

    File.Delete(dbPath + "-wal");
    File.Delete(dbPath + "-shm");
    File.Copy(backupPath, dbPath, overwrite: true);

    using var restored = new SqliteConnection($"Data Source={dbPath};Pooling=False");
    restored.Open();
    using var ver = restored.CreateCommand();
    ver.CommandText = "PRAGMA user_version;";
    if (Convert.ToInt32(ver.ExecuteScalar(), CultureInfo.InvariantCulture) != 4)
        throw new InvalidOperationException("Restored WAL backup after clearing sidecars did not stay at version 4.");
}

static async Task VerifyUnknownVersionPreservedAsync(string root)
{
    const ulong owner = 0x3003UL;
    var storeRoot = Path.Combine(root, "unknown");
    var charDir = Path.Combine(storeRoot, $"{owner:X16}");
    Directory.CreateDirectory(charDir);
    var dbPath = Path.Combine(charDir, "cache.sqlite3");

    using (var seed = new SqliteConnection($"Data Source={dbPath};Pooling=False"))
    {
        seed.Open();
        using var cmd = seed.CreateCommand();
        cmd.CommandText =
            "CREATE TABLE sentinel (id INTEGER PRIMARY KEY); INSERT INTO sentinel (id) VALUES (42); PRAGMA user_version = 99;";
        cmd.ExecuteNonQuery();
    }

    await using var cache = new CacheStore(storeRoot);
    try
    {
        await cache.ReadCachedFriendsAsync(owner);
        throw new InvalidOperationException("Expected InvalidDataException for unrecognized user_version.");
    }
    catch (InvalidDataException)
    {
        if (!cache.IsIncompatibleFor(owner))
            throw new InvalidOperationException("IsIncompatibleFor was not set for unrecognized version.");
    }

    const ulong healthyOwner = 0x3004UL;
    if (await cache.ReadCachedFriendsAsync(healthyOwner) is not null)
        throw new InvalidOperationException("Expected uncached friends for healthy character.");

    if (!cache.IsIncompatibleFor(owner) || !cache.IsFailedFor(owner))
        throw new InvalidOperationException(
            "Opening a healthy character must not clear another character's incompatible store state."
        );

    if (cache.IsIncompatibleFor(healthyOwner) || cache.IsFailedFor(healthyOwner))
        throw new InvalidOperationException("Healthy character must not be marked failed or incompatible.");

    using var verify = new SqliteConnection($"Data Source={dbPath};Pooling=False");
    verify.Open();
    using var ver = verify.CreateCommand();
    ver.CommandText = "PRAGMA user_version;";
    if (Convert.ToInt32(ver.ExecuteScalar(), CultureInfo.InvariantCulture) != 99)
        throw new InvalidOperationException("Unrecognized database version was modified.");
}

static async Task VerifyFailedMigrationRollbackAndRetryAsync(string root)
{
    const ulong owner = 0x4004UL;
    var storeRoot = Path.Combine(root, "retry");
    var charDir = Path.Combine(storeRoot, $"{owner:X16}");
    Directory.CreateDirectory(charDir);
    var dbPath = Path.Combine(charDir, "retry.sqlite3");

    using (var seed = new SqliteConnection($"Data Source={dbPath};Pooling=False"))
    {
        seed.Open();
        using var cmd = seed.CreateCommand();
        cmd.CommandText =
            "CREATE TABLE base_data (val TEXT NOT NULL); INSERT INTO base_data (val) VALUES ('keep'); PRAGMA user_version = 1;";
        cmd.ExecuteNonQuery();
    }

    await using var store = FlakyMigrationStore.Create(storeRoot);
    try
    {
        await store.PingAsync(owner);
        throw new InvalidOperationException("Expected first migration attempt to fail.");
    }
    catch (InvalidOperationException)
    {
        if (store.IsIncompatibleFor(owner))
            throw new InvalidOperationException(
                "Failed migration should allow retry without marking IsIncompatibleFor."
            );
    }

    using (var checkMid = new SqliteConnection($"Data Source={dbPath};Pooling=False"))
    {
        checkMid.Open();
        using var ver = checkMid.CreateCommand();
        ver.CommandText = "PRAGMA user_version;";
        if (Convert.ToInt32(ver.ExecuteScalar(), CultureInfo.InvariantCulture) != 1)
            throw new InvalidOperationException("Rolled-back migration did not preserve user_version 1.");

        using var tbl = checkMid.CreateCommand();
        tbl.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'extra_v2';";
        if (Convert.ToInt32(tbl.ExecuteScalar(), CultureInfo.InvariantCulture) != 0)
            throw new InvalidOperationException("Rolled-back migration left partial DDL changes behind.");
    }

    if (!store.HasMigrationFailure(owner))
        throw new InvalidOperationException("Failed migration should record HasMigrationFailure for the owner.");

    try
    {
        await store.PingAsync(owner);
        throw new InvalidOperationException("Automatic retry should remain paused after migration failure.");
    }
    catch (InvalidOperationException) { }

    await store.RetryMigrationAsync(owner);
    var kept = await store.PingAsync(owner);
    if (kept != "keep" || store.HasMigrationFailure(owner))
        throw new InvalidOperationException(
            "Explicit retry after migration failure did not preserve data or clear failure state."
        );
}

static async Task VerifyFailedBackupMigrationRollbackAndRetryAsync(string root)
{
    const ulong owner = 0x4005UL;
    var storeRoot = Path.Combine(root, "retry-backup");
    var charDir = Path.Combine(storeRoot, $"{owner:X16}");
    Directory.CreateDirectory(charDir);
    var dbPath = Path.Combine(charDir, "retry.sqlite3");

    using (var seed = new SqliteConnection($"Data Source={dbPath};Pooling=False"))
    {
        seed.Open();
        using var cmd = seed.CreateCommand();
        cmd.CommandText =
            "CREATE TABLE base_data (val TEXT NOT NULL); INSERT INTO base_data (val) VALUES ('keep-bak'); PRAGMA user_version = 1;";
        cmd.ExecuteNonQuery();
    }

    var infoLogs = new List<string>();
    await using var store = FlakyMigrationStore.Create(storeRoot, backupBeforeMigrate: true, onInfo: msg =>
        infoLogs.Add(msg)
    );
    try
    {
        await store.PingAsync(owner);
        throw new InvalidOperationException("Expected first backup-enabled migration attempt to fail.");
    }
    catch (InvalidOperationException ex)
    {
        if (
            store.IsIncompatibleFor(owner)
            || !ex.Message.Contains("v1", StringComparison.Ordinal)
            || !ex.Message.Contains("Backup path:", StringComparison.Ordinal)
        )
        {
            throw new InvalidOperationException(
                "Failed backup-enabled migration should report step and backup path without setting IsIncompatibleFor."
            );
        }
    }

    var firstBak = dbPath + ".v1.bak";
    if (!File.Exists(firstBak) || infoLogs.Count != 1)
        throw new InvalidOperationException("First migration attempt did not create a v1 backup before failing.");

    using (var checkMid = new SqliteConnection($"Data Source={dbPath};Pooling=False"))
    {
        checkMid.Open();
        using var ver = checkMid.CreateCommand();
        ver.CommandText = "PRAGMA user_version;";
        if (Convert.ToInt32(ver.ExecuteScalar(), CultureInfo.InvariantCulture) != 1)
            throw new InvalidOperationException("Rolled-back backup migration did not preserve user_version 1.");
    }

    try
    {
        await store.PingAsync(owner);
        throw new InvalidOperationException("Automatic retry should remain paused without creating extra backups.");
    }
    catch (InvalidOperationException) { }

    var secondBak = dbPath + ".v1.bak.1";
    if (File.Exists(secondBak))
        throw new InvalidOperationException("Paused migration failure must not create additional backups.");

    await store.RetryMigrationAsync(owner);
    var kept = await store.PingAsync(owner);
    if (kept != "keep-bak" || !File.Exists(secondBak) || !File.Exists(firstBak))
        throw new InvalidOperationException(
            "Explicit retry after backup migration failure did not preserve original backup or complete."
        );
}

static async Task VerifyFriendProfileStoreAndParsingAsync(string root)
{
    if (FriendProfileStore.NormalizeTag("  Raid\tStatic   Team  ") != "Raid Static Team")
        throw new InvalidOperationException("Tag whitespace normalization failed.");

    if (FriendProfileStore.NormalizeTag(new string('A', 40)).Length != FriendProfileStore.MaxTagLength)
        throw new InvalidOperationException("Tag length clamping failed.");

    var emojiFit = new string('A', 30) + "😀";
    var emojiCut = new string('A', 31) + "😀";
    if (
        FriendProfileStore.NormalizeTag(emojiFit) != emojiFit
        || FriendProfileStore.NormalizeTag(emojiCut) != new string('A', 31)
    )
    {
        throw new InvalidOperationException("NormalizeTag must truncate on complete Unicode character boundaries.");
    }

    if (
        !FriendProfileStore.TryParseHexColor("#4a8ac6", allowShortForm: false, out var hex6)
        || hex6 != 0x4A8AC6
        || !FriendProfileStore.TryParseHexColor("f90", allowShortForm: true, out var hex3)
        || hex3 != 0xFF9900
        || FriendProfileStore.TryParseHexColor("f90", allowShortForm: false, out _)
        || FriendProfileStore.TryParseHexColor("# 12345", allowShortForm: true, out _)
        || FriendProfileStore.TryParseHexColor("#GGGGGG", allowShortForm: true, out _)
    )
    {
        throw new InvalidOperationException("Hex color parsing checks failed.");
    }

    const ulong owner = 0x5005UL;
    const ulong friendId = 9001UL;
    var storeRoot = Path.Combine(root, "profiles");
    await using var store = new FriendProfileStore(storeRoot);

    var added1 = await store.AddTagAsync(owner, friendId, "  Static  Member ");
    var added2 = await store.AddTagAsync(owner, friendId, "static member");
    var added3 = await store.AddTagAsync(owner, friendId, "Mentor");
    if (added1.Count != 1 || added2.Count != 1 || added3 is not ["Static Member", "Mentor"])
        throw new InvalidOperationException("Tag deduplication or ordering failed.");

    await store.SaveColorAsync(owner, friendId, 0xD9536F);
    var snapshot1 = await store.ReadAllAsync(owner);
    if (snapshot1.NameColors[friendId] != 0xD9536F || snapshot1.Tags[friendId] is not ["Static Member", "Mentor"])
    {
        throw new InvalidOperationException("FriendProfileStore ReadAllAsync did not return saved tags and color.");
    }

    var afterEmoji = await store.AddTagAsync(owner, friendId, emojiCut);
    var reloadedEmoji = await store.ReadAllAsync(owner);
    if (afterEmoji[^1] != new string('A', 31) || reloadedEmoji.Tags[friendId][^1] != new string('A', 31))
        throw new InvalidOperationException("Saved truncated tag must not corrupt surrogate pairs.");

    var afterRemove = await store.RemoveTagAsync(owner, friendId, "  STATIC\tMEMBER  ");
    if (afterRemove is not ["Mentor", _])
        throw new InvalidOperationException("Case-insensitive tag removal failed.");

    await store.SaveColorAsync(owner, friendId, null);
    var snapshot2 = await store.ReadAllAsync(owner);
    if (snapshot2.NameColors.ContainsKey(friendId))
        throw new InvalidOperationException("Clearing friend name color failed.");
}

internal sealed class FlakyMigrationStore : CharacterSqliteStore
{
    private FlakyMigrationStore(
        string charactersDirectory,
        IReadOnlyList<SqliteMigration> migrations,
        Action<string>? onInfo
    )
        : base(
            charactersDirectory,
            "retry.sqlite3",
            "retry test",
            2,
            "CREATE TABLE base_data (val TEXT NOT NULL);",
            migrations: migrations,
            onInfo: onInfo
        ) { }

    public static FlakyMigrationStore Create(
        string charactersDirectory,
        bool backupBeforeMigrate = false,
        Action<string>? onInfo = null
    )
    {
        var holder = new AttemptHolder();
        return new FlakyMigrationStore(
            charactersDirectory,
            [
                new SqliteMigration(
                    1,
                    2,
                    "create extra_v2",
                    (conn, tx) =>
                    {
                        using var cmd = conn.CreateCommand();
                        cmd.Transaction = tx;
                        cmd.CommandText = "CREATE TABLE extra_v2 (id INTEGER PRIMARY KEY);";
                        cmd.ExecuteNonQuery();
                        if (Interlocked.Increment(ref holder.Attempts) == 1)
                            throw new IOException("Simulated failure mid-migration.");
                    },
                    backupBeforeMigrate
                ),
            ],
            onInfo
        );
    }

    public Task<string> PingAsync(ulong owner) => Enqueue(owner, connection =>
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT val FROM base_data LIMIT 1;";
            return (string)cmd.ExecuteScalar()!;
        });

    private sealed class AttemptHolder
    {
        public int Attempts;
    }
}
