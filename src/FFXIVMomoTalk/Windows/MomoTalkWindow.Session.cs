using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private void SyncSession(PlayerSession? active)
    {
        if (ReferenceEquals(session, active))
            return;

        session = active;
        aiReply.SyncSession(active);
        ResetTimelineScrollState();
        lastReplyStateConv = null;
        lastReplyStatus = AiReplyStatus.Idle;
        lastReplyGenerationId = 0;
        lastTranslationRevision = aiReply.TranslationRevision;
        inspectedFriend = null;
        inspectedGroup = null;
        selected = null;
        conversation = null;
        bubbleMeasurements.Clear();
        summaryQuery = null;
        notesQuery = null;
        friendProfilesQuery = null;
        groupProfilesQuery = null;
        hiddenQuery = null;
        pinnedQuery = null;
        summaryRevision = -1;
        notesRevision = -1;
        friendProfilesRevision = -1;
        groupProfilesRevision = -1;
        hiddenRevision = -1;
        pinnedRevision = -1;
        hiddenLoaded = false;
        summariesLoaded = false;
        summaryFailed = false;
        notesLoaded = false;
        notesLoadFailed = false;
        migrationRetry = null;
        summaries = [];
        rows = [];
        hiddenRows = [];
        notes.Clear();
        noteEdits.Clear();
        friendTags.Clear();
        friendColors.Clear();
        groupNameColors.Clear();
        groupAvatarColors.Clear();
        groupAvatarIcons.Clear();
        groupAvatarIconColors.Clear();
        activeTagFilters.Clear();
        lastStatics = null;
        hidden.Clear();
        pinned.Clear();
        drafts.Clear();
        unassignedWarning = null;
        dismissedUnavailableStores = null;
        narrowShowingDetail = false;
        contactsSearch = string.Empty;
        chatsSearch = string.Empty;
        groupsSearch = string.Empty;
        hiddenChatsSearch = string.Empty;
        editingNoteFor = null;
        focusNoteInput = false;
        tagDraft = string.Empty;
        focusTagInput = false;
        tagPopupFriendId = null;
        tagSaveFriendId = null;
        tagSaveTask = null;
        tagSaveFailed = false;
        colorPickerTarget = default;
        groupAvatarTab = GroupAvatarTab.Background;
        colorPickerOpen = false;
        colorPickerLivePreview = false;
        colorPickerDirty = false;
        colorPickerRgb = default;
        colorPickerHex = string.Empty;
        colorPickerHexInvalid = false;
        friendColorSaveTask = null;
        groupColorSaveTask = null;
        colorSaveFailed = false;
        contextTagFriendId = null;
        contextTagValue = null;
        contextFriend = null;
        contextConversation = null;
        contextHiddenConversation = null;
        contextGroup = null;
        contextStatic = null;
        contextStaticMember = null;
        contextMessageId = null;
        contextMessageBody = null;
        contextMessageDetail = null;
        contextMessageIsSystem = false;
        inputFocused = false;
        inputFocusedConversation = null;
        wasShowingTyping = false;
        staticSave = null;
        staticDisbandTask = null;
        disbandStaticGroup = null;
        deleteChatTarget = null;
        deleteChatTask = null;
        staticFriendSelection.Clear();
        staticFriendSearch = string.Empty;
        staticHistoryQueryKey = null;
        staticHistoryQuery = null;
        staticHistoryInfo = null;
        staticNameUserEdited = false;
        CloseStaticModal();
    }

    private void SyncLiveState(SocialSnapshot snapshot)
    {
        if (selected is { } currentSelected)
            selected = snapshot.RefreshDescriptor(currentSelected);

        if (!ReferenceEquals(lastStatics, snapshot.Statics))
        {
            lastStatics = snapshot.Statics;
            Reorder(snapshot);
        }

        if (inspectedFriend is { } friend && snapshot.Friends is not null)
        {
            if (snapshot.Friends.TryGetValue(friend.ContentId, out var current))
            {
                inspectedFriend = current;
            }
            else
            {
                if (editingNoteFor == ConversationKey.Tell(friend.ContentId))
                    editingNoteFor = null;
                if (
                    colorPickerTarget.Kind == ColorPickerKind.FriendName
                    && colorPickerTarget.FriendContentId == friend.ContentId
                )
                {
                    colorPickerTarget = default;
                    colorPickerOpen = false;
                    colorPickerLivePreview = false;
                    colorPickerDirty = false;
                }
                inspectedFriend = null;
                if (activeTab == NavTab.Contacts)
                    narrowShowingDetail = false;
            }
        }

        if (inspectedGroup is { } group)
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
                inspectedGroup = snapshot.RefreshDescriptor(group);
            }
            else
            {
                if (editingNoteFor == group.Key)
                    editingNoteFor = null;
                if (
                    colorPickerTarget.Kind is ColorPickerKind.GroupName or ColorPickerKind.GroupAvatar
                    && colorPickerTarget.GroupKey == group.Key
                )
                {
                    colorPickerTarget = default;
                    colorPickerOpen = false;
                    colorPickerLivePreview = false;
                    colorPickerDirty = false;
                }
                inspectedGroup = null;
                if (activeTab == NavTab.Groups)
                    narrowShowingDetail = false;
            }
        }
    }

    private void UpdateHidden(SocialSnapshot snapshot)
    {
        if (hiddenQuery is { IsCompleted: true } completed)
        {
            hiddenQuery = null;
            hiddenLoaded = true;
            if (completed.IsCompletedSuccessfully)
            {
                hidden.Clear();
                hidden.UnionWith(completed.Result);
            }
            else if (completed.Exception is { } exception)
            {
                log.Error(exception, "Failed to read hidden conversations.");
            }

            Reorder(snapshot);
        }

        if (hiddenQuery is null && hiddenRevision != cache.HiddenRevision)
        {
            hiddenRevision = cache.HiddenRevision;
            hiddenQuery = cache.ReadHiddenConversationsAsync(session!.ContentId);
        }
    }

    private void UpdatePinned(SocialSnapshot snapshot)
    {
        if (pinnedQuery is { IsCompleted: true } completed)
        {
            pinnedQuery = null;
            if (completed.IsCompletedSuccessfully)
            {
                pinned.Clear();
                pinned.UnionWith(completed.Result);
            }
            else if (completed.Exception is { } exception)
            {
                log.Error(exception, "Failed to read pinned items.");
            }

            Reorder(snapshot);
        }

        if (pinnedQuery is null && pinnedRevision != cache.PinnedRevision)
        {
            pinnedRevision = cache.PinnedRevision;
            pinnedQuery = cache.ReadPinnedItemsAsync(session!.ContentId);
        }
    }

    private bool IsItemPinned(PinScope scope, ConversationKey key) => pinned.Contains(new PinKey(scope, key));

    private void TogglePin(SocialSnapshot snapshot, PinScope scope, ConversationKey key)
    {
        if (session is null)
            return;

        var pinKey = new PinKey(scope, key);
        var willPin = !pinned.Remove(pinKey);
        if (willPin)
            pinned.Add(pinKey);

        if (cache.IncompatibleOwner != session.ContentId)
        {
            ObserveStoreTask(
                willPin
                    ? cache.PinItemAsync(session.ContentId, pinKey)
                    : cache.UnpinItemAsync(session.ContentId, pinKey),
                willPin ? "Failed to pin item." : "Failed to unpin item."
            );
        }

        if (scope == PinScope.Chat)
            Reorder(snapshot);
    }

    private void UpdateSummaries(SocialSnapshot snapshot)
    {
        if (summaryQuery is { IsCompleted: true } completed)
        {
            summaryQuery = null;
            if (completed.IsCompletedSuccessfully)
            {
                var previous = summaries;
                summaries = completed.Result;
                if (summariesLoaded && hidden.Count > 0)
                {
                    var previousLatest = new Dictionary<ConversationKey, ChatMessage>(previous.Count);
                    foreach (var row in previous)
                    {
                        if (row.Latest is { } prevLatest)
                            previousLatest[row.Conversation.Key] = prevLatest;
                    }

                    foreach (var row in summaries)
                    {
                        if (
                            row.Latest is { } latest
                            && hidden.Contains(row.Conversation.Key)
                            && (
                                !previousLatest.TryGetValue(row.Conversation.Key, out var oldLatest)
                                || latest.Id > oldLatest.Id
                                || !StringComparer.Ordinal.Equals(latest.Body, oldLatest.Body)
                            )
                        )
                        {
                            hidden.Remove(row.Conversation.Key);
                        }
                    }
                }

                summariesLoaded = true;
                Reorder(snapshot);
            }
            else
            {
                if (completed.Exception is { } exception)
                    log.Error(exception, "Failed to read conversations.");
                summaryFailed = true;
            }
        }

        if (summaryQuery is null && !summaryFailed && summaryRevision != messages.Revision)
        {
            summaryRevision = messages.Revision;
            summaryQuery = messages.ReadConversationsAsync(session!.ContentId);
        }
    }

    private void HideChatFromList(SocialSnapshot snapshot, ConversationDescriptor conversationDesc)
    {
        if (session is null)
            return;

        hidden.Add(conversationDesc.Key);
        if (cache.IncompatibleOwner != session.ContentId)
        {
            ObserveStoreTask(
                cache.HideConversationAsync(session.ContentId, conversationDesc.Key),
                "Failed to hide conversation."
            );
        }
        aiReply.Clear(conversationDesc.Key);
        aiReply.ClearTranslationState(conversationDesc.Key);
        if (selected?.Key == conversationDesc.Key)
        {
            selected = null;
            conversation = null;
            bubbleMeasurements.Clear();
            contextMessageId = null;
            contextMessageBody = null;
            contextMessageDetail = null;
            contextMessageIsSystem = false;
            narrowShowingDetail = false;
            inputFocused = false;
            inputFocusedConversation = null;
            wasShowingTyping = false;
            ResetTimelineScrollState();
        }

        Reorder(snapshot);
    }

    private string? GetUnavailableStores(ulong owner, out bool hasMigrationFailure)
    {
        var msgFail = messages.IsFailedFor(owner);
        var notesFail = notesStore.IsFailedFor(owner);
        var staticsFail = staticsStore.IsFailedFor(owner);
        var cacheFail = cache.IsFailedFor(owner);
        var profilesFail = friendProfileStore.IsFailedFor(owner);
        var groupProfilesFail = groupProfileStore.IsFailedFor(owner);
        hasMigrationFailure =
            messages.HasMigrationFailure(owner)
            || notesStore.HasMigrationFailure(owner)
            || staticsStore.HasMigrationFailure(owner)
            || cache.HasMigrationFailure(owner)
            || friendProfileStore.HasMigrationFailure(owner)
            || groupProfileStore.HasMigrationFailure(owner);
        if (!msgFail && !notesFail && !staticsFail && !cacheFail && !profilesFail && !groupProfilesFail)
            return null;

        var failed = new List<string>(6);
        if (msgFail)
            failed.Add(messages.FileName);
        if (notesFail)
            failed.Add(notesStore.FileName);
        if (staticsFail)
            failed.Add(staticsStore.FileName);
        if (cacheFail)
            failed.Add(cache.FileName);
        if (profilesFail)
            failed.Add(friendProfileStore.FileName);
        if (groupProfilesFail)
            failed.Add(groupProfileStore.FileName);

        return string.Join(", ", failed);
    }

    private void StartMigrationRetry(ulong owner)
    {
        if (migrationRetry is not null)
            return;

        var tasks = new List<Task>(6);
        TryQueueMigrationRetry(messages);
        TryQueueMigrationRetry(notesStore);
        TryQueueMigrationRetry(staticsStore);
        TryQueueMigrationRetry(cache);
        TryQueueMigrationRetry(friendProfileStore);
        TryQueueMigrationRetry(groupProfileStore);

        if (tasks.Count > 0)
            migrationRetry = (owner, tasks);

        void TryQueueMigrationRetry(CharacterSqliteStore store)
        {
            if (!store.HasMigrationFailure(owner))
                return;

            var task = store.RetryMigrationAsync(owner);
            ObserveStoreTask(task, $"Failed to retry {store.FileName} migration.");
            tasks.Add(task);
        }
    }

    private void UpdateMigrationRetry()
    {
        if (migrationRetry is not { } pending || session is null || pending.Owner != session.ContentId)
            return;

        foreach (var task in pending.Tasks)
        {
            if (!task.IsCompleted)
                return;
        }

        var owner = pending.Owner;
        migrationRetry = null;
        if (!messages.IsFailedFor(owner))
        {
            capture.ClearFailedWrite(owner);
            summaryFailed = false;
            summaryRevision = -1;
            if (selected is { } currentConv)
            {
                conversation = new ConversationHistory(messages, owner, currentConv.Key);
                bubbleMeasurements.Clear();
                ResetTimelineScrollState();
            }
        }

        if (!notesStore.IsFailedFor(owner))
        {
            notesLoadFailed = false;
            notesRevision = -1;
        }

        if (!staticsStore.IsFailedFor(owner))
            directory.ReloadStatics();

        if (!cache.IsFailedFor(owner))
        {
            hiddenRevision = -1;
            pinnedRevision = -1;
        }

        if (!friendProfileStore.IsFailedFor(owner))
            friendProfilesRevision = -1;

        if (!groupProfileStore.IsFailedFor(owner))
            groupProfilesRevision = -1;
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
