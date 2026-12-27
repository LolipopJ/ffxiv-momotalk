#!/usr/bin/env dotnet
// dotnet run --file tests/StaticLifecycleAndHiddenChats.cs after building the plugin in Debug.
#:property PublishAot=false
#:package Microsoft.Data.Sqlite@10.0.8
#:package SQLitePCLRaw.bundle_e_sqlite3@3.0.3

using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Runtime.Loader;
using Microsoft.Data.Sqlite;

var pluginPath = Path.GetFullPath("src/FFXIVMomoTalk/bin/Debug/FFXIVMomoTalk.dll");
var dalamudPath = Environment.GetEnvironmentVariable("DALAMUD_HOME")
    ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "XIVLauncher",
        "addon",
        "Hooks",
        "dev"
    );
AssemblyLoadContext.Default.Resolving += (context, name) =>
{
    var path = Path.Combine(Path.GetDirectoryName(pluginPath)!, $"{name.Name}.dll");
    if (!File.Exists(path))
        path = Path.Combine(dalamudPath, $"{name.Name}.dll");
    return File.Exists(path) ? context.LoadFromAssemblyPath(Path.GetFullPath(path)) : null;
};

var plugin = Assembly.LoadFrom(pluginPath);

var directory = Directory.CreateTempSubdirectory("momotalk-static-hidden-");
try
{
    await VerifyStaticStoreLifecycleAsync(directory.FullName);
    await VerifyMessageStoreStaticReuseAsync(directory.FullName);
    await VerifyPermanentConversationDeleteAsync(directory.FullName);
    VerifySocialSnapshotAndFriendDates();
    await VerifyCacheStoreHiddenConversationsAsync(directory.FullName);

    Console.WriteLine(
        "Static lifecycle, history preservation/reuse, party matching, FriendDates milliseconds, and hidden chats passed."
    );
}
finally
{
    directory.Delete(recursive: true);
}

