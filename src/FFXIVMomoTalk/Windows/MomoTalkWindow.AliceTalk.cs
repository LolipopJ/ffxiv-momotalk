using System.Numerics;
using Dalamud.Bindings.ImGui;
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private int aliceSan = AliceTalkTheme.InitialSan;
    private bool aliceAwakenedRevealPlayed;
    private bool aliceBlackoutActive;
    private float aliceBlackoutElapsed;
    private float aliceShakenPulseElapsed = AliceTalkTheme.ShakenPulseDuration;
    private int aliceGarbleSeed = Random.Shared.Next();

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

    private void ResetAliceTalkState()
    {
        aliceSan = AliceTalkTheme.InitialSan;
        aliceAwakenedRevealPlayed = false;
        aliceBlackoutActive = false;
        aliceBlackoutElapsed = 0f;
        aliceShakenPulseElapsed = AliceTalkTheme.ShakenPulseDuration;
        aliceGarbleSeed = Random.Shared.Next();
        bubbleMeasurements.Clear();
    }

    private void RerollAliceGarbleSeed()
    {
        if (!IsAliceTalkActive())
            return;

        aliceGarbleSeed = Random.Shared.Next();
        bubbleMeasurements.Clear();
    }

    private void OnNavTabSwitched()
    {
        if (!IsAliceTalkActive() || aliceBlackoutActive)
            return;

        var previousTier = CurrentAliceSanTier;
        aliceSan -= AliceTalkTheme.RollTabSanLoss(Random.Shared);
        if (AliceTalkTheme.ShouldTriggerBlackout(aliceSan))
        {
            aliceBlackoutActive = true;
            aliceBlackoutElapsed = 0f;
            aliceShakenPulseElapsed = AliceTalkTheme.ShakenPulseDuration;
        }

        var nextTier = CurrentAliceSanTier;
        if (nextTier == AliceSanTier.Shaken)
            aliceShakenPulseElapsed = 0f;
        if (nextTier == previousTier)
            return;

        ChatVisuals.SetPaletteOverride(AliceTalkTheme.GetPaletteOverride(nextTier));
        bubbleMeasurements.Clear();

        if (nextTier == AliceSanTier.Awakened && !aliceAwakenedRevealPlayed)
        {
            aliceAwakenedRevealPlayed = true;
            easterEggSpriteIndex = 0;
            previousEasterEggSpriteIndex = -1;
            pendingEasterEggSpriteIndex = -1;
            easterEggSpriteTransition = 1f;
            easterEggSpriteTimer.Restart();
            if (GetActiveEasterEgg() is { } egg)
                StartEasterEggReveal(egg.HeaderTitle, fullScreen: true);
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

    private void DrawAwakenedRevealFlash(
        ImDrawListPtr draw,
        Vector2 winPos,
        Vector2 winSize,
        float elapsed,
        float scale
    )
    {
        if (IsAliceTalkActive())
            AliceTalkTheme.DrawCrimsonFlash(draw, winPos, winSize, elapsed, scale);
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
        AliceTalkTheme.DrawWindowOverlay(fg, winPos, winSize, aliceSan, tier, time, aliceShakenPulseElapsed, scale);
        AliceTalkTheme.DrawBottomRightDecoration(fg, winPos, winSize, tier, time, scale);
    }

    private void UpdateAndDrawAliceBlackout(Vector2 winPos, Vector2 winSize, float dt, float scale)
    {
        if (!aliceBlackoutActive)
            return;

        aliceBlackoutElapsed += Math.Clamp(dt, 0f, 0.05f);
        var animTime = easterEggAnimTimer.Elapsed.TotalSeconds;
        EasterEggRenderFrame? firstFrame = easterEggTextures.TryGetFrame(
            ThemeEasterEggs.AliceBlackoutFirstResourceName,
            animTime,
            out var resolvedFirst
        )
            ? resolvedFirst
            : null;
        EasterEggRenderFrame? nanFrame = easterEggTextures.TryGetFrame(
            ThemeEasterEggs.AliceBlackoutResourceName,
            animTime,
            out var resolvedNan
        )
            ? resolvedNan
            : null;
        AliceTalkTheme.DrawBlackoutOverlay(
            ImGui.GetForegroundDrawList(),
            winPos,
            winSize,
            firstFrame,
            nanFrame,
            aliceBlackoutElapsed,
            scale
        );
        if (aliceBlackoutElapsed >= AliceTalkTheme.BlackoutTotalDuration)
        {
            aliceBlackoutActive = false;
            aliceBlackoutElapsed = 0f;
            aliceShakenPulseElapsed = AliceTalkTheme.ShakenPulseDuration;
            IsOpen = false;
        }
    }
}
