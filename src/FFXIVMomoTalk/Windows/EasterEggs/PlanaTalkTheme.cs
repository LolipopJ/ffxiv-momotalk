using static FFXIVMomoTalk.Windows.EasterEggLocalizedText;

namespace FFXIVMomoTalk.Windows.EasterEggs;

internal static class PlanaTalkTheme
{
    public static ThemeEasterEggGreetingsProfile Profile { get; } =
        new(
            Key: ThemeEasterEggs.PlanaKey,
            Sprites: new Dictionary<string, IReadOnlyList<EasterEggGreetingLine>>(StringComparer.Ordinal)
            {
                ["NP0035_spr_01"] =
                [
                    new(
                        Localized("Connection confirmed.", "接続確認。", "确认连接。", "確認連接。"),
                        Localized(
                            "Sensei. I've been waiting for you.",
                            "先生。お待ちしておりました。",
                            "老师，久候多时了。",
                            "老師，久候多時了。"
                        )
                    ),
                ],
                ["NP0035_spr_09"] =
                [
                    new(
                        Localized("I feel invincible.", "今の私は無敵です、", "现在的我无敌了。", "現在的我無敵了。"),
                        Localized(
                            "I'm twice as strong as usual.",
                            "普段の2倍は強いです。",
                            "比平时强两倍。",
                            "比平時強兩倍。"
                        )
                    ),
                ],
                ["NP0035_spr_13"] =
                [
                    new(
                        Localized(
                            "Confused. Incomprehensible behavior.",
                            "混乱。理解できない行動です。",
                            "混乱。无法理解的行为。",
                            "混亂。無法理解的行為。"
                        ),
                        Localized(
                            "Please don't poke me or I'll break down.",
                            "つつかないでください。故障します。",
                            "请不要戳我。会故障的。",
                            "請不要戳我。會故障的。"
                        )
                    ),
                ],
                ["NP0035_spr_14"] =
                [
                    new(
                        Localized("We're being watched.", "……視線を感じます。", "……感受到了视线。", "……感受到了視線。"),
                        Localized("This is tricky.", "……困ります。", "……很困扰。", "……很困擾。")
                    ),
                ],
                ["NP0035_spr_16"] =
                [
                    new(
                        Localized("Verification complete.", "認証完了。", "认证完成。", "認證完成。"),
                        Localized(
                            "I'll join my power with Arona's to support you, Sensei.",
                            "アロナ先輩と力を合わせて、先生をサポートします。",
                            "我会和阿洛娜前辈齐心协力，支援老师的。",
                            "我會和阿洛娜前輩齊心協力，支援老師的。"
                        )
                    ),
                ],
                ["NP0035_spr_18"] =
                [
                    new(
                        Localized("Welcome, Sensei.", "ようこそ、先生。", "欢迎，老师。", "歡迎，老師。"),
                        Localized(
                            "Connection process verified. Thank you, Sensei.",
                            "先生の接続プロセスを確認。よろしくお願いします。",
                            "已确认老师的连接进程。请多指教。",
                            "已確認老師的連接進程。請多指教。"
                        )
                    ),
                ],
                ["NP0035_spr_20"] =
                [
                    new(
                        Localized("Understood.", "理解しました。", "明白了。", "明白了。"),
                        Localized(
                            "You don't have much to do right now. You're bored.",
                            "先生は今特にやるべきことがないのですね。暇なのですね。",
                            "老师现在没有特别要做的事呢。您很闲呢。",
                            "老師現在沒有特別要做的事呢。您很閒呢。"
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
                            "It's time for work, Sensei.",
                            "お仕事を始める時間です。",
                            "到开始工作的时间了。",
                            "到開始工作的時間了。"
                        ),
                        Localized(
                            "Any task you'd like to start in particular, Sensei?",
                            "どのお仕事から始めますか。先生？",
                            "老师，要从哪项工作开始呢？",
                            "老師，要從哪項工作開始呢？"
                        )
                    ),
                ],
                [EasterEggTimeSlot.Afternoon] =
                [
                    new(
                        Localized("I'm on standby...", "待機中。", "待机中。", "待機中。"),
                        Localized(
                            "There are many tasks that need to be addressed.",
                            "解決しなければならない作業が多数存在しています。",
                            "存在大量需要解决的作业。",
                            "存在大量需要解決的作業。"
                        )
                    ),
                ],
                [EasterEggTimeSlot.Evening] =
                [
                    new(
                        Localized(
                            "Standing by. Commands, Sensei.",
                            "待機中。先生、ご命令を。",
                            "待机中。老师，请下达指令。",
                            "待機中。老師，請下達指令。"
                        ),
                        Localized("I'll also...", "私も……一緒に……", "我也……一起……", "我也……一起……")
                    ),
                ],
                [EasterEggTimeSlot.LateNight] =
                [
                    new(
                        Localized("Are you sleeping...?", "寝ているのでしょうか……。", "睡着了吗……", "睡著了嗎……"),
                        Localized(
                            "You're sleeping... It's time to get going...",
                            "やはり、寝てますね……先輩、そろそろ起きないと……。",
                            "果然，睡着了呢……前辈，差不多该起来了……。",
                            "果然，睡著了呢……前輩，差不多該起來了……。"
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
                            "Shittim Chest restrictions removed.",
                            "シッテムの箱、制約解除。",
                            "什亭之匣，解除限制。",
                            "什亭之匣，解除限制。"
                        ),
                        Localized(
                            "Process Perez Uzzah. Limited operation in progress.",
                            "プロセス「ペレツ･ウザ」限定稼働中。",
                            "进程「佩雷兹·乌扎」限定运行中。",
                            "進程「佩雷茲·烏扎」限定運行中。"
                        )
                    ),
                ],
            }
        );
}