async Task VerifyStaticStoreLifecycleAsync(string root)
{
    const ulong owner = 0x1001UL;
    var storeRoot = Path.Combine(root, "statics");
    await using var store = (IAsyncDisposable)New("StaticStore", storeRoot);

    var ownerPlayer = New("PlayerIdentity", owner, "Local Player", 72U, "Tonberry");
    var allyA = New("PlayerIdentity", 0x2001UL, "Ally Alpha", 72U, "Tonberry");
    var allyB = New("PlayerIdentity", 0x2002UL, "Ally Beta", 63U, "Kujata");
    var members = MakeTypedArray(TypeOf("PlayerIdentity"), ownerPlayer, allyA, allyB);
    var rosterKey = BuildRosterKey(owner, 0x2001UL, 0x2002UL);

    var initialRev = (long)Get(store, "Revision")!;
    var group = New("StaticGroup", rosterKey, "TEA Prog", 1_700_000_000_000L, members);
    var createTask = (Task)Call(store, "CreateStaticAsync", owner, group)!;
    await createTask;
    var created = Get(createTask, "Result")!;
    Check(
        (string)Get(created, "Name")! == "TEA Prog" && (long)Get(store, "Revision")! == initialRev + 1,
        "CreateStaticAsync must insert static group and increment Revision."
    );

    var readTask1 = (Task)Call(store, "ReadStaticsAsync", owner)!;
    await readTask1;
    var statics1 = ((IEnumerable)Get(readTask1, "Result")!).Cast<object>().ToArray();
    Check(
        statics1.Length == 1
            && (string)Get(statics1[0], "StableKey")! == rosterKey
            && ((IEnumerable)Get(statics1[0], "Members")!).Cast<object>().Count() == 3,
        "ReadStaticsAsync must return the inserted static group and all 3 members."
    );

    var revBeforeSameRename = (long)Get(store, "Revision")!;
    var sameRenameTask = (Task<bool>)Call(store, "RenameStaticAsync", owner, rosterKey, "TEA Prog")!;
    Check(await sameRenameTask, "RenameStaticAsync with identical name must still return true.");
    Check(
        (long)Get(store, "Revision")! == revBeforeSameRename,
        "RenameStaticAsync with identical name must not increment Revision."
    );

    var missingRenameTask = (Task<bool>)Call(store, "RenameStaticAsync", owner, "missing", "Other")!;
    Check(!await missingRenameTask, "RenameStaticAsync for a missing static must return false.");
    Check(
        (long)Get(store, "Revision")! == revBeforeSameRename,
        "RenameStaticAsync for a missing static must not increment Revision."
    );

    var changedRenameTask = (Task<bool>)Call(store, "RenameStaticAsync", owner, rosterKey, "DSR Prog")!;
    Check(await changedRenameTask, "RenameStaticAsync with a new name must return true.");
    Check(
        (long)Get(store, "Revision")! == revBeforeSameRename + 1,
        "RenameStaticAsync with a new name must increment Revision."
    );

    var revBeforeDelete = (long)Get(store, "Revision")!;
    var deleteTask = (Task<bool>)Call(store, "DeleteStaticAsync", owner, rosterKey)!;
    Check(await deleteTask, "DeleteStaticAsync must return true when deleting an existing static group.");
    Check(
        (long)Get(store, "Revision")! == revBeforeDelete + 1,
        "DeleteStaticAsync must increment Revision when a static group is deleted."
    );

    var deleteMissingTask = (Task<bool>)Call(store, "DeleteStaticAsync", owner, rosterKey)!;
    Check(!await deleteMissingTask, "DeleteStaticAsync must return false for a non-existent static key.");
    Check(
        (long)Get(store, "Revision")! == revBeforeDelete + 1,
        "DeleteStaticAsync must not increment Revision when key does not exist."
    );

    var readAfterDelete = (Task)Call(store, "ReadStaticsAsync", owner)!;
    await readAfterDelete;
    Check(
        !((IEnumerable)Get(readAfterDelete, "Result")!).Cast<object>().Any(),
        "ReadStaticsAsync must be empty after disbanding the only static group."
    );

    var dbPath = Path.Combine(storeRoot, $"{owner:X16}", "statics.sqlite3");
    using (var verify = new SqliteConnection($"Data Source={dbPath};Pooling=False"))
    {
        verify.Open();
        using var fkCmd = verify.CreateCommand();
        fkCmd.CommandText = "PRAGMA foreign_keys = ON;";
        fkCmd.ExecuteNonQuery();

        using var verCmd = verify.CreateCommand();
        verCmd.CommandText = "PRAGMA user_version;";
        Check(
            Convert.ToInt32(verCmd.ExecuteScalar(), CultureInfo.InvariantCulture) == 1,
            "statics.sqlite3 PRAGMA user_version must stay 1 after delete."
        );

        using var countCmd = verify.CreateCommand();
        countCmd.CommandText = "SELECT (SELECT COUNT(*) FROM static_groups) + (SELECT COUNT(*) FROM static_members);";
        Check(
            Convert.ToInt32(countCmd.ExecuteScalar(), CultureInfo.InvariantCulture) == 0,
            "DeleteStaticAsync must remove both static_members and static_groups cleanly under foreign_keys=ON."
        );
    }

    var revBeforeRecreate = (long)Get(store, "Revision")!;
    var reformed = New("StaticGroup", rosterKey, "TEA Reborn", 1_700_000_500_000L, members);
    var recreateTask = (Task)Call(store, "CreateStaticAsync", owner, reformed)!;
    await recreateTask;
    Check(
        (long)Get(store, "Revision")! == revBeforeRecreate + 1,
        "Re-creating a static with the same StableKey after disband must succeed and increment Revision."
    );

    var readAfterRecreate = (Task)Call(store, "ReadStaticsAsync", owner)!;
    await readAfterRecreate;
    var statics2 = ((IEnumerable)Get(readAfterRecreate, "Result")!).Cast<object>().ToArray();
    Check(
        statics2.Length == 1 && (string)Get(statics2[0], "Name")! == "TEA Reborn",
        "ReadStaticsAsync must return the re-created static with its new name."
    );
}

