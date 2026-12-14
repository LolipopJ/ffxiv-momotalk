using static FFXIVMomoTalk.Windows.EasterEggLocalizedText;

namespace FFXIVMomoTalk.Windows.EasterEggs;

internal static class YuukaTalkTheme
{
    public static ThemeEasterEggGreetingsProfile Profile { get; } =
        new(
            Key: ThemeEasterEggs.YuukaKey,
            DefaultPool:
            [
                new(
                    Static("100 KG"),
                    Localized(
                        "Um, Sensei? Could you stop poking my stomach...? If you call me fat, I'll get seriously mad.",
                        "あの、先生？お腹周り、つつくの、やめてくれませんか…？…太ったとか言ったら、本気で怒りますからね。",
                        "那个，老师？能别戳我肚子附近吗…？敢说我胖了的话，我真的会生气的。",
                        "那個，老師？能別戳我肚子附近嗎…？敢說我胖了的話，我真的會生氣的。"
                    )
                ),
                new(
                    Localized("Sensei!", "せ～ん～せ～い～。", "老——师——。", "老——師——。"),
                    Localized(
                        "I need you to work harder!",
                        "もう少し頑張ってください！",
                        "请再稍微努力一点吧！",
                        "請再稍微努力一點吧！"
                    )
                ),
                new(
                    Localized(
                        "I have 34 tips for you.",
                        "言いたいことが34個あります。",
                        "我有 34 件事要说。",
                        "我有 34 件事要說。"
                    ),
                    Localized(
                        "(...Though one of them isn't quite like the others.)",
                        "（…そのうちの一つは特別な言葉だけど）",
                        "（……虽然其中有一句是特别的话）",
                        "（……雖然其中有一句是特別的話）"
                    )
                ),
                new(
                    Localized(
                        "As calculated, perfect.",
                        "計算通り。完璧～。",
                        "全在计算之中，完美～！",
                        "全在計算之中，完美～！"
                    ),
                    Localized(
                        "Was I lucky? No, it was calculated.",
                        "運がよかった？いいえ。計算通りです。",
                        "运气好？不，全在计算之中。",
                        "運氣好？不，全在計算之中。"
                    )
                ),
                new(
                    Localized(
                        "We'll go bankrupt at this rate...",
                        "このままだと破産する…。",
                        "再这样下去要破产了…",
                        "再這樣下去要破產了…"
                    ),
                    Localized(
                        "We must cut down on spending.",
                        "出費を減らさないと…。",
                        "必须削减开支才行……",
                        "必須削減開支才行……"
                    )
                ),
            ],
            TimeSlots: new Dictionary<EasterEggTimeSlot, IReadOnlyList<EasterEggGreetingLine>>
            {
                [EasterEggTimeSlot.Morning] =
                [
                    new(
                        Localized(
                            "Plan an objective first.",
                            "まず目標と方向性を策定してください。",
                            "先定下今日目标吧。",
                            "先定下今日目標吧。"
                        ),
                        Localized(
                            "Sensei. Please plan an objective and course of action before you proceed. I'll do everything I can to assist you.",
                            "業務を始める前にまず、これからの目標と方向性を策定してください。今日も全力でアシストしますね。",
                            "老师，开始业务前请先制定接下来的目标和方向。今天我也会全力协助您的。",
                            "老師，開始業務前請先制定接下來的目標和方向。今天我也會全力協助您的。"
                        )
                    ),
                ],
                [EasterEggTimeSlot.Afternoon] =
                [
                    new(
                        Localized(
                            "Need a short break?",
                            "少し休んでいきますか？",
                            "要稍微休息一下吗？",
                            "要稍微休息一下嗎？"
                        ),
                        Localized(
                            "We have approximately 1,890 seconds to spare. Use them wisely.",
                            "私も、約1890秒くらいの余裕はありますから。",
                            "我也正好有大约 1890 秒的空余时间。",
                            "我也正好有大約 1890 秒的空餘時間。"
                        )
                    ),
                ],
                [EasterEggTimeSlot.Evening] =
                [
                    new(
                        Localized("Getting enough rest?", "しっかり休めてますか？", "有好好休息吗？", "有好好休息嗎？"),
                        Localized(
                            "Well, judging by your face, maybe you are... or maybe not...",
                            "たしかに、顔からしてそんな感じがするような、しないような……。",
                            "确实，从脸上来看好像有、又好像没有……",
                            "確實，從臉上來看好像有、又好像沒有……"
                        )
                    ),
                ],
                [EasterEggTimeSlot.LateNight] =
                [
                    new(
                        Localized(
                            "Lack of sleep is health's enemy!",
                            "睡眠不足は健康の敵！",
                            "睡眠不足是健康的大敌！",
                            "睡眠不足是健康的大敵！"
                        ),
                        Localized(
                            "Sleep deprivation clouds your judgment and causes mistakes. If you can't sleep well at night... I could whisper the natural logarithm beside you...",
                            "寝不足は思考回路を乱して、ミスを引き起こします。夜あんまり眠れないなら……自然対数とか、隣で数えてあげてもいいですよ……。",
                            "睡眠不足会扰乱思考回路、引发失误的。要是晚上睡不着的话……我在旁边为您数自然对数也可以哦……",
                            "睡眠不足會擾亂思考迴路、引發失誤的。要是晚上睡不著的話……我在旁邊為您數自然對數也可以哦……"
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
                            "The first step is crucial.",
                            "数学でも初めが肝心です。",
                            "数学也是开头最关键。",
                            "數學也是開頭最關鍵。"
                        ),
                        Localized(
                            "Let's start this year on the right foot as well.",
                            "今年の始まりを、一緒に始めましょうか？",
                            "今年的新起点，就让我们一起开始吧？",
                            "今年的新起點，就讓我們一起開始吧？"
                        )
                    ),
                ],
                [EasterEggHolidayKind.Halloween] =
                [
                    new(
                        Localized(
                            "Calculating candy calories...",
                            "飴の数とそのカロリーは…",
                            "算算糖果的热量…",
                            "算算糖果的熱量…"
                        ),
                        Localized(
                            "Calculating total candy distributed in Kivotos via population density... and the associated net calorie intake. *mumble*",
                            "学園都市の人口に比例してみると、現在のキヴォトスに流通している飴の数とそのカロリーは…（ぶつぶつ）",
                            "按学园都市人口比例换算，现在基沃托斯流通的糖果数量和热量是……（嘀咕）",
                            "按學園都市人口比例換算，現在基沃托斯流通的糖果數量和熱量是……（嘀咕）"
                        )
                    ),
                ],
                [EasterEggHolidayKind.Christmas] =
                [
                    new(
                        Localized("Christmas Day...", "クリスマスか…。", "圣诞节啊……。", "聖誕節啊……。"),
                        Localized(
                            "These sorts of holidays usually don't interest me. But I'm having fun this time because I'm with you.",
                            "普段こういう日はちっとも楽しくないけど。今は先生がいてくれて、少しは楽しいですね。",
                            "平时这种日子一点都不开心，但现在有老师在，稍微有点开心呢。",
                            "平時這種日子一點都不開心，但現在有老師在，稍微有點開心呢。"
                        )
                    ),
                ],
            },
            SpecialDates: new Dictionary<EasterEggSpecialDateKind, IReadOnlyList<EasterEggGreetingLine>>
            {
                [EasterEggSpecialDateKind.MonthBoundary] =
                [
                    new(
                        Localized(
                            "Time for a review meeting.",
                            "今から反省会を始めます。",
                            "现在开始反省会。",
                            "現在開始反省會。"
                        ),
                        Localized(
                            "Wait, where are you going? I'll keep the receipts and log them in Schale's ledger.",
                            "あっ、どこに行くんですか？領収証はこっちで取っておきますね。シャーレの家計簿に書いておきます。",
                            "啊，您要去哪儿？收据我先收着，记到夏莱的账本里哦。",
                            "啊，您要去哪兒？收據我先收著，記到夏萊的帳本裡哦。"
                        )
                    ),
                ],
            }
        );
}
