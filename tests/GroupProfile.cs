#!/usr/bin/env dotnet
// dotnet run --file tests/GroupProfile.cs
#:property PublishAot=false
#:package Microsoft.Data.Sqlite@10.0.8
#:package SQLitePCLRaw.bundle_e_sqlite3@3.0.3
#:include ../src/FFXIVMomoTalk/Chat/ChatModels.cs
#:include ../src/FFXIVMomoTalk/Chat/CharacterSqliteStore.cs
#:include ../src/FFXIVMomoTalk/Migrations/GroupProfiles/V1ToV2.cs
#:include ../src/FFXIVMomoTalk/Chat/GroupProfileStore.cs

using System.Globalization;
using FFXIVMomoTalk.Chat;
using Microsoft.Data.Sqlite;

var directory = Directory.CreateTempSubdirectory("momotalk-group-profile-");
try
{
    await VerifyGroupProfileStoreAsync(directory.FullName);
    await VerifyV1ToV2MigrationWithBackupAsync(directory.FullName);
    await VerifyUnknownVersionPreservedAsync(directory.FullName);
    VerifyIconKeysAndDefaults();
    VerifyDeterministicDefaultAvatarColors();
    VerifyAdaptiveForegroundThreshold();

    Console.WriteLine(
        "GroupProfileStore v2 persistence, v1->v2 migration, version guard, icon keys, deterministic avatar colors, and adaptive contrast passed."
    );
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
    if (
        initial.NameColors.Count != 0
        || initial.AvatarColors.Count != 0
        || initial.AvatarIcons.Count != 0
        || initial.AvatarIconColors.Count != 0
    )
    {
        throw new InvalidOperationException("Fresh GroupProfileStore must be empty.");
    }

    // Non-group keys must be rejected.
    var rejectedTell = false;
    try
    {
        await store.SaveAvatarIconAsync(owner, tellKey, GroupAvatarIcon.Crown);
    }
    catch (ArgumentException)
    {
        rejectedTell = true;
    }

    if (!rejectedTell)
        throw new InvalidOperationException("GroupProfileStore must reject non-group ConversationKey values.");

    // Saving all four columns independently preserves each one.
    await store.SaveNameColorAsync(owner, fcKey, 0xD9536F);
    if (store.Revision != initialRev + 1)
        throw new InvalidOperationException("SaveNameColorAsync must increment Revision.");

    await store.SaveAvatarColorAsync(owner, fcKey, 0x2E7AC5);
    if (store.Revision != initialRev + 2)
        throw new InvalidOperationException("SaveAvatarColorAsync must increment Revision.");

    await store.SaveAvatarIconAsync(owner, fcKey, GroupAvatarIcon.Crystal);
    if (store.Revision != initialRev + 3)
        throw new InvalidOperationException("SaveAvatarIconAsync must increment Revision.");

    await store.SaveAvatarIconColorAsync(owner, fcKey, 0xFDE047);
    if (store.Revision != initialRev + 4)
        throw new InvalidOperationException("SaveAvatarIconColorAsync must increment Revision.");

    await store.SaveAvatarColorAsync(owner, lsKey, 0x1F8A5B);

    var afterSave = await store.ReadAllAsync(owner);
    if (
        afterSave.NameColors[fcKey] != 0xD9536F
        || afterSave.AvatarColors[fcKey] != 0x2E7AC5
        || afterSave.AvatarIcons[fcKey] != GroupAvatarIcon.Crystal
        || afterSave.AvatarIconColors[fcKey] != 0xFDE047
        || afterSave.AvatarColors[lsKey] != 0x1F8A5B
        || afterSave.NameColors.ContainsKey(lsKey)
        || afterSave.AvatarIcons.ContainsKey(lsKey)
        || afterSave.AvatarIconColors.ContainsKey(lsKey)
    )
    {
        throw new InvalidOperationException(
            "GroupProfileStore ReadAllAsync did not preserve independent group customizations."
        );
    }

    // Resetting columns one by one preserves remaining customizations.
    await store.SaveNameColorAsync(owner, fcKey, null);
    await store.SaveAvatarIconColorAsync(owner, fcKey, null);
    var afterPartialReset = await store.ReadAllAsync(owner);
    if (
        afterPartialReset.NameColors.ContainsKey(fcKey)
        || afterPartialReset.AvatarIconColors.ContainsKey(fcKey)
        || afterPartialReset.AvatarColors[fcKey] != 0x2E7AC5
        || afterPartialReset.AvatarIcons[fcKey] != GroupAvatarIcon.Crystal
    )
    {
        throw new InvalidOperationException("Clearing name/icon colors must preserve avatar background and icon.");
    }

    // Resetting an already-unset column does not bump Revision.
    var revBeforeNoop = store.Revision;
    await store.SaveAvatarIconColorAsync(owner, fcKey, null);
    if (store.Revision != revBeforeNoop)
        throw new InvalidOperationException("Clearing an already-unset icon color must not increment Revision.");

    // Saving identical non-null values does not bump Revision.
    await store.SaveAvatarColorAsync(owner, fcKey, 0x2E7AC5);
    await store.SaveAvatarIconAsync(owner, fcKey, GroupAvatarIcon.Crystal);
    if (store.Revision != revBeforeNoop)
        throw new InvalidOperationException("Saving identical avatar color/icon must not increment Revision.");

    // Clearing the remaining columns prunes the row.
    await store.SaveAvatarColorAsync(owner, fcKey, null);
    var afterBgReset = await store.ReadAllAsync(owner);
    if (!afterBgReset.AvatarIcons.TryGetValue(fcKey, out var keptIcon) || keptIcon != GroupAvatarIcon.Crystal)
        throw new InvalidOperationException("Clearing avatar background must preserve custom icon.");

    await store.SaveAvatarIconAsync(owner, fcKey, null);
    var afterResetAll = await store.ReadAllAsync(owner);
    if (
        afterResetAll.NameColors.ContainsKey(fcKey)
        || afterResetAll.AvatarColors.ContainsKey(fcKey)
        || afterResetAll.AvatarIcons.ContainsKey(fcKey)
        || afterResetAll.AvatarIconColors.ContainsKey(fcKey)
    )
    {
        throw new InvalidOperationException("Clearing all columns must remove group customization.");
    }

    var dbPath = Path.Combine(storeRoot, $"{owner:X16}", "group_profiles.sqlite3");
    using var verify = new SqliteConnection($"Data Source={dbPath};Pooling=False");
    verify.Open();
    using var countCmd = verify.CreateCommand();
    countCmd.CommandText = "SELECT COUNT(*) FROM group_styles;";
    if (Convert.ToInt32(countCmd.ExecuteScalar(), CultureInfo.InvariantCulture) != 1)
        throw new InvalidOperationException("Cleared group_styles row was not pruned from SQLite.");
}

