#!/usr/bin/env dotnet
// dotnet run --file tests/GroupProfile.cs
#:property PublishAot=false
#:package Microsoft.Data.Sqlite@10.0.8
#:package SQLitePCLRaw.bundle_e_sqlite3@3.0.3
#:include ../src/FFXIVMomoTalk/Chat/ChatModels.cs
#:include ../src/FFXIVMomoTalk/Chat/CharacterSqliteStore.cs
#:include ../src/FFXIVMomoTalk/Chat/GroupProfileStore.cs

using System.Globalization;
using FFXIVMomoTalk.Chat;
using Microsoft.Data.Sqlite;

var directory = Directory.CreateTempSubdirectory("momotalk-group-profile-");
try
{
    await VerifyGroupProfileStoreAsync(directory.FullName);
    await VerifyUnknownVersionPreservedAsync(directory.FullName);
    VerifyDeterministicDefaultAvatarColors();
    VerifyAdaptiveForegroundThreshold();

    Console.WriteLine("GroupProfileStore persistence, version guard, deterministic avatar colors, and adaptive contrast passed.");
}
finally
{
    directory.Delete(recursive: true);
}

static async Task VerifyGroupProfileStoreAsync(string root)
{
    const ulong owner = 0x1001UL;
    var storeRoot = Path.Combine(root, "profiles");
    await using var store = new GroupProfileStore(storeRoot);

    var fcKey = ConversationKey.FreeCompany(0x1111UL);
    var lsKey = ConversationKey.Linkshell(0x2222UL);
    var tellKey = ConversationKey.Tell(0x3333UL);

    var initialRev = store.Revision;
    var initial = await store.ReadAllAsync(owner);
    if (initial.NameColors.Count != 0 || initial.AvatarColors.Count != 0)
        throw new InvalidOperationException("Fresh GroupProfileStore must be empty.");

    // Non-group keys must be rejected.
    var rejectedTell = false;
    try
    {
        await store.SaveNameColorAsync(owner, tellKey, 0xD9536F);
    }
    catch (ArgumentException)
    {
        rejectedTell = true;
    }

    if (!rejectedTell)
        throw new InvalidOperationException("GroupProfileStore must reject non-group ConversationKey values.");

    // Saving name color and avatar color independently preserves both columns.
    await store.SaveNameColorAsync(owner, fcKey, 0xD9536F);
    if (store.Revision != initialRev + 1)
        throw new InvalidOperationException("SaveNameColorAsync must increment Revision.");

    await store.SaveAvatarColorAsync(owner, fcKey, 0x2E7AC5);
    if (store.Revision != initialRev + 2)
        throw new InvalidOperationException("SaveAvatarColorAsync must increment Revision.");

    await store.SaveAvatarColorAsync(owner, lsKey, 0x1F8A5B);

    var afterSave = await store.ReadAllAsync(owner);
    if (afterSave.NameColors[fcKey] != 0xD9536F
        || afterSave.AvatarColors[fcKey] != 0x2E7AC5
        || afterSave.AvatarColors[lsKey] != 0x1F8A5B
        || afterSave.NameColors.ContainsKey(lsKey))
    {
        throw new InvalidOperationException("GroupProfileStore ReadAllAsync did not preserve independent group colors.");
    }

    // Resetting one column preserves the other.
    await store.SaveNameColorAsync(owner, fcKey, null);
    var afterResetName = await store.ReadAllAsync(owner);
    if (afterResetName.NameColors.ContainsKey(fcKey) || afterResetName.AvatarColors[fcKey] != 0x2E7AC5)
        throw new InvalidOperationException("Clearing group name color must preserve avatar color.");

    // Resetting an already-unset column does not bump Revision.
    var revBeforeNoop = store.Revision;
    await store.SaveNameColorAsync(owner, fcKey, null);
    if (store.Revision != revBeforeNoop)
        throw new InvalidOperationException("Clearing an already-unset color must not increment Revision.");

    // Resetting the remaining column deletes the row cleanly.
    await store.SaveAvatarColorAsync(owner, fcKey, null);
    var afterResetBoth = await store.ReadAllAsync(owner);
    if (afterResetBoth.NameColors.ContainsKey(fcKey) || afterResetBoth.AvatarColors.ContainsKey(fcKey))
        throw new InvalidOperationException("Clearing both colors must remove group customization.");

    var dbPath = Path.Combine(storeRoot, $"{owner:X16}", "group_profiles.sqlite3");
    using var verify = new SqliteConnection($"Data Source={dbPath};Pooling=False");
    verify.Open();
    using var countCmd = verify.CreateCommand();
    countCmd.CommandText = "SELECT COUNT(*) FROM group_styles;";
    if (Convert.ToInt32(countCmd.ExecuteScalar(), CultureInfo.InvariantCulture) != 1)
        throw new InvalidOperationException("Cleared group_styles row was not pruned from SQLite.");
}

