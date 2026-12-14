using static FFXIVMomoTalk.Windows.EasterEggLocalizedText;

namespace FFXIVMomoTalk.Windows.EasterEggs;

internal static class ElizabethTalkTheme
{
    public static ThemeEasterEggGreetingsProfile Profile { get; } =
        new(
            Key: ThemeEasterEggs.ElizabethKey,
            Holidays: new Dictionary<EasterEggHolidayKind, IReadOnlyList<EasterEggGreetingLine>>
            {
                [EasterEggHolidayKind.NewYear] = [new(Localized("Happy New Year", "あけおめ", "新年快乐", "新年快樂"))],
            }
        );
}
