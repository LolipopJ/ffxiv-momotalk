using static FFXIVMomoTalk.Windows.EasterEggLocalizedText;

namespace FFXIVMomoTalk.Windows.EasterEggs;

internal static class AronaTalkTheme
{
    public static ThemeEasterEggGreetingsProfile Profile { get; } =
        new(
            Key: ThemeEasterEggs.AronaKey,
            Sprites: new Dictionary<string, IReadOnlyList<EasterEggGreetingLine>>(StringComparer.Ordinal)
            {
                ["arona_spr_00"] =
                [
                    new(
                        Localized("Welcome, Sensei.", "おかえりなさい、先生。", "欢迎回来，老师。", "歡迎回來，老師。"),
                        Localized(
                            "I've been waiting for you!",
                            "お待ちしておりました！",
                            "我已经等您好久了！",
                            "我已經等您好久了！"
                        )
                    ),
                ],
                ["arona_spr_02"] =
                [
                    new(
                        Localized(
                            "What will today bring? ♪",
                            "今日はまたっ、どんなことがっ♬",
                            "今天又会有什么呢♪",
                            "今天又會有什麼呢♪"
                        ),
                        Localized(
                            "Oh, I wonder what today will bring! ♬",
                            "今日はまたっ、どんなことがっ♬待ってるのかな～♪",
                            "今天又会有什么样的事在等着我们呢～♪",
                            "今天又會有什麼樣的事在等著我們呢～♪"
                        )
                    ),
                ],
                ["arona_spr_04"] =
                [
                    new(
                        Localized(
                            "Me? Doze off? Never... Zzz.",
                            "居眠りしているわけではないですよぉ…むにゃ。",
                            "才不是在打瞌睡哦…唔嗯。",
                            "才不是在打瞌睡哦…唔嗯。"
                        )
                    ),
                ],
                ["arona_spr_08"] =
                [
                    new(
                        Localized(
                            "Oh... That's a lot of work.",
                            "うわぁ…。ものすごい量の仕事ですね。",
                            "哇啊…工作量好惊人。",
                            "哇啊…工作量好驚人。"
                        ),
                        Localized(
                            "Here's everything on your docket. Adults have it rough, huh?",
                            "解決していただかねばならないお仕事がたくさんです。大人って大変ですね。",
                            "有好多必须解决的工作呢。大人真辛苦啊。",
                            "有好多必須解決的工作呢。大人真辛苦啊。"
                        )
                    ),
                ],
                ["arona_spr_12"] =
                [
                    new(
                        Localized(
                            "Keep it up, Sensei!",
                            "先生！頑張ってください！",
                            "老师！请加油！",
                            "老師！請加油！"
                        ),
                        Localized(
                            "Pick a task. I'll back you up!",
                            "私が隣で手伝います！",
                            "我会留在老师身边帮忙的！",
                            "我會留在老師身邊幫忙的！"
                        )
                    ),
                ],
                ["arona_spr_13"] =
                [
                    new(
                        Localized("Lalala! ♪", "ランララン、ララ～ン♪", "啦啦啦～♪", "啦啦啦～♪"),
                        Localized(
                            "Another day means another clear sky.",
                            "うん、よし！今日も良い天気ですね。",
                            "嗯，好！今天也是个好天气呢。",
                            "嗯，好！今天也是個好天氣呢。"
                        )
                    ),
                ],
                ["arona_spr_21"] =
                [
                    new(
                        Localized(
                            "Zzz. Strawberry milk... Heeheehee.",
                            "むにゃ、イチゴミルクは…うひひ。",
                            "唔嗯、草莓牛奶…嘿嘿。",
                            "唔嗯、草莓牛奶…嘿嘿。"
                        ),
                        Localized(
                            "Eat all that? No, I couldn't...",
                            "そんなに食べられません……。",
                            "吃不下那么多啦……",
                            "吃不下那麼多啦……"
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
                            "Let's get to work!",
                            "さあ、お仕事を始める時間です！",
                            "该开始工作了！",
                            "該開始工作了！"
                        ),
                        Localized(
                            "Any task you want to do in particular, Sensei?",
                            "どのお仕事から始めますか、先生？",
                            "老师，要从哪项工作开始呢？",
                            "老師，要從哪項工作開始呢？"
                        )
                    ),
                ],
                [EasterEggTimeSlot.Afternoon] =
                [
                    new(
                        Localized(
                            "Another clear sky today.",
                            "今日も良い天気ですね。",
                            "今天也是好天气呢。",
                            "今天也是好天氣呢。"
                        ),
                        Localized(
                            "I wonder what's out there...",
                            "遥か空の向こうには、何があるんだろう…。",
                            "遥远天空的彼方，会有什么呢……",
                            "遙遠天空的彼方，會有什麼呢……"
                        )
                    ),
                ],
                [EasterEggTimeSlot.Evening] =
                [
                    new(
                        Localized(
                            "Good work today, Sensei! ♪",
                            "先生、今日もお疲れさまです♪",
                            "老师，今天也辛苦了♪",
                            "老師，今天也辛苦了♪"
                        ),
                        Localized(
                            "Would you like to look back on our memories together?",
                            "一緒にこれまでの思い出を振り返ってみませんか？",
                            "要不要一起回顾一下至今为止的回忆呢？",
                            "要不要一起回顧一下至今為止的回憶呢？"
                        )
                    ),
                ],
                [EasterEggTimeSlot.LateNight] =
                [
                    new(
                        Localized(
                            "Take care of your health!",
                            "先生の健康が心配です！",
                            "很担心老师的身体！",
                            "很擔心老師的身體！"
                        ),
                        Localized(
                            "Take care of your health too. It's gotta take priority!",
                            "たまには身体のことも考えないと、先生の健康が心配です！",
                            "偶尔也要顾及一下身体才行，我很担心老师的身体！",
                            "偶爾也要顧及一下身體才行，我很擔心老師的身體！"
                        )
                    ),
                ],
            },
            Holidays: new Dictionary<EasterEggHolidayKind, IReadOnlyList<EasterEggGreetingLine>>
            {
                [EasterEggHolidayKind.NewYear] =
                [
                    new(
                        Localized(
                            "Happy New Year, Sensei! ♪",
                            "あけましておめでとうございます！先生♪",
                            "新年快乐，老师♪",
                            "新年快樂，老師♪"
                        ),
                        Localized(
                            "Let me be the first to greet you this year too!",
                            "今年も私からご挨拶させてください！",
                            "今年也请让我先向您拜年吧！",
                            "今年也請讓我先向您拜年吧！"
                        )
                    ),
                ],
                [EasterEggHolidayKind.Valentines] =
                [
                    new(
                        Localized(
                            "Valentine's chocolate from Arona!",
                            "アロナからのバレンタインチョコです！",
                            "阿洛娜的情人节巧克力！",
                            "阿洛娜的情人節巧克力！"
                        )
                    ),
                ],
                [EasterEggHolidayKind.Halloween] =
                [
                    new(
                        Localized("Trick or treat!", "トリック・オア・トリート！", "不给糖就捣蛋！", "不給糖就搗蛋！"),
                        Localized(
                            "I'm going to play a prank on you! Oh, first, here's a present for you, Sensei!",
                            "いたずらしちゃいますよ〜！あ、その前にこちら、先生へのプレゼントです！",
                            "我要捣蛋咯～！啊，在这之前，这是给老师的礼物！",
                            "我要搗蛋咯～！啊，在這之前，這是給老師的禮物！"
                        )
                    ),
                ],
                [EasterEggHolidayKind.Christmas] =
                [
                    new(
                        Localized("Merry Christmas!", "メリークリスマス！", "圣诞快乐！", "聖誕快樂！"),
                        Localized(
                            "I've prepared a present just for you!",
                            "プレゼントもちゃーんと用意しましたよ！",
                            "礼物也好好地准备好了哦！",
                            "禮物也好好地準備好了哦！"
                        )
                    ),
                ],
            },
            SpecialDates: new Dictionary<EasterEggSpecialDateKind, IReadOnlyList<EasterEggGreetingLine>>
            {
                [EasterEggSpecialDateKind.SchaleAnniversary] =
                [
                    new(
                        Localized(
                            "Surprise! It's our special day!",
                            "特別な日を記念し、プレゼントを用意しました！",
                            "准备了纪念日的礼物！",
                            "準備了紀念日的禮物！"
                        ),
                        Localized(
                            "This way! Let us always stand together, Sensei!",
                            "こちらをどうぞ！これからもずっと一緒ですよ、先生！",
                            "请收下！今后也一直在一起哦，老师！",
                            "請收下！今後也一直在一起哦，老師！"
                        )
                    ),
                ],
            },
            Interactions: new Dictionary<string, IReadOnlyList<EasterEggGreetingLine>>(StringComparer.Ordinal)
            {
                [ThemeEasterEggGreetings.GachaRainbowInteractionKey] =
                [
                    new(
                        Localized(
                            "A special gift for you!",
                            "特別なプレゼントです！",
                            "这是特别的礼物哦！",
                            "這是特別的禮物哦！"
                        ),
                        Localized(
                            "I hope you like it!",
                            "気に入っていただけたら嬉しいです！",
                            "您能喜欢的话我会很开心的！",
                            "您能喜歡的話我會很開心的！"
                        )
                    ),
                ],
            }
        );
}
