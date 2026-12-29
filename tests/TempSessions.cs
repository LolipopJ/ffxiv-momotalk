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
#:include ../src/FFXIVMomoTalk/Chat/MessageStore.Descriptors.cs
#:include ../src/FFXIVMomoTalk/Chat/MessageStore.Temp.cs
#:include ../src/FFXIVMomoTalk/Chat/GroupProfileStore.cs
#:include ../src/FFXIVMomoTalk/Chat/NotesStore.cs
#:include ../src/FFXIVMomoTalk/Chat/DiscordSyncStore.cs
#:include ../src/FFXIVMomoTalk/Chat/TempSessionCoordinator.cs
#:include ../src/FFXIVMomoTalk/Migrations/GroupProfiles/V1ToV2.cs
using System.Text.Json;
using FFXIVMomoTalk.Chat;

var me = new PlayerIdentity(1, "First Player", 1, "One");
var other = new PlayerIdentity(0, "Other Player", 2, "Two");
var main = ActiveAlliance.Merge([me, other], [])!;
Check(main.Resolve(new("O. Player", 2, null)) == other);
Check(main.Resolve(new("Other Player", 1, null, true)) == null);
var known = other with { ContentId = 3 };
Check(ActiveAlliance.Merge([], [me, known])!.Members.Count == 2);
Check(ActiveAlliance.Merge([me, other], [known, me])!.Members.SequenceEqual([me, known]));
Check(ActiveAlliance.Merge([other], [new PlayerIdentity(3, "Other Player", 0, "")])!.Members.SequenceEqual([known]));
Check(ActiveAlliance.Merge([], []) == null);

