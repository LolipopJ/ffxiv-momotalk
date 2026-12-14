using static FFXIVMomoTalk.Windows.EasterEggLocalizedText;

namespace FFXIVMomoTalk.Windows.EasterEggs;

internal static class KeiNp0241TalkTheme
{
    public static ThemeEasterEggGreetingsProfile Profile { get; } =
        new(
            Key: ThemeEasterEggs.KeiNp0241Key,
            Sprites: new Dictionary<string, IReadOnlyList<EasterEggGreetingLine>>(StringComparer.Ordinal)
            {
                ["NP0241_spr_04"] =
                [
                    new(
                        Localized(
                            "...Geez, you really are a handful.",
                            "本当にもう、手が焼けるんですから。",
                            "真是太让人操心了。",
                            "真是太讓人操心了。"
                        ),
                        Localized(
                            "Don't you dare make me do something weird.",
                            "はぁ……手間のかかることをさせないでくださいね。",
                            "哈啊……不要让我做这么麻烦的事啊。",
                            "哈啊……不要讓我做這麼麻煩的事啊。"
                        )
                    ),
                ],
                ["NP0241_spr_11"] =
                [
                    new(
                        Localized("...", "……。", "……", "……"),
                        Localized(
                            "That's rude. I'm not even angry.",
                            "……失礼ですね。別に怒っているわけじゃないです。",
                            "失礼了。我可不是在生气。",
                            "失禮了。我可不是在生氣。"
                        )
                    ),
                ],
                ["NP0241_spr_13"] =
                [
                    new(
                        Localized(
                            "I-Is this funny to you?!",
                            "何が楽しいんですか！？",
                            "有什么好玩的！？",
                            "有什麼好玩的！？"
                        ),
                        Localized(
                            "Geez! There's a time and place for everything!",
                            "寝言は時と場所を選んでください！",
                            "梦话请挑对时间和场合再说！",
                            "夢話請挑對時間和場合再說！"
                        )
                    ),
                ],
                ["NP0241_spr_17"] =
                [
                    new(
                        Static("先生を殺して私も死にます！！"),
                        Localized(
                            "Because this is all your fault!!",
                            "これも全部、あなたたちのせいですから！",
                            "这一切全都是你们的错！",
                            "這一切全都是你們的錯！"
                        )
                    ),
                ],
                ["NP0241_spr_21"] =
                [
                    new(
                        Localized("How pathetic.", "つまらないですね。", "好无聊。", "好無聊。"),
                        Localized(
                            "Fine, I get it. I'll do it.",
                            "分かりましたよ、やればいいのでしょう？",
                            "明白了，去做不就行了吗？",
                            "明白了，去做不就行了嗎？"
                        )
                    ),
                ],
            },
            TimeSlots: new Dictionary<EasterEggTimeSlot, IReadOnlyList<EasterEggGreetingLine>>
            {
                [EasterEggTimeSlot.Morning] =
                [
                    new(
                        Localized(
                            "Why are you patting my head?!",
                            "なんでいきなり撫でるんですか！？",
                            "干嘛突然摸我！？",
                            "幹嘛突然摸我！？"
                        ),
                        Localized(
                            "...I didn't tell you to stop, though...?",
                            "……やめて、とは言っていません。",
                            "……我也没说让您停下。",
                            "……我也沒說讓您停下。"
                        )
                    ),
                ],
                [EasterEggTimeSlot.Afternoon] =
                [
                    new(
                        Localized(
                            "Seriously, why do I...",
                            "はぁ……なぜ私が……。",
                            "哈啊……为什么是我……",
                            "哈啊……為什麼是我……"
                        ),
                        Localized(
                            "It had to be done...",
                            "やらなければならない、らしいので……。",
                            "听说是非做不可的样子……",
                            "聽說是非做不可的樣子……"
                        )
                    ),
                ],
                [EasterEggTimeSlot.Evening] =
                [
                    new(
                        Localized("As expected.", "当然の結果です。", "理所当然的结果。", "理所當然的結果。"),
                        Localized(
                            "Did you see that, Sensei? Hmph. You should thank me more, Sensei.",
                            "見ていましたよね、先生？ふん。もう少し私に感謝してください。",
                            "您刚才看着的吧，老师？哼，再多感谢我一点吧。",
                            "您剛才看著的吧，老師？哼，再多感謝我一點吧。"
                        )
                    ),
                ],
                [EasterEggTimeSlot.LateNight] =
                [
                    new(
                        Localized(
                            "Don't overwork yourself.",
                            "あまり無理はしないでくださいね。",
                            "请不要太勉强自己。",
                            "請不要太勉強自己。"
                        ),
                        Localized(
                            "Don't forget to rest when you can, Sensei. And to brush your teeth!",
                            "先生も休憩を忘れずに！あと歯磨きも！",
                            "老师也别忘了休息！还有刷牙！",
                            "老師也別忘了休息！還有刷牙！"
                        )
                    ),
                ],
            }
        );
}
