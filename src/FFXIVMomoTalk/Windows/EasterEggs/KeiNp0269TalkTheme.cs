using static FFXIVMomoTalk.Windows.EasterEggLocalizedText;

namespace FFXIVMomoTalk.Windows.EasterEggs;

internal static class KeiNp0269TalkTheme
{
    public const string TicklePrimarySpriteResource = "FFXIVMomoTalk.Assets.bonus.NP0269_spr_17.png";
    public const string TickleSecondarySpriteResource = "FFXIVMomoTalk.Assets.bonus.NP0269_spr_09.png";

    public static ThemeEasterEggGreetingsProfile Profile { get; } =
        new(
            Key: ThemeEasterEggs.KeiNp0269Key,
            Sprites: new Dictionary<string, IReadOnlyList<EasterEggGreetingLine>>(StringComparer.Ordinal)
            {
                ["NP0269_spr_03"] =
                [
                    new(
                        Localized(
                            "Don't worry. I won't disappear.",
                            "心配しないでください。私が消えることはありません。",
                            "请不要担心，我不会消失。",
                            "請不要擔心，我不會消失。"
                        ),
                        Localized(
                            "So... It's okay. Everything is okay. I'll continue to be here.",
                            "だから大丈夫……絶対、大丈夫です。私はずっとここにいます。",
                            "所以没关系……绝对没关系的。我会一直在这里。",
                            "所以沒關係……絕對沒關係的。我會一直在這裡。"
                        )
                    ),
                ],
                ["NP0269_spr_05"] =
                [
                    new(
                        Localized("Ah, you're here.", "あっ、いらしたのですね。", "啊，您来了呢。", "啊，您來了呢。"),
                        Localized(
                            "Let's get started then. ...What's with that smug look on your face?!",
                            "では始めましょうか。……何をニヤニヤしてるんですか！",
                            "那么开始吧。……您在偷笑什么啊！",
                            "那麼開始吧。……您在偷笑什麼啊！"
                        )
                    ),
                ],
                ["NP0269_spr_09"] =
                [
                    new(
                        Localized(
                            "Stop calling me cute!",
                            "可愛いって言うのやめてください！",
                            "别老说我可爱！",
                            "別老說我可愛！"
                        ),
                        Localized(
                            "...Don't JUST call me cute...",
                            "可愛い以外も言ってください、という意味です……。",
                            "我的意思是……也请夸夸可爱以外的地方……",
                            "我的意思是……也請誇誇可愛以外的地方……"
                        )
                    ),
                ],
                ["NP0269_spr_11"] =
                [
                    new(
                        Localized(
                            "Heehee... Feels nice...",
                            "ふふ……なんだか楽しいです……。",
                            "呼呼……总觉得挺开心的。",
                            "呼呼……總覺得挺開心的。"
                        ),
                        Localized(
                            "But, you know... I suppose even being able to be like this is nice.",
                            "でもまあ……こういうやりとりも、嫌いではありません。",
                            "不过嘛……这样的来往，我也并不讨厌。",
                            "不過嘛……這樣的來往，我也並不討厭。"
                        )
                    ),
                ],
                ["NP0269_spr_15"] =
                [
                    new(
                        Localized(
                            "Don't call me if it's not important.",
                            "用がないなら呼ばないでください。",
                            "没事就别叫我。",
                            "沒事就別叫我。"
                        ),
                        Localized(
                            "Seriously, this adult just says anything!",
                            "本当にこの人は！いっつも適当なことばっかり言って！",
                            "真是的！您总是净说些随口胡扯的话！",
                            "真是的！您總是淨說些隨口胡扯的話！"
                        )
                    ),
                ],
                ["NP0269_spr_17"] =
                [
                    new(
                        Localized(
                            "Stop treating me like a child!",
                            "子ども扱いしないでください！",
                            "别把我当小孩子！",
                            "別把我當小孩子！"
                        ),
                        Localized(
                            "You laughed?! Sensei, you just laughed, right?! I saw you!",
                            "笑いました！？今笑いましたね！？私ちゃんと見たんですから！",
                            "您笑了吧！？刚才绝对笑了吧！？我都看在眼里了！",
                            "您笑了吧！？剛才絕對笑了吧！？我都看在眼裡了！"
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
                            "What were you doing? You're late!",
                            "もう、何してたんですか？遅いですよ！",
                            "您去干嘛了？太慢了！",
                            "您去幹嘛了？太慢了！"
                        ),
                        Localized(
                            "...I've already prepped everything, so come sit.",
                            "準備は済ませておいたので……はい、座ってください。",
                            "准备工作已经做好了……来，请坐吧。",
                            "準備工作已經做好了……來，請坐吧。"
                        )
                    ),
                ],
                [EasterEggTimeSlot.Afternoon] =
                [
                    new(
                        Localized(
                            "Are you eating properly?",
                            "食事はちゃんと取っていますか？",
                            "有好好吃饭吗？",
                            "有好好吃飯嗎？"
                        ),
                        Localized(
                            "And you'd best be exercising well. Work hard, but in moderation. And relax in moderation.",
                            "適度な運動も必要です。仕事はほどほどに。とはいえ怠けるのもほどほどに。",
                            "适度的运动也很必要。工作要适可而止，偷懒也要适可而止。",
                            "適度的運動也很必要。工作要適可而止，偷懶也要適可而止。"
                        )
                    ),
                ],
                [EasterEggTimeSlot.Evening] =
                [
                    new(
                        Localized(
                            "So this is what relaxing feels like...",
                            "これが、まったりするということ……。",
                            "这就是悠闲放松的感觉……",
                            "這就是悠閒放鬆的感覺……"
                        ),
                        Localized(
                            "Wh-What now?! You want a compliment or something?! ...Good job, Sensei.",
                            "な、なんですか！？何か言ってほしいんですか！？……よくできました、先生。",
                            "干嘛呀！？您是想让我夸您吗！？……做得很好，老师。",
                            "幹嘛呀！？您是想讓我誇您嗎！？……做得很好，老師。"
                        )
                    ),
                ],
                [EasterEggTimeSlot.LateNight] =
                [
                    new(
                        Localized("Early to bed, early to rise.", "早寝早起きを。", "请早睡早起。", "請早睡早起。"),
                        Localized(
                            "It's beneficial for adults to go to bed and wake up early too! Don't forget to rest when you can, Sensei. And to brush your teeth!",
                            "早寝早起きが良いのは、大人にも当てはまることなんですよ。先生も休憩を忘れずに！あと歯磨きも！",
                            "早睡早起对大人也一样适用哦。老师也别忘了休息！还有刷牙！",
                            "早睡早起對大人也一樣適用哦。老師也別忘了休息！還有刷牙！"
                        )
                    ),
                ],
            },
            Holidays: new Dictionary<EasterEggHolidayKind, IReadOnlyList<EasterEggGreetingLine>>
            {
                [EasterEggHolidayKind.NewYear] =
                [
                    new(
                        Localized("Happy New Year.", "あけましておめでとうございます。", "新年快乐。", "新年快樂。"),
                        Localized(
                            "No. I should get used to this way of life now. I'm a full-fledged \"student\" now, after all.",
                            "いえ、私もそろそろ慣れないといけませんね。もう立派な「生徒」なのですから。",
                            "不，我也差不多该习惯了。毕竟现在已经是堂堂正正的「学生」了嘛。",
                            "不，我也差不多該習慣了。畢竟現在已經是堂堂正正的「學生」了嘛。"
                        )
                    ),
                ],
                [EasterEggHolidayKind.Halloween] =
                [
                    new(
                        Localized(
                            "What a superstitious festival...",
                            "迷信深い祝祭ですね……。",
                            "真是迷信的节日呢……",
                            "真是迷信的節日呢……"
                        ),
                        Localized(
                            "Gimme candy!!",
                            "私に、飴はないんですか？",
                            "没有给我的糖果吗？",
                            "沒有給我的糖果嗎？"
                        )
                    ),
                ],
                [EasterEggHolidayKind.Christmas] =
                [
                    new(
                        Localized(
                            "Not expecting a gift or anything.",
                            "別にプレゼントとか求めていません。",
                            "我倒也没指望什么礼物。",
                            "我倒也沒指望什麼禮物。"
                        ),
                        Localized(
                            "I wouldn't refuse one, however. Naturally. D-Do you really not have one for me?",
                            "もちろん、頂けるならちゃんと頂きますが。ほ、本当に何もないんですか……？",
                            "当然，要是给我的话我还是会好好收下的。……真、真的什么都没有吗？",
                            "當然，要是給我的話我還是會好好收下的。……真、真的什麼都沒有嗎？"
                        )
                    ),
                ],
            },
            Interactions: new Dictionary<string, IReadOnlyList<EasterEggGreetingLine>>(StringComparer.Ordinal)
            {
                [ThemeEasterEggGreetings.TickleInteractionKey] =
                [
                    new(
                        Localized("AAAHHH!", "うあ～～っ！！", "呜啊——！！", "嗚啊——！！"),
                        Localized(
                            "Take this! TICKLE ATTACK!!",
                            "くらえ、こちょこちょ攻撃！！",
                            "看招，挠痒痒攻击！！",
                            "看招，撓癢癢攻擊！！"
                        )
                    ),
                ],
            }
        );
}