static async Task VerifyUnknownVersionPreservedAsync(string root)
{
    const ulong owner = 0x2002UL;
    var storeRoot = Path.Combine(root, "unknown");
    var charDir = Path.Combine(storeRoot, $"{owner:X16}");
    Directory.CreateDirectory(charDir);
    var dbPath = Path.Combine(charDir, "group_profiles.sqlite3");

    using (var seed = new SqliteConnection($"Data Source={dbPath};Pooling=False"))
    {
        seed.Open();
        using var cmd = seed.CreateCommand();
        cmd.CommandText = "CREATE TABLE sentinel (id INTEGER PRIMARY KEY); INSERT INTO sentinel (id) VALUES (7); PRAGMA user_version = 99;";
        cmd.ExecuteNonQuery();
    }

    await using var store = new GroupProfileStore(storeRoot);
    try
    {
        await store.ReadAllAsync(owner);
        throw new InvalidOperationException("Expected InvalidDataException for unrecognized group_profiles.sqlite3 user_version.");
    }
    catch (InvalidDataException)
    {
        if (store.IncompatibleOwner != owner)
            throw new InvalidOperationException("IncompatibleOwner was not set for unrecognized group profiles version.");
    }

    using var verify = new SqliteConnection($"Data Source={dbPath};Pooling=False");
    verify.Open();
    using var ver = verify.CreateCommand();
    ver.CommandText = "PRAGMA user_version;";
    if (Convert.ToInt32(ver.ExecuteScalar(), CultureInfo.InvariantCulture) != 99)
        throw new InvalidOperationException("Unrecognized group_profiles.sqlite3 database was modified.");
}

static void VerifyDeterministicDefaultAvatarColors()
{
    var a1 = GroupProfileStore.GenerateAvatarColorRgb("Alpha Raid", ConversationKind.Static);
    var a2 = GroupProfileStore.GenerateAvatarColorRgb("Alpha Raid", ConversationKind.Static);
    var aTrim = GroupProfileStore.GenerateAvatarColorRgb("  Alpha Raid  ", ConversationKind.Static);
    if (a1 != a2 || a1 != aTrim)
        throw new InvalidOperationException("GenerateAvatarColorRgb must be deterministic and ignore surrounding whitespace.");

    var cwls1 = GroupProfileStore.GenerateAvatarColorRgb("CWLS 1", ConversationKind.CrossWorldLinkshell);
    var cwls2 = GroupProfileStore.GenerateAvatarColorRgb("CWLS 2", ConversationKind.CrossWorldLinkshell);
    if (cwls1 == cwls2)
        throw new InvalidOperationException("GenerateAvatarColorRgb must distinguish similar group names.");

    var blankFc = GroupProfileStore.GenerateAvatarColorRgb("   ", ConversationKind.FreeCompany);
    var blankStatic = GroupProfileStore.GenerateAvatarColorRgb(null, ConversationKind.Static);
    if (blankFc != 0xE09258 || blankStatic != 0x4A8AC6)
        throw new InvalidOperationException("Blank group names must fall back to conversation kind default colors.");
}

static void VerifyAdaptiveForegroundThreshold()
{
    uint[] presetColors =
    [
        0xD9536F, 0xC0392B, 0xD97706, 0x9A7B0A, 0x1F8A5B, 0x14848B,
        0x2E7AC5, 0x4F46E5, 0x7C3AED, 0xC0267A, 0x8B5A2B, 0x4B5A6F,
    ];
    foreach (var rgb in presetColors)
    {
        if (GroupProfileStore.ShouldUseDarkForeground(rgb))
            throw new InvalidOperationException($"Preset color #{rgb:X6} should use light foreground icon.");
    }

    uint[] lightColors = [0xFFFFFF, 0xFFEE55, 0xFFD6E0, 0x86EFAC];
    foreach (var rgb in lightColors)
    {
        if (!GroupProfileStore.ShouldUseDarkForeground(rgb))
            throw new InvalidOperationException($"Light color #{rgb:X6} should use dark foreground icon.");
    }
}
