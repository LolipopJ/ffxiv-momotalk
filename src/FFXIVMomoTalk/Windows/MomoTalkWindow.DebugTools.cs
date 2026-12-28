#if DEBUG
using System.Numerics;
using Dalamud.Bindings.ImGui;
using FFXIVMomoTalk.Chat;
using FFXIVMomoTalk.Debug;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private DebugPromoController? debugPromoController;
    private bool screenshotCaptureNextFrame;

    internal void AttachDebugPromoController(DebugPromoController controller) => debugPromoController = controller;

    internal DebugWindowState CaptureDebugWindowState() =>
        new(
            IsOpen,
            settingsOpen,
            (int)settingsTab,
            (int)activeTab,
            sessionState.Selected?.Key,
            sessionState.InspectedFriend?.ContentId,
            sessionState.InspectedGroup?.Key,
            sessionState.NarrowShowingDetail,
            debugSimulatedTimeSlot,
            debugSimulatedHoliday,
            debugSimulatedSpecialDate
        );

    internal void PrepareForShowcaseHandoff()
    {
        CommitActiveNote();
        CloseColorPicker();
        CloseStaticModal();
        ResetEdgeDockForHandoff();
        clickEffects.Clear();
        lastClickEffectsFrame = -1;
    }

    internal void ApplyDebugWindowState(DebugWindowState state, bool preserveNavigation)
    {
        var snapshot = directory.Current;
        SyncSession(snapshot.Session);

        debugSimulatedTimeSlot = state.SimulatedTimeSlot;
        debugSimulatedHoliday = state.SimulatedHoliday;
        debugSimulatedSpecialDate = state.SimulatedSpecialDate;
        RefreshActiveEasterEggForDebugSimulation();

        if (preserveNavigation && CurrentSession is not null)
        {
            var restoredTab = (NavTab)state.ActiveTab;
            activeTab = restoredTab;

            if (
                state.InspectedFriendId is { } friendId
                && snapshot.Friends?.TryGetValue(friendId, out var friend) == true
            )
                sessionState.InspectedFriend = friend;

            if (state.InspectedGroupKey is { } groupKey)
                sessionState.InspectedGroup = ResolveDescriptor(snapshot, groupKey);

            if (state.SelectedKey is { } selectedKey && ResolveDescriptor(snapshot, selectedKey) is { } selectedDesc)
            {
                if (restoredTab == NavTab.HiddenChats)
                    PreviewHiddenConversation(selectedDesc);
                else
                    OpenConversation(selectedDesc);

                activeTab = restoredTab;
            }

            sessionState.NarrowShowingDetail = state.NarrowShowingDetail;
        }

        settingsTab = (SettingsTab)state.SettingsTab;
        if (state.SettingsOpen)
        {
            settingsOpen = true;
            settingsOpenedThisFrame = true;
            settingsAnim = 1f;
            SyncThemeAnimations(triggerPop: false);
            showApiKey = false;
            showDeepLApiKey = false;
        }
        else
        {
            CloseSettings(immediate: true);
        }

        if (state.IsOpen)
        {
            OpenWithoutIntro();
        }
        else
        {
            IsOpen = false;
        }
    }

    private void OpenWithoutIntro()
    {
        if (!IsOpen)
        {
            suppressNextIntro = true;
            IsOpen = true;
        }

        ExpandWindowImmediate();
        RevealOnExplicitOpen();
        BringToFront();
        playingIntro = false;
        introWaitingCover = false;
        introTimer.Reset();
    }

    private static ConversationDescriptor? ResolveDescriptor(SocialSnapshot snapshot, ConversationKey key) =>
        key.Kind switch
        {
            ConversationKind.Tell
                when key.TryGetTellContentId(out var cid)
                    && snapshot.Friends is not null
                    && snapshot.Friends.TryGetValue(cid, out var friend) => ConversationDescriptor.FromFriend(friend),
            ConversationKind.FreeCompany when snapshot.FreeCompany?.Key == key => snapshot.FreeCompany.ToDescriptor(),
            ConversationKind.Linkshell => snapshot
                .Linkshells.Values.FirstOrDefault(item => item.Key == key)
                ?.ToDescriptor(),
            ConversationKind.CrossWorldLinkshell => snapshot
                .CrossWorldLinkshells.Values.FirstOrDefault(item => item.Key == key)
                ?.ToDescriptor(),
            ConversationKind.Static
                when snapshot.Statics is not null && snapshot.Statics.TryGetValue(key.StableKey, out var group) =>
                group.ToDescriptor(),
            _ => null,
        };

    private void ReplayIntroAnimation()
    {
        CloseSettings(immediate: true);
        ExpandWindowImmediate();
        playingIntro = true;
        introWaitingCover = coverTexture.GetWrapOrDefault() is null;
        introTimer.Restart();
    }

    private void UpdateDebugPromoTools(Vector2 winPos, Vector2 winSize, float scale)
    {
        if (debugPromoController is null)
            return;

        var io = ImGui.GetIO();
        var imguiTriggered = io.KeyCtrl && io.KeyShift && !io.KeyAlt && ImGui.IsKeyPressed(ImGuiKey.F12, false);
        if (debugPromoController.ConsumeScreenshotHotkey(imguiTriggered))
        {
            debugPromoController.ClearScreenshotToast();
            screenshotCaptureNextFrame = true;
            suppressEdgeDockOverlayThisFrame = true;
            return;
        }

        if (screenshotCaptureNextFrame)
        {
            screenshotCaptureNextFrame = false;
            suppressEdgeDockOverlayThisFrame = true;
            var viewport = ImGui.GetWindowViewport();
            if (!viewport.IsNull && viewport.Size.X > 1f && viewport.Size.Y > 1f)
            {
                var vpMin = viewport.Pos;
                var vpSize = viewport.Size;
                var uv0 = new Vector2(
                    Math.Clamp((winPos.X - vpMin.X) / vpSize.X, 0f, 1f),
                    Math.Clamp((winPos.Y - vpMin.Y) / vpSize.Y, 0f, 1f)
                );
                var uv1 = new Vector2(
                    Math.Clamp((winPos.X + winSize.X - vpMin.X) / vpSize.X, 0f, 1f),
                    Math.Clamp((winPos.Y + winSize.Y - vpMin.Y) / vpSize.Y, 0f, 1f)
                );
                if (uv1.X > uv0.X && uv1.Y > uv0.Y)
                    debugPromoController.BeginScreenshotCapture(viewport.ID, uv0, uv1, winSize.X, 10f * scale);
            }

            return;
        }

        if (debugPromoController.TryGetActiveScreenshotToast(out var message, out var isError, out var alpha))
            DrawScreenshotToast(winPos, winSize, message, isError, alpha, scale);
    }

    private static void DrawScreenshotToast(
        Vector2 winPos,
        Vector2 winSize,
        string message,
        bool isError,
        float alpha,
        float scale
    )
    {
        var fg = ImGui.GetForegroundDrawList();
        var fontSize = ImGui.GetFontSize() * 0.88f;
        var padX = 14f * scale;
        var padY = 8f * scale;
        var maxTextWidth = MathF.Max(100f * scale, winSize.X - 40f * scale - padX * 2f);
        var textSize = ChatVisuals.CalcTextSize(message, fontSize, maxTextWidth);
        var boxSize = new Vector2(textSize.X + padX * 2f, textSize.Y + padY * 2f);
        var boxPos = new Vector2(
            winPos.X + (winSize.X - boxSize.X) * 0.5f,
            winPos.Y + winSize.Y - boxSize.Y - 14f * scale
        );
        var rounding = 8f * scale;

        var bg = isError ? ChatVisuals.SystemBg : ChatVisuals.MatchSuccessBg;
        var border = isError ? ChatVisuals.AlertText : ChatVisuals.HeaderPink;
        var textCol = isError ? ChatVisuals.AlertText : ChatVisuals.MatchSuccessText;

        fg.AddRectFilled(
            boxPos + new Vector2(0f, 2f * scale),
            boxPos + boxSize + new Vector2(0f, 2f * scale),
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.Shadow, alpha)),
            rounding
        );
        fg.AddRectFilled(boxPos, boxPos + boxSize, ChatVisuals.Color(ChatVisuals.ScaleAlpha(bg, alpha)), rounding);
        fg.AddRect(
            boxPos,
            boxPos + boxSize,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(border, alpha * 0.45f)),
            rounding,
            ImDrawFlags.None,
            MathF.Max(1f, scale)
        );
        ChatVisuals.AddText(
            fg,
            boxPos + new Vector2(padX, padY),
            fontSize,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(textCol, alpha)),
            message,
            maxTextWidth
        );
    }

    internal sealed record DebugWindowState(
        bool IsOpen,
        bool SettingsOpen,
        int SettingsTab,
        int ActiveTab,
        ConversationKey? SelectedKey,
        ulong? InspectedFriendId,
        ConversationKey? InspectedGroupKey,
        bool NarrowShowingDetail,
        EasterEggTimeSlot? SimulatedTimeSlot,
        EasterEggHolidayKind? SimulatedHoliday,
        EasterEggSpecialDateKind? SimulatedSpecialDate
    );
}
#endif
