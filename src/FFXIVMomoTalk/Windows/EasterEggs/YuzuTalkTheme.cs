using static FFXIVMomoTalk.Windows.EasterEggLocalizedText;

namespace FFXIVMomoTalk.Windows.EasterEggs;

internal static class YuzuTalkTheme
{
    public static ThemeEasterEggGreetingsProfile Profile { get; } =
        new(Key: ThemeEasterEggs.YuzuSoftKey, DefaultPool: [new(Static("Ciallo～(∠・ω< )⌒☆"))]);
}
