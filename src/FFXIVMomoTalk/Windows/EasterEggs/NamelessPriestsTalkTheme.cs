using static FFXIVMomoTalk.Windows.EasterEggLocalizedText;

namespace FFXIVMomoTalk.Windows.EasterEggs;

internal static class NamelessPriestsTalkTheme
{
    public static ThemeEasterEggGreetingsProfile Profile { get; } =
        new(
            Key: ThemeEasterEggs.NamelessPriestsKey,
            DefaultPool:
            [
                new(
                    Localized("Incomprehensible.", "理解できぬ。", "无法理解。", "無法理解。"),
                    Localized(
                        "Incomprehensible—Incomprehensible—Incomprehensible—",
                        "理解できぬ――理解できぬ――理解できぬ――",
                        "无法理解——无法理解——无法理解——",
                        "無法理解——無法理解——無法理解——"
                    )
                ),
                new(Localized("Do not be arrogant——!!", "驕るな——！！", "休得狂妄——！！", "休得狂妄——！！")),
                new(
                    Localized(
                        "What does this mean?",
                        "つまり——何を意味する？",
                        "也就是说——意欲何为？",
                        "也就是說——意欲何為？"
                    ),
                    Localized(
                        "If that \"Chest\" is ours, there is no need to understand.",
                        "だが、あの『箱』を我々が所有できるのなら、理解する必要も無い。",
                        "但若那「箱子」归我等所有，便也无需理解。",
                        "但若那「箱子」歸我等所有，便也無需理解。"
                    )
                ),
                new(
                    Localized(
                        "You will regret this——!",
                        "未来永劫後悔するだろう——！",
                        "汝必将追悔莫及——！",
                        "汝必將追悔莫及——！"
                    ),
                    Localized(
                        "You shall regret that choice for all eternity——!",
                        "貴様はその選択を、未来永劫後悔することになるだろう——！",
                        "汝必将为这一选择，永生永世追悔莫及——！",
                        "汝必將為這一選擇，永生永世追悔莫及——！"
                    )
                ),
            ]
        );
}
