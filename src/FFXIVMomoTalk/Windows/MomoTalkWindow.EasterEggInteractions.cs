using System.Numerics;
using Dalamud.Bindings.ImGui;
using FFXIVMomoTalk.Windows.EasterEggs;

namespace FFXIVMomoTalk.Windows;

internal sealed partial class MomoTalkWindow
{
    private const double KeiTickleWindowSeconds = 1.5;
    private const int KeiTickleClickThreshold = 3;

    private EasterEggGreetingLine? activeEasterEggGreeting;
    private bool easterEggGreetingPendingSilentRefresh;
    private EasterEggHeaderEffectState easterEggEffectState;
    private bool easterEggIconPressTracking;
    private Vector2 easterEggIconPressPos;
    private readonly List<double> keiTickleClickTimes = [];

#if DEBUG
    private EasterEggTimeSlot? debugSimulatedTimeSlot;
    private EasterEggHolidayKind? debugSimulatedHoliday;
    private EasterEggSpecialDateKind? debugSimulatedSpecialDate;
#endif

    private void ResetEasterEggInteractions()
    {
        activeEasterEggGreeting = null;
        easterEggGreetingPendingSilentRefresh = false;
        ThemeEasterEggEffects.Reset(ref easterEggEffectState);
        easterEggIconPressTracking = false;
        easterEggIconPressPos = Vector2.Zero;
        keiTickleClickTimes.Clear();
    }

    private void RefreshEasterEggGreetingOnActivate(ThemeEasterEggInfo egg, bool recordSeen = true)
    {
        easterEggGreetingPendingSilentRefresh = false;
        ThemeEasterEggEffects.Reset(ref easterEggEffectState);
        easterEggIconPressTracking = false;
        keiTickleClickTimes.Clear();

        if (egg.Key == ThemeEasterEggs.PhrenapatesKey)
        {
            activeEasterEggGreeting = null;
            return;
        }

        ResolveAndApplyGreeting(egg, interactionKey: null, avoidPrevious: false, recordSeen: recordSeen);
        ThemeEasterEggEffects.TriggerTagAppear(ref easterEggEffectState, egg.Key);
    }

    private void RefreshEasterEggGreetingSilentlyOnSpriteRotate(ThemeEasterEggInfo egg)
    {
        if (
            egg.Key == ThemeEasterEggs.AliceKey
            || egg.Key == ThemeEasterEggs.AemeathKey
            || egg.Key == ThemeEasterEggs.PhrenapatesKey
            || GetEasterEggRevealTagProgress() > 0.001f
        )
        {
            return;
        }

        var spriteResourceName = GetActiveSpriteResourceName(egg);
        var now = DateTime.Now;
        GetDebugSimulationOverrides(out var simSlot, out var simHoliday, out var simSpecial);
        var resolution = ThemeEasterEggGreetings.Resolve(
            egg.Key,
            spriteResourceName,
            now,
            hasSeenHolidayOrSpecialToday: true,
            Random.Shared,
            previousLine: activeEasterEggGreeting,
            simulatedTimeSlot: simSlot,
            simulatedHoliday: simHoliday,
            simulatedSpecialDate: simSpecial,
            forceSimulatedTimeSlot: simSlot.HasValue
        );
        activeEasterEggGreeting = resolution.Line;
    }

    private string GetActiveEasterEggTagText(ThemeEasterEggInfo egg)
    {
        if (egg.Key == ThemeEasterEggs.PhrenapatesKey)
            return string.Empty;

        if (egg.Key == ThemeEasterEggs.AliceKey)
            return AliceTalkTheme.DefaultGreeting.Tag.Resolve();

        if (egg.Key == ThemeEasterEggs.AemeathKey)
            return AemeathIdleTheme.DefaultGreeting.Tag.Resolve();

        var raw = activeEasterEggGreeting?.Tag.Resolve() ?? string.Empty;
        return ThemeEasterEggEffects.FormatHeaderTagText(in easterEggEffectState, egg.Key, raw, ImGui.GetTime());
    }

    private string? GetActiveEasterEggTooltipText(ThemeEasterEggInfo egg)
    {
        if (egg.Key == ThemeEasterEggs.PhrenapatesKey)
            return null;

        if (egg.Key == ThemeEasterEggs.AliceKey)
            return AliceTalkTheme.DefaultGreeting.Tooltip?.Resolve();

        if (egg.Key == ThemeEasterEggs.AemeathKey)
            return AemeathIdleTheme.DefaultGreeting.Tooltip?.Resolve();

        return activeEasterEggGreeting?.Tooltip?.Resolve();
    }

