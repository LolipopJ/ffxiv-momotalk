using System.Numerics;
using Dalamud.Bindings.ImGui;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private readonly record struct DiscordSyncAuditEntry(
        DiscordSyncBinding Binding,
        string DisplayName,
        string TypeTag,
        DiscordSyncStatusSnapshot Status,
        bool IsEndedTemporary,
        string StatusLabel
    );

    private readonly record struct DiscordSyncAuditMetrics(
        DiscordSyncAuditEntry[] Entries,
        float BoxHeight,
        float ChildGapTop,
        float ChildPad,
        float ChildIndent,
        float RowGap,
        float ButtonHeight,
        float ButtonGap,
        bool StackButtons,
        string EmptyText,
        string PauseLabel,
        string ResumeLabel,
        string UnbindLabel,
        float PauseButtonWidth,
        float UnbindButtonWidth
    );

    private DiscordSyncAuditMetrics MeasureDiscordSyncAudit(
        float innerWidth,
        float descFont,
        float uiScale,
        float childIndent,
        float childPad,
        float childGapTop
    )
    {
        var entries = BuildDiscordSyncAuditEntries();
        var rowGap = 8f * uiScale;
        var buttonHeight = 24f * uiScale;
        var buttonGap = 6f * uiScale;
        var pauseLabel = Loc.Text("DiscordSyncAuditPause");
        var resumeLabel = Loc.Text("DiscordSyncAuditResume");
        var unbindLabel = Loc.Text("DiscordSyncAuditUnbind");
        var emptyText = CurrentSession is null
            ? Loc.Text("DiscordSyncAuditLoggedOut")
            : Loc.Text("DiscordSyncAuditEmpty");

        var childInnerW = MathF.Max(60f * uiScale, innerWidth - childIndent - childPad * 2f);
        var maxPauseW = MathF.Max(
            ChatVisuals.CalcTextSize(pauseLabel, descFont).X,
            ChatVisuals.CalcTextSize(resumeLabel, descFont).X
        );
        var pauseBtnW = MathF.Min(MathF.Max(46f * uiScale, maxPauseW + 16f * uiScale), childInnerW * 0.45f);
        var unbindBtnW = MathF.Min(
            MathF.Max(46f * uiScale, ChatVisuals.CalcTextSize(unbindLabel, descFont).X + 16f * uiScale),
            childInnerW * 0.45f
        );
        var buttonsTotalW = pauseBtnW + buttonGap + unbindBtnW;
        var stackButtons = childInnerW - buttonsTotalW - 10f * uiScale < 110f * uiScale;

        float contentH;
        if (entries.Length == 0)
        {
            contentH = ChatVisuals.CalcTextSize(emptyText, descFont, childInnerW).Y;
        }
        else
        {
            contentH = 0f;
            var textMaxW = stackButtons
                ? childInnerW
                : MathF.Max(60f * uiScale, childInnerW - buttonsTotalW - 10f * uiScale);
            for (var i = 0; i < entries.Length; i++)
            {
                if (i > 0)
                    contentH += rowGap;
                var entry = entries[i];
                var titleLine = $"{entry.DisplayName} · {entry.TypeTag}";
                var visibleTitle = ChatVisuals.TruncateSingleLine(titleLine, descFont, textMaxW);
                var titleH = ChatVisuals.CalcTextSize(visibleTitle, descFont).Y;
                var statusH = MathF.Max(14f * uiScale, descFont * 0.96f);
                var textBlockH = titleH + 2f * uiScale + statusH;
                contentH += stackButtons
                    ? textBlockH + 5f * uiScale + buttonHeight
                    : MathF.Max(textBlockH, buttonHeight);
            }
        }

        var boxH = childPad * 2f + contentH;
        return new DiscordSyncAuditMetrics(
            entries,
            boxH,
            childGapTop,
            childPad,
            childIndent,
            rowGap,
            buttonHeight,
            buttonGap,
            stackButtons,
            emptyText,
            pauseLabel,
            resumeLabel,
            unbindLabel,
            pauseBtnW,
            unbindBtnW
        );
    }

    private float DrawDiscordSyncAudit(
        ImDrawListPtr draw,
        float leftX,
        float innerWidth,
        float cursorY,
        DiscordSyncAuditMetrics m,
        float descFont,
        float uiScale,
        float alpha,
        bool interactive
    )
    {
        cursorY += m.ChildGapTop;
        var boxPos = new Vector2(leftX + m.ChildIndent, cursorY);
        var boxW = MathF.Max(80f * uiScale, innerWidth - m.ChildIndent);
        DrawSettingsChildBox(draw, boxPos, boxW, m.BoxHeight, uiScale, alpha);

        var innerLeft = boxPos.X + m.ChildPad;
        var innerW = MathF.Max(60f * uiScale, boxW - m.ChildPad * 2f);
        var rowY = boxPos.Y + m.ChildPad;

        if (m.Entries.Length == 0)
        {
            ChatVisuals.AddText(
                draw,
                new Vector2(innerLeft, rowY),
                descFont,
                ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Muted, alpha)),
                m.EmptyText,
                innerW
            );
            return cursorY + m.BoxHeight;
        }

        var buttonsTotalW = m.PauseButtonWidth + m.ButtonGap + m.UnbindButtonWidth;
        var textMaxW = m.StackButtons ? innerW : MathF.Max(60f * uiScale, innerW - buttonsTotalW - 10f * uiScale);
        var statusFont = descFont * 0.92f;
        var dotR = 3.6f * uiScale;

        for (var i = 0; i < m.Entries.Length; i++)
        {
            if (i > 0)
                rowY += m.RowGap;

            var entry = m.Entries[i];
            var titleLine = $"{entry.DisplayName} · {entry.TypeTag}";
            var visibleTitle = ChatVisuals.TruncateSingleLine(titleLine, descFont, textMaxW);
            var titleH = ChatVisuals.CalcTextSize(visibleTitle, descFont).Y;
            var statusH = MathF.Max(14f * uiScale, descFont * 0.96f);
            var textBlockH = titleH + 2f * uiScale + statusH;
            var rowH = m.StackButtons
                ? textBlockH + 5f * uiScale + m.ButtonHeight
                : MathF.Max(textBlockH, m.ButtonHeight);

            var textTopY = m.StackButtons ? rowY : rowY + (rowH - textBlockH) * 0.5f;
            ChatVisuals.AddBoldText(
                draw,
                new Vector2(innerLeft, textTopY),
                descFont,
                ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, alpha)),
                visibleTitle,
                uiScale
            );
            if (
                interactive
                && visibleTitle != titleLine
                && ImGui.IsWindowHovered()
                && ImGui.IsMouseHoveringRect(
                    new Vector2(innerLeft, textTopY),
                    new Vector2(innerLeft + textMaxW, textTopY + titleH)
                )
            )
            {
                ChatVisuals.SetTooltip(titleLine);
            }

            var statusY = textTopY + titleH + 2f * uiScale;
            var statusCol = entry.Status.VisualState switch
            {
                DiscordSyncVisualState.Active => ChatVisuals.DiscordSyncActiveBg,
                DiscordSyncVisualState.Error => ChatVisuals.DiscordSyncErrorBg,
                _ => ChatVisuals.DiscordSyncPausedFg,
            };
            var dotCenter = new Vector2(innerLeft + dotR, statusY + statusH * 0.5f);
            draw.AddCircleFilled(dotCenter, dotR, ChatVisuals.Color(ChatVisuals.ScaleAlpha(statusCol, alpha)), 12);

            var statusTextX = innerLeft + dotR * 2f + 6f * uiScale;
            var statusTextMaxW = MathF.Max(20f * uiScale, textMaxW - (statusTextX - innerLeft));
            var visibleStatus = ChatVisuals.TruncateSingleLine(entry.StatusLabel, statusFont, statusTextMaxW);
            var statusSize = ChatVisuals.CalcTextSize(visibleStatus, statusFont);
            ChatVisuals.AddText(
                draw,
                new Vector2(statusTextX, statusY + (statusH - statusSize.Y) * 0.5f),
                statusFont,
                ChatVisuals.Color(ChatVisuals.ScaleAlpha(statusCol, alpha)),
                visibleStatus
            );
            if (
                interactive
                && entry.Status.VisualState == DiscordSyncVisualState.Error
                && !string.IsNullOrEmpty(entry.Status.ErrorSummary)
                && ImGui.IsWindowHovered()
                && ImGui.IsMouseHoveringRect(
                    new Vector2(innerLeft, statusY),
                    new Vector2(innerLeft + textMaxW, statusY + statusH)
                )
            )
            {
                ChatVisuals.SetTooltip(DiscordSyncStatusText.FormatError(entry.Status.ErrorSummary));
            }

            var btnY = m.StackButtons ? rowY + textBlockH + 5f * uiScale : rowY + (rowH - m.ButtonHeight) * 0.5f;
            var unbindX = innerLeft + innerW - m.UnbindButtonWidth;
            var pauseX = unbindX - m.ButtonGap - m.PauseButtonWidth;
            var canToggle = interactive && !(entry.IsEndedTemporary && !entry.Binding.Enabled);
            var toggleLabel = entry.Binding.Enabled ? m.PauseLabel : m.ResumeLabel;

            if (
                ChatVisuals.DrawCompactModalButton(
                    draw,
                    $"##discord-audit-toggle-{entry.Binding.Conversation.StorageId}",
                    toggleLabel,
                    new Vector2(pauseX, btnY),
                    new Vector2(m.PauseButtonWidth, m.ButtonHeight),
                    enabled: canToggle,
                    uiScale,
                    alpha
                )
            )
            {
                ObserveStoreTask(
                    discordSync.SetBindingEnabledAsync(entry.Binding.Conversation, !entry.Binding.Enabled),
                    "Failed to toggle Discord sync binding."
                );
            }

            var visibleUnbind = ChatVisuals.TruncateSingleLine(
                m.UnbindLabel,
                ImGui.GetFontSize() * 0.90f,
                MathF.Max(12f * uiScale, m.UnbindButtonWidth - 10f * uiScale)
            );
            if (
                ChatVisuals.DrawModalButton(
                    draw,
                    $"##discord-audit-unbind-{entry.Binding.Conversation.StorageId}",
                    visibleUnbind,
                    new Vector2(unbindX, btnY),
                    new Vector2(m.UnbindButtonWidth, m.ButtonHeight),
                    primary: false,
                    enabled: interactive,
                    uiScale,
                    alpha,
                    danger: true
                )
            )
            {
                ObserveStoreTask(
                    discordSync.DeleteBindingAsync(entry.Binding.Conversation),
                    "Failed to unbind Discord sync binding."
                );
            }

            rowY += rowH;
        }

        return cursorY + m.BoxHeight;
    }

    private DiscordSyncAuditEntry[] BuildDiscordSyncAuditEntries()
    {
        if (CurrentSession is null)
            return [];

        var all = discordSync.GetAllBindings();
        if (all.Count == 0)
            return [];

        var snapshot = directory.Current;
        var summaryByKey = new Dictionary<ConversationKey, ConversationDescriptor>(sessionState.Summaries.Count);
        foreach (var row in sessionState.Summaries)
            summaryByKey[row.Conversation.Key] = row.Conversation;

        var entries = new List<DiscordSyncAuditEntry>(all.Count);
        foreach (var binding in all)
        {
            var key = binding.Conversation;
            var descriptor = ResolveAuditDescriptor(snapshot, summaryByKey, key);
            var displayName = LocalizeChannelName(snapshot, descriptor).DisplayName;
            var typeTag = FormatChannelTag(snapshot, descriptor);
            var status = discordSync.GetStatus(key);
            var isEndedTemp = IsEndedTemporaryConversation(snapshot, descriptor);
            var statusLabel = status.VisualState switch
            {
                DiscordSyncVisualState.Active => Loc.Text("DiscordSyncStatusActive"),
                DiscordSyncVisualState.Error => Loc.Text("DiscordSyncStatusError"),
                _ => Loc.Text("DiscordSyncStatusPaused"),
            };
            entries.Add(new DiscordSyncAuditEntry(binding, displayName, typeTag, status, isEndedTemp, statusLabel));
        }

        entries.Sort(
            (a, b) =>
            {
                var kindCmp = ((int)a.Binding.Conversation.Kind).CompareTo((int)b.Binding.Conversation.Kind);
                return kindCmp != 0 ? kindCmp : StringComparer.OrdinalIgnoreCase.Compare(a.DisplayName, b.DisplayName);
            }
        );
        return entries.ToArray();
    }

    private static ConversationDescriptor ResolveAuditDescriptor(
        SocialSnapshot snapshot,
        Dictionary<ConversationKey, ConversationDescriptor> summaryByKey,
        ConversationKey key
    )
    {
        if (summaryByKey.TryGetValue(key, out var fromSummary))
            return snapshot.RefreshDescriptor(fromSummary);

        switch (key.Kind)
        {
            case ConversationKind.Tell when key.TryGetTellContentId(out var cid):
                if (snapshot.Friends is not null && snapshot.Friends.TryGetValue(cid, out var friend))
                    return ConversationDescriptor.FromFriend(friend);
                break;
            case ConversationKind.FreeCompany when snapshot.FreeCompany?.Key == key:
                return snapshot.FreeCompany.ToDescriptor();
            case ConversationKind.Linkshell:
                foreach (var ls in snapshot.Linkshells.Values)
                {
                    if (ls.Key == key)
                        return ls.ToDescriptor();
                }
                break;
            case ConversationKind.CrossWorldLinkshell:
                foreach (var cwls in snapshot.CrossWorldLinkshells.Values)
                {
                    if (cwls.Key == key)
                        return cwls.ToDescriptor();
                }
                break;
            case ConversationKind.Static
                when snapshot.Statics is not null && snapshot.Statics.TryGetValue(key.StableKey, out var group):
                return group.ToDescriptor();
            case ConversationKind.TempParty when snapshot.TempParty?.Key == key:
                return snapshot.TempParty;
            case ConversationKind.TempAlliance when snapshot.TempAlliance?.Key == key:
                return snapshot.TempAlliance;
        }

        var fallbackName = key.StableKey.Length > 8 ? key.StableKey[..8] : key.StableKey;
        return new ConversationDescriptor(key, fallbackName);
    }
}
