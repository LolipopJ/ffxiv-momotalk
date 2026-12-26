#!/usr/bin/env dotnet
#:property PublishAot=false
#:package Microsoft.Data.Sqlite@10.0.8
#:package SQLitePCLRaw.bundle_e_sqlite3@3.0.3
#:include ../src/FFXIVMomoTalk/Chat/ChatModels.cs
#:include ../src/FFXIVMomoTalk/Chat/CharacterSqliteStore.cs
#:include ../src/FFXIVMomoTalk/Chat/MessageStore.cs
#:include ../src/FFXIVMomoTalk/Chat/CacheStore.cs
#:include ../src/FFXIVMomoTalk/Migrations/Cache/V1ToV2.cs
#:include ../src/FFXIVMomoTalk/Migrations/Cache/V2ToV3.cs
#:include ../src/FFXIVMomoTalk/Migrations/Cache/V3ToV4.cs
#:include ../src/FFXIVMomoTalk/Migrations/Cache/V4ToV5.cs
#:include ../src/FFXIVMomoTalk/Migrations/Messages/V1ToV2.cs
#:include ../src/FFXIVMomoTalk/Migrations/Messages/V2ToV3.cs
#:include ../src/FFXIVMomoTalk/Migrations/Messages/V3ToV4.cs

using FFXIVMomoTalk.Chat;
using Microsoft.Data.Sqlite;

var root = Directory.CreateTempSubdirectory();
try
{
    const ulong owner = 1;
    var dir = Path.Combine(root.FullName, $"{owner:X16}");
    var path = Path.Combine(dir, "messages.sqlite3");
    var cachePath = Path.Combine(dir, "cache.sqlite3");
    var key = ConversationKey.Tell(2);
    await using (var messages = new MessageStore(root.FullName))
    await using (var cache = new CacheStore(root.FullName))
    {
        var peer = new PlayerIdentity(2, "Friend", 1, "World");
        await messages.RecordAsync(
            new(
                new PlayerSession(owner, new(owner, "Owner", 1, "World")),
                ConversationDescriptor.FromFriend(peer),
                peer,
                1000,
                false,
                "Keep"
            )
        );
        await cache.HideConversationAsync(owner, key);
        Check((await cache.ReadHiddenConversationsAsync(owner))[key] > 0);
    }
    Check(Sql(path, "PRAGMA user_version") == 4 && Sql(cachePath, "PRAGMA user_version") == 5);
    Sql(
        path,
        "ALTER TABLE conversations DROP COLUMN is_custom_named; ALTER TABLE conversations DROP COLUMN started_at; PRAGMA user_version=3;"
    );
    Sql(cachePath, "PRAGMA user_version=3;");
    await using var store = new MessageStore(root.FullName);
    await using var migrated = new CacheStore(root.FullName);
    try
    {
        await store.ReadConversationsAsync(owner);
        throw new InvalidDataException("Duplicate ended_at should fail");
    }
    catch (InvalidOperationException) { }
    Check(
        Sql(path, "PRAGMA user_version") == 3
            && Sql(path, "SELECT count(*) FROM pragma_table_info('conversations') WHERE name='started_at'") == 0
    );
    Sql(path, "ALTER TABLE conversations DROP COLUMN ended_at;");
    await store.RetryMigrationAsync(owner);
    Check((await store.ReadConversationsAsync(owner)).Single().Latest!.Body == "Keep");
    Check(Sql(path + ".v3.bak", "SELECT count(*) FROM pragma_table_info('conversations') WHERE name='ended_at'") == 1);
    Check(Directory.GetFiles(dir, "messages.sqlite3.v3.bak*").Length == 2);
    try
    {
        await migrated.ReadHiddenConversationsAsync(owner);
        throw new InvalidDataException("Duplicate hidden_at should fail");
    }
    catch (InvalidOperationException) { }
    Check(Sql(cachePath, "PRAGMA user_version") == 3);
    Sql(cachePath, "ALTER TABLE hidden_conversations DROP COLUMN hidden_at; DROP TABLE player_track_notes;");
    await migrated.RetryMigrationAsync(owner);
    Check((await migrated.ReadHiddenConversationsAsync(owner))[key] == 0);
    Check(Sql(path, "PRAGMA user_version") == 4 && Sql(cachePath, "PRAGMA user_version") == 5);
}
finally
{
    root.Delete(true);
}

static long Sql(string path, string sql)
{
    using var db = new SqliteConnection($"Data Source={path};Pooling=False");
    db.Open();
    using var command = db.CreateCommand();
    command.CommandText = sql;
    return Convert.ToInt64(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
}
static void Check(bool ok)
{
    if (!ok)
        throw new InvalidDataException("Migration check failed");
}