var root = Directory.CreateTempSubdirectory();
try
{
    await using var messages = new MessageStore(root.FullName);
    await using var cache = new CacheStore(root.FullName);
    await using var notes = new NotesStore(root.FullName);
    await using var profiles = new GroupProfileStore(root.FullName);
    var coordinator = new TempSessionCoordinator(
        messages,
        cache,
        notes,
        profiles,
        c => $"{c.StartedAt}-{c.EndedAt}",
        ex => throw new InvalidOperationException("Temp operation", ex)
    );
    var session = new PlayerSession(1, me);
    var roster = ConversationKey.BuildStaticRosterKey([1, 3]);
    var snapshot = SocialSnapshot.Empty(session) with
    {
        Party = new(roster, [me, known]),
        Alliance = main,
        Statics = new Dictionary<string, StaticGroup>(),
    };
    coordinator.Update(snapshot, 30);
    await coordinator.ReadyAsync();
    var active = coordinator.Update(snapshot, 30);
    var chat = active.TempParty!;
    Check(active.FindSendTarget(chat.Key, out _)?.CommandPrefix == "/p");
    Check(active.FindSendTarget(active.TempAlliance!.Key, out _)?.CommandPrefix == "/a");
    Check(chat.StartedAt > 0 && active.TempAlliance != null && (await messages.ReadConversationsAsync(1)).Count == 0);
    Check(coordinator.Update(active with { Party = null, PartyUnresolved = true }, 30).TempParty == chat);
    await messages.RecordAsync(new(session, chat, known, 1000, false, "keep"));
    var full = coordinator.Update(
        active with
        {
            Statics = new Dictionary<string, StaticGroup> { { roster, new(roster, "Team", 1, [me, known]) } },
        },
        30
    );
    Check(full.FindSendTarget(chat.Key, out var reason) == null && reason == "TempUnavailable");
    Check(full.TempParty == null && full.TempAlliance == active.TempAlliance);
    var next = coordinator.Update(snapshot, 30);
    Check(next.TempParty!.Key != chat.Key);
    await coordinator.Rename(1, next.TempParty, "Empty");
    await coordinator.EndAll();
    var ended = (await messages.ReadConversationsAsync(1)).Single().Conversation;
    Check(ended.EndedAt > 0 && ended.DisplayName == $"{chat.StartedAt}-{ended.EndedAt}");
    var hidden = (await cache.ReadHiddenConversationsAsync(1)).Single();
    Check(
        hidden.Key == chat.Key
            && TempSessionCoordinator.Expiry(ended, hidden.Value, 30) == hidden.Value + 30L * 86400000
    );
    Check(
        TempSessionCoordinator.Expiry(ended, 0, 0) == null
            && TempSessionCoordinator.Expiry(ended with { Key = ConversationKey.Tell(3) }, 1, 0) == null
    );
    await coordinator.SetHidden(1, chat.Key, false);
    coordinator.Update(SocialSnapshot.Empty(session), 0);
    await coordinator.EndAll();
    Check((await messages.ReadConversationsAsync(1)).Count == 1);
    await coordinator.Rename(1, ended, "Named");
    await coordinator.SetHidden(1, chat.Key, true);
    var named = (await messages.ReadConversationsAsync(1)).Single().Conversation;
    Check(
        named.IsCustomNamed
            && named.DisplayName == "Named"
            && (await cache.ReadHiddenConversationsAsync(1))[chat.Key] >= hidden.Value
    );
    await notes.SaveNoteAsync(1, chat.Key, "note");
    await profiles.SaveNameColorAsync(1, chat.Key, 1);
    await cache.PinItemAsync(1, new(PinScope.Chat, chat.Key));
    await coordinator.Rename(1, named, " ");
    Check(
        (await messages.ReadConversationsAsync(1)).Count == 0
            && (await cache.ReadHiddenConversationsAsync(1)).Count == 0
            && (await notes.ReadNotesAsync(1)).Count == 0
            && (await cache.ReadPinnedItemsAsync(1)).Count == 0
            && (await profiles.ReadAllAsync(1)).NameColors.Count == 0
    );

    var last = coordinator.Update(snapshot, 0);
    await coordinator.Rename(1, last.TempAlliance!, "Raid");
    await messages.RecordAsync(new(session, last.TempAlliance!, other, 2000, false, "alliance"));
    await messages.RecordAsync(new(session, last.TempParty!, known, 2001, false, "party"));
    coordinator.Update(SocialSnapshot.Empty(null), 0);
    await coordinator.EndAll();
    var preserved = (await messages.ReadConversationsAsync(1)).Single().Conversation;
    Check(
        preserved.Key == last.TempAlliance!.Key
            && preserved.EndedAt > 0
            && preserved.IsCustomNamed
            && preserved.DisplayName == "Raid"
    );
    Check((await cache.ReadHiddenConversationsAsync(1)).Single().Key == preserved.Key);

    // Ending a currently-viewed temporary chat defers archiving until focus leaves.
    coordinator.Update(snapshot, 30);
    await coordinator.ReadyAsync();
    var focused = coordinator.Update(snapshot, 30);
    var viewedParty = focused.TempParty!;
    await messages.RecordAsync(new(session, viewedParty, known, 3000, false, "still reading"));
    await coordinator.SetViewed(viewedParty.Key);
    var leftParty = coordinator.Update(focused with { Party = null }, 30);
    Check(leftParty.TempParty == null && coordinator.DeferredChat?.Key == viewedParty.Key);
    await coordinator.SetViewed(viewedParty.Key);
    Check(!(await cache.ReadHiddenConversationsAsync(1)).ContainsKey(viewedParty.Key));
    await coordinator.SetViewed(null);
    Check(
        coordinator.DeferredChat == null && (await cache.ReadHiddenConversationsAsync(1)).ContainsKey(viewedParty.Key)
    );

    // Plugin restart in the same party/alliance reuses the existing temporary sessions.
    var beforeRestart = coordinator.Update(snapshot, 30);
    var restartParty = beforeRestart.TempParty!;
    var restartAlliance = beforeRestart.TempAlliance!;
    await messages.RecordAsync(new(session, restartParty, known, 4000, false, "before reload party"));
    await messages.RecordAsync(new(session, restartAlliance, other, 4001, false, "before reload alliance"));
    await coordinator.SuspendAll();

    var restarted = new TempSessionCoordinator(
        messages,
        cache,
        notes,
        profiles,
        c => $"{c.StartedAt}-{c.EndedAt}",
        ex => throw new InvalidOperationException("Temp operation", ex)
    );
    restarted.Update(snapshot, 30);
    await restarted.ReadyAsync();
    var resumed = restarted.Update(snapshot, 30);
    Check(
        resumed.TempParty?.Key == restartParty.Key
            && resumed.TempAlliance?.Key == restartAlliance.Key
            && !(await cache.ReadHiddenConversationsAsync(1)).ContainsKey(restartParty.Key)
            && !(await cache.ReadHiddenConversationsAsync(1)).ContainsKey(restartAlliance.Key)
    );
    await restarted.SuspendAll();

    // Plugin restart after leaving party/alliance archives the suspended sessions.
    var afterLeave = new TempSessionCoordinator(
        messages,
        cache,
        notes,
        profiles,
        c => $"{c.StartedAt}-{c.EndedAt}",
        ex => throw new InvalidOperationException("Temp operation", ex)
    );
    var soloSnapshot = SocialSnapshot.Empty(session) with { Statics = new Dictionary<string, StaticGroup>() };
    afterLeave.Update(soloSnapshot, 30);
    await afterLeave.ReadyAsync();
    var soloActive = afterLeave.Update(soloSnapshot, 30);
    await afterLeave.EndAll();
    Check(
        soloActive.TempParty == null
            && soloActive.TempAlliance == null
            && (await cache.ReadHiddenConversationsAsync(1)).ContainsKey(restartParty.Key)
            && (await cache.ReadHiddenConversationsAsync(1)).ContainsKey(restartAlliance.Key)
    );

    // No-op EndTempAsync and RenameTempAsync must not bump MessageStore.Revision.
    var endedBeforeNoop = (await messages.ReadConversationsAsync(1))
        .First(r => r.Conversation.Key == restartParty.Key)
        .Conversation;
    var revBeforeNoop = messages.Revision;
    var repeatEnd = await messages.EndTempAsync(1, endedBeforeNoop, endedBeforeNoop.DisplayName);
    Check(repeatEnd.Exists && repeatEnd.HasMessages && messages.Revision == revBeforeNoop);
    await messages.RenameTempAsync(1, endedBeforeNoop);
    Check(messages.Revision == revBeforeNoop);

    // Mid-session roster change persists to cache.sqlite3 even without SuspendAll() (crash recovery).
    var crashCoord = new TempSessionCoordinator(
        messages,
        cache,
        notes,
        profiles,
        c => $"{c.StartedAt}-{c.EndedAt}",
        ex => throw new InvalidOperationException("Temp operation", ex)
    );
    var initialPartySnap = soloSnapshot with { Party = new(roster, [me, known]) };
    crashCoord.Update(initialPartySnap, 30);
    await crashCoord.ReadyAsync();
    var crashStarted = crashCoord.Update(initialPartySnap, 30);
    var crashPartyKey = crashStarted.TempParty!.Key;
    var replacement = new PlayerIdentity(9, "Replacement Player", 2, "Two");
    var replacedRoster = ConversationKey.BuildStaticRosterKey([1, 9]);
    var replacedSnap = crashStarted with { Party = new(replacedRoster, [me, replacement]) };
    crashCoord.Update(replacedSnap, 30);

    var persisted = false;
    var deadline = Environment.TickCount64 + 2000;
    while (Environment.TickCount64 < deadline)
    {
        var raw = await cache.ReadActiveTempSessionsAsync(1);
        if (raw is not null)
        {
            using var doc = JsonDocument.Parse(raw);
            if (
                doc.RootElement.TryGetProperty("Party", out var partyNode)
                && partyNode.ValueKind == JsonValueKind.Object
                && partyNode.TryGetProperty("StableKey", out var stableKeyNode)
                && stableKeyNode.GetString() == crashPartyKey.StableKey
                && partyNode.TryGetProperty("MemberIds", out var memberIdsNode)
                && memberIdsNode.ValueKind == JsonValueKind.Array
                && memberIdsNode.EnumerateArray().Select(el => el.GetUInt64()).SequenceEqual([9UL])
            )
            {
                persisted = true;
                break;
            }
        }
        await Task.Delay(20);
    }
    Check(persisted);

    var recovered = new TempSessionCoordinator(
        messages,
        cache,
        notes,
        profiles,
        c => $"{c.StartedAt}-{c.EndedAt}",
        ex => throw new InvalidOperationException("Temp operation", ex)
    );
    recovered.Update(replacedSnap, 30);
    await recovered.ReadyAsync();
    var recoveredActive = recovered.Update(replacedSnap, 30);
    Check(recoveredActive.TempParty?.Key == crashPartyKey);
    await recovered.EndAll();

    // Deleting the last message of a named ended temp chat prunes the row and scan cleans up orphaned metadata.
    var pruneCoord = new TempSessionCoordinator(
        messages,
        cache,
        notes,
        profiles,
        c => $"{c.StartedAt}-{c.EndedAt}",
        ex => throw new InvalidOperationException("Temp operation", ex)
    );
    pruneCoord.Update(initialPartySnap, 30);
    await pruneCoord.ReadyAsync();
    var pruneStarted = pruneCoord.Update(initialPartySnap, 30);
    var pruneParty = pruneStarted.TempParty!;
    await messages.RecordAsync(new(session, pruneParty, known, 5000, false, "last message"));
    await pruneCoord.Rename(1, pruneParty, "KeepName");
    pruneCoord.Update(soloSnapshot, 30);
    await pruneCoord.EndAll();

    await notes.SaveNoteAsync(1, pruneParty.Key, "orphan note");
    await profiles.SaveNameColorAsync(1, pruneParty.Key, 2);
    await cache.PinItemAsync(1, new(PinScope.Chat, pruneParty.Key));

    var page = await messages.ReadPageAsync(1, pruneParty.Key);
    var lastMsgId = page.Messages.Single().Id;
    var deleteResult = await messages.DeleteMessagesAsync(1, pruneParty.Key, [lastMsgId]);
    Check(deleteResult.Deleted && deleteResult.ConversationPruned);

    var scanCoord = new TempSessionCoordinator(
        messages,
        cache,
        notes,
        profiles,
        c => $"{c.StartedAt}-{c.EndedAt}",
        ex => throw new InvalidOperationException("Temp operation", ex)
    );
    scanCoord.Update(soloSnapshot, 30);
    await scanCoord.ReadyAsync();
    scanCoord.Update(soloSnapshot, 30);
    await scanCoord.EndAll();
    Check(
        !(await cache.ReadHiddenConversationsAsync(1)).ContainsKey(pruneParty.Key)
            && !(await cache.ReadPinnedItemsAsync(1)).Contains(new PinKey(PinScope.Chat, pruneParty.Key))
            && !(await notes.ReadNotesAsync(1)).ContainsKey(pruneParty.Key)
            && !(await profiles.ReadAllAsync(1)).NameColors.ContainsKey(pruneParty.Key)
    );

    // Active hidden empty temp chat retains its metadata during scan until it ends.
    var activeEmptyCoord = new TempSessionCoordinator(
        messages,
        cache,
        notes,
        profiles,
        c => $"{c.StartedAt}-{c.EndedAt}",
        ex => throw new InvalidOperationException("Temp operation", ex)
    );
    activeEmptyCoord.Update(initialPartySnap, 0);
    await activeEmptyCoord.ReadyAsync();
    var activeEmpty = activeEmptyCoord.Update(initialPartySnap, 0);
    var activeEmptyKey = activeEmpty.TempParty!.Key;
    await notes.SaveNoteAsync(1, activeEmptyKey, "active note");
    await profiles.SaveNameColorAsync(1, activeEmptyKey, 3);
    await cache.PinItemAsync(1, new(PinScope.Chat, activeEmptyKey));
    await activeEmptyCoord.SetHidden(1, activeEmptyKey, true);
    Check(
        (await cache.ReadHiddenConversationsAsync(1)).ContainsKey(activeEmptyKey)
            && (await cache.ReadPinnedItemsAsync(1)).Contains(new PinKey(PinScope.Chat, activeEmptyKey))
    );
    await activeEmptyCoord.EndAll();
    Check(
        !(await cache.ReadHiddenConversationsAsync(1)).ContainsKey(activeEmptyKey)
            && !(await cache.ReadPinnedItemsAsync(1)).Contains(new PinKey(PinScope.Chat, activeEmptyKey))
            && !(await notes.ReadNotesAsync(1)).ContainsKey(activeEmptyKey)
            && !(await profiles.ReadAllAsync(1)).NameColors.ContainsKey(activeEmptyKey)
    );

    // Deleting the sole message of an active custom-named temp chat preserves its metadata row.
    var activeNamedCoord = new TempSessionCoordinator(
        messages,
        cache,
        notes,
        profiles,
        c => $"{c.StartedAt}-{c.EndedAt}",
        ex => throw new InvalidOperationException("Temp operation", ex)
    );
    activeNamedCoord.Update(initialPartySnap, 30);
    await activeNamedCoord.ReadyAsync();
    var activeNamed = activeNamedCoord.Update(initialPartySnap, 30);
    var activeNamedParty = activeNamed.TempParty!;
    await activeNamedCoord.Rename(1, activeNamedParty, "ActiveCustom");
    await messages.RecordAsync(new(session, activeNamedParty, known, 6000, false, "only msg"));
    var activeNamedPage = await messages.ReadPageAsync(1, activeNamedParty.Key);
    var activeDeleteRes = await messages.DeleteMessagesAsync(
        1,
        activeNamedParty.Key,
        [activeNamedPage.Messages.Single().Id]
    );
    Check(activeDeleteRes.Deleted && !activeDeleteRes.ConversationPruned);
    await messages.RecordAsync(new(session, activeNamedParty, known, 6001, false, "after delete"));
    var stillPresent = (await messages.ReadConversationsAsync(1)).FirstOrDefault(r =>
        r.Conversation.Key == activeNamedParty.Key
    );
    Check(
        stillPresent is not null
            && stillPresent.Conversation.IsCustomNamed
            && stillPresent.Conversation.DisplayName == "ActiveCustom"
    );

    // TempReady must stay false while a saved pendingPartyResume is unresolved due to PartyUnresolved/Statics == null.
    await activeNamedCoord.SuspendAll();
    var pendingResumeCoord = new TempSessionCoordinator(
        messages,
        cache,
        notes,
        profiles,
        c => $"{c.StartedAt}-{c.EndedAt}",
        ex => throw new InvalidOperationException("Temp operation", ex)
    );
    var unresolvedSnap = SocialSnapshot.Empty(session) with { PartyUnresolved = true, Statics = null };
    var loadingSnap = pendingResumeCoord.Update(unresolvedSnap, 30);
    Check(!loadingSnap.TempReady);
    await pendingResumeCoord.ReadyAsync();
    var stillAwaitingSnap = pendingResumeCoord.Update(unresolvedSnap, 30);
    Check(!stillAwaitingSnap.TempReady);
    var resolvedSnap = pendingResumeCoord.Update(initialPartySnap, 30);
    Check(resolvedSnap.TempReady && resolvedSnap.TempParty?.Key == activeNamedParty.Key);
    await pendingResumeCoord.EndAll();

    // Switching owner with retentionDays == 0 must use the new retentionDays when EndAll archives old unnamed sessions.
    var retentionCoord = new TempSessionCoordinator(
        messages,
        cache,
        notes,
        profiles,
        c => $"{c.StartedAt}-{c.EndedAt}",
        ex => throw new InvalidOperationException("Temp operation", ex)
    );
    retentionCoord.Update(initialPartySnap, 30);
    await retentionCoord.ReadyAsync();
    var retentionActive = retentionCoord.Update(initialPartySnap, 30);
    var retentionKey = retentionActive.TempParty!.Key;
    await messages.RecordAsync(new(session, retentionActive.TempParty!, known, 7000, false, "drop on switch"));
    retentionCoord.Update(SocialSnapshot.Empty(null), 0);
    await retentionCoord.EndAll();
    Check(!(await cache.ReadHiddenConversationsAsync(1)).ContainsKey(retentionKey));

    // Discord sync binding cleanup hooks for temp sessions: zero-message end, retention=0 end, and DeleteMetadata.
    await using var discordSync = new DiscordSyncStore(root.FullName);
    var syncCoord = new TempSessionCoordinator(
        messages,
        cache,
        notes,
        profiles,
        c => $"{c.StartedAt}-{c.EndedAt}",
        ex => throw new InvalidOperationException("Temp operation", ex),
        discordSync
    );
    syncCoord.Update(initialPartySnap, 30);
    await syncCoord.ReadyAsync();
    var zeroTemp = syncCoord.Update(initialPartySnap, 30).TempParty!;
    await discordSync.UpsertAsync(1, zeroTemp.Key, "https://discord.com/api/webhooks/1/tok", true, true, false, "");
    Check((await discordSync.ReadAllAsync(1)).ContainsKey(zeroTemp.Key));
    await syncCoord.EndAll();
    Check(!(await discordSync.ReadAllAsync(1)).ContainsKey(zeroTemp.Key));

    var immediateTemp = syncCoord.Update(initialPartySnap, 0).TempParty!;
    await messages.RecordAsync(new(session, immediateTemp, known, 8000, false, "drop binding"));
    await discordSync.UpsertAsync(
        1,
        immediateTemp.Key,
        "https://discord.com/api/webhooks/2/tok",
        true,
        true,
        false,
        ""
    );
    await syncCoord.EndAll();
    Check(!(await discordSync.ReadAllAsync(1)).ContainsKey(immediateTemp.Key));

    var namedTemp = syncCoord.Update(initialPartySnap, 0).TempParty!;
    await syncCoord.Rename(1, namedTemp, "KeepBinding");
    await messages.RecordAsync(new(session, namedTemp, known, 8001, false, "keep binding"));
    await discordSync.UpsertAsync(1, namedTemp.Key, "https://discord.com/api/webhooks/3/tok", true, true, false, "");
    await syncCoord.EndAll();
    Check((await discordSync.ReadAllAsync(1)).ContainsKey(namedTemp.Key));
    await syncCoord.DeleteMetadata(1, namedTemp.Key);
    Check(!(await discordSync.ReadAllAsync(1)).ContainsKey(namedTemp.Key));
}
finally
{
    root.Delete(true);
}

static void Check(bool ok)
{
    if (!ok)
        throw new InvalidOperationException("Temporary session check failed");
}