async Task VerifyMessageStoreStaticReuseAsync(string root)
{
    const ulong owner = 0x2002UL;
    var storeRoot = Path.Combine(root, "messages");
    await using var store = (IAsyncDisposable)New("MessageStore", storeRoot, null);

    var ownerIdentity = New("PlayerIdentity", owner, "Local Player", 72U, "Tonberry");
    var allyIdentity = New("PlayerIdentity", 0x3003UL, "Static Ally", 72U, "Tonberry");
    var session = New("PlayerSession", owner, ownerIdentity);

    var rosterKey = BuildRosterKey(owner, 0x3003UL);
    var missingRosterKey = BuildRosterKey(owner, 0x4004UL);
    var emptyShellKey = BuildRosterKey(owner, 0x5005UL);
    var convKeyType = TypeOf("ConversationKey");
    var descType = TypeOf("ConversationDescriptor");
    var staticKey = convKeyType.GetMethod("Static")!.Invoke(null, [rosterKey])!;
    var missingKey = convKeyType.GetMethod("Static")!.Invoke(null, [missingRosterKey])!;
    var staticConv = Activator.CreateInstance(descType, [staticKey, "FRU Squad", 0U, string.Empty])!;
    var missingConv = Activator.CreateInstance(descType, [missingKey, "Never Chatted", 0U, string.Empty])!;

    var chatKind = Enum.ToObject(TypeOf("MessageKind"), 0);
    var silentKind = Enum.ToObject(TypeOf("MessageKind"), 2);

    // 1) ReadStaticHistoryInfoAsync returns null when conversation does not exist.
    var missingInfoTask = (Task)Call(store, "ReadStaticHistoryInfoAsync", owner, rosterKey)!;
    await missingInfoTask;
    Check(
        Get(missingInfoTask, "Result") is null,
        "ReadStaticHistoryInfoAsync must return null when conversation does not exist."
    );

    // 2) Record messages, then ReadStaticHistoryInfoAsync returns exact DisplayName and MessageCount.
    var msg1Id = await (Task<long>)
        Call(
            store,
            "RecordAsync",
            New("CapturedMessage", session, staticConv, allyIdentity, 1_000L, false, "Ready for P1?", chatKind, null),
            true
        )!;
    var msg2Id = await (Task<long>)
        Call(
            store,
            "RecordAsync",
            New("CapturedMessage", session, staticConv, ownerIdentity, 2_000L, true, "Yes, pulling!", chatKind, null),
            true
        )!;
    Check(msg1Id > 0 && msg2Id > msg1Id, "Static messages must persist.");

    var infoTask = (Task)Call(store, "ReadStaticHistoryInfoAsync", owner, rosterKey)!;
    await infoTask;
    var histInfo = Get(infoTask, "Result")!;
    Check(
        histInfo is not null
            && (string)Get(histInfo, "DisplayName")! == "FRU Squad"
            && (int)Get(histInfo, "MessageCount")! == 2,
        "ReadStaticHistoryInfoAsync must return exact DisplayName and MessageCount for existing static history."
    );

    // 3) Empty conversation shell (0 messages) must also return null from ReadStaticHistoryInfoAsync.
    var dbPath = Path.Combine(storeRoot, $"{owner:X16}", "messages.sqlite3");
    using (var seed = new SqliteConnection($"Data Source={dbPath};Pooling=False"))
    {
        seed.Open();
        using var insertShell = seed.CreateCommand();
        insertShell.CommandText = """
            INSERT INTO conversations (kind, stable_key, display_name, world_id, world_name)
            VALUES (4, $key, 'Empty Shell', 0, '');
            """;
        insertShell.Parameters.AddWithValue("$key", emptyShellKey);
        insertShell.ExecuteNonQuery();
    }

    var emptyShellInfoTask = (Task)Call(store, "ReadStaticHistoryInfoAsync", owner, emptyShellKey)!;
    await emptyShellInfoTask;
    Check(
        Get(emptyShellInfoTask, "Result") is null,
        "ReadStaticHistoryInfoAsync must return null when conversation has 0 messages."
    );

    // 4) RecordExistingOnlyAsync with SilentSystem skips non-existent static conversation, appends to existing without updating preview.
    var skipDisbandId = await (Task<long>)
        Call(
            store,
            "RecordExistingOnlyAsync",
            New(
                "CapturedMessage",
                session,
                missingConv,
                ownerIdentity,
                3_000L,
                true,
                "Static \"Never Chatted\" was disbanded.",
                silentKind,
                null
            ),
            false
        )!;
    Check(skipDisbandId == 0L, "RecordExistingOnlyAsync must skip non-existent static conversations and return 0.");

    var disbandId = await (Task<long>)
        Call(
            store,
            "RecordExistingOnlyAsync",
            New(
                "CapturedMessage",
                session,
                staticConv,
                ownerIdentity,
                3_500L,
                true,
                "Static \"FRU Squad\" was disbanded.",
                silentKind,
                null
            ),
            false
        )!;
    Check(
        disbandId > msg2Id,
        "RecordExistingOnlyAsync must append SilentSystem disband notice to existing static conversation."
    );

    var convsAfterDisbandTask = (Task)Call(store, "ReadConversationsAsync", owner)!;
    await convsAfterDisbandTask;
    var summaryAfterDisband = ((IEnumerable)Get(convsAfterDisbandTask, "Result")!).Cast<object>().Single();
    Check(
        (long)Get(Get(summaryAfterDisband, "Latest")!, "Id")! == msg2Id
            && (long)Get(summaryAfterDisband, "LastSentAt")! == 2_000L
            && (string)Get(Get(summaryAfterDisband, "Latest")!, "Body")! == "Yes, pulling!",
        "SilentSystem disband notice must not overwrite last_message_id or ReadConversationsAsync preview."
    );

    // 5) RecordStaticReformedAsync returns false for non-existent conversations (and does not create a shell),
    //    and for existing conversations updates display_name, appends SilentSystem reform notice, and preserves prior messages.
    var reformMissingTask =
        (Task<bool>)
            Call(
                store,
                "RecordStaticReformedAsync",
                owner,
                missingKey,
                "Reborn Missing",
                "Static re-formed as \"Reborn Missing\".",
                ownerIdentity,
                4_000L
            )!;
    Check(!await reformMissingTask, "RecordStaticReformedAsync must return false when no conversation exists.");

    var missingPageTask = (Task)Call(store, "ReadPageAsync", owner, missingKey, null)!;
    await missingPageTask;
    Check(
        !((IEnumerable)Get(Get(missingPageTask, "Result")!, "Messages")!).Cast<object>().Any(),
        "RecordStaticReformedAsync on missing conversation must not create messages."
    );

    using (var verifyShell = new SqliteConnection($"Data Source={dbPath};Pooling=False"))
    {
        verifyShell.Open();
        using var checkShell = verifyShell.CreateCommand();
        checkShell.CommandText = "SELECT COUNT(*) FROM conversations WHERE kind = 4 AND stable_key = $key;";
        checkShell.Parameters.AddWithValue("$key", missingRosterKey);
        Check(
            Convert.ToInt32(checkShell.ExecuteScalar(), CultureInfo.InvariantCulture) == 0,
            "RecordStaticReformedAsync must not create an empty conversation shell for a non-existent static."
        );
    }

    var reformExistingTask =
        (Task<bool>)
            Call(
                store,
                "RecordStaticReformedAsync",
                owner,
                staticKey,
                "FRU Clear Squad",
                "Static re-formed as \"FRU Clear Squad\".",
                ownerIdentity,
                5_000L
            )!;
    Check(await reformExistingTask, "RecordStaticReformedAsync must return true for an existing static conversation.");

    var convsAfterReformTask = (Task)Call(store, "ReadConversationsAsync", owner)!;
    await convsAfterReformTask;
    var summaryAfterReform = ((IEnumerable)Get(convsAfterReformTask, "Result")!).Cast<object>().Single();
    Check(
        (string)Get(Get(summaryAfterReform, "Conversation")!, "DisplayName")! == "FRU Clear Squad"
            && (long)Get(Get(summaryAfterReform, "Latest")!, "Id")! == msg2Id,
        "RecordStaticReformedAsync must update display_name while preserving last chat message as Latest preview."
    );

    var pageAfterReformTask = (Task)Call(store, "ReadPageAsync", owner, staticKey, null)!;
    await pageAfterReformTask;
    var messagesAfterReform = ((IEnumerable)Get(Get(pageAfterReformTask, "Result")!, "Messages")!)
        .Cast<object>()
        .ToArray();
    Check(
        messagesAfterReform.Length == 4
            && (string)Get(messagesAfterReform[0], "Body")! == "Ready for P1?"
            && (string)Get(messagesAfterReform[1], "Body")! == "Yes, pulling!"
            && (bool)Get(messagesAfterReform[2], "IsSilentSystem")!
            && (string)Get(messagesAfterReform[2], "Body")! == "Static \"FRU Squad\" was disbanded."
            && (bool)Get(messagesAfterReform[3], "IsSilentSystem")!
            && (string)Get(messagesAfterReform[3], "Body")! == "Static re-formed as \"FRU Clear Squad\".",
        "RecordStaticReformedAsync must preserve all prior messages and append the SilentSystem reform notice."
    );
}

