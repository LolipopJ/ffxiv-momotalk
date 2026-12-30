using System.Globalization;

namespace FFXIVMomoTalk;

public sealed partial class Configuration
{
    private string? activeEasterEgg;
    private List<string> unlockedEasterEggs = [];
    private List<string> unseenEasterEggs = [];
    private Dictionary<string, string> easterEggHolidaySeenDates = new(StringComparer.Ordinal);

    public string? ActiveEasterEgg
    {
        get => activeEasterEgg;
        set => activeEasterEgg = FFXIVMomoTalk.Windows.ThemeEasterEggs.NormalizeKey(value);
    }

    public List<string> UnlockedEasterEggs
    {
        get => unlockedEasterEggs;
        set
        {
            unlockedEasterEggs = [];
            if (value is null)
                return;

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in value)
            {
                if (
                    FFXIVMomoTalk.Windows.ThemeEasterEggs.Find(item) is { AlwaysUnlocked: false } egg
                    && seen.Add(egg.Key)
                )
                    unlockedEasterEggs.Add(egg.Key);
            }
        }
    }

    public List<string> UnseenEasterEggs
    {
        get => unseenEasterEggs;
        set
        {
            unseenEasterEggs = [];
            if (value is null)
                return;

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in value)
            {
                if (
                    FFXIVMomoTalk.Windows.ThemeEasterEggs.Find(item) is { AlwaysUnlocked: false } egg
                    && seen.Add(egg.Key)
                )
                    unseenEasterEggs.Add(egg.Key);
            }
        }
    }

    public Dictionary<string, string> EasterEggHolidaySeenDates
    {
        get => easterEggHolidaySeenDates;
        set
        {
            easterEggHolidaySeenDates = new Dictionary<string, string>(StringComparer.Ordinal);
            if (value is null)
                return;

            foreach (var (rawKey, rawDate) in value)
            {
                if (
                    FFXIVMomoTalk.Windows.ThemeEasterEggs.NormalizeKey(rawKey) is { } key
                    && DateOnly.TryParseExact(
                        rawDate,
                        "yyyy-MM-dd",
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out var date
                    )
                )
                {
                    easterEggHolidaySeenDates[key] = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                }
            }
        }
    }

    internal bool IsEasterEggUnlocked(string key) =>
        FFXIVMomoTalk.Windows.ThemeEasterEggs.Find(key) is { } egg
        && (egg.AlwaysUnlocked || unlockedEasterEggs.Contains(egg.Key));

    internal bool IsEasterEggUnseen(string key) =>
        FFXIVMomoTalk.Windows.ThemeEasterEggs.Find(key) is { AlwaysUnlocked: false } egg
        && unlockedEasterEggs.Contains(egg.Key)
        && unseenEasterEggs.Contains(egg.Key);

    internal bool MarkEasterEggSeen(string key) =>
        FFXIVMomoTalk.Windows.ThemeEasterEggs.NormalizeKey(key) is { } normalized
        && unseenEasterEggs.Remove(normalized);

    internal bool UnlockEasterEgg(string key)
    {
        if (FFXIVMomoTalk.Windows.ThemeEasterEggs.Find(key) is not { } egg)
            return false;

        var changed = false;
        if (!egg.AlwaysUnlocked && !unlockedEasterEggs.Contains(egg.Key))
        {
            unlockedEasterEggs.Add(egg.Key);
            if (!unseenEasterEggs.Contains(egg.Key))
                unseenEasterEggs.Add(egg.Key);
            changed = true;
        }

        foreach (var companionKey in egg.CompanionUnlockKeys)
        {
            if (
                FFXIVMomoTalk.Windows.ThemeEasterEggs.Find(companionKey) is { AlwaysUnlocked: false } companion
                && !unlockedEasterEggs.Contains(companion.Key)
            )
            {
                unlockedEasterEggs.Add(companion.Key);
                if (!unseenEasterEggs.Contains(companion.Key))
                    unseenEasterEggs.Add(companion.Key);
                changed = true;
            }
        }

        return changed;
    }

    internal void ClearUnlockedEasterEggs()
    {
        unlockedEasterEggs.Clear();
        unseenEasterEggs.Clear();
        activeEasterEgg = null;
    }

    private void PruneUnseenEasterEggs() => unseenEasterEggs.RemoveAll(key => !unlockedEasterEggs.Contains(key));

    internal bool HasSeenHolidayOrSpecialToday(string? key, DateOnly today)
    {
        if (FFXIVMomoTalk.Windows.ThemeEasterEggs.NormalizeKey(key) is not { } normalized)
            return false;

        if (!easterEggHolidaySeenDates.TryGetValue(normalized, out var recorded))
            return false;

        return string.Equals(
            recorded,
            today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            StringComparison.Ordinal
        );
    }

    internal bool MarkHolidayOrSpecialSeenToday(string? key, DateOnly today)
    {
        var changed = PruneExpiredEasterEggHolidayDates(today);
        if (FFXIVMomoTalk.Windows.ThemeEasterEggs.NormalizeKey(key) is not { } normalized)
            return changed;

        var todayText = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (
            easterEggHolidaySeenDates.TryGetValue(normalized, out var existing)
            && string.Equals(existing, todayText, StringComparison.Ordinal)
        )
        {
            return changed;
        }

        easterEggHolidaySeenDates[normalized] = todayText;
        return true;
    }

    internal bool PruneExpiredEasterEggHolidayDates(DateOnly today)
    {
        if (easterEggHolidaySeenDates.Count == 0)
            return false;

        var todayText = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        List<string>? toRemove = null;
        foreach (var (key, value) in easterEggHolidaySeenDates)
        {
            if (
                FFXIVMomoTalk.Windows.ThemeEasterEggs.NormalizeKey(key) is null
                || !string.Equals(value, todayText, StringComparison.Ordinal)
            )
            {
                (toRemove ??= []).Add(key);
            }
        }

        if (toRemove is null)
            return false;

        foreach (var key in toRemove)
            easterEggHolidaySeenDates.Remove(key);

        return true;
    }

    internal bool ClearEasterEggHolidaySeenDates()
    {
        if (easterEggHolidaySeenDates.Count == 0)
            return false;

        easterEggHolidaySeenDates.Clear();
        return true;
    }
}