    private void HandleEasterEggIconClick(
        ThemeEasterEggInfo? activeEgg,
        Vector2 logoPos,
        float logoSize,
        float scale,
        bool headerHovered
    )
    {
        if (
            activeEgg is null
            || easterEggRevealActive
            || playingIntro
            || IsAliceCinematicActive
            || settingsOpen
            || IsStaticModalOpen
            || isHoveringEggMenu
        )
        {
            easterEggIconPressTracking = false;
            return;
        }

        var io = ImGui.GetIO();
        var mousePos = io.MousePos;
        var inIcon =
            mousePos.X >= logoPos.X
            && mousePos.X <= logoPos.X + logoSize
            && mousePos.Y >= logoPos.Y
            && mousePos.Y <= logoPos.Y + logoSize;
        var threshold = 4f * scale;
        var thresholdSq = threshold * threshold;

        if (headerHovered && inIcon && ImGui.IsMouseClicked(ImGuiMouseButton.Left))
        {
            easterEggIconPressTracking = true;
            easterEggIconPressPos = mousePos;
        }

        if (!easterEggIconPressTracking)
            return;

        if (ImGui.IsMouseDown(ImGuiMouseButton.Left))
        {
            if ((mousePos - easterEggIconPressPos).LengthSquared() > thresholdSq)
                easterEggIconPressTracking = false;
            return;
        }

        var wasClick =
            inIcon
            && ImGui.IsMouseReleased(ImGuiMouseButton.Left)
            && (mousePos - easterEggIconPressPos).LengthSquared() <= thresholdSq;
        easterEggIconPressTracking = false;

        if (wasClick)
            OnEasterEggIconClicked(activeEgg);
    }

    private void OnEasterEggIconClicked(ThemeEasterEggInfo egg)
    {
        if (egg.Key == ThemeEasterEggs.AemeathKey)
        {
            RequestAemeathIconToggle();
            return;
        }

        if (egg.Key == ThemeEasterEggs.AliceKey)
        {
            OnAliceIconClicked(egg);
            return;
        }

        if (egg.Key == ThemeEasterEggs.PhrenapatesKey)
        {
            ThemeEasterEggEffects.TriggerIconClick(ref easterEggEffectState, egg.Key);
            return;
        }

        if (egg.Key == ThemeEasterEggs.KeiNp0269Key)
        {
            var nowTime = ImGui.GetTime();
            keiTickleClickTimes.RemoveAll(t => nowTime - t > KeiTickleWindowSeconds);
            keiTickleClickTimes.Add(nowTime);
            if (keiTickleClickTimes.Count >= KeiTickleClickThreshold)
            {
                keiTickleClickTimes.Clear();
                SwitchToKeiTickleSprite(egg);
                ResolveAndApplyGreeting(
                    egg,
                    interactionKey: ThemeEasterEggGreetings.TickleInteractionKey,
                    avoidPrevious: false
                );
                ResetEasterEggTagFadeTimer();
                ThemeEasterEggEffects.TriggerIconClick(ref easterEggEffectState, egg.Key, isTickle: true);
                return;
            }
        }

        if (egg.Key == ThemeEasterEggs.AronaKey)
        {
            AdvanceEasterEggSpriteOnClick(egg);
            var isRainbow = Random.Shared.NextDouble() < ThemeEasterEggGreetings.AronaRainbowChance;
            ResolveAndApplyGreeting(
                egg,
                interactionKey: isRainbow ? ThemeEasterEggGreetings.GachaRainbowInteractionKey : null,
                avoidPrevious: true
            );
            if (activeEasterEggGreeting is not null)
                ResetEasterEggTagFadeTimer();
            ThemeEasterEggEffects.TriggerIconClick(ref easterEggEffectState, egg.Key, isRainbow: isRainbow);
            return;
        }

        AdvanceEasterEggSpriteOnClick(egg);
        ResolveAndApplyGreeting(egg, interactionKey: null, avoidPrevious: true);
        if (activeEasterEggGreeting is not null)
            ResetEasterEggTagFadeTimer();
        ThemeEasterEggEffects.TriggerIconClick(ref easterEggEffectState, egg.Key);
    }

