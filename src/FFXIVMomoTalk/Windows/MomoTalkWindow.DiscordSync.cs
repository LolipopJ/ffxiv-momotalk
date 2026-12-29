using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private DiscordSyncStatusSnapshot GetDiscordSyncStatus(ConversationKey key) =>
        discordSync is { IsMasterEnabled: true } ? discordSync.GetStatus(key) : DiscordSyncStatusSnapshot.Unbound;

    private static bool IsEndedTemporaryConversation(SocialSnapshot snapshot, ConversationDescriptor conversation)
    {
        if (!conversation.Key.IsTemporary)
            return false;

        if (conversation.Key.Kind == ConversationKind.TempParty)
            return snapshot.TempParty?.Key != conversation.Key;

        return snapshot.TempAlliance?.Key != conversation.Key;
    }

    private bool CanShowDiscordSyncMenu(SocialSnapshot snapshot, ConversationDescriptor conversation)
    {
        if (!discordSync.IsMasterEnabled || CurrentSession is null)
            return false;

        if (!IsEndedTemporaryConversation(snapshot, conversation))
            return true;

        return discordSync.GetBinding(conversation.Key) is not null;
    }

    private static void ShowDiscordSyncBadgeTooltip(DiscordSyncStatusSnapshot status)
    {
        if (DiscordSyncStatusText.FormatBadgeTooltip(status) is { } text)
            ChatVisuals.SetTooltip(text);
    }

    private static void ShowDiscordSyncSubheaderTooltip(DiscordSyncStatusSnapshot status)
    {
        if (DiscordSyncStatusText.FormatSubheaderTooltip(status) is { } text)
            ChatVisuals.SetTooltip(text);
    }

    private void OpenDiscordSyncModal(SocialSnapshot snapshot, ConversationDescriptor conversation)
    {
        if (CurrentSession is null || HasPendingStaticModalTask || !discordSync.IsMasterEnabled)
            return;

        CommitActiveNote();
        CloseColorPicker();
        CloseSettings(immediate: true);
        ResetCompletionState();
        sessionState.ClearComposerFocus();

        var refreshed = snapshot.RefreshDescriptor(conversation);
        var displayName = LocalizeChannelName(snapshot, refreshed).DisplayName;
        var channelTag = FormatChannelTag(snapshot, refreshed);
        var existing = discordSync.GetBinding(refreshed.Key);
        var isEndedTemp = IsEndedTemporaryConversation(snapshot, refreshed);
        sessionState.ActiveModal = new DiscordSyncModal(refreshed, displayName, channelTag, existing, isEndedTemp);
    }

    private void UpdateDiscordSyncModal(DiscordSyncModal modal)
    {
        if (modal.TestTask is { IsCompleted: true } testDone)
        {
            modal.TestTask = null;
            modal.TestCts?.Dispose();
            modal.TestCts = null;
            if (testDone.IsCompletedSuccessfully)
            {
                modal.TestResult = testDone.Result;
            }
            else if (!testDone.IsCanceled)
            {
                _ = testDone.Exception;
                modal.TestResult = new DiscordWebhookTestResult(false, null, "ERR:NETWORK");
            }
        }

        if (modal.SaveTask is { IsCompleted: true } saveDone)
        {
            modal.SaveTask = null;
            if (saveDone.IsCompletedSuccessfully)
            {
                CloseStaticModal();
                return;
            }

            _ = saveDone.Exception;
            modal.ActionFailed = true;
            modal.ValidationError = Loc.Text("DiscordSyncSaveFailed");
        }

        if (modal.DeleteTask is { IsCompleted: true } deleteDone)
        {
            modal.DeleteTask = null;
            if (deleteDone.IsCompletedSuccessfully)
            {
                CloseStaticModal();
                return;
            }

            _ = deleteDone.Exception;
            modal.ActionFailed = true;
            modal.ValidationError = Loc.Text("DiscordSyncDeleteFailed");
        }
    }

    private void DrawDiscordSyncModal(DiscordSyncModal modal, Vector2 winPos, Vector2 winSize, float scale)
    {
        var justOpened = modal.OpenedThisFrame;
        modal.OpenedThisFrame = false;
        var isBusy = modal.IsBusy;
        var readOnly = modal.IsEndedTemporary;

        if (!isBusy && !justOpened && ImGui.IsKeyPressed(ImGuiKey.Escape))
        {
            CloseStaticModal();
            return;
        }

        var eased = EvaluateStaticModalAnim(modal, scale, out var cardScale, out var cardOffsetY, out var uiScale);

        ImGui.SetCursorScreenPos(winPos);
        using var pad = ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        using var spacing = ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, Vector2.Zero);
        using var overlay = ImRaii.Child(
            "##discord-sync-modal-overlay",
            winSize,
            false,
            ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse
        );
        if (!overlay)
            return;

        var draw = ImGui.GetWindowDrawList();
        var headerHeight = 52f * uiScale;
        var footerHeight = 54f * uiScale;
        var outerPad = 12f * uiScale;
        var innerPadX = 14f * uiScale;
        var innerPadY = 12f * uiScale;
        var fieldGap = 10f * uiScale;
        var toggleRowH = 30f * uiScale;
        var inputHeight = 32f * uiScale;
        var labelFontSize = ImGui.GetFontSize() * 0.92f * cardScale;
        var labelH = labelFontSize + 5f * uiScale;
        var noteFontSize = ImGui.GetFontSize() * 0.82f * cardScale;

        var cardWidth = MathF.Min(432f * scale, MathF.Max(280f * scale, winSize.X - 32f * scale)) * cardScale;
        var maxCardHeight = MathF.Max(220f * scale, winSize.Y - 28f * scale) * cardScale;
        var sectionWidth = MathF.Max(100f * uiScale, cardWidth - outerPad * 2f);
        var innerW = MathF.Max(80f * uiScale, sectionWidth - innerPadX * 2f);

        var targetTitle = string.IsNullOrEmpty(modal.ChannelTag)
            ? modal.DisplayName
            : $"{modal.DisplayName}  ·  {modal.ChannelTag}";
        var endedBannerText = readOnly ? Loc.Text("DiscordSyncEndedTempNotice") : null;
        var autoPausedBannerText = !string.IsNullOrEmpty(modal.AutoPausedReason)
            ? Loc.Format("DiscordSyncAutoPausedBanner", DiscordSyncStatusText.FormatError(modal.AutoPausedReason))
            : null;
        var privacyText = Loc.Text("DiscordSyncPrivacyHint");
        var testBannerText = modal.TestResult is { } tr
            ? (
                tr.Success
                    ? Loc.Format("DiscordSyncTestSuccess", tr.ElapsedMs ?? 0)
                    : Loc.Format("DiscordSyncTestFailed", DiscordSyncStatusText.FormatError(tr.ErrorSummary))
            )
            : null;
        var errorBannerText = modal.ValidationError;

        float MeasureInner(float w)
        {
            var h = innerPadY;
            h += ChatVisuals.CalcTextSize(targetTitle, labelFontSize * 1.04f, w).Y + 8f * uiScale;
            if (endedBannerText is not null)
                h += ChatVisuals.MeasureSystemBanner(endedBannerText, w, uiScale).Height + 6f * uiScale;
            if (autoPausedBannerText is not null)
                h += ChatVisuals.MeasureSystemBanner(autoPausedBannerText, w, uiScale).Height + 6f * uiScale;

            h += toggleRowH + fieldGap;
            h += labelH + inputHeight + 8f * uiScale;
            h += inputHeight + 6f * uiScale;
            if (testBannerText is not null)
                h += ChatVisuals.MeasureSystemBanner(testBannerText, w, uiScale).Height + 6f * uiScale;
            h += toggleRowH + 4f * uiScale + toggleRowH + fieldGap;
            h += labelH + inputHeight + fieldGap;
            h += ChatVisuals.MeasureOptionNoteHeight(privacyText, w, noteFontSize, uiScale);
            if (errorBannerText is not null)
                h += 8f * uiScale + ChatVisuals.MeasureSystemBanner(errorBannerText, w, uiScale).Height;
            if (modal.HasExistingBinding)
                h += fieldGap + inputHeight;
            return h + innerPadY;
        }

        // Reserve scrollbar width first if needed so height matches the drawn width accurately.
        var initialInnerHeight = MeasureInner(innerW);
        var needsScrollEstimate =
            outerPad * 2f + initialInnerHeight > maxCardHeight - headerHeight - footerHeight + 0.5f;
        var measureAvailW = needsScrollEstimate
            ? MathF.Max(120f * uiScale, cardWidth - ImGui.GetStyle().ScrollbarSize)
            : cardWidth;
        var measureInnerW = MathF.Max(60f * uiScale, measureAvailW - (outerPad + innerPadX) * 2f);
        var innerHeight = MeasureInner(measureInnerW);
        var naturalBodyH = outerPad * 2f + innerHeight;
        var cardHeight = MathF.Min(headerHeight + naturalBodyH + footerHeight, maxCardHeight);
        var cardSize = new Vector2(cardWidth, cardHeight);
        var cardPos = winPos + (winSize - cardSize) * 0.5f + new Vector2(0f, cardOffsetY);

        if (
            !BeginStaticModalCard(
                draw,
                winPos,
                winSize,
                cardPos,
                cardSize,
                headerHeight,
                Loc.Text("DiscordSyncModalTitle"),
                isBusy,
                scale,
                uiScale,
                cardScale,
                eased
            )
        )
            return;

        var bodyPos = new Vector2(cardPos.X, cardPos.Y + headerHeight);
        var bodySize = new Vector2(cardWidth, MathF.Max(60f * uiScale, cardHeight - headerHeight - footerHeight));
        var interactive = !isBusy && !readOnly;

        ImGui.SetCursorScreenPos(bodyPos);
        using (ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, Vector2.Zero))
        using (ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, Vector2.Zero))
        using (ImRaii.PushStyle(ImGuiStyleVar.Alpha, eased))
        using (var body = ImRaii.Child("##discord-sync-modal-body", bodySize, false, ImGuiWindowFlags.NoBackground))
        {
            if (body)
            {
                var bodyDraw = ImGui.GetWindowDrawList();
                var bodyOrigin = ImGui.GetCursorScreenPos();
                var needsScroll = naturalBodyH > bodySize.Y + 0.5f;
                var scrollReserve = needsScroll ? ImGui.GetStyle().ScrollbarSize : 0f;
                var availW = MathF.Max(120f * uiScale, cardWidth - scrollReserve);
                var boxW = MathF.Max(80f * uiScale, availW - outerPad * 2f);
                var effectiveW = MathF.Max(60f * uiScale, boxW - innerPadX * 2f);
                var boxH = MeasureInner(effectiveW);
                var boxPos = new Vector2(bodyOrigin.X + outerPad, bodyOrigin.Y + outerPad);

                bodyDraw.AddRectFilled(
                    boxPos,
                    boxPos + new Vector2(boxW, boxH),
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.White, eased)),
                    8f * uiScale
                );
                bodyDraw.AddRect(
                    boxPos,
                    boxPos + new Vector2(boxW, boxH),
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.InputBorder, eased)),
                    8f * uiScale,
                    ImDrawFlags.None,
                    MathF.Max(1f, uiScale)
                );

                var leftX = boxPos.X + innerPadX;
                var cursorY = boxPos.Y + innerPadY;

                var titleSize = ChatVisuals.CalcTextSize(targetTitle, labelFontSize * 1.04f, effectiveW);
                ChatVisuals.AddBoldText(
                    bodyDraw,
                    new Vector2(leftX, cursorY),
                    labelFontSize * 1.04f,
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, eased)),
                    ChatVisuals.TruncateSingleLine(targetTitle, labelFontSize * 1.04f, effectiveW),
                    uiScale
                );
                cursorY += titleSize.Y + 8f * uiScale;

                if (endedBannerText is not null)
                {
                    var layout = ChatVisuals.MeasureSystemBanner(endedBannerText, effectiveW, uiScale);
                    ChatVisuals.DrawSystemBanner(
                        bodyDraw,
                        new Vector2(leftX, cursorY),
                        effectiveW,
                        endedBannerText,
                        isAlert: false,
                        uiScale,
                        layout,
                        eased
                    );
                    cursorY += layout.Height + 6f * uiScale;
                }

                if (autoPausedBannerText is not null)
                {
                    var layout = ChatVisuals.MeasureSystemBanner(autoPausedBannerText, effectiveW, uiScale);
                    ChatVisuals.DrawSystemBanner(
                        bodyDraw,
                        new Vector2(leftX, cursorY),
                        effectiveW,
                        autoPausedBannerText,
                        isAlert: true,
                        uiScale,
                        layout,
                        eased
                    );
                    cursorY += layout.Height + 6f * uiScale;
                }

                if (
                    DrawSettingToggleRow(
                        bodyDraw,
                        "##discord-sync-enabled",
                        Loc.Text("DiscordSyncEnable"),
                        new Vector2(leftX, cursorY),
                        effectiveW,
                        toggleRowH,
                        modal.Enabled,
                        ref modal.EnabledAnim,
                        uiScale,
                        cardScale,
                        eased,
                        interactive
                    )
                )
                {
                    modal.Enabled = !modal.Enabled;
                    modal.ValidationError = null;
                }
                cursorY += toggleRowH + fieldGap;

                ChatVisuals.AddText(
                    bodyDraw,
                    new Vector2(leftX, cursorY),
                    labelFontSize,
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, eased)),
                    Loc.Text("DiscordSyncWebhookUrl")
                );
                cursorY += labelH;

                var toggleBtnW = 58f * uiScale;
                var toggleGap = 6f * uiScale;
                var urlInputW = MathF.Max(60f * uiScale, effectiveW - toggleBtnW - toggleGap);
                var prevUrl = modal.WebhookUrl;
                if (
                    DrawSettingTextField(
                        bodyDraw,
                        "##discord-sync-url",
                        "https://discord.com/api/webhooks/...",
                        new Vector2(leftX, cursorY),
                        urlInputW,
                        inputHeight,
                        ref modal.WebhookUrl,
                        1024,
                        modal.ShowWebhookUrl ? ImGuiInputTextFlags.None : ImGuiInputTextFlags.Password,
                        uiScale,
                        eased,
                        interactive
                    ) && !StringComparer.Ordinal.Equals(prevUrl, modal.WebhookUrl)
                )
                {
                    modal.ValidationError = null;
                    modal.TestResult = null;
                }

                if (
                    ChatVisuals.DrawModalButton(
                        bodyDraw,
                        "##discord-sync-url-toggle",
                        modal.ShowWebhookUrl ? Loc.Text("Hide") : Loc.Text("Show"),
                        new Vector2(leftX + urlInputW + toggleGap, cursorY),
                        new Vector2(toggleBtnW, inputHeight),
                        primary: false,
                        enabled: !isBusy,
                        uiScale,
                        eased
                    )
                )
                {
                    modal.ShowWebhookUrl = !modal.ShowWebhookUrl;
                }
                cursorY += inputHeight + 8f * uiScale;

                var canTest = !isBusy && !readOnly && !modal.IsTesting && !string.IsNullOrWhiteSpace(modal.WebhookUrl);
                if (
                    ChatVisuals.DrawModalButton(
                        bodyDraw,
                        "##discord-sync-test",
                        modal.IsTesting ? Loc.Text("DiscordSyncTesting") : Loc.Text("DiscordSyncTestSend"),
                        new Vector2(leftX, cursorY),
                        new Vector2(effectiveW, inputHeight),
                        primary: false,
                        enabled: canTest,
                        uiScale,
                        eased,
                        loading: modal.IsTesting
                    )
                )
                {
                    modal.CancelTest();
                    modal.TestResult = null;
                    modal.ValidationError = null;
                    var cts = new CancellationTokenSource();
                    modal.TestCts = cts;
                    var testMsg = Loc.Format("DiscordSyncTestMessage", modal.DisplayName);
                    modal.TestTask = discordSync.TestWebhookAsync(modal.WebhookUrl, testMsg, cts.Token);
                }
                cursorY += inputHeight + 6f * uiScale;

                if (testBannerText is not null && modal.TestResult is { } res)
                {
                    var layout = ChatVisuals.MeasureSystemBanner(testBannerText, effectiveW, uiScale);
                    ChatVisuals.DrawSystemBanner(
                        bodyDraw,
                        new Vector2(leftX, cursorY),
                        effectiveW,
                        testBannerText,
                        isAlert: !res.Success,
                        uiScale,
                        layout,
                        eased,
                        bgOverride: res.Success ? ChatVisuals.MatchSuccessBg : null,
                        textOverride: res.Success ? ChatVisuals.MatchSuccessText : null
                    );
                    cursorY += layout.Height + 6f * uiScale;
                }

                if (
                    DrawSettingToggleRow(
                        bodyDraw,
                        "##discord-sync-self",
                        Loc.Text("DiscordSyncIncludeSelf"),
                        new Vector2(leftX, cursorY),
                        effectiveW,
                        toggleRowH,
                        modal.IncludeSelf,
                        ref modal.IncludeSelfAnim,
                        uiScale,
                        cardScale,
                        eased,
                        interactive
                    )
                )
                {
                    modal.IncludeSelf = !modal.IncludeSelf;
                }
                cursorY += toggleRowH + 4f * uiScale;

                if (
                    DrawSettingToggleRow(
                        bodyDraw,
                        "##discord-sync-system",
                        Loc.Text("DiscordSyncIncludeSystem"),
                        new Vector2(leftX, cursorY),
                        effectiveW,
                        toggleRowH,
                        modal.IncludeSystem,
                        ref modal.IncludeSystemAnim,
                        uiScale,
                        cardScale,
                        eased,
                        interactive
                    )
                )
                {
                    modal.IncludeSystem = !modal.IncludeSystem;
                }
                cursorY += toggleRowH + fieldGap;

                ChatVisuals.AddText(
                    bodyDraw,
                    new Vector2(leftX, cursorY),
                    labelFontSize,
                    ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Ink, eased)),
                    Loc.Text("DiscordSyncSourcePrefix")
                );
                cursorY += labelH;

                _ = DrawSettingTextField(
                    bodyDraw,
                    "##discord-sync-prefix",
                    Loc.Text("DiscordSyncSourcePrefixHint"),
                    new Vector2(leftX, cursorY),
                    effectiveW,
                    inputHeight,
                    ref modal.SourcePrefix,
                    32,
                    ImGuiInputTextFlags.None,
                    uiScale,
                    eased,
                    interactive
                );
                cursorY += inputHeight + fieldGap;

                cursorY += ChatVisuals.DrawOptionNote(
                    bodyDraw,
                    new Vector2(leftX, cursorY),
                    effectiveW,
                    privacyText,
                    noteFontSize,
                    uiScale,
                    eased
                );

                if (errorBannerText is not null)
                {
                    cursorY += 8f * uiScale;
                    var layout = ChatVisuals.MeasureSystemBanner(errorBannerText, effectiveW, uiScale);
                    ChatVisuals.DrawSystemBanner(
                        bodyDraw,
                        new Vector2(leftX, cursorY),
                        effectiveW,
                        errorBannerText,
                        isAlert: true,
                        uiScale,
                        layout,
                        eased
                    );
                    cursorY += layout.Height;
                }

                if (modal.HasExistingBinding)
                {
                    cursorY += fieldGap;
                    if (
                        ChatVisuals.DrawModalButton(
                            bodyDraw,
                            "##discord-sync-unbind",
                            modal.DeleteTask is not null ? Loc.Text("Deleting") : Loc.Text("DiscordSyncUnbind"),
                            new Vector2(leftX, cursorY),
                            new Vector2(effectiveW, inputHeight),
                            primary: false,
                            enabled: !isBusy,
                            uiScale,
                            eased,
                            danger: true,
                            loading: modal.DeleteTask is not null
                        )
                    )
                    {
                        modal.CancelTest();
                        modal.ValidationError = null;
                        modal.ActionFailed = false;
                        modal.DeleteTask = discordSync.DeleteBindingAsync(modal.Target.Key);
                        ObserveStoreTask(modal.DeleteTask, "Failed to delete Discord sync binding.");
                    }
                }

                ImGui.SetCursorScreenPos(bodyOrigin);
                ImGui.Dummy(new Vector2(availW, outerPad * 2f + boxH));
            }
        }

        var footerPos = new Vector2(cardPos.X, cardPos.Y + cardHeight - footerHeight);
        ChatVisuals.DrawModalFooterBar(draw, footerPos, cardWidth, footerHeight, 11f * uiScale, uiScale, eased);

        var btnPadX = 16f * uiScale;
        var btnGap = 10f * uiScale;
        var buttonsHeight = 34f * uiScale;
        var btnWidth = MathF.Max(60f * uiScale, (cardWidth - btnPadX * 2f - btnGap) * 0.5f);
        var btnY = footerPos.Y + (footerHeight - buttonsHeight) * 0.5f;
        var cancelPos = new Vector2(footerPos.X + btnPadX, btnY);
        var savePos = new Vector2(cancelPos.X + btnWidth + btnGap, btnY);

        if (
            ChatVisuals.DrawModalButton(
                draw,
                "##discord-sync-cancel",
                Loc.Text("Cancel"),
                cancelPos,
                new Vector2(btnWidth, buttonsHeight),
                primary: false,
                enabled: !isBusy,
                uiScale,
                alpha: eased
            )
        )
        {
            CloseStaticModal();
            return;
        }

        var canSave = !isBusy && !readOnly && !modal.IsTesting;
        if (
            ChatVisuals.DrawModalButton(
                draw,
                "##discord-sync-save",
                modal.SaveTask is not null ? Loc.Text("Saving") : Loc.Text("Save"),
                savePos,
                new Vector2(btnWidth, buttonsHeight),
                primary: true,
                enabled: canSave,
                uiScale,
                alpha: eased,
                loading: modal.SaveTask is not null
            )
        )
        {
            if (
                !DiscordWebhookUrlValidator.TryValidate(modal.WebhookUrl, out _, out var urlErrorKey)
                && (modal.Enabled || !string.IsNullOrWhiteSpace(modal.WebhookUrl))
            )
            {
                modal.ValidationError = Loc.Text(urlErrorKey ?? "DiscordWebhookUrlInvalid");
            }
            else if (string.IsNullOrWhiteSpace(modal.WebhookUrl))
            {
                modal.ValidationError = Loc.Text("DiscordWebhookUrlRequired");
            }
            else
            {
                modal.ValidationError = null;
                modal.ActionFailed = false;
                modal.SaveTask = discordSync.SaveBindingAsync(
                    modal.Target.Key,
                    modal.WebhookUrl,
                    modal.Enabled,
                    modal.IncludeSelf,
                    modal.IncludeSystem,
                    modal.SourcePrefix
                );
                ObserveStoreTask(modal.SaveTask, "Failed to save Discord sync binding.");
            }

            return;
        }

        var inCard = ImGui.IsMouseHoveringRect(cardPos, cardPos + cardSize);
        if (!isBusy && !justOpened && !inCard && ImGui.IsWindowHovered() && ImGui.IsMouseClicked(ImGuiMouseButton.Left))
            CloseStaticModal();
    }
}
