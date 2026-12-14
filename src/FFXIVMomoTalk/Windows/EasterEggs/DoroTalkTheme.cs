using static FFXIVMomoTalk.Windows.EasterEggLocalizedText;

namespace FFXIVMomoTalk.Windows.EasterEggs;

internal static class DoroTalkTheme
{
    public static ThemeEasterEggGreetingsProfile Profile { get; } =
        new(
            Key: ThemeEasterEggs.DoroKey,
            DefaultPool:
            [
                new(
                    Localized("Doro~", "どろ～", "Doro～", "Doro～"),
                    Localized(
                        "Human, have an orange!",
                        "にんげん、みかんどうぞ！",
                        "人，来颗欧润吉！",
                        "人，來顆歐潤吉！"
                    )
                ),
                new(
                    Localized(
                        "Spacing out, human?",
                        "にんげん、ぼーっとしてる？",
                        "人，你在发呆吗？",
                        "人，你在發呆嗎？"
                    ),
                    Localized(
                        "Doro is watching you.",
                        "どろはここで見ているよ。",
                        "Doro 在这里看着你哦。",
                        "Doro 在這裡看著你哦。"
                    )
                ),
            ],
            TimeSlots: new Dictionary<EasterEggTimeSlot, IReadOnlyList<EasterEggGreetingLine>>
            {
                [EasterEggTimeSlot.LateNight] =
                [
                    new(
                        Localized(
                            "Still awake, human?",
                            "にんげん、まだ起きてるの？",
                            "人，怎么还不睡？",
                            "人，怎麼還不睡？"
                        ),
                        Localized(
                            "Stay up too late and you'll turn into Doro! Go to sleep!",
                            "夜ふかしするとどろになっちゃうよ！早く寝なよ！",
                            "再熬夜会变成 Doro 哦！快去睡觉吧！",
                            "再熬夜會變成 Doro 哦！快去睡覺吧！"
                        )
                    ),
                ],
            }
        );
}
