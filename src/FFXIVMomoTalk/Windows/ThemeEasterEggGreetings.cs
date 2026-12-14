using System.Globalization;
using FFXIVMomoTalk.Windows.EasterEggs;

namespace FFXIVMomoTalk.Windows;

internal enum EasterEggTimeSlot
{
    Morning,
    Afternoon,
    Evening,
    LateNight,
}

internal enum EasterEggHolidayKind
{
    None,
    NewYear,
    LunarNewYear,
    Valentines,
    AprilFools,
    Halloween,
    Christmas,
}

internal enum EasterEggSpecialDateKind
{
    None,
    MonthBoundary,
    SchaleAnniversary,
}

internal readonly record struct EasterEggLocalizedText
{
    public string? StaticText { get; }
    public string En { get; }
    public string Ja { get; }
    public string ZhHans { get; }
    public string ZhHant { get; }

    public bool IsStatic => StaticText is not null;

    private EasterEggLocalizedText(string staticText)
    {
        StaticText = staticText;
        En = string.Empty;
        Ja = string.Empty;
        ZhHans = string.Empty;
        ZhHant = string.Empty;
    }

    private EasterEggLocalizedText(string en, string ja, string zhHans, string zhHant)
    {
        StaticText = null;
        En = en;
        Ja = ja;
        ZhHans = zhHans;
        ZhHant = zhHant;
    }

    public static EasterEggLocalizedText Static(string text) => new(text);

    public static EasterEggLocalizedText Localized(string en, string ja, string zhHans, string zhHant) =>
        new(en, ja, zhHans, zhHant);

    public string Resolve(CultureInfo? culture = null)
    {
        if (StaticText is not null)
            return StaticText;

        var name = (culture ?? Loc.Culture).Name;
        if (
            string.Equals(name, "zh-Hant", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("zh-Hant-", StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, "zh-TW", StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, "zh-HK", StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, "zh-MO", StringComparison.OrdinalIgnoreCase)
        )
        {
            return ZhHant;
        }

        if (
            string.Equals(name, "zh-Hans", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
        )
        {
            return ZhHans;
        }

        if (name.StartsWith("ja", StringComparison.OrdinalIgnoreCase))
            return Ja;

        return En;
    }

    public IEnumerable<string> EnumerateGlyphSources()
    {
        if (StaticText is not null)
        {
            yield return StaticText;
            yield break;
        }

        yield return ZhHans;
        yield return ZhHant;
    }
}

internal sealed record EasterEggGreetingLine(EasterEggLocalizedText Tag, EasterEggLocalizedText? Tooltip = null);

internal sealed record ThemeEasterEggGreetingsProfile(
    string Key,
    IReadOnlyDictionary<string, IReadOnlyList<EasterEggGreetingLine>>? Sprites = null,
    IReadOnlyList<EasterEggGreetingLine>? DefaultPool = null,
    IReadOnlyDictionary<EasterEggTimeSlot, IReadOnlyList<EasterEggGreetingLine>>? TimeSlots = null,
    IReadOnlyDictionary<EasterEggHolidayKind, IReadOnlyList<EasterEggGreetingLine>>? Holidays = null,
    IReadOnlyDictionary<EasterEggSpecialDateKind, IReadOnlyList<EasterEggGreetingLine>>? SpecialDates = null,
    IReadOnlyDictionary<string, IReadOnlyList<EasterEggGreetingLine>>? Interactions = null
);

internal readonly record struct EasterEggGreetingResolution(
    EasterEggGreetingLine? Line,
    bool TriggeredFirstHolidayOrSpecialToday,
    bool UsedHolidayOrSpecial
);

internal static class ThemeEasterEggGreetings
{
    public const double RepeatHolidayOrSpecialChance = 0.35;
    public const double LateNightSlotChance = 0.45;
    public const double NormalTimeSlotChance = 0.28;
    public const double AronaRainbowChance = 0.05;
    public const string TickleInteractionKey = "tickle";
    public const string GachaRainbowInteractionKey = "gachaRainbow";

    private static readonly ChineseLunisolarCalendar LunarCalendar = new();

    public static IReadOnlyDictionary<string, ThemeEasterEggGreetingsProfile> Profiles { get; } =
        new ThemeEasterEggGreetingsProfile[]
        {
            AronaTalkTheme.Profile,
            PlanaTalkTheme.Profile,
            KeiNp0241TalkTheme.Profile,
            KeiNp0269TalkTheme.Profile,
            YuukaTalkTheme.Profile,
            DoroTalkTheme.Profile,
            ElizabethTalkTheme.Profile,
            PhoebeTalkTheme.Profile,
            YuzuTalkTheme.Profile,
            PhrenapatesTalkTheme.Profile,
            NamelessPriestsTalkTheme.Profile,
        }.ToDictionary(profile => profile.Key, StringComparer.OrdinalIgnoreCase);

    public static EasterEggTimeSlot GetTimeSlot(DateTime localNow) =>
        localNow.Hour switch
        {
            >= 5 and <= 11 => EasterEggTimeSlot.Morning,
            >= 12 and <= 17 => EasterEggTimeSlot.Afternoon,
            >= 18 and <= 22 => EasterEggTimeSlot.Evening,
            _ => EasterEggTimeSlot.LateNight,
        };

    public static IReadOnlyList<EasterEggHolidayKind> GetMatchingHolidays(DateTime localDate)
    {
        var matches = new List<EasterEggHolidayKind>(2);

        switch ((localDate.Month, localDate.Day))
        {
            case (1, 1):
                matches.Add(EasterEggHolidayKind.NewYear);
                break;
            case (2, 14):
                matches.Add(EasterEggHolidayKind.Valentines);
                break;
            case (4, 1):
                matches.Add(EasterEggHolidayKind.AprilFools);
                break;
            case (10, 31):
                matches.Add(EasterEggHolidayKind.Halloween);
                break;
            case (12, 25):
                matches.Add(EasterEggHolidayKind.Christmas);
                break;
        }

        var dateOnly = localDate.Date;
        if (dateOnly >= LunarCalendar.MinSupportedDateTime.Date && dateOnly <= LunarCalendar.MaxSupportedDateTime.Date)
        {
            var lunarYear = LunarCalendar.GetYear(dateOnly);
            var lunarMonth = LunarCalendar.GetMonth(dateOnly);
            var lunarDay = LunarCalendar.GetDayOfMonth(dateOnly);
            var leapMonth = LunarCalendar.GetLeapMonth(lunarYear);
            if (lunarMonth == 1 && lunarDay == 1 && leapMonth != 1)
                matches.Add(EasterEggHolidayKind.LunarNewYear);
        }

        return matches;
    }

    public static EasterEggHolidayKind GetHoliday(DateTime localDate)
    {
        var matches = GetMatchingHolidays(localDate);
        return matches.Count > 0 ? matches[0] : EasterEggHolidayKind.None;
    }

    public static EasterEggSpecialDateKind GetSpecialDate(string? eggKey, DateTime localDate)
    {
        var normalized = ThemeEasterEggs.NormalizeKey(eggKey);
        if (normalized == ThemeEasterEggs.YuukaKey)
        {
            var daysInMonth = DateTime.DaysInMonth(localDate.Year, localDate.Month);
            if (localDate.Day == 1 || localDate.Day == daysInMonth)
                return EasterEggSpecialDateKind.MonthBoundary;
        }
        else if (
            normalized is ThemeEasterEggs.AronaKey or ThemeEasterEggs.PlanaKey
            && localDate.Month == 2
            && localDate.Day == 4
        )
        {
            return EasterEggSpecialDateKind.SchaleAnniversary;
        }

        return EasterEggSpecialDateKind.None;
    }

    public static string? GetSpriteStem(string? resourceName)
    {
        if (string.IsNullOrWhiteSpace(resourceName))
            return null;

        var span = resourceName.AsSpan().Trim();
        var bonusIndex = span.LastIndexOf(".bonus.", StringComparison.OrdinalIgnoreCase);
        if (bonusIndex >= 0)
            span = span[(bonusIndex + ".bonus.".Length)..];

        var lastDot = span.LastIndexOf('.');
        if (lastDot > 0)
            span = span[..lastDot];

        return span.IsEmpty ? null : span.ToString();
    }

    public static EasterEggGreetingResolution Resolve(
        string? eggKey,
        string? spriteResourceName,
        DateTime localNow,
        bool hasSeenHolidayOrSpecialToday,
        Random random,
        EasterEggGreetingLine? previousLine = null,
        EasterEggTimeSlot? simulatedTimeSlot = null,
        EasterEggHolidayKind? simulatedHoliday = null,
        EasterEggSpecialDateKind? simulatedSpecialDate = null,
        string? interactionKey = null,
        bool forceSimulatedTimeSlot = false
    )
    {
        var normalized = ThemeEasterEggs.NormalizeKey(eggKey);
        if (normalized is null || normalized == ThemeEasterEggs.PhrenapatesKey)
            return default;

        if (normalized == ThemeEasterEggs.AliceKey)
            return new EasterEggGreetingResolution(AliceTalkTheme.DefaultGreeting, false, false);

        if (normalized == ThemeEasterEggs.AemeathKey)
            return new EasterEggGreetingResolution(AemeathIdleTheme.DefaultGreeting, false, false);

        if (!Profiles.TryGetValue(normalized, out var profile))
            return default;

        if (
            !string.IsNullOrEmpty(interactionKey)
            && profile.Interactions is { } interactions
            && interactions.TryGetValue(interactionKey, out var interactionPool)
            && interactionPool.Count > 0
        )
        {
            return new EasterEggGreetingResolution(PickLine(interactionPool, random, previousLine), false, false);
        }

        if (profile.Holidays is { Count: > 0 } holidays)
        {
            IReadOnlyList<EasterEggGreetingLine>? matchedHolidayPool = null;
            if (simulatedHoliday is { } simHoliday)
            {
                if (simHoliday != EasterEggHolidayKind.None)
                    holidays.TryGetValue(simHoliday, out matchedHolidayPool);
            }
            else if (simulatedSpecialDate is null or EasterEggSpecialDateKind.None)
            {
                foreach (var holiday in GetMatchingHolidays(localNow))
                {
                    if (holidays.TryGetValue(holiday, out matchedHolidayPool) && matchedHolidayPool.Count > 0)
                        break;

                    matchedHolidayPool = null;
                }
            }

            if (matchedHolidayPool is { Count: > 0 })
            {
                if (!hasSeenHolidayOrSpecialToday)
                {
                    return new EasterEggGreetingResolution(
                        PickLine(matchedHolidayPool, random, previousLine),
                        TriggeredFirstHolidayOrSpecialToday: true,
                        UsedHolidayOrSpecial: true
                    );
                }

                if (random.NextDouble() < RepeatHolidayOrSpecialChance)
                {
                    return new EasterEggGreetingResolution(
                        PickLine(matchedHolidayPool, random, previousLine),
                        TriggeredFirstHolidayOrSpecialToday: false,
                        UsedHolidayOrSpecial: true
                    );
                }
            }
        }

        if (profile.SpecialDates is { Count: > 0 } specialDates)
        {
            var activeSpecial = simulatedSpecialDate is { } simSpecial
                ? simSpecial
                : (
                    simulatedHoliday is null or EasterEggHolidayKind.None
                        ? GetSpecialDate(normalized, localNow)
                        : EasterEggSpecialDateKind.None
                );

            if (
                activeSpecial != EasterEggSpecialDateKind.None
                && specialDates.TryGetValue(activeSpecial, out var specialPool)
                && specialPool.Count > 0
            )
            {
                if (!hasSeenHolidayOrSpecialToday)
                {
                    return new EasterEggGreetingResolution(
                        PickLine(specialPool, random, previousLine),
                        TriggeredFirstHolidayOrSpecialToday: true,
                        UsedHolidayOrSpecial: true
                    );
                }

                if (random.NextDouble() < RepeatHolidayOrSpecialChance)
                {
                    return new EasterEggGreetingResolution(
                        PickLine(specialPool, random, previousLine),
                        TriggeredFirstHolidayOrSpecialToday: false,
                        UsedHolidayOrSpecial: true
                    );
                }
            }
        }

        if (profile.TimeSlots is { Count: > 0 } timeSlots)
        {
            var slot = simulatedTimeSlot ?? GetTimeSlot(localNow);
            if (timeSlots.TryGetValue(slot, out var slotPool) && slotPool.Count > 0)
            {
                var chance =
                    forceSimulatedTimeSlot && simulatedTimeSlot.HasValue
                        ? 1.0
                        : (slot == EasterEggTimeSlot.LateNight ? LateNightSlotChance : NormalTimeSlotChance);
                if (chance >= 1.0 || random.NextDouble() < chance)
                {
                    return new EasterEggGreetingResolution(PickLine(slotPool, random, previousLine), false, false);
                }
            }
        }

        var stem = GetSpriteStem(spriteResourceName);
        if (
            stem is not null
            && profile.Sprites is { Count: > 0 } sprites
            && sprites.TryGetValue(stem, out var spritePool)
            && spritePool.Count > 0
        )
        {
            return new EasterEggGreetingResolution(PickLine(spritePool, random, previousLine), false, false);
        }

        if (profile.DefaultPool is { Count: > 0 } defaultPool)
            return new EasterEggGreetingResolution(PickLine(defaultPool, random, previousLine), false, false);

        return default;
    }

    public static string ResolveStaticTag(string? eggKey, CultureInfo? culture = null)
    {
        var resolution = Resolve(
            eggKey,
            spriteResourceName: null,
            localNow: new DateTime(2026, 6, 15, 14, 0, 0),
            hasSeenHolidayOrSpecialToday: true,
            random: new AlwaysFailRollRandom()
        );
        return resolution.Line?.Tag.Resolve(culture) ?? string.Empty;
    }

    public static bool HasAnyLines(string? eggKey)
    {
        var normalized = ThemeEasterEggs.NormalizeKey(eggKey);
        if (normalized is null || normalized == ThemeEasterEggs.PhrenapatesKey)
            return false;

        if (normalized is ThemeEasterEggs.AliceKey or ThemeEasterEggs.AemeathKey)
            return true;

        if (!Profiles.TryGetValue(normalized, out var profile))
            return false;

        return EnumerateProfileLines(profile).Any();
    }

    public static IEnumerable<EasterEggLocalizedText> EnumerateAllLocalizedTexts()
    {
        yield return AliceTalkTheme.DefaultGreeting.Tag;
        if (AliceTalkTheme.DefaultGreeting.Tooltip is { } aliceTip)
            yield return aliceTip;

        foreach (var internalLocalized in AliceTalkTheme.EnumerateInternalLocalizedTexts())
            yield return internalLocalized;

        yield return AemeathIdleTheme.DefaultGreeting.Tag;
        if (AemeathIdleTheme.DefaultGreeting.Tooltip is { } aemeathTip)
            yield return aemeathTip;

        foreach (var profile in Profiles.Values)
        {
            foreach (var line in EnumerateProfileLines(profile))
            {
                yield return line.Tag;
                if (line.Tooltip is { } tip)
                    yield return tip;
            }
        }
    }

    public static IEnumerable<string> EnumerateChineseGlyphSources()
    {
        foreach (var localized in EnumerateAllLocalizedTexts())
        {
            foreach (var source in localized.EnumerateGlyphSources())
                yield return source;
        }
    }

    private static IEnumerable<EasterEggGreetingLine> EnumerateProfileLines(ThemeEasterEggGreetingsProfile profile)
    {
        if (profile.Sprites is not null)
        {
            foreach (var list in profile.Sprites.Values)
            {
                foreach (var line in list)
                    yield return line;
            }
        }

        if (profile.DefaultPool is not null)
        {
            foreach (var line in profile.DefaultPool)
                yield return line;
        }

        if (profile.TimeSlots is not null)
        {
            foreach (var list in profile.TimeSlots.Values)
            {
                foreach (var line in list)
                    yield return line;
            }
        }

        if (profile.Holidays is not null)
        {
            foreach (var list in profile.Holidays.Values)
            {
                foreach (var line in list)
                    yield return line;
            }
        }

        if (profile.SpecialDates is not null)
        {
            foreach (var list in profile.SpecialDates.Values)
            {
                foreach (var line in list)
                    yield return line;
            }
        }

        if (profile.Interactions is not null)
        {
            foreach (var list in profile.Interactions.Values)
            {
                foreach (var line in list)
                    yield return line;
            }
        }
    }

    private static EasterEggGreetingLine PickLine(
        IReadOnlyList<EasterEggGreetingLine> pool,
        Random random,
        EasterEggGreetingLine? previousLine
    )
    {
        if (pool.Count == 1)
            return pool[0];

        if (previousLine is not null)
        {
            var prevIdx = -1;
            for (var i = 0; i < pool.Count; i++)
            {
                if (Equals(pool[i], previousLine))
                {
                    prevIdx = i;
                    break;
                }
            }

            if (prevIdx >= 0)
            {
                var next = random.Next(pool.Count - 1);
                return pool[next >= prevIdx ? next + 1 : next];
            }
        }

        return pool[random.Next(pool.Count)];
    }

    private sealed class AlwaysFailRollRandom : Random
    {
        public override double NextDouble() => 0.999999;

        public override int Next(int maxValue) => 0;
    }
}
