using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private void SyncSession(PlayerSession? active)
    {
        if (ReferenceEquals(sessionState.Session, active))
            return;

        discordSync?.SyncSession(active);
        aiReply.SyncSession(active);
        chatTranslation.SyncSession(active);
        integrations.SyncSession(active);
        ResetCompletionState();
        (directory as SocialDirectory)?.TempSessions.SetViewed(null);
        sessionState = new WindowSessionState(active, chatTranslation.TranslationRevision);
    }

    private void SyncLiveState(SocialSnapshot snapshot)
    {
        var state = sessionState;
        if (state.Selected is { } currentSelected)
            state.Selected = snapshot.RefreshDescriptor(currentSelected);

        var social = directory as SocialDirectory;
        if (state.LastParty != snapshot.TempParty || state.LastAlliance != snapshot.TempAlliance)
        {
            if (
                state.Selected is { } selected
                && (selected.Key == state.LastParty?.Key || selected.Key == state.LastAlliance?.Key)
                && selected.Key != snapshot.TempParty?.Key
                && selected.Key != snapshot.TempAlliance?.Key
            )
            {
                if (social?.TempSessions.DeferredChat is { } ended && ended.Key == selected.Key)
                    state.Selected = ended;
                else if (selected.EndedAt == 0)
                    state.Selected = selected with { EndedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() };
            }
            state.LastParty = snapshot.TempParty;
            state.LastAlliance = snapshot.TempAlliance;
            Reorder(snapshot);
        }

        social?.TempSessions.SetViewed(activeTab == NavTab.Chats ? state.Selected?.Key : null);

        if (!ReferenceEquals(state.LastStatics, snapshot.Statics))
        {
            state.LastStatics = snapshot.Statics;
            Reorder(snapshot);
        }

        if (state.InspectedFriend is { } friend && snapshot.Friends is not null)
        {
            if (snapshot.Friends.TryGetValue(friend.ContentId, out var current))
            {
                state.InspectedFriend = current;
            }
            else
            {
                var friendKey = ConversationKey.Tell(friend.ContentId);
                if (state.EditingNoteFor == friendKey)
                    state.EditingNoteFor = null;
                if (state.NoteEdits.TryGetValue(friendKey, out var friendNoteEdit) && friendNoteEdit.Write is null)
                    state.NoteEdits.Remove(friendKey);
                if (
                    state.ColorPicker.Target.Kind == ColorPickerKind.FriendName
                    && state.ColorPicker.Target.FriendContentId == friend.ContentId
                )
                {
                    state.ColorPicker.Close();
                }

                state.InspectedFriend = null;
                if (activeTab == NavTab.Contacts)
                    state.NarrowShowingDetail = false;
            }
        }

        if (state.InspectedGroup is { } group)
        {
            var stillActive = group.Key.Kind switch
            {
                ConversationKind.FreeCompany => snapshot.FreeCompany?.Key == group.Key,
                ConversationKind.Linkshell => snapshot.FindActiveSlot(group.Key) is not null,
                ConversationKind.CrossWorldLinkshell => snapshot.FindActiveSlot(group.Key) is not null,
                ConversationKind.Static => snapshot.Statics is null
                    || snapshot.Statics.ContainsKey(group.Key.StableKey),
                _ => false,
            };

            if (stillActive)
            {
                state.InspectedGroup = snapshot.RefreshDescriptor(group);
            }
            else
            {
                if (state.EditingNoteFor == group.Key)
                    state.EditingNoteFor = null;
                if (state.NoteEdits.TryGetValue(group.Key, out var groupNoteEdit) && groupNoteEdit.Write is null)
                    state.NoteEdits.Remove(group.Key);
                if (
                    state.ColorPicker.Target.Kind is ColorPickerKind.GroupName or ColorPickerKind.GroupAvatar
                    && state.ColorPicker.Target.GroupKey == group.Key
                )
                {
                    state.ColorPicker.Close();
                }

                state.InspectedGroup = null;
                if (activeTab == NavTab.Groups)
                    state.NarrowShowingDetail = false;
            }
        }
    }

    private void UpdateHidden(SocialSnapshot snapshot)
    {
        var state = sessionState;
        if (state.Session is not { } active)
            return;

        var result = state.HiddenSync.Poll(
            cache.HiddenRevision,
            () => cache.ReadHiddenConversationsAsync(active.ContentId),
            onQueryError: exception => log.Error(exception, "Failed to read hidden conversations.")
        );
        if (result.HasValue)
        {
            state.Hidden.Clear();
            state.HiddenTimes = result.Value!;
            state.Hidden.UnionWith(state.HiddenTimes.Keys);
            Reorder(snapshot);
        }
        else if (result.QueryFailed)
        {
            Reorder(snapshot);
        }
    }

    private void UpdatePinned(SocialSnapshot snapshot)
    {
        var state = sessionState;
        if (state.Session is not { } active)
            return;

        var result = state.PinnedSync.Poll(
            cache.PinnedRevision,
            () => cache.ReadPinnedItemsAsync(active.ContentId),
            onQueryError: exception => log.Error(exception, "Failed to read pinned items.")
        );
        if (result.HasValue)
        {
            state.Pinned.Clear();
            state.Pinned.UnionWith(result.Value!);
            state.PinnedVersion++;
            Reorder(snapshot);
        }
    }

    private bool IsItemPinned(PinScope scope, ConversationKey key) =>
        sessionState.Pinned.Contains(new PinKey(scope, key));

    private void TogglePin(SocialSnapshot snapshot, PinScope scope, ConversationKey key)
    {
        var state = sessionState;
        if (state.Session is not { } active)
            return;

        var pinKey = new PinKey(scope, key);
        var willPin = !state.Pinned.Remove(pinKey);
        if (willPin)
            state.Pinned.Add(pinKey);
        state.PinnedVersion++;

        if (!cache.IsIncompatibleFor(active.ContentId))
        {
            var write = willPin
                ? cache.PinItemAsync(active.ContentId, pinKey)
                : cache.UnpinItemAsync(active.ContentId, pinKey);
            ObserveStoreTask(write, willPin ? "Failed to pin item." : "Failed to unpin item.");
            state.PinnedSync.TrackWrite(write);
        }

        if (scope == PinScope.Chat)
            Reorder(snapshot);
    }

    private void ClearConversationSelection() =>
        sessionState.ClearConversationSelection(clearNarrowDetail: activeTab is NavTab.Chats or NavTab.HiddenChats);

    private void UpdateSummaries(SocialSnapshot snapshot)
    {
        var state = sessionState;
        if (state.Session is not { } active)
            return;

        var wasLoaded = state.SummariesSync.Loaded;
        var result = state.SummariesSync.Poll(
            messages.Revision,
            () => messages.ReadConversationsAsync(active.ContentId),
            onQueryError: exception => log.Error(exception, "Failed to read conversations.")
        );
        if (!result.HasValue)
            return;

        var previous = state.Summaries;
        state.Summaries = result.Value!;
        if (state.Selected is { Key.IsTemporary: true } selected)
        {
            var updated = state.Summaries.FirstOrDefault(row => row.Conversation.Key == selected.Key);
            var deferred = (directory as SocialDirectory)?.TempSessions.DeferredChat;
            if (updated != null)
            {
                var next = updated.Conversation;
                if (deferred?.Key == selected.Key)
                    next = deferred;
                else if (selected.EndedAt > 0 && next.EndedAt == 0)
                    next = next with { EndedAt = selected.EndedAt };
                state.Selected = next;
            }
            else if (
                snapshot.TempParty?.Key != selected.Key
                && snapshot.TempAlliance?.Key != selected.Key
                && deferred?.Key != selected.Key
            )
            {
                ClearConversationSelection();
                ResetCompletionState();
            }
        }
        if (wasLoaded && state.Hidden.Count > 0)
        {
            var previousLatest = new Dictionary<ConversationKey, ChatMessage>(previous.Count);
            foreach (var row in previous)
            {
                if (row.Latest is { } prevLatest)
                    previousLatest[row.Conversation.Key] = prevLatest;
            }

            var unhidAny = false;
            foreach (var row in state.Summaries)
            {
                if (
                    row.Latest is { } latest
                    && !row.Conversation.Key.IsTemporary
                    && state.Hidden.Contains(row.Conversation.Key)
                    && (
                        !previousLatest.TryGetValue(row.Conversation.Key, out var oldLatest)
                        || latest.Id > oldLatest.Id
                        || !StringComparer.Ordinal.Equals(latest.Body, oldLatest.Body)
                    )
                )
                {
                    unhidAny |= state.Hidden.Remove(row.Conversation.Key);
                }
            }

            if (unhidAny)
                state.HiddenSync.MarkLocalMutation();
        }

        Reorder(snapshot);
    }

    private void HideChatFromList(SocialSnapshot snapshot, ConversationDescriptor conversationDesc)
    {
        var state = sessionState;
        if (state.Session is not { } active)
            return;

        state.Hidden.Add(conversationDesc.Key);
        if (!cache.IsIncompatibleFor(active.ContentId))
        {
            var write =
                conversationDesc.Key.IsTemporary && directory is SocialDirectory social
                    ? social.TempSessions.SetHidden(active.ContentId, conversationDesc.Key, true)
                    : cache.HideConversationAsync(active.ContentId, conversationDesc.Key);
            ObserveStoreTask(write, "Failed to hide conversation.");
            state.HiddenSync.TrackWrite(write);
        }

        aiReply.Clear(conversationDesc.Key);
        chatTranslation.ClearTranslationState(conversationDesc.Key);
        if (state.Selected?.Key == conversationDesc.Key)
            ClearConversationSelection();

        Reorder(snapshot);
    }

    private string? GetUnavailableStores(ulong owner, out bool canRetry)
    {
        canRetry = false;
        List<string>? failed = null;
        foreach (var store in stores)
        {
            if (!store.IsFailedFor(owner))
                continue;

            (failed ??= []).Add(store.FileName);
            canRetry |= store.CanRetryFor(owner);
        }

        return failed is null ? null : string.Join(", ", failed);
    }

    private bool IsRetryingMigration(CharacterSqliteStore store) => sessionState.MigrationRetries.ContainsKey(store);

    private void StartStoreMigrationRetry(CharacterSqliteStore store, ulong owner)
    {
        var retries = sessionState.MigrationRetries;
        if (!store.CanRetryFor(owner) || retries.ContainsKey(store))
            return;

        var task = store.RetryMigrationAsync(owner);
        ObserveStoreTask(task, $"Failed to retry {store.FileName} storage.");
        retries.Add(store, task);
    }

    private void StartMigrationRetry(ulong owner)
    {
        foreach (var store in stores)
            StartStoreMigrationRetry(store, owner);
    }

    private void UpdateMigrationRetry()
    {
        var state = sessionState;
        if (state.MigrationRetries.Count == 0 || state.Session is not { } active)
            return;

        var owner = active.ContentId;
        foreach (var store in stores)
        {
            if (!state.MigrationRetries.TryGetValue(store, out var task) || !task.IsCompleted)
                continue;

            state.MigrationRetries.Remove(store);
            if (!task.IsCompletedSuccessfully || store.IsFailedFor(owner))
                continue;

            if (store == messages)
            {
                capture.ClearFailedWrite(owner);
                state.SummariesSync.Invalidate();
                if (state.Selected is { } currentConv)
                {
                    state.Conversation = new ConversationHistory(messages, owner, currentConv.Key);
                    state.BubbleMeasurements.Clear();
                    state.ResetTimelineScrollState();
                }
            }
            else if (store == notesStore)
            {
                state.NotesSync.Invalidate();
            }
            else if (store == staticsStore)
            {
                directory.ReloadStatics();
            }
            else if (store == cache)
            {
                directory.ReloadCachedLists();
                state.HiddenSync.Invalidate();
                state.PinnedSync.Invalidate();
                integrations.ReloadPlayerTrackNotesCache();
            }
            else if (store == friendProfileStore)
            {
                state.FriendProfilesSync.Invalidate();
            }
            else if (store == groupProfileStore)
            {
                state.GroupProfilesSync.Invalidate();
            }
            else if (store == discordSyncStore)
            {
                discordSync?.ReloadBindings();
            }
        }
    }

    private static float DrawStorageErrorBar(
        ImDrawListPtr draw,
        Vector2 pos,
        float width,
        string text,
        bool showRetry,
        bool retryDisabled,
        float scale,
        out bool retryClicked,
        out bool dismissed
    )
    {
        var fontSize = ImGui.GetFontSize() * 0.90f;
        var pad = new Vector2(12f * scale, 6f * scale);
        var closeBtnSize = 18f * scale;
        var closeGap = 8f * scale;
        var retryLabel = Loc.Text("Retry");
        var retryFontSize = ImGui.GetFontSize() * 0.84f;
        var retryTextSize = showRetry ? ChatVisuals.CalcTextSize(retryLabel, retryFontSize) : Vector2.Zero;
        var retrySize = showRetry ? retryTextSize + new Vector2(14f, 5f) * scale : Vector2.Zero;
        var retryReserve = showRetry ? retrySize.X + closeGap : 0f;
        var maxTextWidth = MathF.Max(40f * scale, width - pad.X * 2f - closeBtnSize - closeGap - retryReserve);
        var textSize = ChatVisuals.CalcTextSize(text, fontSize, maxTextWidth);
        var controlsHeight = showRetry ? MathF.Max(closeBtnSize, retrySize.Y) : closeBtnSize;
        var height = MathF.Round(MathF.Max(controlsHeight + pad.Y, textSize.Y + pad.Y * 2f));

        draw.AddRectFilled(pos, pos + new Vector2(width, height), ChatVisuals.Color(ChatVisuals.SystemBg));
        draw.AddLine(
            new Vector2(pos.X, pos.Y + height - 1f),
            new Vector2(pos.X + width, pos.Y + height - 1f),
            ChatVisuals.Color(ChatVisuals.Divider),
            1f
        );
        ChatVisuals.AddText(
            draw,
            new Vector2(pos.X + pad.X, pos.Y + (height - textSize.Y) * 0.5f),
            fontSize,
            ChatVisuals.Color(ChatVisuals.AlertText),
            text,
            maxTextWidth
        );

        var btnPos = new Vector2(pos.X + width - pad.X - closeBtnSize, pos.Y + (height - closeBtnSize) * 0.5f);
        var cursorBackup = ImGui.GetCursorScreenPos();
        retryClicked = false;
        if (showRetry)
        {
            var retryPos = new Vector2(btnPos.X - closeGap - retrySize.X, pos.Y + (height - retrySize.Y) * 0.5f);
            ImGui.SetCursorScreenPos(retryPos);
            using (ImRaii.Disabled(retryDisabled))
                retryClicked = ImGui.InvisibleButton("##retry-storage-error", retrySize);

            var retryHovered = !retryDisabled && ImGui.IsItemHovered();
            var retryActive = !retryDisabled && ImGui.IsItemActive();
            if (retryHovered)
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);

            var retryBg =
                retryActive ? ChatVisuals.BadgeBorder
                : retryHovered ? ChatVisuals.ListHover
                : ChatVisuals.White;
            draw.AddRectFilled(retryPos, retryPos + retrySize, ChatVisuals.Color(retryBg), 5f * scale);
            draw.AddRect(
                retryPos,
                retryPos + retrySize,
                ChatVisuals.Color(ChatVisuals.InputBorder),
                5f * scale,
                ImDrawFlags.None,
                1f
            );
            ChatVisuals.AddText(
                draw,
                retryPos + (retrySize - retryTextSize) * 0.5f,
                retryFontSize,
                ChatVisuals.Color(retryDisabled ? ChatVisuals.Muted : ChatVisuals.Ink),
                retryLabel
            );
        }

        ImGui.SetCursorScreenPos(btnPos);
        dismissed = ImGui.InvisibleButton("##dismiss-storage-error", new Vector2(closeBtnSize));
        var hovered = ImGui.IsItemHovered();
        var active = ImGui.IsItemActive();
        if (hovered)
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        ImGui.SetCursorScreenPos(cursorBackup);

        if (hovered || active)
        {
            var hoverCol = ChatVisuals.WithAlpha(ChatVisuals.AlertText, active ? 0.20f : 0.12f);
            draw.AddRectFilled(btnPos, btnPos + new Vector2(closeBtnSize), ChatVisuals.Color(hoverCol), 5f * scale);
        }

        ChatVisuals.DrawCloseIcon(
            draw,
            btnPos + new Vector2(closeBtnSize * 0.5f),
            10f * scale,
            ChatVisuals.Color(ChatVisuals.WithAlpha(ChatVisuals.AlertText, hovered || active ? 1f : 0.72f)),
            MathF.Max(1.3f, 1.5f * scale)
        );
        return height;
    }

    private void ObserveStoreTask(Task task, string message) =>
        _ = task.ContinueWith(
            completed => log.Error(completed.Exception, message),
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted,
            TaskScheduler.Default
        );
}