    private void ResolveAndApplyGreeting(
        ThemeEasterEggInfo egg,
        string? interactionKey,
        bool avoidPrevious,
        bool recordSeen = true
    )
    {
        var now = DateTime.Now;
        var today = DateOnly.FromDateTime(now);
        var pruned = recordSeen && config.PruneExpiredEasterEggHolidayDates(today);
        var seenToday = config.HasSeenHolidayOrSpecialToday(egg.Key, today);
        var spriteResourceName = GetActiveSpriteResourceName(egg);
        GetDebugSimulationOverrides(out var simSlot, out var simHoliday, out var simSpecial);

        var resolution = ThemeEasterEggGreetings.Resolve(
            egg.Key,
            spriteResourceName,
            now,
            seenToday,
            Random.Shared,
            previousLine: avoidPrevious ? activeEasterEggGreeting : null,
            simulatedTimeSlot: simSlot,
            simulatedHoliday: simHoliday,
            simulatedSpecialDate: simSpecial,
            interactionKey: interactionKey,
            forceSimulatedTimeSlot: simSlot.HasValue
        );
        activeEasterEggGreeting = resolution.Line;
        easterEggGreetingPendingSilentRefresh = false;

        if (!recordSeen)
            return;

        var marked =
            resolution.TriggeredFirstHolidayOrSpecialToday && config.MarkHolidayOrSpecialSeenToday(egg.Key, today);
        if (pruned || marked)
            saveConfig();
    }

    private void AdvanceEasterEggSpriteOnClick(ThemeEasterEggInfo egg)
    {
        var iconCount = GetActiveEasterEggIconCount(egg);
        if (iconCount <= 1)
            return;

        var nextIdx = ThemeEasterEggs.NextDifferentSpriteIndex(iconCount, easterEggSpriteIndex, Random.Shared);
        previousEasterEggSpriteIndex = easterEggSpriteIndex;
        easterEggSpriteIndex = nextIdx;
        pendingEasterEggSpriteIndex = -1;
        easterEggSpriteTransition = 0f;
        ResetEasterEggSpriteTimer();
    }

    private void SwitchToKeiTickleSprite(ThemeEasterEggInfo egg)
    {
        var icons = GetActiveEasterEggIcons(egg);
        var primaryIdx = IndexOfResource(icons, KeiNp0269TalkTheme.TicklePrimarySpriteResource);
        var secondaryIdx = IndexOfResource(icons, KeiNp0269TalkTheme.TickleSecondarySpriteResource);
        var targetIdx =
            primaryIdx >= 0 && secondaryIdx >= 0
                ? (Random.Shared.Next(2) == 0 ? primaryIdx : secondaryIdx)
                : Math.Max(primaryIdx, secondaryIdx);

        if (targetIdx >= 0 && targetIdx != easterEggSpriteIndex)
        {
            previousEasterEggSpriteIndex = easterEggSpriteIndex;
            easterEggSpriteIndex = targetIdx;
            pendingEasterEggSpriteIndex = -1;
            easterEggSpriteTransition = 0f;
            ResetEasterEggSpriteTimer();
        }
    }

    private string? GetActiveSpriteResourceName(ThemeEasterEggInfo egg)
    {
        var icons = GetActiveEasterEggIcons(egg);
        if (icons.Count == 0)
            return null;

        var idx = Math.Clamp(easterEggSpriteIndex, 0, icons.Count - 1);
        return icons[idx];
    }

    private static int IndexOfResource(IReadOnlyList<string> resources, string target)
    {
        for (var i = 0; i < resources.Count; i++)
        {
            if (string.Equals(resources[i], target, StringComparison.Ordinal))
                return i;
        }

        return -1;
    }

#if DEBUG
    private void GetDebugSimulationOverrides(
        out EasterEggTimeSlot? simSlot,
        out EasterEggHolidayKind? simHoliday,
        out EasterEggSpecialDateKind? simSpecial
    )
    {
        simSlot = debugSimulatedTimeSlot;
        simHoliday = debugSimulatedHoliday;
        simSpecial = debugSimulatedSpecialDate;
    }
#else
    private static void GetDebugSimulationOverrides(
        out EasterEggTimeSlot? simSlot,
        out EasterEggHolidayKind? simHoliday,
        out EasterEggSpecialDateKind? simSpecial
    )
    {
        simSlot = null;
        simHoliday = null;
        simSpecial = null;
    }
#endif

#if DEBUG
    private void RefreshActiveEasterEggForDebugSimulation()
    {
        if (GetActiveEasterEgg() is not { } egg || egg.Key == ThemeEasterEggs.PhrenapatesKey)
            return;

        if (egg.Key is ThemeEasterEggs.AliceKey or ThemeEasterEggs.AemeathKey)
            return;

        ResolveAndApplyGreeting(egg, interactionKey: null, avoidPrevious: false);
        ThemeEasterEggEffects.TriggerTagAppear(ref easterEggEffectState, egg.Key);
        if (activeEasterEggGreeting is not null)
            ResetEasterEggTagFadeTimer();
    }
#endif
}
