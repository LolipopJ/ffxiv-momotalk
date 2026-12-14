using static FFXIVMomoTalk.Windows.EasterEggLocalizedText;

namespace FFXIVMomoTalk.Windows.EasterEggs;

internal static class PhoebeTalkTheme
{
    public static ThemeEasterEggGreetingsProfile Profile { get; } =
        new(Key: ThemeEasterEggs.PhoebeKey, DefaultPool: [new(Static("菲比啾比"))]);
}