async Task VerifyPermanentConversationDeleteAsync(string root)
{
    const ulong owner = 0x4004UL;
    var storeRoot = Path.Combine(root, "delete-conversation");
    await using var store = (IAsyncDisposable)New("MessageStore", storeRoot, null);

    var ownerIdentity = New("PlayerIdentity", owner, "Local Player", 72U, "Tonberry");
    var allyIdentity = New("PlayerIdentity", 0x5005UL, "Target Ally", 72U, "Tonberry");
    var otherIdentity = New("PlayerIdentity", 0x6006UL, "Other Friend", 63U, "Kujata");
    var session = New("PlayerSession", owner, ownerIdentity);

    var convKeyType = TypeOf("ConversationKey");
    var descType = TypeOf("ConversationDescriptor");
    var targetRosterKey = BuildRosterKey(owner, 0x5005UL);
    var missingRosterKey = BuildRosterKey(owner, 0x7007UL);
    var targetKey = convKeyType.GetMethod("Static")!.Invoke(null, [targetRosterKey])!;
    var missingKey = convKeyType.GetMethod("Static")!.Invoke(null, [missingRosterKey])!;
    var otherKey = convKeyType.GetMethod("Tell")!.Invoke(null, [0x6006UL])!;

    var targetConv = Activator.CreateInstance(descType, [targetKey, "Doomed Static", 0U, string.Empty])!;
    var otherConv = Activator.CreateInstance(descType, [otherKey, "Other Friend", 63U, "Kujata"])!;

    var chatKind = Enum.ToObject(TypeOf("MessageKind"), 0);

    await (Task<long>)
        Call(
            store,
            "RecordAsync",
            New("CapturedMessage", session, targetConv, allyIdentity, 1_000L, false, "First message", chatKind, null),
            true
        )!;
    await (Task<long>)
        Call(
            store,
            "RecordFailedTellAsync",
            New("CapturedMessage", session, targetConv, ownerIdentity, 2_000L, true, "Failed message", chatKind, null),
            "TellRejected"
        )!;
    var otherMsgId = await (Task<long>)
        Call(
            store,
            "RecordAsync",
            New("CapturedMessage", session, otherConv, otherIdentity, 3_000L, false, "Keep me intact", chatKind, null),
            true
        )!;

    var revBefore = (long)Get(store, "Revision")!;
    var rejRevBefore = (long)Get(store, "RejectionRevision")!;

    var deleted = await (Task<bool>)Call(store, "DeleteConversationAsync", owner, targetKey)!;
    Check(deleted, "DeleteConversationAsync must return true when deleting an existing conversation.");
    Check(
        (long)Get(store, "Revision")! == revBefore + 1,
        "DeleteConversationAsync must increment Revision when a conversation is deleted."
    );
    Check(
        (long)Get(store, "RejectionRevision")! == rejRevBefore + 1,
        "DeleteConversationAsync must increment RejectionRevision when a conversation is deleted."
    );

    var deletedAgain = await (Task<bool>)Call(store, "DeleteConversationAsync", owner, targetKey)!;
    Check(!deletedAgain, "DeleteConversationAsync must return false on a second call for the same conversation.");
    var deletedMissing = await (Task<bool>)Call(store, "DeleteConversationAsync", owner, missingKey)!;
    Check(!deletedMissing, "DeleteConversationAsync must return false for a missing conversation key.");
    Check(
        (long)Get(store, "Revision")! == revBefore + 1 && (long)Get(store, "RejectionRevision")! == rejRevBefore + 1,
        "DeleteConversationAsync must not increment revisions when no conversation is deleted."
    );

    var convsTask = (Task)Call(store, "ReadConversationsAsync", owner)!;
    await convsTask;
    var convs = ((IEnumerable)Get(convsTask, "Result")!).Cast<object>().ToArray();
    Check(
        convs.Length == 1
            && Equals(Get(Get(convs[0], "Conversation")!, "Key"), otherKey)
            && (long)Get(Get(convs[0], "Latest")!, "Id")! == otherMsgId,
        "ReadConversationsAsync must exclude the deleted conversation and keep unrelated conversations intact."
    );

    var deletedPageTask = (Task)Call(store, "ReadPageAsync", owner, targetKey, null)!;
    await deletedPageTask;
    Check(
        !((IEnumerable)Get(Get(deletedPageTask, "Result")!, "Messages")!).Cast<object>().Any(),
        "ReadPageAsync must return no messages for the deleted conversation."
    );

    var otherPageTask = (Task)Call(store, "ReadPageAsync", owner, otherKey, null)!;
    await otherPageTask;
    var otherMessages = ((IEnumerable)Get(Get(otherPageTask, "Result")!, "Messages")!).Cast<object>().ToArray();
    Check(
        otherMessages.Length == 1 && (string)Get(otherMessages[0], "Body")! == "Keep me intact",
        "ReadPageAsync must preserve messages in unrelated conversations."
    );

    var deletedInfoTask = (Task)Call(store, "ReadStaticHistoryInfoAsync", owner, targetRosterKey)!;
    await deletedInfoTask;
    Check(
        Get(deletedInfoTask, "Result") is null,
        "ReadStaticHistoryInfoAsync must return null after permanent conversation deletion."
    );
}