static async Task VerifyV1ToV2MigrationWithBackupAsync(string root)
{
    const ulong owner = 0x1555UL;
    var storeRoot = Path.Combine(root, "migrate-v1");
    var charDir = Path.Combine(storeRoot, $"{owner:X16}");
    Directory.CreateDirectory(charDir);
    var dbPath = Path.Combine(charDir, "group_profiles.sqlite3");

    var fcKey = ConversationKey.FreeCompany(0x4444UL);
    using (var seed = new SqliteConnection($"Data Source={dbPath};Pooling=False"))
    {
        seed.Open();
        using var cmd = seed.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE group_styles (
                kind INTEGER NOT NULL,
                stable_key TEXT NOT NULL,
                name_color_rgb INTEGER NULL,
                avatar_color_rgb INTEGER NULL,
                PRIMARY KEY (kind, stable_key)
            );
            INSERT INTO group_styles (kind, stable_key, name_color_rgb, avatar_color_rgb)
            VALUES ($kind, $stableKey, $nameRgb, $avatarRgb);
            PRAGMA user_version = 1;
            """;
        cmd.Parameters.AddWithValue("$kind", (int)fcKey.Kind);
        cmd.Parameters.AddWithValue("$stableKey", fcKey.StableKey);
        cmd.Parameters.AddWithValue("$nameRgb", 0xD9536FL);
        cmd.Parameters.AddWithValue("$avatarRgb", 0x2E7AC5L);
        cmd.ExecuteNonQuery();
    }

    var infoLogs = new List<string>();
    await using var store = new GroupProfileStore(storeRoot, infoLogs.Add);
    var migrated = await store.ReadAllAsync(owner);
    if (
        migrated.NameColors[fcKey] != 0xD9536F
        || migrated.AvatarColors[fcKey] != 0x2E7AC5
        || migrated.AvatarIcons.Count != 0
        || migrated.AvatarIconColors.Count != 0
    )
    {
        throw new InvalidOperationException("v1->v2 migration did not preserve existing group colors.");
    }

    var backupPath = $"{dbPath}.v1.bak";
    if (!File.Exists(backupPath))
        throw new InvalidOperationException("v1->v2 migration did not create a v1 backup file.");
    if (!infoLogs.Any(line => line.Contains(backupPath, StringComparison.Ordinal)))
        throw new InvalidOperationException("v1->v2 migration did not report backup path via onInfo.");

    // Backup file must be a readable v1 snapshot preserving pre-migration data for rollback.
    using (var backupVerify = new SqliteConnection($"Data Source={backupPath};Pooling=False"))
    {
        backupVerify.Open();
        using var backupVer = backupVerify.CreateCommand();
        backupVer.CommandText = "PRAGMA user_version;";
        if (Convert.ToInt32(backupVer.ExecuteScalar(), CultureInfo.InvariantCulture) != 1)
            throw new InvalidOperationException("v1 backup user_version must remain 1.");

        using var backupRow = backupVerify.CreateCommand();
        backupRow.CommandText =
            "SELECT name_color_rgb, avatar_color_rgb FROM group_styles WHERE kind = $kind AND stable_key = $stableKey;";
        backupRow.Parameters.AddWithValue("$kind", (int)fcKey.Kind);
        backupRow.Parameters.AddWithValue("$stableKey", fcKey.StableKey);
        using var reader = backupRow.ExecuteReader();
        if (!reader.Read() || reader.GetInt64(0) != 0xD9536FL || reader.GetInt64(1) != 0x2E7AC5L)
            throw new InvalidOperationException("v1 backup did not preserve pre-migration group_styles data.");
    }

    // New v2 columns must be writable after migration.
    await store.SaveAvatarIconAsync(owner, fcKey, GroupAvatarIcon.Crown);
    await store.SaveAvatarIconColorAsync(owner, fcKey, 0xFFFFFF);
    var updated = await store.ReadAllAsync(owner);
    if (updated.AvatarIcons[fcKey] != GroupAvatarIcon.Crown || updated.AvatarIconColors[fcKey] != 0xFFFFFF)
        throw new InvalidOperationException("Migrated v2 store did not persist avatar icon or icon color.");

    using var verify = new SqliteConnection($"Data Source={dbPath};Pooling=False");
    verify.Open();
    using var ver = verify.CreateCommand();
    ver.CommandText = "PRAGMA user_version;";
    if (Convert.ToInt32(ver.ExecuteScalar(), CultureInfo.InvariantCulture) != 2)
        throw new InvalidOperationException("Migrated group_profiles.sqlite3 user_version must be 2.");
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
        cmd.CommandText =
            "CREATE TABLE sentinel (id INTEGER PRIMARY KEY); INSERT INTO sentinel (id) VALUES (7); PRAGMA user_version = 99;";
        cmd.ExecuteNonQuery();
    }

    await using var store = new GroupProfileStore(storeRoot);
    try
    {
        await store.ReadAllAsync(owner);
        throw new InvalidOperationException(
            "Expected InvalidDataException for unrecognized group_profiles.sqlite3 user_version."
        );
    }
    catch (InvalidDataException)
    {
        if (!store.IsIncompatibleFor(owner))
            throw new InvalidOperationException(
                "IsIncompatibleFor was not set for unrecognized group profiles version."
            );
    }

    using var verify = new SqliteConnection($"Data Source={dbPath};Pooling=False");
    verify.Open();
    using var ver = verify.CreateCommand();
    ver.CommandText = "PRAGMA user_version;";
    if (Convert.ToInt32(ver.ExecuteScalar(), CultureInfo.InvariantCulture) != 99)
        throw new InvalidOperationException("Unrecognized group_profiles.sqlite3 database was modified.");
}

static void VerifyIconKeysAndDefaults()
{
    var allIcons = Enum.GetValues<GroupAvatarIcon>();
    if (GroupProfileStore.SelectableIcons.Count != 54 || GroupProfileStore.SelectableIcons.Count != allIcons.Length)
        throw new InvalidOperationException(
            $"Expected 54 selectable icons matching enum values, got {GroupProfileStore.SelectableIcons.Count}/{allIcons.Length}."
        );

    var seen = new HashSet<string>(StringComparer.Ordinal);
    foreach (var icon in GroupProfileStore.SelectableIcons)
    {
        var key = GroupProfileStore.FormatIconKey(icon);
        if (!seen.Add(key))
            throw new InvalidOperationException($"Duplicate icon key: {key}");
        if (!GroupProfileStore.TryParseIconKey(key, out var parsed) || parsed != icon)
            throw new InvalidOperationException($"Icon key round-trip failed for {icon}.");
    }

    if (GroupProfileStore.TryParseIconKey("unknown_icon", out _) || GroupProfileStore.TryParseIconKey("", out _))
        throw new InvalidOperationException("TryParseIconKey must reject invalid or empty keys.");

    if (
        GroupProfileStore.GetDefaultIcon(ConversationKind.FreeCompany) != GroupAvatarIcon.Shield
        || GroupProfileStore.GetDefaultIcon(ConversationKind.CrossWorldLinkshell) != GroupAvatarIcon.CrossWorld
        || GroupProfileStore.GetDefaultIcon(ConversationKind.Linkshell) != GroupAvatarIcon.Linkshell
        || GroupProfileStore.GetDefaultIcon(ConversationKind.Static) != GroupAvatarIcon.Groups
    )
    {
        throw new InvalidOperationException("GetDefaultIcon must match each group ConversationKind.");
    }
}

static void VerifyDeterministicDefaultAvatarColors()
{
    var a1 = GroupProfileStore.GenerateAvatarColorRgb("Alpha Raid", ConversationKind.Static);
    var a2 = GroupProfileStore.GenerateAvatarColorRgb("Alpha Raid", ConversationKind.Static);
    var aTrim = GroupProfileStore.GenerateAvatarColorRgb("  Alpha Raid  ", ConversationKind.Static);
    if (a1 != a2 || a1 != aTrim)
        throw new InvalidOperationException(
            "GenerateAvatarColorRgb must be deterministic and ignore surrounding whitespace."
        );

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
        0xD9536F,
        0xC0392B,
        0xD97706,
        0x9A7B0A,
        0x1F8A5B,
        0x14848B,
        0x2E7AC5,
        0x4F46E5,
        0x7C3AED,
        0xC0267A,
        0x8B5A2B,
        0x4B5A6F,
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
