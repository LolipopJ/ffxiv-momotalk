using System.Numerics;
using Dalamud.Bindings.ImGui;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private int aliceSan = AliceTalkTheme.InitialSan;
    private bool aliceAwakenedRevealPlayed;
    private AliceCinematicPhase aliceCinematicPhase;
    private float aliceCinematicElapsed;
    private float aliceShakenPulseElapsed = AliceTalkTheme.ShakenPulseDuration;
    private int aliceGarbleSeed = Random.Shared.Next();

    private bool IsAliceCinematicActive => aliceCinematicPhase != AliceCinematicPhase.None;

    private bool IsAliceTalkActive() => GetActiveEasterEgg()?.Key == ThemeEasterEggs.AliceKey;

    private AliceSanTier CurrentAliceSanTier => AliceTalkTheme.GetTier(aliceSan);

    private bool ShouldShowAliceSanTag() => IsAliceTalkActive() && AliceTalkTheme.ShouldShowSanTag(aliceSan);

    private string GetActiveEasterEggHeaderTitle(ThemeEasterEggInfo egg) =>
        egg.Key == ThemeEasterEggs.AliceKey
            ? AliceTalkTheme.GetDisplayHeaderTitle(CurrentAliceSanTier, aliceSan, ImGui.GetTime(), egg.HeaderTitle)
            : egg.HeaderTitle;

    private string GetAliceSanTagText() => AliceTalkTheme.GetSanTagText(aliceSan, ImGui.GetTime());

    private IReadOnlyList<string> GetActiveEasterEggIcons(ThemeEasterEggInfo egg)
    {
        if (
            egg.Key == ThemeEasterEggs.AliceKey
            && CurrentAliceSanTier == AliceSanTier.Awakened
            && egg.SecondaryIconResourceNames.Count > 0
        )
        {
            return egg.SecondaryIconResourceNames;
        }

        return egg.IconResourceNames;
    }

    private void CancelAliceCinematics()
    {
        aliceCinematicPhase = AliceCinematicPhase.None;
        aliceCinematicElapsed = 0f;
        aliceShakenPulseElapsed = AliceTalkTheme.ShakenPulseDuration;
    }

    private void ResetAliceTalkState()
    {
        aliceSan = AliceTalkTheme.InitialSan;
        aliceAwakenedRevealPlayed = false;
        aliceCinematicPhase = AliceCinematicPhase.None;
        aliceCinematicElapsed = 0f;
        aliceShakenPulseElapsed = AliceTalkTheme.ShakenPulseDuration;
        aliceGarbleSeed = Random.Shared.Next();
        sessionState.BubbleMeasurements.Clear();
        sessionState.TimelineLayout = null;
    }

    private void RerollAliceGarbleSeed()
    {
        if (!IsAliceTalkActive())
            return;

        aliceGarbleSeed = Random.Shared.Next();
        sessionState.BubbleMeasurements.Clear();
        sessionState.TimelineLayout = null;
    }

    private void OnNavTabSwitched() => ApplyAliceSanLoss();

    private void OnAliceIconClicked(ThemeEasterEggInfo egg)
    {
        if (!IsAliceTalkActive() || IsAliceCinematicActive || windowCollapsed || collapseTransitionActive)
            return;

        ApplyAliceSanLoss();
        if (!IsAliceCinematicActive)
        {
            AdvanceEasterEggSpriteOnClick(egg);
            ResetEasterEggTagFadeTimer();
        }
    }

    private void ApplyAliceSanLoss()
    {
        if (!IsAliceTalkActive() || IsAliceCinematicActive)
            return;

        var previousTier = CurrentAliceSanTier;
        aliceSan -= AliceTalkTheme.RollTabSanLoss(Random.Shared);
        if (AliceTalkTheme.ShouldTriggerBlackout(aliceSan))
        {
            aliceCinematicElapsed = 0f;
#if DEBUG
            AliceEndingKind ending;
            if (debugPromoController?.Settings is { ForceAliceTrueEnding: true } debugSettings)
            {
                ending = AliceEndingKind.True;
                debugSettings.ForceAliceTrueEnding = false;
                debugSettings.Save();
            }
            else
            {
                ending = AliceTalkTheme.RollEnding(Random.Shared.NextDouble());
            }
#else
            var ending = AliceTalkTheme.RollEnding(Random.Shared.NextDouble());
#endif
            aliceCinematicPhase =
                ending == AliceEndingKind.True ? AliceCinematicPhase.TrueEndingBlackout : AliceCinematicPhase.BadEnding;
            aliceShakenPulseElapsed = AliceTalkTheme.ShakenPulseDuration;
        }

        var nextTier = CurrentAliceSanTier;
        if (nextTier == AliceSanTier.Shaken)
            aliceShakenPulseElapsed = 0f;
        if (nextTier == previousTier)
            return;

        ChatVisuals.SetPaletteOverride(AliceTalkTheme.GetPaletteOverride(nextTier));
        sessionState.BubbleMeasurements.Clear();
        sessionState.TimelineLayout = null;

        if (nextTier == AliceSanTier.Awakened && !aliceAwakenedRevealPlayed && !IsAliceCinematicActive)
        {
            aliceAwakenedRevealPlayed = true;
            aliceCinematicPhase = AliceCinematicPhase.AwakenedTransition;
            aliceCinematicElapsed = 0f;
            easterEggSpriteIndex = 0;
            previousEasterEggSpriteIndex = -1;
            pendingEasterEggSpriteIndex = -1;
            easterEggSpriteTransition = 1f;
            ResetEasterEggSpriteTimer();
        }
    }

    private string GetDisplayMessageBody(ChatMessage message) =>
        IsAliceTalkActive()
            ? AliceTalkTheme.MaybeGarbleMessage(message.Body, message.Id, aliceGarbleSeed, CurrentAliceSanTier)
            : message.Body;

    private string GetDisplayTimeDivider(string label, long sentAt) =>
        IsAliceTalkActive() ? AliceTalkTheme.MaybeDistortTimeDivider(label, sentAt, aliceGarbleSeed, aliceSan) : label;

    private string GetComposerHint(string defaultHint) =>
        IsAliceTalkActive() ? AliceTalkTheme.GetComposerPlaceholder(CurrentAliceSanTier, defaultHint) : defaultHint;

    private void ApplyPeripheralRowGlitch(
        ConversationKey key,
        bool isSelected,
        bool hovered,
        ref string? subtitle,
        ref string trailingTag
    )
    {
        if (isSelected || hovered || !IsAliceTalkActive())
            return;

        if (
            AliceTalkTheme.TryGetPeripheralGlitch(
                key.GetHashCode(),
                aliceSan,
                ImGui.GetTime(),
                out var glitchedSub,
                out var glitchedTag
            )
        )
        {
            if (glitchedSub is not null && !string.IsNullOrEmpty(subtitle))
                subtitle = glitchedSub;
            if (glitchedTag is not null && !string.IsNullOrEmpty(trailingTag))
                trailingTag = glitchedTag;
        }
    }

    private Vector2 GetBubbleHorrorStyle(long messageId, float scale, out bool hasBloodShadow)
    {
        if (!IsAliceTalkActive())
        {
            hasBloodShadow = false;
            return Vector2.Zero;
        }

        return AliceTalkTheme.GetBubbleHorrorOffset(messageId, aliceGarbleSeed, aliceSan, scale, out hasBloodShadow);
    }

    private static void DrawBubbleHorrorBacking(
        ImDrawListPtr draw,
        Vector2 bubblePos,
        Vector2 bubbleSize,
        float scale
    ) => AliceTalkTheme.DrawBubbleBloodShadow(draw, bubblePos, bubbleSize, scale);

    private bool ShouldShowPhantomTyping() =>
        IsAliceTalkActive() && AliceTalkTheme.IsPhantomTypingActive(aliceSan, ImGui.GetTime());

    private static float MeasurePhantomTypingHeight(float fontSize, float scale) => SnapHeight(fontSize + 18f * scale);

    private static void DrawPhantomTypingRow(float availWidth, float fontSize, float scale)
    {
        var sideMargin = 16f * scale;
        var bubbleSize = new Vector2(62f * scale, fontSize + 14f * scale);
        var totalHeight = SnapHeight(bubbleSize.Y + 4f * scale);
        var origin = ImGui.GetCursorScreenPos();
        if (ImGui.IsRectVisible(origin, origin + new Vector2(availWidth, totalHeight)))
        {
            AliceTalkTheme.DrawPhantomTypingBubble(
                ImGui.GetWindowDrawList(),
                new Vector2(origin.X + sideMargin, origin.Y),
                bubbleSize,
                (float)ImGui.GetTime(),
                scale
            );
        }

        ImGui.Dummy(new Vector2(availWidth, totalHeight));
    }

    private void DrawHeaderTitleText(
        ImDrawListPtr draw,
        Vector2 pos,
        float fontSize,
        string text,
        float alpha,
        float scale
    )
    {
        if (IsAliceTalkActive() && CurrentAliceSanTier == AliceSanTier.Awakened)
        {
            AliceTalkTheme.DrawGlitchedTitle(draw, pos, fontSize, text, aliceSan, (float)ImGui.GetTime(), alpha, scale);
            return;
        }

        ChatVisuals.AddBoldText(
            draw,
            pos,
            fontSize,
            ChatVisuals.Color(ChatVisuals.ScaleAlpha(ChatVisuals.White, alpha)),
            text,
            scale
        );
    }

    private bool TryDrawInvertedHeaderTag(
        ImDrawListPtr draw,
        Vector2 rectMin,
        Vector2 rectMax,
        Vector2 textPos,
        float fontSize,
        string display,
        float alpha,
        float scale
    )
    {
        if (!ShouldShowAliceSanTag())
            return false;

        if (AliceTalkTheme.ShouldUseInvertedSanTag(aliceSan))
        {
            AliceTalkTheme.DrawInvertedSanTag(
                draw,
                rectMin,
                rectMax,
                textPos,
                fontSize,
                display,
                aliceSan,
                (float)ImGui.GetTime(),
                alpha,
                scale
            );
            return true;
        }

        if (CurrentAliceSanTier == AliceSanTier.Shaken)
        {
            AliceTalkTheme.DrawShakenSanTag(
                draw,
                rectMin,
                rectMax,
                textPos,
                fontSize,
                display,
                aliceSan,
                (float)ImGui.GetTime(),
                alpha,
                scale
            );
            return true;
        }

        return false;
    }

    private Vector2 PrepareHeaderIconPreviewHorror(ImDrawListPtr draw, Vector2 origin, float size, float scale)
    {
        if (!IsAliceTalkActive() || !AliceTalkTheme.ShouldUseSevereHorror(aliceSan))
            return Vector2.Zero;

        AliceTalkTheme.DrawIconPreviewHorrorFrame(draw, origin, size, (float)ImGui.GetTime(), scale, out var jitter);
        return jitter;
    }

    private bool TryDrawCloseButtonOverride(
        ImDrawListPtr draw,
        Vector2 closePos,
        float btnSize,
        bool hovered,
        bool active,
        float scale
    )
    {
        if (!IsAliceTalkActive() || !AliceTalkTheme.ShouldUseSevereHorror(aliceSan) || (!hovered && !active))
            return false;

        AliceTalkTheme.DrawHorrorCloseButton(draw, closePos, btnSize, hovered, active, (float)ImGui.GetTime(), scale);
        return true;
    }

    private void DrawAliceHeaderDecoration(ImDrawListPtr draw, Vector2 winPos, float width, float height, float scale)
    {
        if (!IsAliceTalkActive())
            return;

        AliceTalkTheme.DrawHeaderDecoration(
            draw,
            winPos,
            width,
            height,
            CurrentAliceSanTier,
            (float)ImGui.GetTime(),
            scale
        );
    }

    private void DrawAliceWindowEffects(Vector2 winPos, Vector2 winSize, float scale)
    {
        if (!IsAliceTalkActive())
            return;

        if (aliceShakenPulseElapsed < AliceTalkTheme.ShakenPulseDuration)
            aliceShakenPulseElapsed += Math.Clamp(ImGui.GetIO().DeltaTime, 0f, 0.05f);

        var fg = ImGui.GetForegroundDrawList();
        var time = (float)ImGui.GetTime();
        var tier = CurrentAliceSanTier;
        EasterEggRenderFrame? shakenCornerFrame =
            tier == AliceSanTier.Shaken
            && easterEggTextures.TryGetFrame(
                ThemeEasterEggs.AliceShakenCornerResourceName,
                easterEggAnimTimer.Elapsed.TotalSeconds,
                out var resolvedCorner
            )
                ? resolvedCorner
                : null;
        AliceTalkTheme.DrawWindowOverlay(fg, winPos, winSize, aliceSan, tier, time, aliceShakenPulseElapsed, scale);
        AliceTalkTheme.DrawBottomRightDecoration(fg, winPos, winSize, aliceSan, tier, shakenCornerFrame, time, scale);
    }

    private EasterEggRenderFrame? TryGetAliceSceneFrame(string resourceName, double animTime) =>
        easterEggTextures.TryGetFrame(resourceName, animTime, out var resolved) ? resolved : null;

    private void UpdateAndDrawAliceBlackout(Vector2 winPos, Vector2 winSize, float dt, float scale)
    {
        if (aliceCinematicPhase == AliceCinematicPhase.None)
            return;

        var clampedDt = Math.Clamp(dt, 0f, 0.05f);
        var animTime = easterEggAnimTimer.Elapsed.TotalSeconds;
        aliceCinematicElapsed += clampedDt;

        switch (aliceCinematicPhase)
        {
            case AliceCinematicPhase.AwakenedTransition:
            {
                var firstFrame = TryGetAliceSceneFrame(
                    ThemeEasterEggs.AliceAwakenedTransitionResourceNames[0],
                    animTime
                );
                var secondFrame = TryGetAliceSceneFrame(
                    ThemeEasterEggs.AliceAwakenedTransitionResourceNames[1],
                    animTime
                );
                AliceTalkTheme.DrawAwakenedTransitionOverlay(
                    ImGui.GetForegroundDrawList(),
                    winPos,
                    winSize,
                    firstFrame,
                    secondFrame,
                    aliceCinematicElapsed,
                    scale
                );
                if (aliceCinematicElapsed >= AliceTalkTheme.AwakenedTransitionTotalDuration)
                {
                    aliceCinematicPhase = AliceCinematicPhase.None;
                    aliceCinematicElapsed = 0f;
                    easterEggSpriteIndex = 0;
                    ResetEasterEggSpriteTimer();
                    if (GetActiveEasterEgg() is { } egg)
                        StartEasterEggReveal(egg.HeaderTitle);
                }
                break;
            }

            case AliceCinematicPhase.TrueEndingBlackout:
            case AliceCinematicPhase.TrueEndingRestored:
            {
                if (
                    aliceCinematicPhase == AliceCinematicPhase.TrueEndingBlackout
                    && aliceCinematicElapsed >= AliceTalkTheme.TrueEndingWhiteFadeEnd
                )
                {
                    aliceCinematicPhase = AliceCinematicPhase.TrueEndingRestored;
                    aliceSan = AliceTalkTheme.InitialSan;
                    aliceAwakenedRevealPlayed = false;
                    aliceShakenPulseElapsed = AliceTalkTheme.ShakenPulseDuration;
                    ChatVisuals.SetPaletteOverride(null);
                    easterEggSpriteIndex = 0;
                    previousEasterEggSpriteIndex = -1;
                    pendingEasterEggSpriteIndex = -1;
                    easterEggSpriteTransition = 1f;
                    ResetEasterEggSpriteTimer();
                    sessionState.BubbleMeasurements.Clear();
                    sessionState.TimelineLayout = null;
                }

                var noAlice1 = TryGetAliceSceneFrame(ThemeEasterEggs.AliceBadEndingResourceNames[0], animTime);
                var alice1 = TryGetAliceSceneFrame(ThemeEasterEggs.AliceTrueEndingResourceNames[0], animTime);
                var alice2 = TryGetAliceSceneFrame(ThemeEasterEggs.AliceTrueEndingResourceNames[1], animTime);
                var alice3 = TryGetAliceSceneFrame(ThemeEasterEggs.AliceTrueEndingResourceNames[2], animTime);
                AliceTalkTheme.DrawTrueEndingOverlay(
                    ImGui.GetForegroundDrawList(),
                    winPos,
                    winSize,
                    noAlice1,
                    alice1,
                    alice2,
                    alice3,
                    aliceCinematicElapsed,
                    scale
                );
                if (aliceCinematicElapsed >= AliceTalkTheme.TrueEndingTotalDuration)
                {
                    if (GetActiveEasterEgg() is { } egg)
                        ActivateEasterEgg(egg, playReveal: true, previousTitle: AliceTalkTheme.AwakenedHeaderTitle);
                    else
                        ResetAliceTalkState();
                }
                break;
            }

            case AliceCinematicPhase.BadEnding:
            {
                var noAlice1 = TryGetAliceSceneFrame(ThemeEasterEggs.AliceBadEndingResourceNames[0], animTime);
                var noAlice2 = TryGetAliceSceneFrame(ThemeEasterEggs.AliceBadEndingResourceNames[1], animTime);
                var noAlice3 = TryGetAliceSceneFrame(ThemeEasterEggs.AliceBadEndingResourceNames[2], animTime);
                AliceTalkTheme.DrawBadEndingOverlay(
                    ImGui.GetForegroundDrawList(),
                    winPos,
                    winSize,
                    noAlice1,
                    noAlice2,
                    noAlice3,
                    aliceCinematicElapsed,
                    scale
                );
                if (aliceCinematicElapsed >= AliceTalkTheme.BadEndingTotalDuration)
                {
                    CancelAliceCinematics();
                    IsOpen = false;
                }
                break;
            }
        }
    }

    private enum AliceCinematicPhase
    {
        None,
        AwakenedTransition,
        BadEnding,
        TrueEndingBlackout,
        TrueEndingRestored,
    }
}