void VerifySocialSnapshotAndFriendDates()
{
    const ulong owner = 100UL;
    var local = New("PlayerIdentity", owner, "Local Player", 72U, "Tonberry");
    var m2 = New("PlayerIdentity", 200UL, "Member Two", 72U, "Tonberry");
    var m3 = New("PlayerIdentity", 300UL, "Member Three", 63U, "Kujata");
    var m4 = New("PlayerIdentity", 400UL, "Member Four", 63U, "Kujata");
    var outsider = New("PlayerIdentity", 900UL, "Outsider Guest", 72U, "Tonberry");
    var session = New("PlayerSession", owner, local);

    var staticRosterKey = BuildRosterKey(owner, 200UL, 300UL, 400UL);
    var staticMembers = MakeTypedArray(TypeOf("PlayerIdentity"), local, m2, m3, m4);
    var staticGroup = New("StaticGroup", staticRosterKey, "Savage Team", 1_700_000_000_000L, staticMembers);
    var staticConvKey = TypeOf("ConversationKey").GetMethod("Static")!.Invoke(null, [staticRosterKey])!;

    var emptyLs = Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(int), TypeOf("ChannelInfo")))!;
    var emptyCwls = Activator.CreateInstance(
        typeof(Dictionary<,>).MakeGenericType(typeof(int), TypeOf("ChannelInfo"))
    )!;
    var availNone = Enum.ToObject(TypeOf("ChannelAvailability"), 0);

    var snapshotType = TypeOf("SocialSnapshot");
    var findSendTarget = snapshotType.GetMethod("FindSendTarget")!;

    string? CheckUnavailable(object snap, object key)
    {
        var args = new object?[] { key, null };
        var target = findSendTarget.Invoke(snap, args);
        Check(target is null, "Unavailable static snapshot must return null SendTarget.");
        return args[1] as string;
    }

    // Statics is null -> StaticUnavailable
    var snapNullStatics = New(
        "SocialSnapshot",
        session,
        null,
        null,
        emptyLs,
        emptyCwls,
        null,
        null,
        availNone,
        null,
        false
    );
    Check(
        CheckUnavailable(snapNullStatics, staticConvKey) == "StaticUnavailable",
        "FindSendTarget must return StaticUnavailable when Statics is null."
    );

    // Statics loaded without that key -> StaticDisbandedNotice
    var emptyStatics = Activator.CreateInstance(
        typeof(Dictionary<,>).MakeGenericType(typeof(string), TypeOf("StaticGroup")),
        [StringComparer.Ordinal]
    )!;
    var snapEmptyStatics = New(
        "SocialSnapshot",
        session,
        null,
        null,
        emptyLs,
        emptyCwls,
        emptyStatics,
        null,
        availNone,
        null,
        false
    );
    Check(
        CheckUnavailable(snapEmptyStatics, staticConvKey) == "StaticDisbandedNotice",
        "FindSendTarget must return StaticDisbandedNotice when Statics is loaded without the static key."
    );

    // Loaded static + party evaluation scenarios
    var loadedStatics = (IDictionary)
        Activator.CreateInstance(
            typeof(Dictionary<,>).MakeGenericType(typeof(string), TypeOf("StaticGroup")),
            [StringComparer.Ordinal]
        )!;
    loadedStatics.Add(staticRosterKey, staticGroup);

    object MakePartySnap(params object[] partyMembers)
    {
        if (partyMembers.Length == 0)
            return New(
                "SocialSnapshot",
                session,
                null,
                null,
                emptyLs,
                emptyCwls,
                loadedStatics,
                null,
                availNone,
                null,
                false
            );

        var cids = partyMembers.Select(m => (ulong)Get(m, "ContentId")!).ToArray();
        var partyKey = BuildRosterKey(cids);
        var partyArr = MakeTypedArray(TypeOf("PlayerIdentity"), partyMembers);
        var activeParty = New("ActiveParty", partyKey, partyArr);
        return New(
            "SocialSnapshot",
            session,
            null,
            null,
            emptyLs,
            emptyCwls,
            loadedStatics,
            activeParty,
            availNone,
            null,
            false
        );
    }

    // 1) No party
    var snapNoParty = MakePartySnap();
    var matchNoParty = Call(snapNoParty, "EvaluateStaticParty", staticGroup)!;
    Check(
        (int)Get(matchNoParty, "PresentCount")! == 0
            && (int)Get(matchNoParty, "TotalCount")! == 4
            && (int)Get(matchNoParty, "ExtraCount")! == 0
            && !(bool)Get(matchNoParty, "IsFullMatch")!
            && !(bool)Call(snapNoParty, "IsMemberInCurrentParty", owner)!,
        "No party must evaluate to 0/4 present, 0 extra, IsFullMatch=false, and IsMemberInCurrentParty=false."
    );

    // 2) Unrelated party (local + outsider)
    var snapUnrelated = MakePartySnap(local, outsider);
    var matchUnrelated = Call(snapUnrelated, "EvaluateStaticParty", staticGroup)!;
    Check(
        (int)Get(matchUnrelated, "PresentCount")! == 1
            && (int)Get(matchUnrelated, "TotalCount")! == 4
            && (int)Get(matchUnrelated, "ExtraCount")! == 1
            && !(bool)Get(matchUnrelated, "IsFullMatch")!
            && (bool)Call(snapUnrelated, "IsMemberInCurrentParty", owner)!
            && !(bool)Call(snapUnrelated, "IsMemberInCurrentParty", 200UL)!,
        "Unrelated party must reflect ExtraCount=1, IsFullMatch=false, and accurate member party presence."
    );

    // 3) Partial match without outsiders (ExtraCount == 0)
    var snapPartialClean = MakePartySnap(local, m2);
    var matchPartialClean = Call(snapPartialClean, "EvaluateStaticParty", staticGroup)!;
    Check(
        (int)Get(matchPartialClean, "PresentCount")! == 2
            && (int)Get(matchPartialClean, "TotalCount")! == 4
            && (int)Get(matchPartialClean, "ExtraCount")! == 0
            && !(bool)Get(matchPartialClean, "IsFullMatch")!
            && (bool)Get(matchPartialClean, "HasMultiplePresent")!
            && (bool)Call(snapPartialClean, "IsMemberInCurrentParty", 200UL)!
            && !(bool)Call(snapPartialClean, "IsMemberInCurrentParty", 300UL)!,
        "Partial match without outsiders must report PresentCount=2, TotalCount=4, ExtraCount=0, IsFullMatch=false."
    );

    // 4) Partial match with outsiders (ExtraCount > 0)
    var snapPartialExtra = MakePartySnap(local, m2, outsider);
    var matchPartialExtra = Call(snapPartialExtra, "EvaluateStaticParty", staticGroup)!;
    Check(
        (int)Get(matchPartialExtra, "PresentCount")! == 2
            && (int)Get(matchPartialExtra, "TotalCount")! == 4
            && (int)Get(matchPartialExtra, "ExtraCount")! == 1
            && !(bool)Get(matchPartialExtra, "IsFullMatch")!,
        "Partial match with outsiders must report PresentCount=2, TotalCount=4, ExtraCount=1, IsFullMatch=false."
    );

    // 5) Full match (IsFullMatch == true)
    var snapFull = MakePartySnap(m4, local, m3, m2);
    var matchFull = Call(snapFull, "EvaluateStaticParty", staticGroup)!;
    Check(
        (int)Get(matchFull, "PresentCount")! == 4
            && (int)Get(matchFull, "TotalCount")! == 4
            && (int)Get(matchFull, "ExtraCount")! == 0
            && (bool)Get(matchFull, "IsFullMatch")!
            && (bool)Call(snapFull, "IsMemberInCurrentParty", 400UL)!,
        "Full match must report PresentCount=4, TotalCount=4, ExtraCount=0, IsFullMatch=true regardless of member order."
    );

    // FriendDates.ToLocalDateFromMilliseconds
    var friendDatesType = TypeOf("FriendDates");
    var toLocalDate = friendDatesType.GetMethod("ToLocalDate", BindingFlags.Static | BindingFlags.Public)!;
    var toLocalDateMs = friendDatesType.GetMethod(
        "ToLocalDateFromMilliseconds",
        BindingFlags.Static | BindingFlags.Public
    )!;
    const long sampleSeconds = 1_700_000_123L;
    var expectedDate = (DateOnly)toLocalDate.Invoke(null, [sampleSeconds])!;
    var actualDateStart = (DateOnly)toLocalDateMs.Invoke(null, [sampleSeconds * 1000L])!;
    var actualDateEnd = (DateOnly)toLocalDateMs.Invoke(null, [sampleSeconds * 1000L + 999L])!;
    Check(
        actualDateStart == expectedDate && actualDateEnd == expectedDate,
        "FriendDates.ToLocalDateFromMilliseconds must match ToLocalDate for the same Unix instant."
    );
}

async Task VerifyCacheStoreHiddenConversationsAsync(string root)
{
    const ulong owner = 0x3003UL;
    var storeRoot = Path.Combine(root, "cache-hidden");
    await using var store = (IAsyncDisposable)New("CacheStore", storeRoot);

    var convKeyType = TypeOf("ConversationKey");
    var friendKey = convKeyType.GetMethod("Tell")!.Invoke(null, [0x9999UL])!;
    var staticKey = convKeyType.GetMethod("Static")!.Invoke(null, ["0000000000003003-0000000000009999"])!;

    var rev0 = (long)Get(store, "HiddenRevision")!;
    await (Task)Call(store, "HideConversationAsync", owner, friendKey)!;
    var rev1 = (long)Get(store, "HiddenRevision")!;
    Check(rev1 == rev0 + 1, "HideConversationAsync must increment HiddenRevision.");

    await (Task)Call(store, "HideConversationAsync", owner, staticKey)!;
    var rev2 = (long)Get(store, "HiddenRevision")!;
    Check(rev2 == rev1 + 1, "HideConversationAsync must increment HiddenRevision for second conversation.");

    var readHidden1 = (Task)Call(store, "ReadHiddenConversationsAsync", owner)!;
    await readHidden1;
    var hiddenSet1 = ((IDictionary)Get(readHidden1, "Result")!).Keys.Cast<object>().ToArray();
    Check(
        hiddenSet1.Length == 2 && hiddenSet1.Contains(friendKey) && hiddenSet1.Contains(staticKey),
        "ReadHiddenConversationsAsync must contain both hidden conversation keys."
    );

    await (Task)Call(store, "UnhideConversationAsync", owner, friendKey)!;
    var rev3 = (long)Get(store, "HiddenRevision")!;
    Check(rev3 == rev2 + 1, "UnhideConversationAsync must increment HiddenRevision when removing a hidden key.");

    var readHidden2 = (Task)Call(store, "ReadHiddenConversationsAsync", owner)!;
    await readHidden2;
    var hiddenSet2 = ((IDictionary)Get(readHidden2, "Result")!).Keys.Cast<object>().ToArray();
    Check(
        hiddenSet2.Length == 1 && !hiddenSet2.Contains(friendKey) && hiddenSet2.Contains(staticKey),
        "ReadHiddenConversationsAsync must remove unhidden key while keeping remaining keys."
    );

    // Idempotent unhide on already-visible key must not increment HiddenRevision
    await (Task)Call(store, "UnhideConversationAsync", owner, friendKey)!;
    Check(
        (long)Get(store, "HiddenRevision")! == rev3,
        "UnhideConversationAsync on non-hidden key must not increment HiddenRevision."
    );

    // WAL mode must be enabled while open
    var dbPath = Path.Combine(storeRoot, $"{owner:X16}", "cache.sqlite3");
    Check(File.Exists(dbPath), "cache.sqlite3 must exist while store is open.");
    await store.DisposeAsync();
    Check(
        !File.Exists(dbPath + "-wal") && !File.Exists(dbPath + "-shm"),
        "WAL sidecar files should be checkpointed and removed after clean DisposeAsync."
    );

    // Fresh CacheStore calling UnhideConversationAsync BEFORE ReadHiddenConversationsAsync must still delete persisted row
    await using var reopened = (IAsyncDisposable)New("CacheStore", storeRoot);
    var reopenedRev0 = (long)Get(reopened, "HiddenRevision")!;
    await (Task)Call(reopened, "UnhideConversationAsync", owner, staticKey)!;
    Check(
        (long)Get(reopened, "HiddenRevision")! == reopenedRev0 + 1,
        "UnhideConversationAsync before ReadHiddenConversationsAsync must remove persisted hidden row."
    );
    var readHiddenAfterReopen = (Task)Call(reopened, "ReadHiddenConversationsAsync", owner)!;
    await readHiddenAfterReopen;
    Check(
        ((IDictionary)Get(readHiddenAfterReopen, "Result")!).Count == 0,
        "Persisted hidden row must be gone after cold unhide."
    );
}

string BuildRosterKey(params ulong[] contentIds) =>
    (string)TypeOf("ConversationKey").GetMethod("BuildStaticRosterKey")!.Invoke(null, [contentIds])!;

Array MakeTypedArray(Type elementType, params object[] items)
{
    var arr = Array.CreateInstance(elementType, items.Length);
    for (var i = 0; i < items.Length; i++)
        arr.SetValue(items[i], i);
    return arr;
}

Type TypeOf(string name) => plugin.GetType($"FFXIVMomoTalk.Chat.{name}", throwOnError: true)!;
object New(string name, params object?[] arguments) => Activator.CreateInstance(TypeOf(name), arguments)!;
static object? Get(object instance, string property) => instance.GetType().GetProperty(property)!.GetValue(instance);
static object? Call(object instance, string name, params object?[] arguments) =>
    (
        instance.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.Public)
        ?? instance.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)
    )!.Invoke(instance, arguments);
static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}
