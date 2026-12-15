#if DEBUG
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Debug;

internal static partial class ShowcaseDataset
{
    private static readonly SixLangText[] ZhRaidPresetReplies =
    [
        new(
            "All good here! Let's queue as soon as everyone's food is up.",
            "こちら準備OKです！全員お食事が済んだら突入しましょう。",
            "Hier ist alles bereit! Lasst uns anmelden, sobald alle Bufffood haben.",
            "Tout est prêt ici ! On lance dès que tout le monde a mangé.",
            "我这边准备好了，大家吃好爆发药和料理就随时排本！",
            "我這邊準備好了，大家吃好爆發藥和料理就隨時排本！",
            "Bên mình xong rồi! Mọi người ăn food xong là mình queue luôn nhé."
        ),
        new(
            "Copy that! I'll cover the first raidwide with Spreadlo.",
            "了解です！最初の全体攻撃は展開戦術で軽減しますね。",
            "Verstanden! Den ersten Raidwide decke ich mit Aufmuntern-Verteilung ab.",
            "Compris ! Je couvre la première AoE de raid avec Déploiement.",
            "收到！第一波全屏 AOE 我来铺盾减。",
            "收到！第一波全屏 AOE 我來鋪盾減。",
            "Rõ rồi! Đợt AOE đầu để mình trải khiên phụ cho cả đội."
        ),
        new(
            "Thanks for the reminder, heading to Solution Nine now.",
            "リマインドありがとうございます！今ソリューション・ナインへ向かっています。",
            "Danke für die Erinnerung, bin auf dem Weg nach Solution Nine.",
            "Merci du rappel, j'arrive à Solution Neuf tout de suite.",
            "谢谢提醒，我现在就飞去九号解决方案集合。",
            "謝謝提醒，我現在就飛去九號解決方案集合。",
            "Cảm ơn đã nhắc nhé, mình đang bay qua Solution Nine ngay đây."
        ),
    ];

    private static readonly SixLangText[] ZhSocialPresetReplies =
    [
        new(
            "Count me in! Just finishing up my retainers.",
            "参加します！リテイナーの確認が終わったらすぐ行きますね。",
            "Ich bin dabei! Ich schicke nur noch schnell meine Gehilfen los.",
            "Je suis partant ! Je finis juste mes servants et j'arrive.",
            "算我一个！我收完雇员马上飞过来。",
            "算我一個！我收完僱員馬上飛過來。",
            "Cho mình tham gia với! Mình thu đồ retainer xong là qua liền."
        ),
        new(
            "Haha that screenshot turned out awesome! Let's shoot another spot next.",
            "そのSSめちゃくちゃ良いですね！次は別のロケ地でも撮りましょう。",
            "Haha, der Screenshot ist echt stark geworden! Lass uns noch einen Spot testen.",
            "Haha ce screen est génial ! On va tester un autre spot après.",
            "哈哈这张截图拍得太好看了，下次我们再去别的风景点拍！",
            "哈哈這張截圖拍得太好看了，下次我們再去別的風景點拍！",
            "Haha tấm ảnh đó đẹp thật đấy! Lát nữa qua chỗ khác chụp tiếp nhé."
        ),
        new(
            "Good luck with the drops tonight, hope the rare loot shows up!",
            "今夜のドロップ運に期待ですね！レア枠が出ますように！",
            "Viel Glück bei den Drops heute Abend, hoffentlich fällt der seltene Loot!",
            "Bonne chance pour les loots ce soir, j'espère que le rare va tomber !",
            "祝今晚手气爆棚，稀有箱子和坐骑一次出齐！",
            "祝今晚手氣爆棚，稀有箱子和坐騎一次出齊！",
            "Chúc tối nay may mắn nhé, hy vọng rớt đồ hiếm ngay lượt đầu!"
        ),
    ];

    private static readonly SixLangText[] JaRaidPresetReplies =
    [
        new(
            "Sure! I'll provoke right after Hallowed Ground fades.",
            "了解です！インビン終了のタイミングで即挑発入れますね。",
            "Klar! Ich spotte sofort ab, sobald Heiliger Boden ausläuft.",
            "D'accord ! Je provoque juste après la fin de Invincible.",
            "没问题！无敌结束的瞬间我立刻接挑衅。",
            "沒問題！無敵結束的瞬間我立刻接挑釁。",
            "Ok luôn! Vừa hết Hallowed Ground là mình khiêu khích ngay."
        ),
        new(
            "Let's double-check the mitigation timeline before the next pull!",
            "次のワイプ前に軽減表だけ軽く確認しておきましょう！",
            "Lasst uns vor dem nächsten Pull kurz die Mitigations-Tabelle prüfen!",
            "Vérifions vite le plan de mitigation avant le prochain pull !",
            "开怪前我们再简单对一下减伤轴吧！",
            "開怪前我們再簡單對一下減傷軸吧！",
            "Trước khi pull tiếp mình xem lại bảng giảm sát thương một chút nhé!"
        ),
        new(
            "Thanks for the clear run! Everyone played super clean tonight.",
            "お疲れ様でした！今夜の消化めちゃくちゃ安定してましたね。",
            "Danke für den klaren Kill! Alle haben heute sehr sauber gespielt.",
            "Merci pour ce clean ! Tout le monde a super bien joué ce soir.",
            "辛苦啦！今晚的过本节奏真的稳到不行。",
            "辛苦啦！今晚的過本節奏真的穩到不行。",
            "Cảm ơn mọi người nhé! Tối nay đánh mượt thật sự luôn."
        ),
    ];

    private static readonly SixLangText[] JaCraftPresetReplies =
    [
        new(
            "That new macro saves two steps! Mind if I bookmark it?",
            "その新マクロ、2ターン短縮できて便利ですね！保存して使わせてもらいます。",
            "Das neue Makro spart zwei Schritte! Darf ich es mir speichern?",
            "Cette nouvelle macro économise deux étapes ! Je peux la garder ?",
            "这个新宏居然能省两步，太强了！我先收藏一份。",
            "這個新巨集居然能省兩步，太強了！我先收藏一份。",
            "Macro mới này tiết kiệm được tận 2 bước luôn à! Cho mình lưu lại với nhé."
        ),
        new(
            "I still have extra HQ precrafts—want me to send some over?",
            "中間素材のHQが余っているので、必要ならお送りしましょうか？",
            "Ich habe noch HQ-Zwischenmaterial übrig – soll ich dir etwas schicken?",
            "Il me reste des composants HQ en trop, je t'en envoie ?",
            "我包里还有多余的 HQ 半成品，需要的话我直接寄给你？",
            "我包裡還有多餘的 HQ 半成品，需要的話我直接寄給你？",
            "Mình vẫn còn dư nguyên liệu trung gian HQ, bạn cần thì mình gửi qua cho nhé?"
        ),
        new(
            "Checked the marketboard on Chocobo—gemdraught prices just stabilized!",
            "Chocobo鯖のマケボ見てきましたが、新薬の相場そろそろ落ち着いてきましたね。",
            "Habe gerade das Marktbrett auf Chocobo geprüft – Trankpreise sind wieder stabil!",
            "J'ai vérifié le tableau des ventes sur Chocobo : le prix des potions se stabilise !",
            "刚看过 Chocobo 板子，这波新爆发药价格总算稳下来了！",
            "剛看過 Chocobo 板子，這波新爆發藥價格總算穩下來了！",
            "Mình mới xem marketboard bên Chocobo, giá thuốc nổ bắt đầu ổn định rồi đó!"
        ),
    ];

    private static readonly SixLangText[] ViPresetReplies =
    [
        new(
            "Sounds great! Give me two minutes to repair and grab food.",
            "いいですね！修理とご飯の補充だけ2分待ってください。",
            "Klingt super! Gib mir zwei Minuten zum Reparieren und Essen holen.",
            "Ça marche ! Laisse-moi deux minutes pour réparer et prendre à manger.",
            "好呀！等我两分钟修好装备和带食物就来。",
            "好呀！等我兩分鐘修好裝備和帶食物就來。",
            "Nghe hay đó! Chờ mình hai phút sửa đồ với lấy thêm food nha."
        ),
        new(
            "No worries at all, take your time—we're waiting in Party Finder.",
            "全然大丈夫ですよ、ゆっくりで！PT募集で待ってますね。",
            "Kein Stress, lass dir Zeit – wir warten in der Gruppensuche.",
            "Pas de souci, prends ton temps, on t'attend en Recherche d'équipe.",
            "完全不急，你慢慢来，我们在招募板等你。",
            "完全不急，你慢慢來，我們在招募板等你。",
            "Không sao đâu cứ từ từ nhé, tụi mình đang đợi sẵn trong Party Finder rồi."
        ),
        new(
            "That clear was super smooth! Same time tomorrow for reclears?",
            "めちゃスムーズにクリアできましたね！明日も同じ時間に消化しますか？",
            "Der Kill lief richtig rund! Morgen zur gleichen Zeit wieder?",
            "C'était super fluide ! Même heure demain pour les reclears ?",
            "这把打得太顺畅了！明天同一时间继续清 CD 吗？",
            "這把打得太順暢了！明天同一時間繼續清 CD 嗎？",
            "Trận vừa rồi đánh mượt quá trời! Mai cũng giờ này đi tiếp nha?"
        ),
    ];

    private static readonly SixLangText[] EnPresetReplies =
    [
        new(
            "On my way! Just porting to the nearest Aetheryte now.",
            "今向かっています！最寄りのエーテライトへテレポ中です。",
            "Bin unterwegs! Teleporte gerade zum nächsten Ätheryten.",
            "J'arrive ! Je me téléporte vers l'éthérite la plus proche.",
            "在路上了！正在传送到最近的以太之光。",
            "在路上了！正在傳送到最近的乙太之光。",
            "Đang qua đây! Mình đang teleport tới Aetheryte gần nhất."
        ),
        new(
            "Thanks for the heads-up! Got my macros and food ready.",
            "お知らせありがとう！マクロと食事の準備は万全です。",
            "Danke für die Info! Makros und Bufffood sind bereit.",
            "Merci pour l'info ! Mes macros et mon repas sont prêts.",
            "多谢通知！宏和料理都提前备好了。",
            "多謝通知！巨集和料理都提前備好了。",
            "Cảm ơn đã báo trước nha! Macro với food mình chuẩn bị sẵn hết rồi."
        ),
        new(
            "Awesome run tonight—catch you around on Elemental!",
            "今夜も楽しかったです！またElementalで会いましょう！",
            "Starker Run heute Abend – man sieht sich auf Elemental!",
            "Super soirée, à très vite sur Elemental !",
            "今晚玩得超开心，之后 Elemental 再一起组队！",
            "今晚玩得超開心，之後 Elemental 再一起組隊！",
            "Tối nay chạy vui lắm luôn, hẹn gặp lại bên Elemental nha!"
        ),
    ];

    private static readonly SixLangText[] FrPresetReplies =
    [
        new(
            "With pleasure! Let's meet at the Limsa plaza in five minutes.",
            "喜んで！5分後にリムサのエーテライト広場で会いましょう。",
            "Sehr gerne! Treffen wir uns in fünf Minuten am Platz in Limsa.",
            "Avec plaisir ! On se retrouve sur la place de Limsa dans cinq minutes.",
            "乐意之至！五分钟后在利姆萨广场碰面吧。",
            "樂意之至！五分鐘後在利姆薩廣場碰面吧。",
            "Rất sẵn lòng! Năm phút nữa gặp nhau ở quảng trường Limsa nhé."
        ),
        new(
            "I just updated my glamour plate with the new pastel dye too!",
            "私も新しいパステルカララントでミラプリプレート更新しました！",
            "Ich habe meine Projektionsplatte auch gerade mit der neuen Pastellfarbe aktualisiert!",
            "J'ai justement mis à jour ma planche mirage avec la nouvelle teinture pastel !",
            "我也刚刚用新的淡彩色染剂改了一套幻化投影台！",
            "我也剛剛用新的淡彩色染劑改了一套幻化投影台！",
            "Mình cũng vừa cập nhật bảng glamour bằng thuốc nhuộm pastel mới luôn!"
        ),
        new(
            "Can't wait to see your screenshots—send the best ones later!",
            "SSの仕上がり楽しみです！あとでお気に入りの一枚を送ってくださいね。",
            "Bin schon gespannt auf deine Screenshots – schick mir später die besten!",
            "Hâte de voir tes captures ! Envoie-moi tes préférées tout à l'heure.",
            "好期待你的成片，修好之后记得把最好看的几张发我！",
            "好期待你的成片，修好之後記得把最好看的幾張發我！",
            "Hóng xem ảnh của bạn quá, lát nhớ gửi mấy tấm đẹp nhất cho mình xem nha!"
        ),
    ];

    private static readonly SixLangText[] DePresetReplies =
    [
        new(
            "Great idea! I'll bring extra HQ raid food for everyone.",
            "いいですね！全員分のHQ料理を余分に持っていきますね。",
            "Super Idee! Ich bringe für alle extra HQ-Raidfood mit.",
            "Excellente idée ! J'apporte du repas HQ en plus pour tout le monde.",
            "好主意！我给大家都多带一份 HQ 高难料理。",
            "好主意！我給大家都多帶一份 HQ 高難料理。",
            "Ý hay đó! Để mình mang thêm food HQ cho cả đội luôn."
        ),
        new(
            "Give me a moment to finish this craft, then I'll join the party.",
            "この製作だけ終わらせたらすぐPTに入りますね！",
            "Gib mir kurz einen Moment für dieses Rezept, dann komme ich in die Gruppe.",
            "Laisse-moi finir ce craft et je rejoins l'équipe tout de suite.",
            "等我搓完手头这件配方就立刻进组。",
            "等我搓完手頭這件配方就立刻進組。",
            "Chờ mình craft nốt món này một lát rồi mình vào party ngay."
        ),
        new(
            "Sounds like a plan—see you in duty at 20:00 CET!",
            "それで決まりですね！CET 20時にコンテンツ内で会いましょう。",
            "Klingt nach einem Plan – bis um 20:00 Uhr MEZ im Inhalt!",
            "Ça marche, rendez-vous en mission à 20h00 CET !",
            "就这么定了！欧服时间晚上 8 点副本里见！",
            "就這麼定了！歐服時間晚上 8 點副本裡見！",
            "Chốt vậy nha, hẹn gặp lúc 20:00 giờ CET trong phụ bản!"
        ),
    ];

    private static readonly SixLangText[][] AllReplyBundles =
    [
        ZhRaidPresetReplies,
        ZhSocialPresetReplies,
        JaRaidPresetReplies,
        JaCraftPresetReplies,
        ViPresetReplies,
        EnPresetReplies,
        FrPresetReplies,
        DePresetReplies,
    ];

    private static readonly ShowcaseConversationTemplate[] ConversationTemplates = BuildConversationTemplates();

    private static ShowcaseConversationTemplate[] BuildConversationTemplates() =>
        [
            // 1. Friend 0 (Kana Tachibana, China - default) - 14 messages
            new(
                FriendIndex: 0,
                GroupTarget: null,
                NativeLanguage: "zh",
                Replies: ZhRaidPresetReplies,
                Messages:
                [
                    ZhMsg(
                        0,
                        false,
                        1,
                        20,
                        42,
                        0,
                        "今晚开荒进度超稳，M3S 第二轮机制一次就全员活下来了！",
                        "Great prog tonight! Everyone survived M3S second intermission on the first try!",
                        "今晚開荒進度超穩，M3S 第二輪機制一次就全員活下來了！"
                    ),
                    ZhMsg(
                        null,
                        true,
                        1,
                        20,
                        44,
                        0,
                        "对呀，你那个提前铺的展开盾救了大命，我差点没吃到奶。",
                        "Right? Your early Spreadlo saved us—I nearly missed a heal there.",
                        "對呀，你那個提前鋪的展開盾救了大命，我差點沒吃到補。"
                    ),
                    ZhMsg(
                        0,
                        false,
                        1,
                        20,
                        46,
                        0,
                        "哈哈习惯提前半个 GCD 按了，明天清完前两层再冲一把四层吧。",
                        "Haha I hit it half a GCD early out of habit. Let's reclear 1-2 tomorrow then push M4S.",
                        "哈哈習慣提前半個 GCD 按了，明天清完前兩層再衝一把四層吧。"
                    ),
                    ZhMsg(
                        0,
                        false,
                        1,
                        20,
                        46,
                        3,
                        "对了，今天队伍里爆发药好像快见底了。",
                        "By the way, it looked like our tincture stock was running low today.",
                        "對了，今天隊伍裡爆發藥好像快見底了。"
                    ),
                    ZhMsg(
                        null,
                        true,
                        1,
                        20,
                        48,
                        0,
                        "没问题，我下线前搓两组新爆发药带在身上。",
                        "No worries, I'll craft two fresh stacks of tinctures before logging off.",
                        "沒問題，我下線前搓兩組新爆發藥帶在身上。"
                    ),
                    ZhMsg(
                        0,
                        false,
                        1,
                        20,
                        50,
                        0,
                        "那明天晚上 21:00 JST 老地方见，记得留好神典石哦！",
                        "See you tomorrow at 21:00 JST at the usual spot—save your tomestones!",
                        "那明天晚上 21:00 JST 老地方見，記得留好神典石哦！"
                    ),
                    ZhMsg(
                        null,
                        true,
                        1,
                        20,
                        51,
                        0,
                        "收到！晚安安，明天见～",
                        "Copy that! Nighty night, see you tomorrow~",
                        "收到！晚安安，明天見～"
                    ),
                    ZhMsg(
                        0,
                        false,
                        0,
                        8,
                        55,
                        0,
                        "Kana Tachibana 为你加油打气！",
                        "Kana Tachibana cheers you on!",
                        "Kana Tachibana 為你加油打氣！",
                        MessageKind.System
                    ),
                    ZhMsg(
                        0,
                        false,
                        0,
                        8,
                        56,
                        0,
                        "早安！我刚上线去九号解决方案看了一眼招募板，今天人好多。",
                        "Morning! Just hopped online in Solution Nine—Party Finder is super lively today.",
                        "早安！我剛上線去九號解決方案看了一眼招募板，今天人好多。"
                    ),
                    ZhMsg(
                        null,
                        true,
                        0,
                        8,
                        57,
                        0,
                        "早呀！昨天搓的爆发药和料理我都分好格子放包里了。",
                        "Morning! I already sorted yesterday's tinctures and raid food in my bag.",
                        "早呀！昨天搓的爆發藥和料理我都分好格子放包裡了。"
                    ),
                    ZhMsg(
                        0,
                        false,
                        0,
                        8,
                        58,
                        0,
                        "太靠谱了！等下要不要先一起打个每日讨伐顺便摸奖？",
                        "So reliable! Wanna knock out trial roulette together first?",
                        "太靠譜了！等下要不要先一起打個每日討伐順便摸獎？"
                    ),
                    ZhMsg(
                        null,
                        true,
                        0,
                        8,
                        59,
                        0,
                        "好呀，我换个占星刷一下手感，你排本吧。",
                        "Sure! Let me swap to Astrologian to warm up, go ahead and queue.",
                        "好呀，我換個占星刷一下手感，你排本吧。"
                    ),
                    ZhMsg(
                        0,
                        false,
                        0,
                        9,
                        0,
                        0,
                        "排上了，等会儿顺便把昨天那段减伤轴细节再对一下！",
                        "Queued! Let's also sync on that mitigation timing right after.",
                        "排上了，等會兒順便把昨天那段減傷軸細節再對一下！"
                    ),
                    ZhMsg(
                        null,
                        true,
                        0,
                        9,
                        1,
                        0,
                        "OK，一会语音房里见～",
                        "OK, see you in voice chat in a bit~",
                        "OK，一會語音房裡見～"
                    ),
                ]
            ),
            // 2. Friend 1 (Ren Takahashi, Japan) - 12 messages (Japanese)
            new(
                FriendIndex: 1,
                GroupTarget: null,
                NativeLanguage: "ja",
                Replies: JaRaidPresetReplies,
                Messages:
                [
                    FxMsg(
                        1,
                        false,
                        1,
                        21,
                        10,
                        0,
                        "お疲れ様です！明日の消化、21時からで大丈夫そうですか？",
                        "Hey! Does 21:00 work for tomorrow's reclears?",
                        "辛苦了！明天晚上 9 点开始清 CD 方便吗？",
                        "辛苦了！明天晚上 9 點開始清 CD 方便嗎？"
                    ),
                    FxMsg(
                        null,
                        true,
                        1,
                        21,
                        11,
                        0,
                        "はい、21時で問題ないです！少し早めにインしておきますね。",
                        "Yes, 21:00 works great! I'll log in a bit early.",
                        "好的，21 点完全没问题！我会提前一点上线。",
                        "好的，21 點完全沒問題！我會提前一點上線。"
                    ),
                    FxMsg(
                        1,
                        false,
                        1,
                        21,
                        12,
                        0,
                        "助かります！2層のタンクスイッチ、無敵受けの後に挑発お願いしてもいいですか？",
                        "Thanks! For the M2S tank swap, could you provoke right after my invuln?",
                        "太好了！零式二层换坦时，可以在我开完无敌后帮忙挑衅接仇吗？",
                        "太好了！零式二層換坦時，可以在我開完無敵後幫忙挑釁接仇嗎？"
                    ),
                    FxMsg(
                        null,
                        true,
                        1,
                        21,
                        13,
                        0,
                        "了解です！インビンの効果切れを見たらすぐ挑発入れます。",
                        "Got it! I'll hit Provoke right as Hallowed Ground wears off.",
                        "收到！看到神圣领域快结束我就立刻挑衅。",
                        "收到！看到神聖領域快結束我就立刻挑釁。"
                    ),
                    FxMsg(
                        1,
                        false,
                        1,
                        21,
                        14,
                        0,
                        "ありがとうございます。あと飯と薬の残り数が不安なら多めに作って持っていきますよ。",
                        "Thanks! Also let me know if you need extra raid food or tinctures.",
                        "谢谢！如果料理和爆发药不够的话，我也可以多搓一点带去。",
                        "謝謝！如果料理和爆發藥不夠的話，我也可以多搓一點帶去。"
                    ),
                    FxMsg(
                        null,
                        true,
                        1,
                        21,
                        15,
                        0,
                        "ちょうど先週分を使い切ったので、もし余っていれば少し分けていただけると嬉しいです！",
                        "I just ran out of last week's stack, so I'd love a few if you have spares!",
                        "刚好上周的快用完了，如果有多的话分我一点就太感谢了！",
                        "剛好上週的快用完了，如果有多的话分我一點就太感謝了！"
                    ),
                    FxMsg(
                        1,
                        false,
                        0,
                        8,
                        20,
                        0,
                        "おはようございます！モグメールで料理HQを10個送っておきました。",
                        "Morning! I sent 10 HQ raid meals via Moogle Mail.",
                        "早安！我刚刚用莫古力邮件给你寄了 10 份 HQ 料理。",
                        "早安！我剛剛用莫古力郵件給你寄了 10 份 HQ 料理。"
                    ),
                    FxMsg(
                        null,
                        true,
                        0,
                        8,
                        22,
                        0,
                        "わあ、ありがとうございます！先ほど受け取りました。",
                        "Whoa, thank you! Just picked them up from the post.",
                        "哇太感谢了！刚刚已经去邮差那领到了。",
                        "哇太感謝了！剛剛已經去郵差那領到了。"
                    ),
                    FxMsg(
                        1,
                        false,
                        0,
                        8,
                        24,
                        0,
                        "どういたしまして！ついでにエキルレも今日行けそうならお声がけください。",
                        "You're welcome! Ping me if you want to run Expert Roulette today too.",
                        "不客气！顺便今天如果想打专家随机也可以喊我。",
                        "不客氣！順便今天如果想打專家隨機也可以喊我。"
                    ),
                    FxMsg(
                        null,
                        true,
                        0,
                        8,
                        26,
                        0,
                        "ぜひ！20時ごろに一度エキルレ行ってから固定に合流しましょうか。",
                        "Definitely! Shall we run Expert around 20:00 before static starts?",
                        "好呀！20 点左右我们先打一把专家，再去固定队集合吧。",
                        "好呀！20 點左右我們先打一場專家，再去固定隊集合吧。"
                    ),
                    FxMsg(
                        1,
                        false,
                        0,
                        8,
                        28,
                        0,
                        "完璧なスケジュールですね。では今夜20時にChocoboでお待ちしています！",
                        "Sounds like a perfect plan. See you at 20:00 on Chocobo!",
                        "完美的安排！那今晚 20 点我在 Chocobo 等你。",
                        "完美的安排！那今晚 20 點我在 Chocobo 等你。"
                    ),
                    FxMsg(
                        null,
                        true,
                        0,
                        8,
                        30,
                        0,
                        "はい、今夜よろしくお願いします！",
                        "Yes, looking forward to tonight!",
                        "好的，今晚请多关照！",
                        "好的，今晚請多關照！"
                    ),
                ]
            ),
            // 3. Friend 2 (Mina Serizawa, China - default) - 12 messages (includes trade system message)
            new(
                FriendIndex: 2,
                GroupTarget: null,
                NativeLanguage: "zh",
                Replies: ZhSocialPresetReplies,
                Messages:
                [
                    ZhMsg(
                        2,
                        false,
                        1,
                        19,
                        10,
                        0,
                        "你上次说想要的那套东方木制阁楼和窗帘，我终于搓齐啦！",
                        "I finally finished crafting the Oriental lofts and curtains you asked for!",
                        "你上次說想要的那套東方木製閣樓和窗簾，我終於搓齊啦！"
                    ),
                    ZhMsg(
                        null,
                        true,
                        1,
                        19,
                        12,
                        0,
                        "这么快！要多少金币呀，我直接去海雾村找你。",
                        "So fast! How much gil do I owe you? Heading to Mist now.",
                        "這麼快！要多少金幣呀，我直接去海霧村找你。"
                    ),
                    ZhMsg(
                        2,
                        false,
                        1,
                        19,
                        14,
                        0,
                        "咱们之间算成本价就好啦，12 万金凑个整，顺便帮你染好煤玉黑。",
                        "Just material cost between us—120k gil flat, dyed Jet Black too.",
                        "咱們之間算成本價就好啦，12 萬金湊個整，順便幫你染好煤玉黑。"
                    ),
                    ZhMsg(
                        null,
                        true,
                        1,
                        19,
                        16,
                        0,
                        "太贴心了吧！我刚好在部队房门口搓东西，马上传送过去。",
                        "You're the best! I'm right outside the FC house, porting over now.",
                        "太貼心了吧！我剛好在部隊房門口搓東西，馬上傳送過去。"
                    ),
                    ZhMsg(
                        2,
                        false,
                        0,
                        8,
                        10,
                        0,
                        "我已经在你房门口的水池边站着啦，随时点我交易～",
                        "Standing by the fountain outside your house—trade me whenever!",
                        "我已經在你房門口的水池邊站著啦，隨時點我交易～"
                    ),
                    ZhMsg(
                        2,
                        false,
                        0,
                        8,
                        12,
                        0,
                        "与 Mina Serizawa 完成了交易。",
                        "Completed a trade with Mina Serizawa.",
                        "與 Mina Serizawa 完成了交易。",
                        MessageKind.System,
                        Detail: new(
                            "Received: Wooden Loft ×4, Jet Black Dye ×3\nGave: 120,000 Gil",
                            "获得：木制阁楼 ×4、煤玉黑染剂 ×3\n给出：120,000 金币",
                            "獲得：木製閣樓 ×4、煤玉黑染劑 ×3\n給出：120,000 金幣"
                        )
                    ),
                    ZhMsg(
                        null,
                        true,
                        0,
                        8,
                        13,
                        0,
                        "收到啦！摆上阁楼之后二楼的采光瞬间变得超棒。",
                        "Got them! Placing the lofts instantly made the upstairs lighting look amazing.",
                        "收到啦！擺上閣樓之後二樓的採光瞬間變得超棒。"
                    ),
                    ZhMsg(
                        2,
                        false,
                        0,
                        8,
                        14,
                        0,
                        "窗帘记得用浮空稍微卡高半格，这样从下面看不会挡住茶几。",
                        "Remember to float the curtains half a grid higher so they don't clip the tea table.",
                        "窗簾記得用浮空稍微卡高半格，這樣從下面看不會擋住茶几。"
                    ),
                    ZhMsg(
                        null,
                        true,
                        0,
                        8,
                        15,
                        0,
                        "学到了，晚上我试着把二楼书房也一起翻新一下！",
                        "Noted! I'll try renovating the upstairs study tonight too.",
                        "學到了，晚上我試著把二樓書房也一起翻新一下！"
                    ),
                    ZhMsg(
                        2,
                        false,
                        0,
                        8,
                        16,
                        0,
                        "装修完记得叫我来参观打卡，顺便帮你打打光拍几张。",
                        "Invite me over for a tour once it's done—I'll help set up lighting for photos!",
                        "裝修完記得叫我來參觀打卡，順便幫你打打光拍幾張。"
                    ),
                    ZhMsg(
                        null,
                        true,
                        0,
                        8,
                        17,
                        0,
                        "一言为定！搞定了立刻给你发房屋门牌号。",
                        "Deal! I'll send you the plot address as soon as it's ready.",
                        "一言為定！搞定了立刻給你發房屋門牌號。"
                    ),
                    ZhMsg(
                        2,
                        false,
                        0,
                        8,
                        18,
                        0,
                        "好嘞，我去清下雇员仓库先～",
                        "Awesome, gonna go clear out my retainers first~",
                        "好嘞，我去清下僱員倉庫先～"
                    ),
                ]
            ),
            // 4. Friend 3 (Leo Vance, China - default) - 10 messages
            new(
                FriendIndex: 3,
                GroupTarget: null,
                NativeLanguage: "zh",
                Replies: ZhRaidPresetReplies,
                Messages:
                [
                    ZhMsg(
                        3,
                        false,
                        1,
                        22,
                        0,
                        0,
                        "昨晚那把 M2S 狂暴前 0.3% 没打掉也太可惜了吧……",
                        "Man, wiping at 0.3% enrage on M2S last night was heartbreaking...",
                        "昨晚那把 M2S 狂暴前 0.3% 沒打掉也太可惜了吧……"
                    ),
                    ZhMsg(
                        null,
                        true,
                        1,
                        22,
                        1,
                        0,
                        "对啊，其实就差两三个爆击，今晚换上新武器肯定稳过。",
                        "Yeah, we were literally two crits short. Tonight with the new weapons it'll melt.",
                        "對啊，其實就差兩三個爆擊，今晚換上新武器肯定穩過。"
                    ),
                    ZhMsg(
                        3,
                        false,
                        1,
                        22,
                        2,
                        0,
                        "我刚去木桩测了十分钟蝰蛇的新循环，团辅里多打了一发祖灵。",
                        "Just spent ten minutes on a dummy testing the new VPR opener—fit an extra Reawaken in buffs.",
                        "我剛去木樁測了十分鐘蝰蛇的新循環，團輔裡多打了一發祖靈。"
                    ),
                    ZhMsg(
                        null,
                        true,
                        1,
                        22,
                        3,
                        0,
                        "牛啊！那我们队里 2 分钟爆发期又能多一大截伤害。",
                        "Nice! That adds a huge chunk to our 2-minute burst window.",
                        "牛啊！那我們隊裡 2 分鐘爆發期又能多一大截傷害。"
                    ),
                    ZhMsg(
                        3,
                        false,
                        1,
                        22,
                        4,
                        0,
                        "不过 2 运站位我还是稍微怕和近战二号撞线，等下能提前进本对一下吗？",
                        "Still a tiny bit worried about crossing tethers with melee 2 on mech 2—can we check spots early?",
                        "不過 2 運站位我還是稍微怕和近戰二號撞線，等下能提前進本對一下嗎？"
                    ),
                    ZhMsg(
                        null,
                        true,
                        1,
                        22,
                        5,
                        0,
                        "可以呀，我把标点方案和斜点安全区都再确认一遍。",
                        "Sure thing, I'll double-check the waymarks and diagonal safe spots.",
                        "可以呀，我把標點方案和斜點安全區都再確認一遍。"
                    ),
                    ZhMsg(
                        3,
                        false,
                        0,
                        7,
                        40,
                        0,
                        "刚换完这周的 730 腿甲，副属性终于把技速压到 2.12 了！",
                        "Just picked up the 730 legs for this week—finally got my GCD down to 2.12!",
                        "剛換完這週的 730 腿甲，副屬性終於把技速壓到 2.12 了！"
                    ),
                    ZhMsg(
                        null,
                        true,
                        0,
                        7,
                        41,
                        0,
                        "恭喜毕业一件！今晚木桩之王准备出山了属于是。",
                        "Grats on the BiS piece! Ready to top the meters tonight.",
                        "恭喜畢業一件！今晚木樁之王準備出山了屬於是。"
                    ),
                    ZhMsg(
                        3,
                        false,
                        0,
                        7,
                        42,
                        0,
                        "哈哈争取不死就是最大输出，晚上见！",
                        "Haha staying alive is the real DPS. See you tonight!",
                        "哈哈爭取不死就是最大輸出，晚上見！"
                    ),
                    ZhMsg(
                        null,
                        true,
                        0,
                        7,
                        43,
                        0,
                        "晚上见！记得提前把爆发药放顺手键位。",
                        "See you tonight! Keep those tinctures on an easy keybind.",
                        "晚上見！記得提前把爆發藥放順手鍵位。"
                    ),
                ]
            ),
            // 5. Friend 4 (Sora Kisaragi, China - default, HIDDEN CHAT) - 10 messages
            new(
                FriendIndex: 4,
                GroupTarget: null,
                NativeLanguage: "zh",
                Replies: ZhSocialPresetReplies,
                Messages:
                [
                    ZhMsg(
                        4,
                        false,
                        2,
                        19,
                        30,
                        0,
                        "下周末要不要一起去旧萨雷安拍几张学者校服合照？",
                        "Wanna take some GPose shots in Old Sharlayan with Scholar AF gear next weekend?",
                        "下週末要不要一起去舊薩雷安拍幾張學者校服合照？"
                    ),
                    ZhMsg(
                        null,
                        true,
                        2,
                        19,
                        32,
                        0,
                        "好呀好呀，我刚染了一套纯白配色，正愁没地方试镜！",
                        "Yes please! I just dyed a pure white set and needed an excuse to shoot.",
                        "好呀好呀，我剛染了一套純白配色，正愁沒地方試鏡！"
                    ),
                    ZhMsg(
                        4,
                        false,
                        2,
                        19,
                        34,
                        0,
                        "图书馆二楼阳台日出时的逆光超级出片，等天晴我们就飞过去。",
                        "The second-floor library balcony at sunrise has dreamy backlighting—let's go on clear weather.",
                        "圖書館二樓陽台日出時的逆光超級出片，等天晴我們就飛過去。"
                    ),
                    ZhMsg(
                        null,
                        true,
                        2,
                        19,
                        36,
                        0,
                        "顺便还能把新买的伞和书本情感动作都用上。",
                        "We can use the new umbrella and book emotes too.",
                        "順便還能把新買的傘和書本情感動作都用上。"
                    ),
                    ZhMsg(
                        4,
                        false,
                        2,
                        19,
                        38,
                        0,
                        "对！我最近又收集了三个新滤镜参数，到时候直接套用给你看看效果。",
                        "Yup! I saved three new shader presets to try out with you.",
                        "對！我最近又收集了三個新濾鏡參數，到時候直接套用給你看看效果。"
                    ),
                    ZhMsg(
                        null,
                        true,
                        2,
                        19,
                        40,
                        0,
                        "太期待了，我先去美容师换个适配的发型。",
                        "Can't wait! Gonna visit the aesthetician for a matching hairstyle first.",
                        "太期待了，我先去美容師換個適配的髮型。"
                    ),
                    ZhMsg(
                        4,
                        false,
                        2,
                        19,
                        42,
                        0,
                        "别忘了带上双人坐骑，拍完还能顺路去厄尔庇斯逛一圈。",
                        "Bring your two-seater mount too—we can swing by Elpis afterward.",
                        "別忘了帶上雙人坐騎，拍完還能順路去厄爾庇斯逛一圈。"
                    ),
                    ZhMsg(
                        null,
                        true,
                        2,
                        19,
                        44,
                        0,
                        "已经塞进快捷栏了，周六下午两点准时集合！",
                        "Already on my hotbar! Saturday 14:00 sharp.",
                        "已經塞進快捷欄了，週六下午兩點準時集合！"
                    ),
                    ZhMsg(
                        4,
                        false,
                        2,
                        19,
                        46,
                        0,
                        "没问题，到时候我在广场传送水晶旁等你～",
                        "Got it, I'll wait by the plaza Aetheryte~",
                        "沒問題，到時候我在廣場傳送水晶旁等你～"
                    ),
                    ZhMsg(null, true, 2, 19, 48, 0, "不见不散！", "See you then!", "不見不散！"),
                ]
            ),
            // 6. Friend 6 (Elias Thorne, USA - English) - 12 messages
            new(
                FriendIndex: 6,
                GroupTarget: null,
                NativeLanguage: "en",
                Replies: EnPresetReplies,
                Messages:
                [
                    FxMsg(
                        6,
                        false,
                        1,
                        18,
                        10,
                        0,
                        "Hey! An S-rank just spawned in Kozama'uka on Hades—need an invite?",
                        "Hey! An S-rank just spawned in Kozama'uka on Hades—need an invite?",
                        "嗨！Hades 服务器的 Kozama'uka 刚刷了一只 S 怪，要进组吗？",
                        "嗨！Hades 伺服器的 Kozama'uka 剛刷了一隻 S 怪，要進組嗎？"
                    ),
                    FxMsg(
                        null,
                        true,
                        1,
                        18,
                        11,
                        0,
                        "Yes please! World-visiting Hades right now.",
                        "Yes please! World-visiting Hades right now.",
                        "要的！我现在马上跨服飞去 Hades。",
                        "要的！我現在馬上跨服飛去 Hades。"
                    ),
                    FxMsg(
                        6,
                        false,
                        1,
                        18,
                        12,
                        0,
                        "Sent party invite! Pull time is in about 3 minutes.",
                        "Sent party invite! Pull time is in about 3 minutes.",
                        "组队邀请发过去啦，大约 3 分钟后开怪。",
                        "組隊邀請發過去啦，大約 3 分鐘後開怪。"
                    ),
                    FxMsg(
                        null,
                        true,
                        1,
                        18,
                        13,
                        0,
                        "Got in just in time, thanks for the quick shout!",
                        "Got in just in time, thanks for the quick shout!",
                        "刚好压线赶上，多谢第一时间喊我！",
                        "剛好壓線趕上，多謝第一時間喊我！"
                    ),
                    FxMsg(
                        6,
                        false,
                        1,
                        18,
                        17,
                        0,
                        "Nice, 40 free nuts and a cracked cluster! Want to hop onto the A-rank train after?",
                        "Nice, 40 free nuts and a cracked cluster! Want to hop onto the A-rank train after?",
                        "稳拿 40 怪物狩猎点数和魔晶石！待会儿要不要顺便蹭一趟 A 怪车？",
                        "穩拿 40 怪物狩獵點數和魔晶石！待會兒要不要順便蹭一趟 A 怪車？"
                    ),
                    FxMsg(
                        null,
                        true,
                        1,
                        18,
                        18,
                        0,
                        "Count me in, I still need tomestones for my alt job's weapon.",
                        "Count me in, I still need tomestones for my alt job's weapon.",
                        "算我一个，我还差不少点数换副职武器呢。",
                        "算我一個，我還差不少點數換副職武器呢。"
                    ),
                    FxMsg(
                        6,
                        false,
                        0,
                        7,
                        10,
                        0,
                        "Morning! Also got 3 fresh Br'aaxskin maps saved up for Saturday.",
                        "Morning! Also got 3 fresh Br'aaxskin maps saved up for Saturday.",
                        "早安！我包里还攒了 3 张周六用的新藏宝图。",
                        "早安！我包裡還攢了 3 張週六用的新藏寶圖。"
                    ),
                    FxMsg(
                        null,
                        true,
                        0,
                        7,
                        12,
                        0,
                        "Awesome! I've got 2 maps in my saddlebag too, should be a rich night.",
                        "Awesome! I've got 2 maps in my saddlebag too, should be a rich night.",
                        "太棒了，我陆行鸟鞍囊里也留了两张，周六绝对大丰收。",
                        "太棒了，我陸行鳥鞍囊裡也留了兩張，週六絕對大豐收。"
                    ),
                    FxMsg(
                        6,
                        false,
                        0,
                        7,
                        14,
                        0,
                        "Fingers crossed the portal stays open past floor 4 this time haha.",
                        "Fingers crossed the portal stays open past floor 4 this time haha.",
                        "希望这次传送门能撑过第四层别把我踢出去哈哈。",
                        "希望這次傳送門能撐過第四層別把我踢出去哈哈。"
                    ),
                    FxMsg(
                        null,
                        true,
                        0,
                        7,
                        15,
                        0,
                        "Last week's back-to-back floor 1 doors were cursed, tonight we break the streak.",
                        "Last week's back-to-back floor 1 doors were cursed, tonight we break the streak.",
                        "上周连着两张图一门直接炸也太邪门了，这周必须打破魔咒！",
                        "上週連著兩張圖一門直接炸也太邪門了，這週必須打破魔咒！"
                    ),
                    FxMsg(
                        6,
                        false,
                        0,
                        7,
                        16,
                        0,
                        "For sure! Catch you around 20:00 JST on Mana.",
                        "For sure! Catch you around 20:00 JST on Mana.",
                        "必须的！大概晚上 8 点（JST）Mana 见。",
                        "必須的！大概晚上 8 點（JST）Mana 見。"
                    ),
                    FxMsg(null, true, 0, 7, 17, 0, "See ya then!", "See you then!", "到时候见！", "到時候見！"),
                ]
            ),
            // 7. Friend 17 (Haruka Sato, Japan) - 10 messages (Japanese)
            new(
                FriendIndex: 17,
                GroupTarget: null,
                NativeLanguage: "ja",
                Replies: JaRaidPresetReplies,
                Messages:
                [
                    FxMsg(
                        17,
                        false,
                        1,
                        20,
                        10,
                        0,
                        "こんばんは！先ほどの極討滅戦ありがとうございました。",
                        "Good evening! Thanks for the Extreme trial run earlier.",
                        "晚上好！刚才的极神讨伐多谢照顾啦。",
                        "晚上好！剛才的極神討伐多謝照顧啦。"
                    ),
                    FxMsg(
                        null,
                        true,
                        1,
                        20,
                        11,
                        0,
                        "こちらこそありがとうございました！白魔のヒールワーク完璧でしたね。",
                        "Thank you too! Your WHM healing was spotless.",
                        "我才要谢谢你！白魔的治疗轴稳得不可思议。",
                        "我才要謝謝你！白魔的治療軸穩得不可思議。"
                    ),
                    FxMsg(
                        17,
                        false,
                        1,
                        20,
                        12,
                        0,
                        "えへへ、そう言ってもらえると嬉しいです。マウントまだ出ませんね…",
                        "Hehe, glad to hear that! Still no mount drop though...",
                        "嘿嘿，被夸得好开心～可惜坐骑还是没见影呢…",
                        "嘿嘿，被誇得好開心～可惜坐騎還是沒見影呢…"
                    ),
                    FxMsg(
                        null,
                        true,
                        1,
                        20,
                        13,
                        0,
                        "あとトーテム30個で交換できそうなので、今週中に取れそうですね！",
                        "You're only 30 totems away from exchanging it, should get it this week!",
                        "再攒 30 个图腾就能直接保底兑换了，这周肯定能毕业！",
                        "再攢 30 個圖騰就能直接保底兌換了，這週肯定能畢業！"
                    ),
                    FxMsg(
                        17,
                        false,
                        0,
                        7,
                        30,
                        0,
                        "今日は21時ごろから周回PT立てようと思ってますが、ご都合いかがですか？",
                        "Thinking of putting up a farm PF around 21:00 today—are you free?",
                        "今天晚上 9 点左右我打算开个极神刷坐骑招募，有空一起来吗？",
                        "今天晚上 9 點左右我打算開個極神刷坐騎招募，有空一起來嗎？"
                    ),
                    FxMsg(
                        null,
                        true,
                        0,
                        7,
                        31,
                        0,
                        "ちょうどその時間は空いています！BH枠で入りますね。",
                        "I'm free right around then! I'll join as shield healer.",
                        "刚好那个时间有空！我切个盾奶来帮忙。",
                        "剛好那個時間有空！我切個盾奶來幫忙。"
                    ),
                    FxMsg(
                        17,
                        false,
                        0,
                        7,
                        32,
                        0,
                        "心強いです！PH/BH揃っていれば募集もすぐ埋まりそうです。",
                        "Awesome! With both healers filled, the PF should fill super fast.",
                        "太安心了！双奶齐了招募应该很快就能组满。",
                        "太安心了！雙奶齊了招募應該很快就能組滿。"
                    ),
                    FxMsg(
                        null,
                        true,
                        0,
                        7,
                        33,
                        0,
                        "募集出したら合言葉を教えてくださいね。",
                        "Send me the PF password once it's up.",
                        "挂好招募记得把暗号发我哦。",
                        "掛好招募記得把暗號發我哦。"
                    ),
                    FxMsg(
                        17,
                        false,
                        0,
                        7,
                        34,
                        0,
                        "はい！あとでお知らせします。今日もよろしくお願いします！",
                        "Will do! I'll message you later—see you tonight!",
                        "好的！待会通知你，今晚也请多关照！",
                        "好的！待會通知你，今晚也請多關照！"
                    ),
                    FxMsg(
                        null,
                        true,
                        0,
                        7,
                        35,
                        0,
                        "こちらこそ、よろしくお願いします！",
                        "Same here, see you tonight!",
                        "彼此彼此，今晚见！",
                        "彼此彼此，今晚見！"
                    ),
                ]
            ),
            // 8. Friend 22 (Minh Nguyen, Vietnam) - 12 messages (Vietnamese)
            new(
                FriendIndex: 22,
                GroupTarget: null,
                NativeLanguage: "vi",
                Replies: ViPresetReplies,
                Messages:
                [
                    FxMsg(
                        22,
                        false,
                        1,
                        22,
                        10,
                        0,
                        "Ê tối nay đi clear lại M1S-M3S không? Bên mình đang thiếu 1 healer nè.",
                        "Hey, wanna reclear M1S-M3S tonight? Our party needs 1 healer.",
                        "喂今晚去清 M1S-M3S 吗？我们队正好缺一个治疗位。",
                        "喂今晚去清 M1S-M3S 嗎？我們隊正好缺一個治療位。"
                    ),
                    FxMsg(
                        null,
                        true,
                        1,
                        22,
                        11,
                        0,
                        "Đi luôn bạn ơi! Mấy giờ mọi người bắt đầu vậy?",
                        "I'm down! What time is everyone starting?",
                        "去呀！你们几点开始打？",
                        "去呀！你們幾點開始打？"
                    ),
                    FxMsg(
                        22,
                        false,
                        1,
                        22,
                        12,
                        0,
                        "Khoảng 20:30 giờ Việt Nam (22:30 JST) nha, đủ người là vô luôn.",
                        "Around 20:30 Vietnam time (22:30 JST), going in once full.",
                        "大概越南时间 20:30（东京 22:30），人齐就进本。",
                        "大概越南時間 20:30（東京 22:30），人齊就進本。"
                    ),
                    FxMsg(
                        null,
                        true,
                        1,
                        22,
                        13,
                        0,
                        "Ok hợp lý quá, giờ đó mình xong hết việc rồi. Cần mình đi Học Giả hay Chiêm Tinh?",
                        "Works perfectly, I'm done with everything by then. Want SCH or AST?",
                        "这个时间超合适，我那会儿刚好忙完。需要我打学者还是占星？",
                        "這個時間超合適，我那會兒剛好忙完。需要我打學者還是占星？"
                    ),
                    FxMsg(
                        22,
                        false,
                        1,
                        22,
                        14,
                        0,
                        "Bạn đi Học Giả đi, có khiên dày đánh tầng 3 cho nhàn.",
                        "Go Scholar, big shields make floor 3 so chill.",
                        "你玩学者吧，盾厚打三层安逸很多。",
                        "你玩學者吧，盾厚打三層安逸很多。"
                    ),
                    FxMsg(
                        null,
                        true,
                        1,
                        22,
                        15,
                        0,
                        "Chốt luôn! Mình chuẩn bị sẵn đồ ăn với thuốc hết rồi.",
                        "Locked in! Already got food and potions ready.",
                        "妥了！食物和爆发药我都备齐了。",
                        "妥了！食物和爆發藥我都備齊了。"
                    ),
                    FxMsg(
                        22,
                        false,
                        0,
                        8,
                        5,
                        0,
                        "Sáng nay check đồ mới thấy hôm qua rớt được cái nhẫn luôn, hên xỉu!",
                        "Checked my inventory this morning and noticed I won the ring yesterday—so lucky!",
                        "今早清包才发现昨天居然骰到了戒指，运气太欧了！",
                        "今早清包才發現昨天居然骰到了戒指，運氣太歐了！"
                    ),
                    FxMsg(
                        null,
                        true,
                        0,
                        8,
                        6,
                        0,
                        "Chúc mừng nha! Tuần sau chỉ cần lấy thêm vũ khí nữa là đẹp.",
                        "Congrats! Next week just grab the weapon and you're golden.",
                        "恭喜恭喜！下周再拿把武器就完美了。",
                        "恭喜恭喜！下週再拿把武器就完美了。"
                    ),
                    FxMsg(
                        22,
                        false,
                        0,
                        8,
                        7,
                        0,
                        "Cảm ơn nhiều nhé! Cuối tuần rảnh thì qua Tonberry uống trà ở nhà FC tụi mình chơi.",
                        "Thanks a ton! Swing by our FC house on Tonberry for tea this weekend.",
                        "多谢！周末有空来 Tonberry 我们部队房喝茶逛逛呀。",
                        "多謝！週末有空來 Tonberry 我們部隊房喝茶逛逛呀。"
                    ),
                    FxMsg(
                        null,
                        true,
                        0,
                        8,
                        8,
                        0,
                        "Nhất định rồi, cuối tuần mình ghé chụp vài tấm hình kỷ niệm.",
                        "For sure, I'll drop by this weekend for some screenshots.",
                        "一定的，周末一定去打卡拍几张合照。",
                        "一定的，週末一定去打卡拍幾張合照。"
                    ),
                    FxMsg(
                        22,
                        false,
                        0,
                        8,
                        9,
                        0,
                        "Ok hẹn bạn tối nay 20:30 nha!",
                        "Cool, see you tonight at 20:30!",
                        "行，那今晚 20:30 见！",
                        "行，那今晚 20:30 見！"
                    ),
                    FxMsg(null, true, 0, 8, 10, 0, "Hẹn gặp tối nay!", "See you tonight!", "晚上见！", "晚上見！"),
                ]
            ),
            // 9. Friend 23 (Linh Pham, Vietnam) - 10 messages (Vietnamese)
            new(
                FriendIndex: 23,
                GroupTarget: null,
                NativeLanguage: "vi",
                Replies: ViPresetReplies,
                Messages:
                [
                    FxMsg(
                        23,
                        false,
                        1,
                        19,
                        15,
                        0,
                        "Bộ váy mới ở event lần này nhuộm màu hồng pastel nhìn cưng xỉu luôn á!",
                        "The new event dress dyed pastel pink looks adorable!",
                        "这次活动的新裙子染成淡粉色也太可爱了吧！",
                        "這次活動的新裙子染成淡粉色也太可愛了吧！"
                    ),
                    FxMsg(
                        null,
                        true,
                        1,
                        19,
                        16,
                        0,
                        "Công nhận luôn, mình cũng mới phối thử với đôi giày bốt trắng nhìn hợp cực kỳ.",
                        "Agreed! I just paired it with white boots and it matches so well.",
                        "确实！我还搭了一双白色长靴，超级配。",
                        "確實！我還搭了一雙白色長靴，超級配。"
                    ),
                    FxMsg(
                        23,
                        false,
                        1,
                        19,
                        17,
                        0,
                        "Bạn có làm nhiệm vụ bộ tộc mới chưa? Có cái emote nhảy dễ thương lắm.",
                        "Have you done the new allied society quests yet? The dance emote is super cute.",
                        "你做新的友好部族任务了吗？新给的跳舞动作超萌。",
                        "你做新的友好部族任務了嗎？新給的跳舞動作超萌。"
                    ),
                    FxMsg(
                        null,
                        true,
                        1,
                        19,
                        18,
                        0,
                        "Mình đang cày mỗi ngày nè, chắc mai là mở khóa được emote đó rồi.",
                        "Doing them daily—should unlock that emote tomorrow!",
                        "每天都在清呢，大概明天就能解锁那个动作了。",
                        "每天都在清呢，大概明天就能解鎖那個動作了。"
                    ),
                    FxMsg(
                        23,
                        false,
                        0,
                        7,
                        50,
                        0,
                        "À chiều nay bạn có đi săn kho báu với mọi người bên Carbuncle không?",
                        "Oh, are you joining our Carbuncle treasure map run this afternoon?",
                        "对了，今天下午要不要跟我们一起去 Carbuncle 挖宝？",
                        "對了，今天下午要不要跟我們一起去 Carbuncle 挖寶？"
                    ),
                    FxMsg(
                        null,
                        true,
                        0,
                        7,
                        51,
                        0,
                        "Có chứ! Mình còn 3 bản đồ trong túi, lát mang qua góp vui luôn.",
                        "Totally! I have 3 maps left in my bag to bring along.",
                        "去呀！我包里还留着 3 张图，等会儿一起开。",
                        "去呀！我包裡還留著 3 張圖，等會兒一起開。"
                    ),
                    FxMsg(
                        23,
                        false,
                        0,
                        7,
                        52,
                        0,
                        "Tuyệt vời! Để mình chuẩn bị sẵn vài cái bánh ngọt làm quà may mắn.",
                        "Awesome! I'll bring some sweet pastries as good-luck charms.",
                        "太棒了！我再去搓点小甜点当幸运符。",
                        "太棒了！我再去搓點小甜點當幸運符。"
                    ),
                    FxMsg(
                        null,
                        true,
                        0,
                        7,
                        53,
                        0,
                        "Mong hôm nay mở cửa thông một mạch tới tầng cuối luôn!",
                        "Hope we sail straight through the portal to the final floor today!",
                        "希望今天能一路绿灯直通最底层！",
                        "希望今天能一路綠燈直通最底層！"
                    ),
                    FxMsg(
                        23,
                        false,
                        0,
                        7,
                        54,
                        0,
                        "Lần này nhất định full clear, hẹn 16:00 nha!",
                        "Full clear for sure this time—see you at 16:00!",
                        "这次一定通关拿大奖，16 点见！",
                        "這次一定通關拿大獎，16 點見！"
                    ),
                    FxMsg(
                        null,
                        true,
                        0,
                        7,
                        55,
                        0,
                        "Ok hẹn gặp chiều nay nhé!",
                        "Sounds good, see you this afternoon!",
                        "好嘞下午见！",
                        "好嘞下午見！"
                    ),
                ]
            ),
            // 10. Friend 26 (Chloe Mercer, Australia - English) - 10 messages
            new(
                FriendIndex: 26,
                GroupTarget: null,
                NativeLanguage: "en",
                Replies: EnPresetReplies,
                Messages:
                [
                    FxMsg(
                        26,
                        false,
                        1,
                        20,
                        5,
                        0,
                        "Hey Aoi! Are you around for Mentor Roulette later tonight?",
                        "Hey Aoi! Are you around for Mentor Roulette later tonight?",
                        "嗨 Aoi！今晚晚些时候要不要一起排几把导师随机？",
                        "嗨 Aoi！今晚晚些時候要不要一起排幾把導師隨機？"
                    ),
                    FxMsg(
                        null,
                        true,
                        1,
                        20,
                        6,
                        0,
                        "Always down for Mentor Roulette! How far are you on the Astrope grind?",
                        "Always down for Mentor Roulette! How far are you on the Astrope grind?",
                        "随时奉陪！你的 2000 把天马进度到哪了？",
                        "隨時奉陪！你的 2000 場天馬進度到哪了？"
                    ),
                    FxMsg(
                        26,
                        false,
                        1,
                        20,
                        7,
                        0,
                        "Just crossed 1,640 runs! Getting super close now.",
                        "Just crossed 1,640 runs! Getting super close now.",
                        "刚突破 1640 把啦！离毕业越来越近了。",
                        "剛突破 1640 場啦！離畢業越來越近了。"
                    ),
                    FxMsg(
                        null,
                        true,
                        1,
                        20,
                        8,
                        0,
                        "Whoa, 360 to go! Hopefully no Extreme Ramuh pops today haha.",
                        "Whoa, 360 to go! Hopefully no Extreme Ramuh pops today haha.",
                        "哇只剩 360 把了！祈祷今天千万别排到极拉姆哈。",
                        "哇只剩 360 場了！祈禱今天千萬別排到極拉姆哈。"
                    ),
                    FxMsg(
                        26,
                        false,
                        1,
                        20,
                        9,
                        0,
                        "Don't jinx it—we got Extreme Shiva twice in a row yesterday!",
                        "Don't jinx it—we got Extreme Shiva twice in a row yesterday!",
                        "别乌鸦嘴，我昨天还连排到两把极希瓦呢！",
                        "別烏鴉嘴，我昨天還連排到兩場極希瓦呢！"
                    ),
                    FxMsg(
                        null,
                        true,
                        1,
                        20,
                        10,
                        0,
                        "At least Shiva is quick once everyone figures out the staff/sword swaps.",
                        "At least Shiva is quick once everyone figures out the staff/sword swaps.",
                        "好歹希瓦看懂剑杖切换之后打得还是挺快的。",
                        "好歹希瓦看懂劍杖切換之後打得還是挺快的。"
                    ),
                    FxMsg(
                        26,
                        false,
                        0,
                        7,
                        25,
                        0,
                        "True! Just finished my coffee and logging into Tonberry now.",
                        "True! Just finished my coffee and logging into Tonberry now.",
                        "确实！刚喝完咖啡，现在正登录 Tonberry。",
                        "確實！剛喝完咖啡，現在正登入 Tonberry。"
                    ),
                    FxMsg(
                        null,
                        true,
                        0,
                        7,
                        26,
                        0,
                        "Nice, send a tell when you're ready to queue a couple!",
                        "Nice, send a tell when you're ready to queue a couple!",
                        "行，准备好排本了随时私聊喊我！",
                        "行，準備好排本了隨時私聊喊我！"
                    ),
                    FxMsg(
                        26,
                        false,
                        0,
                        7,
                        27,
                        0,
                        "Will do—gonna grab my Gunbreaker gear set and ping you.",
                        "Will do—gonna grab my Gunbreaker gear set and ping you.",
                        "好嘞，我切个绝枪套装就喊你。",
                        "好嘞，我切個絕槍套裝就喊你。"
                    ),
                    FxMsg(null, true, 0, 7, 28, 0, "Ready whenever!", "Ready whenever!", "随时等你！", "隨時等你！"),
                ]
            ),
            // 11. Friend 28 (Camille Laurent, France - French) - 10 messages
            new(
                FriendIndex: 28,
                GroupTarget: null,
                NativeLanguage: "fr",
                Replies: FrPresetReplies,
                Messages:
                [
                    FxMsg(
                        28,
                        false,
                        1,
                        17,
                        10,
                        0,
                        "Coucou Aoi ! Tu as vu les nouveaux meubles de la mise à jour ?",
                        "Hey Aoi! Did you see the new housing furnishings from the patch?",
                        "嗨 Aoi！你看到这次更新的新房屋家具了吗？",
                        "嗨 Aoi！你看到這次更新的新房屋家具了嗎？"
                    ),
                    FxMsg(
                        null,
                        true,
                        1,
                        17,
                        12,
                        0,
                        "Oui ! La verrière botanique est magnifique, j'en veux absolument une pour mon studio.",
                        "Yes! The botanical conservatory window is gorgeous—I totally want one for my studio.",
                        "看了！那个植物花房玻璃窗美极了，我好想在自己小屋里放一个。",
                        "看了！那個植物花房玻璃窗美極了，我好想在自己小屋裡放一個。"
                    ),
                    FxMsg(
                        28,
                        false,
                        1,
                        17,
                        14,
                        0,
                        "J'ai déjà commencé à décorer mon appartement à Lavandière avec, tu veux passer voir ?",
                        "I already started decorating my Lavender Beds apartment with it—wanna come see?",
                        "我已经用它在薰衣草苗圃公寓开始装修了，要不要来看看？",
                        "我已經用它在薰衣草苗圃公寓開始裝修了，要不要來看看？"
                    ),
                    FxMsg(
                        null,
                        true,
                        1,
                        17,
                        16,
                        0,
                        "Avec grand plaisir ! J'apporte mon appareil GPosé pour prendre quelques photos.",
                        "Would love to! Bringing my GPose setup to snap a few photos.",
                        "太想看啦！我带上摄影滤镜过去帮你拍几张照。",
                        "太想看啦！我帶上攝影濾鏡過去幫你拍幾張照。"
                    ),
                    FxMsg(
                        28,
                        false,
                        0,
                        6,
                        40,
                        0,
                        "Bonjour ! Le coin lecture près de la fenêtre est enfin terminé.",
                        "Morning! The reading nook by the window is finally finished.",
                        "早安！窗边的阅读小角落终于布置完工啦。",
                        "早安！窗邊的閱讀小角落終於佈置完工啦。"
                    ),
                    FxMsg(
                        null,
                        true,
                        0,
                        6,
                        42,
                        0,
                        "Superbe ! Quelle teinture as-tu utilisée pour les rideaux ?",
                        "Awesome! What dye did you use for the curtains?",
                        "太赞了！窗帘你用的是哪款染剂呀？",
                        "太讚了！窗簾你用的是哪款染劑呀？"
                    ),
                    FxMsg(
                        28,
                        false,
                        0,
                        6,
                        44,
                        0,
                        "J'ai choisi Blanc Pur et Rose Pastel pour garder une ambiance très douce.",
                        "I picked Pure White and Pastel Pink to keep a super soft vibe.",
                        "我挑了无瑕白配淡粉色，整体氛围特别温柔。",
                        "我挑了無瑕白配淡粉色，整體氛圍特別溫柔。"
                    ),
                    FxMsg(
                        null,
                        true,
                        0,
                        6,
                        46,
                        0,
                        "Très bon choix, ça va être parfait pour des clichés au lever du soleil.",
                        "Great choice, it's going to look amazing for sunrise shots.",
                        "好有品味，日出光线打进来拍起来绝对绝美。",
                        "好有品味，日出光線打進來拍起來絕對絕美。"
                    ),
                    FxMsg(
                        28,
                        false,
                        0,
                        6,
                        48,
                        0,
                        "On se retrouve ce week-end pour la séance photo alors !",
                        "Let's meet up this weekend for the photoshoot then!",
                        "那我们周末约起来一起拍写真吧！",
                        "那我們週末約起來一起拍寫真吧！"
                    ),
                    FxMsg(
                        null,
                        true,
                        0,
                        6,
                        50,
                        0,
                        "C'est noté, à très vite Camille !",
                        "Noted, see you soon Camille!",
                        "记好啦，很快见 Camille！",
                        "記好啦，很快見 Camille！"
                    ),
                ]
            ),
            // 12. Friend 30 (Lukas Weber, Germany - German) - 10 messages
            new(
                FriendIndex: 30,
                GroupTarget: null,
                NativeLanguage: "de",
                Replies: DePresetReplies,
                Messages:
                [
                    FxMsg(
                        30,
                        false,
                        1,
                        16,
                        20,
                        0,
                        "Hallo Aoi! Hast du diese Woche schon alle wöchentlichen Steine voll?",
                        "Hi Aoi! Did you cap your weekly tomestones yet?",
                        "你好 Aoi！这周的神典石上限你刷满了吗？",
                        "你好 Aoi！這週的神典石上限你刷滿了嗎？"
                    ),
                    FxMsg(
                        null,
                        true,
                        1,
                        16,
                        22,
                        0,
                        "Fast! Mir fehlen nur noch etwa 90 Steine bis zum Cap.",
                        "Almost! I'm only missing about 90 tomestones to cap.",
                        "快了！还差大概 90 点神典石就满周上限了。",
                        "快了！還差大概 90 點神典石就滿週上限了。"
                    ),
                    FxMsg(
                        30,
                        false,
                        1,
                        16,
                        24,
                        0,
                        "Perfekt, dann können wir heute Abend schnell ein Experten-Zufallsinhalt laufen.",
                        "Perfect, then we can run a quick Expert Roulette tonight.",
                        "太好了，那今晚我们刚好快速打一把专家随机。",
                        "太好了，那今晚我們剛好快速打一場專家隨機。"
                    ),
                    FxMsg(
                        null,
                        true,
                        1,
                        16,
                        26,
                        0,
                        "Klingt super! Soll ich als Heiler anmelden, damit die Wartezeit kurz bleibt?",
                        "Sounds great! Should I queue as healer for instant pop?",
                        "听起来超棒！要不要我排治疗这样秒进本？",
                        "聽起來超棒！要不要我排治療這樣秒進本？"
                    ),
                    FxMsg(
                        30,
                        false,
                        1,
                        16,
                        28,
                        0,
                        "Ja gerne, ich gehe als Krieger rein – Instant-Invite garantiert!",
                        "Yes please, I'll go as Warrior—instant queue guaranteed!",
                        "太欢迎了，我切战士进组——保证瞬间排进去！",
                        "太歡迎了，我切戰士進組——保證瞬間排進去！"
                    ),
                    FxMsg(
                        null,
                        true,
                        1,
                        16,
                        30,
                        0,
                        "Und danach probieren wir vielleicht noch deine neuen Gerichte für den Raid aus.",
                        "And afterward maybe we can test your new raid dishes.",
                        "打完顺便还可以试试你新搓的高难料理。",
                        "打完順便還可以試試你新搓的高難料理。"
                    ),
                    FxMsg(
                        30,
                        false,
                        0,
                        6,
                        15,
                        0,
                        "Guten Morgen! Ich habe über Nacht 60 HQ-Mahlzeiten vorgekocht.",
                        "Good morning! I pre-crafted 60 HQ meals overnight.",
                        "早安！我昨晚顺手先搓了 60 份 HQ 料理备着。",
                        "早安！我昨晚順手先搓了 60 份 HQ 料理備著。"
                    ),
                    FxMsg(
                        null,
                        true,
                        0,
                        6,
                        16,
                        0,
                        "Wahnsinn, du bist echt unser bester Chefkoch auf Shiva!",
                        "Amazing, you're truly our best chef on Shiva!",
                        "厉害呀，你真是 Shiva 最靠谱的大厨！",
                        "厲害呀，你真是 Shiva 最靠譜的大廚！"
                    ),
                    FxMsg(
                        30,
                        false,
                        0,
                        6,
                        17,
                        0,
                        "Immer gerne! Bis um 20:00 Uhr MEZ im Spiel.",
                        "Always happy to help! See you in-game at 20:00 CET.",
                        "不客气！欧服晚上 8 点游戏里见。",
                        "不客氣！歐服晚上 8 點遊戲裡見。"
                    ),
                    FxMsg(
                        null,
                        true,
                        0,
                        6,
                        18,
                        0,
                        "Bis später, Lukas!",
                        "See you later, Lukas!",
                        "待会见 Lukas！",
                        "待會見 Lukas！"
                    ),
                ]
            ),
            // 13. Static (Arcadion Savage Static, China) - 14 messages
            new(
                FriendIndex: null,
                GroupTarget: ShowcaseTarget.Static,
                NativeLanguage: "zh",
                Replies: ZhRaidPresetReplies,
                Messages:
                [
                    ZhMsg(
                        3,
                        false,
                        1,
                        20,
                        50,
                        0,
                        "大家今晚 21:00 JST 准时进本对吧，我先把招募加密挂好？",
                        "Everyone good for 21:00 JST tonight? I'll put up the private PF.",
                        "大家今晚 21:00 JST 準時進本對吧，我先把招募加密掛好？"
                    ),
                    ZhMsg(
                        0,
                        false,
                        1,
                        20,
                        51,
                        0,
                        "到齐！我已经吃完HQ料理站在九号解决方案啦。",
                        "Here! Already ate HQ food and standing in Solution Nine.",
                        "到齊！我已經吃完 HQ 料理站在九號解決方案啦。"
                    ),
                    ZhMsg(
                        1,
                        false,
                        1,
                        20,
                        52,
                        0,
                        "我也准备好了，今晚先顺手把 1-3 层 CD 清完。",
                        "Ready too—let's sweep 1-3 reclears first tonight.",
                        "我也準備好了，今晚先順手把 1-3 層 CD 清完。"
                    ),
                    ZhMsg(
                        5,
                        false,
                        1,
                        20,
                        53,
                        0,
                        "等我半分钟修个装备！马上进来。",
                        "Give me 30 seconds to repair gear, joining right now!",
                        "等我半分鐘修個裝備！馬上進來。"
                    ),
                    ZhMsg(
                        null,
                        true,
                        1,
                        20,
                        54,
                        0,
                        "今天我给大家带了新搓的爆发药，进本前缺的扣 1 我发。",
                        "Brought fresh tinctures for everyone—type 1 before we pull if you need some.",
                        "今天我給大家帶了新搓的爆發藥，進本前缺的扣 1 我發。"
                    ),
                    ZhMsg(
                        6,
                        false,
                        1,
                        20,
                        55,
                        0,
                        "111！老板大气，我正好还剩 5 瓶。",
                        "111! Generous! I'm down to my last 5 bottles.",
                        "111！老闆大氣，我正好還剩 5 瓶。"
                    ),
                    ZhMsg(
                        7,
                        false,
                        1,
                        20,
                        56,
                        0,
                        "1 层一把过！这波团辅对齐也太舒服了。",
                        "One-shot floor 1! Those raid buff alignments felt awesome.",
                        "1 層一把過！這波團輔對齊也太舒服了。"
                    ),
                    ZhMsg(
                        2,
                        false,
                        1,
                        21,
                        30,
                        0,
                        "2 层箱子出了黑魔武器和药，按分配表优先法系！",
                        "Floor 2 dropped the BLM weapon and twine—goes to caster per sheet!",
                        "2 層箱子出了黑魔武器和藥，按分配表優先法系！"
                    ),
                    ZhMsg(
                        3,
                        false,
                        1,
                        22,
                        10,
                        0,
                        "3 层机制也一次稳过，今晚手感热得发烫啊！",
                        "Clean one-shot on floor 3 too—everyone's on fire tonight!",
                        "3 層機制也一次穩過，今晚手感熱得發燙啊！"
                    ),
                    ZhMsg(
                        null,
                        true,
                        0,
                        8,
                        35,
                        0,
                        "昨晚 1-3 层四十分钟速通收工也太爽了吧，今天继续推进四层！",
                        "Clearing 1-3 in 40 minutes last night felt amazing—onward to floor 4 today!",
                        "昨晚 1-3 層四十分鐘速通收工也太爽了吧，今天繼續推進四層！"
                    ),
                    ZhMsg(
                        0,
                        false,
                        0,
                        8,
                        37,
                        0,
                        "是呀，今天我们主要练四层后半段的狂暴前走位，稳住就能过本。",
                        "Yeah! Today let's focus on clean movement in the second half of M4S.",
                        "是呀，今天我們主要練四層後半段的狂暴前走位，穩住就能過本。"
                    ),
                    ZhMsg(
                        5,
                        false,
                        0,
                        8,
                        39,
                        0,
                        "我刚刚又把四层时间轴减伤表看了一遍，舞伴这次绑给近战位。",
                        "Reviewed the M4S timeline—keeping Dance Partner on melee this run.",
                        "我剛剛又把四層時間軸減傷表看了一遍，舞伴這次綁給近戰位。"
                    ),
                    ZhMsg(
                        1,
                        false,
                        0,
                        8,
                        41,
                        0,
                        "没问题，开怪前五秒我先开减伤覆盖第一波分散。",
                        "Got it, I'll prep mitigation 5 seconds pre-pull for the first spread.",
                        "沒問題，開怪前五秒我先開減傷覆蓋第一波分散。"
                    ),
                    ZhMsg(
                        null,
                        true,
                        0,
                        8,
                        43,
                        0,
                        "今晚争取一把见狂暴然后顺利过本！冲冲冲～",
                        "Let's push straight to clear tonight! Let's go~",
                        "今晚爭取一把見狂暴然後順利過本！衝衝衝～"
                    ),
                ]
            ),
            // 14. Free Company (Astral Atelier, China) - 12 messages
            new(
                FriendIndex: null,
                GroupTarget: ShowcaseTarget.FreeCompany,
                NativeLanguage: "zh",
                Replies: ZhSocialPresetReplies,
                Messages:
                [
                    ZhMsg(
                        2,
                        false,
                        1,
                        19,
                        0,
                        0,
                        "部队潜艇刚从灰海返航，带回了一整箱沉船饰品和维修材料！",
                        "Submarines just returned from Sea of Ash with salvage and repair mats!",
                        "部隊潛艇剛從灰海返航，帶回了一整箱沉船飾品和維修材料！"
                    ),
                    ZhMsg(
                        6,
                        false,
                        1,
                        19,
                        2,
                        0,
                        "太棒了，我等下把剩下的三艘船也顺便派出去。",
                        "Awesome, I'll dispatch the remaining three subs right away.",
                        "太棒了，我等下把剩下的三艘船也順便派出去。"
                    ),
                    ZhMsg(
                        null,
                        true,
                        1,
                        19,
                        5,
                        0,
                        "话说这周的部队特效还开经验提升 II 和传送优惠 II 吗？",
                        "Are we keeping Heat of Battle II & Reduced Rates II up this week?",
                        "話說這週的部隊特效還開經驗提升 II 和傳送優惠 II 嗎？"
                    ),
                    ZhMsg(
                        8,
                        false,
                        1,
                        19,
                        8,
                        0,
                        "开着呢，高难日晚上八点还会额外换一次装备耐久减免。",
                        "Yep! And we'll swap in Gear Maintenance on raid nights at 20:00.",
                        "開著呢，高難日晚上八點還會額外換一次裝備耐久減免。"
                    ),
                    ZhMsg(
                        10,
                        false,
                        1,
                        19,
                        12,
                        0,
                        "刚把部队地下室改成了小型温泉庭院，大家回家记得去泡泡！",
                        "Turned the FC basement into a mini hot-spring courtyard—come soak!",
                        "剛把部隊地下室改成了小型溫泉庭院，大家回家記得去泡泡！"
                    ),
                    ZhMsg(
                        12,
                        false,
                        1,
                        19,
                        15,
                        0,
                        "哇好会整活！我这就带两把竖琴去地下室伴奏。",
                        "Ooh fancy! Bringing my harps down for live ambient music.",
                        "哇好會整活！我這就帶兩把豎琴去地下室伴奏。"
                    ),
                    ZhMsg(
                        null,
                        true,
                        0,
                        7,
                        45,
                        0,
                        "早安大家～刚回部队房看到新温泉太治愈了！",
                        "Morning everyone~ Just saw the new basement hot spring, so cozy!",
                        "早安大家～剛回部隊房看到新溫泉太治癒了！"
                    ),
                    ZhMsg(
                        2,
                        false,
                        0,
                        7,
                        47,
                        0,
                        "哈哈里面还能卡坐姿泡脚，记得找那块平滑石头试试。",
                        "Haha you can clip sitting emotes by the smooth rock too!",
                        "哈哈裡面還能卡坐姿泡腳，記得找那塊平滑石頭試試。"
                    ),
                    ZhMsg(
                        6,
                        false,
                        0,
                        7,
                        49,
                        0,
                        "箱子里刚补了一批新幻化染色剂和宠物，新来的小伙伴自取哈。",
                        "Restocked glam dyes and minions in the FC chest—help yourselves!",
                        "箱子裡剛補了一批新幻化染劑和寵物，新來的夥伴自取哈。"
                    ),
                    ZhMsg(
                        9,
                        false,
                        0,
                        7,
                        51,
                        0,
                        "谢大佬投喂！顺便问下下午有人一起排日随吗？",
                        "Thanks for the goodies! Anyone down for roulettes this afternoon?",
                        "謝大佬投餵！順便問下下午有人一起排日隨嗎？"
                    ),
                    ZhMsg(
                        null,
                        true,
                        0,
                        7,
                        53,
                        0,
                        "我大概五点后上线清随机，到时候在部队频道喊一声就行。",
                        "I'll be on around 17:00 for roulettes—just shout in FC chat!",
                        "我大概五點後上線清隨機，到時候在部隊頻道喊一聲就行。"
                    ),
                    ZhMsg(
                        2,
                        false,
                        0,
                        7,
                        55,
                        0,
                        "好耶，晚上大家一起热闹起来～",
                        "Yay, gonna be a lively evening~",
                        "好耶，晚上大家一起熱鬧起來～"
                    ),
                ]
            ),
            // 15. CWLS 1 (Mana Raid Lounge, Japan) - 12 messages (Japanese)
            new(
                FriendIndex: null,
                GroupTarget: ShowcaseTarget.Cwls1,
                NativeLanguage: "ja",
                Replies: JaRaidPresetReplies,
                Messages:
                [
                    FxMsg(
                        1,
                        false,
                        1,
                        20,
                        30,
                        0,
                        "今夜22時から4層クリ目行けるヒラさんいらっしゃいますか？",
                        "Any healers free for an M4S clear party tonight at 22:00?",
                        "今晚 22 点有治疗朋友能来打四层过本队吗？",
                        "今晚 22 點有治療朋友能來打四層過本隊嗎？"
                    ),
                    FxMsg(
                        17,
                        false,
                        1,
                        20,
                        31,
                        0,
                        "白魔（PH）なら出せます！軽減相談もOKです。",
                        "I can come as WHM (pure healer)! Happy to coordinate mitigation.",
                        "白魔（PH）可以来！减伤也很乐意配合。",
                        "白魔（PH）可以來！減傷也很樂意配合。"
                    ),
                    FxMsg(
                        null,
                        true,
                        1,
                        20,
                        32,
                        0,
                        "自分も学者（BH）で入れます！残りDPS1名ですね？",
                        "I can hop in as SCH (barrier healer) too! Just 1 DPS left?",
                        "我也能切学者（BH）进队！那只差 1 个 DPS 了？",
                        "我也能切學者（BH）進隊！那只差 1 個 DPS 了？"
                    ),
                    FxMsg(
                        20,
                        false,
                        1,
                        20,
                        33,
                        0,
                        "竜騎士空いてたら参加したいです！",
                        "I'd love to join as Dragoon if melee is open!",
                        "近战还有空位的话龙骑申请参战！",
                        "近戰還有空位的話龍騎申請參戰！"
                    ),
                    FxMsg(
                        1,
                        false,
                        1,
                        20,
                        35,
                        0,
                        "フルパ揃いました！パス「1145」で募集立てますね。",
                        "Full party! Putting up PF with pass 1145.",
                        "满员啦！我现在挂招募暗号 1145。",
                        "滿員啦！我現在掛招募暗號 1145。"
                    ),
                    FxMsg(
                        17,
                        false,
                        1,
                        20,
                        37,
                        0,
                        "入りました～よろしくお願いします！",
                        "Joined~ Let's do this!",
                        "进组啦～请多关照！",
                        "進組啦～請多關照！"
                    ),
                    FxMsg(
                        null,
                        true,
                        1,
                        22,
                        40,
                        0,
                        "お疲れ様でした！最後のLB3タイミング完璧でしたね！",
                        "GGs everyone! That final LB3 timing was clutch!",
                        "辛苦啦！最后那波三段极限技时机太绝了！",
                        "辛苦啦！最後那波三段極限技時機太絕了！"
                    ),
                    FxMsg(
                        20,
                        false,
                        1,
                        22,
                        42,
                        0,
                        "クリアありがとうございます！初クリア嬉しいです！",
                        "Thank you so much for my first clear!!",
                        "多谢大家带过本！拿到初通成就好开心！",
                        "多謝大家帶過本！拿到初通成就好開心！"
                    ),
                    FxMsg(
                        1,
                        false,
                        0,
                        7,
                        15,
                        0,
                        "おはようございます！昨晩はお疲れ様でした。今日は1-4消化募集とかありますか？",
                        "Morning! GGs last night. Anyone looking for 1-4 reclears today?",
                        "早安！昨晚辛苦啦，今天有人一起清 1-4 层吗？",
                        "早安！昨晚辛苦啦，今天有人一起清 1-4 層嗎？"
                    ),
                    FxMsg(
                        null,
                        true,
                        0,
                        7,
                        18,
                        0,
                        "夜21時以降なら何層でも補欠いけますよ～",
                        "After 21:00 I can fill any floor~",
                        "晚上 9 点之后任意层数缺人都能来补位～",
                        "晚上 9 點之後任意層數缺人都能來補位～"
                    ),
                    FxMsg(
                        17,
                        false,
                        0,
                        7,
                        20,
                        0,
                        "私も21時半から空いてます！足りなければいつでもどうぞ。",
                        "I'm free from 21:30 too! Ping anytime if short.",
                        "我 21 点半后也有空，缺奶随时叫我。",
                        "我 21 點半後也有空，缺補隨時叫我。"
                    ),
                    FxMsg(
                        20,
                        false,
                        0,
                        7,
                        22,
                        0,
                        "今夜もよろしくお願いします！",
                        "Looking forward to tonight too!",
                        "今晚也请多关照！",
                        "今晚也請多關照！"
                    ),
                ]
            ),
            // 16. CWLS 2 (Elemental Hunt Relay, English) - 10 messages
            new(
                FriendIndex: null,
                GroupTarget: ShowcaseTarget.Cwls2,
                NativeLanguage: "en",
                Replies: EnPresetReplies,
                Messages:
                [
                    FxMsg(
                        6,
                        false,
                        1,
                        21,
                        5,
                        0,
                        "[A-Rank Train] Dawntrail 12-mark train starting in 5 mins from Shaaloani!",
                        "[A-Rank Train] Dawntrail 12-mark train starting in 5 mins from Shaaloani!",
                        "【A 怪列车】7.0 新大陆 12 只连车 5 分钟后从夏劳尼荒野发车！",
                        "【A 怪列車】7.0 新大陸 12 隻連車 5 分鐘後從夏勞尼荒野發車！"
                    ),
                    FxMsg(
                        26,
                        false,
                        1,
                        21,
                        6,
                        0,
                        "Porting to Hhusatahwi now, thanks for scouting!",
                        "Porting to Hhusatahwi now, thanks for scouting!",
                        "正在传送去夏劳尼，辛苦车头探点啦！",
                        "正在傳送去夏勞尼，辛苦車頭探點啦！"
                    ),
                    FxMsg(
                        null,
                        true,
                        1,
                        21,
                        7,
                        0,
                        "On my way too! Let me grab a hunt party in PF.",
                        "On my way too! Let me grab a hunt party in PF.",
                        "我也在路上了，去招募板蹭个狩猎队。",
                        "我也在路上了，去招募板蹭個狩獵隊。"
                    ),
                    FxMsg(
                        30,
                        false,
                        1,
                        21,
                        20,
                        0,
                        "Clean train, zero early pulls! 240 nuts in 12 minutes.",
                        "Clean train, zero early pulls! 240 nuts in 12 minutes.",
                        "超顺畅的一趟车，零抢开！12 分钟白拿 240 狩猎点。",
                        "超順暢的一趟車，零搶開！12 分鐘白拿 240 狩獵點。"
                    ),
                    FxMsg(
                        27,
                        false,
                        0,
                        6,
                        50,
                        0,
                        "Heads up: S-Rank Neyoozoteel popped on Tonberry (Kozama'uka X:14 Y:26).",
                        "Heads up: S-Rank Neyoozoteel popped on Tonberry (Kozama'uka X:14 Y:26).",
                        "报点：Tonberry 的 Kozama'uka (14, 26) 刚刷了 S 怪！",
                        "報點：Tonberry 的 Kozama'uka (14, 26) 剛刷了 S 怪！"
                    ),
                    FxMsg(
                        null,
                        true,
                        0,
                        6,
                        51,
                        0,
                        "World-visiting Tonberry now! Hold pull for 2 mins if possible.",
                        "World-visiting Tonberry now! Hold pull for 2 mins if possible.",
                        "正在跨服去 Tonberry，方便的话帮忙等两分钟！",
                        "正在跨服去 Tonberry，方便的話幫忙等兩分鐘！"
                    ),
                    FxMsg(
                        26,
                        false,
                        0,
                        6,
                        52,
                        0,
                        "Confirmed pull timer at ET 12:00 (~2m), plenty of time!",
                        "Confirmed pull timer at ET 12:00 (~2m), plenty of time!",
                        "确认 ET 12:00（约两分钟后）开怪，时间很充足！",
                        "確認 ET 12:00（約兩分鐘後）開怪，時間很充足！"
                    ),
                    FxMsg(
                        6,
                        false,
                        0,
                        6,
                        55,
                        0,
                        "Got credit! Thanks for the relay callout.",
                        "Got credit! Thanks for the relay callout.",
                        "摸到满分啦，多谢频道报点！",
                        "摸到滿分啦，多謝頻道報點！"
                    ),
                    FxMsg(
                        null,
                        true,
                        0,
                        6,
                        56,
                        0,
                        "Got mine too, appreciate the quick call!",
                        "Got mine too, appreciate the quick call!",
                        "我也吃满奖励了，感谢速报！",
                        "我也吃滿獎勵了，感謝速報！"
                    ),
                    FxMsg(
                        27,
                        false,
                        0,
                        6,
                        57,
                        0,
                        "Anytime—happy hunting everyone!",
                        "Anytime—happy hunting everyone!",
                        "客气客气，祝大家狩猎愉快！",
                        "客氣客氣，祝大家狩獵愉快！"
                    ),
                ]
            ),
            // 17. CWLS 3 (JP Craft & Market, Japanese) - 10 messages (Japanese)
            new(
                FriendIndex: null,
                GroupTarget: ShowcaseTarget.Cwls3,
                NativeLanguage: "ja",
                Replies: JaCraftPresetReplies,
                Messages:
                [
                    FxMsg(
                        18,
                        false,
                        1,
                        18,
                        30,
                        0,
                        "新式装備の最新マクロ組んでみましたが、初期品質ゼロから100%行けました！",
                        "Built a new macro for the crafted gear—hits 100% HQ from zero initial quality!",
                        "试着写了新式装备的制作宏，零初期品质也能直接 100% HQ！",
                        "試著寫了新式裝備的製作巨集，零初期品質也能直接 100% HQ！"
                    ),
                    FxMsg(
                        null,
                        true,
                        1,
                        18,
                        32,
                        0,
                        "すごい！食事だけで薬なしでも回せますか？",
                        "Whoa! Does it work with food only and no Crafter's Draught?",
                        "好厉害！只需要吃料理不喝药水也能稳搓吗？",
                        "好厲害！只需要吃料理不喝藥水也能穩搓嗎？"
                    ),
                    FxMsg(
                        18,
                        false,
                        1,
                        18,
                        34,
                        0,
                        "加工精度4950以上あれば食事のみで安定しますよ～",
                        "With 4950+ Control it's completely stable on food alone~",
                        "只要加工精度够 4950，单吃料理就稳稳出 HQ～",
                        "只要加工精度夠 4950，單吃料理就穩穩出 HQ～"
                    ),
                    FxMsg(
                        19,
                        false,
                        1,
                        18,
                        36,
                        0,
                        "ついでに伝説素材の価格が少し下がり始めてるので今のうちですね！",
                        "Also legendary mat prices are starting to dip—great time to stock up!",
                        "顺便提醒传说采集材料开始降价了，趁现在屯一波刚好！",
                        "順便提醒傳說採集材料開始降價了，趁現在屯一波剛好！"
                    ),
                    FxMsg(
                        null,
                        true,
                        1,
                        18,
                        38,
                        0,
                        "情報助かります！霊砂と合わせて今のうちに買い足しておきます。",
                        "Thanks for the tip! Buying extra mats and aethersands right now.",
                        "情报太及时了！我顺便把灵砂一起补满。",
                        "情報太及時了！我順便把靈砂一起補滿。"
                    ),
                    FxMsg(
                        18,
                        false,
                        0,
                        7,
                        5,
                        0,
                        "おはようございます！今朝のリテイナーがレア染色を2個拾ってきました。",
                        "Morning! My retainer brought back two rare dyes this morning.",
                        "早安！今早雇员探险带回了两瓶稀有染剂。",
                        "早安！今早僱員探險帶回了兩瓶稀有染劑。"
                    ),
                    FxMsg(
                        19,
                        false,
                        0,
                        7,
                        7,
                        0,
                        "うらやましい！うちは今日も魚ばかりでした…",
                        "Jealous! Mine just brought back more fish again...",
                        "好羡慕！我家雇员今天又只带回一堆鱼…",
                        "好羨慕！我家僱員今天又只帶回一堆魚…"
                    ),
                    FxMsg(
                        null,
                        true,
                        0,
                        7,
                        9,
                        0,
                        "あるあるですねｗ 今日もしばらくクラフター日和になりそうです。",
                        "Classic retainer RNG lol. Looks like another cozy crafting day.",
                        "哈哈太真实了，今天看来又是愉快的搓线日常。",
                        "哈哈太真實了，今天看來又是愉快的製作日常。"
                    ),
                    FxMsg(
                        18,
                        false,
                        0,
                        7,
                        11,
                        0,
                        "もし新式の代行依頼があればいつでもお声かけください～",
                        "Let me know anytime if you need help crafting crafted sets~",
                        "如果有人需要代搓新式装备随时在贝里喊一声就好～",
                        "如果有人需要代搓新式裝備隨時在貝裡喊一聲就好～"
                    ),
                    FxMsg(
                        null,
                        true,
                        0,
                        7,
                        13,
                        0,
                        "ありがとうございます、助かります！",
                        "Thanks, much appreciated!",
                        "太感谢啦！",
                        "太感謝啦！"
                    ),
                ]
            ),
            // 18. CWLS 4 (SEA & VN Casual Hub, Vietnamese) - 10 messages (Vietnamese)
            new(
                FriendIndex: null,
                GroupTarget: ShowcaseTarget.Cwls4,
                NativeLanguage: "vi",
                Replies: ViPresetReplies,
                Messages:
                [
                    FxMsg(
                        24,
                        false,
                        1,
                        20,
                        0,
                        0,
                        "Tối nay có ai đi roulette chung cho vui không nè?",
                        "Anyone want to run roulettes together tonight for fun?",
                        "今晚有人一起打每日随机玩吗？",
                        "今晚有人一起打每日隨機玩嗎？"
                    ),
                    FxMsg(
                        22,
                        false,
                        1,
                        20,
                        2,
                        0,
                        "Có mình đây! Đang thiếu EXP cày nghề Tank lên 100.",
                        "I'm in! Still leveling my Tank job to 100.",
                        "算我一个！刚好给坦克副职刷经验冲 100 级。",
                        "算我一個！剛好給坦克副職刷經驗衝 100 級。"
                    ),
                    FxMsg(
                        25,
                        false,
                        1,
                        20,
                        4,
                        0,
                        "Cho mình ké 1 slot DPS nha, mới đổi đồ xong đang muốn test.",
                        "Save me a DPS slot! Just geared up and wanna test my damage.",
                        "给我也留一个 DPS 位，刚换完装备想试下输出。",
                        "給我也留一個 DPS 位，剛換完裝備想試下輸出。"
                    ),
                    FxMsg(
                        null,
                        true,
                        1,
                        20,
                        6,
                        0,
                        "Vậy mình đi Healer là đủ team 4 người luôn rồi!",
                        "Then I'll go Healer and we've got a full light party!",
                        "那我切治疗刚好凑齐 4 人小队！",
                        "那我切治療剛好湊齊 4 人小隊！"
                    ),
                    FxMsg(
                        23,
                        false,
                        1,
                        20,
                        10,
                        0,
                        "Vô được Alliance Raid mới nữa thì càng vui, lâu rồi chưa đi 24 người.",
                        "Even better if we queue the new Alliance Raid—haven't done 24-man in a while.",
                        "待会顺便排把新 24 人团本也很欢乐，好久没去了。",
                        "待會順便排把新 24 人團本也很歡樂，好久沒去了。"
                    ),
                    FxMsg(
                        null,
                        true,
                        1,
                        20,
                        40,
                        0,
                        "Trận vừa rồi cười xỉu luôn, boss còn 1% mà cả đội né trượt haha.",
                        "That last run had me dying—boss at 1% and half the alliance ate the cleave haha.",
                        "刚才那把太好笑了，Boss 剩 1% 大家一起吃技能躺一半哈哈。",
                        "剛才那把太好笑了，Boss 剩 1% 大家一起吃技能躺一半哈哈。"
                    ),
                    FxMsg(
                        24,
                        false,
                        0,
                        7,
                        35,
                        0,
                        "Chào buổi sáng mọi người! Cuối tuần này mình làm buổi farm thú cưỡi Cực nhé?",
                        "Good morning everyone! Shall we do an Extreme mount farm this weekend?",
                        "大家早安！这周末要不要组织一波极神坐骑刷本车？",
                        "大家早安！這週末要不要組織一波極神坐騎刷本車？"
                    ),
                    FxMsg(
                        25,
                        false,
                        0,
                        7,
                        37,
                        0,
                        "Ủng hộ hai tay! Mình vẫn chưa rớt con cáo lửa nào luôn.",
                        "Two thumbs up! I still haven't gotten the mount drop yet.",
                        "举双手赞成！我到现在一只坐骑都还没掉过。",
                        "舉雙手贊成！我到現在一隻坐騎都還沒掉過。"
                    ),
                    FxMsg(
                        null,
                        true,
                        0,
                        7,
                        39,
                        0,
                        "Mình tham gia với, tối thứ Bảy 20:00 tụ họp bên Tonberry nha!",
                        "Count me in! Let's gather Saturday 20:00 on Tonberry!",
                        "我也参加！周六晚上 8 点在 Tonberry 集合吧！",
                        "我也參加！週六晚上 8 點在 Tonberry 集合吧！"
                    ),
                    FxMsg(
                        22,
                        false,
                        0,
                        7,
                        41,
                        0,
                        "Ok chốt kèo cuối tuần luôn!",
                        "Locked in for the weekend!",
                        "好嘞周末不见不散！",
                        "好嘞週末不見不散！"
                    ),
                ]
            ),
            // 19. Linkshell 1 (Eorzea Treasure Maps, China) - 10 messages
            new(
                FriendIndex: null,
                GroupTarget: ShowcaseTarget.Linkshell1,
                NativeLanguage: "zh",
                Replies: ZhSocialPresetReplies,
                Messages:
                [
                    ZhMsg(
                        6,
                        false,
                        1,
                        21,
                        50,
                        0,
                        "昨晚厄尔庇斯连开四次传送门直通底层，大家每人分了快 80 万金！",
                        "Four straight Elpis portals to the final floor last night—almost 800k gil each!",
                        "昨晚厄爾庇斯連開四次傳送門直通底層，大家每人分了快 80 萬金！"
                    ),
                    ZhMsg(
                        null,
                        true,
                        1,
                        21,
                        52,
                        0,
                        "太红了吧！我昨晚没赶上简直亏了一个亿。",
                        "What insane RNG! Missing last night feels like losing a fortune.",
                        "太紅了吧！我昨晚沒趕上簡直虧了一個億。"
                    ),
                    ZhMsg(
                        14,
                        false,
                        1,
                        21,
                        54,
                        0,
                        "没事，今晚图莱尤拉宝图车还差两张图，我多挖了两张备用。",
                        "No worries, tonight's Tural map train still has spots—I gathered two extra maps.",
                        "沒事，今晚圖萊尤拉寶圖車還差兩張圖，我多挖了兩張備用。"
                    ),
                    ZhMsg(
                        21,
                        false,
                        1,
                        21,
                        56,
                        0,
                        "我也刚去板子扫了三张便宜图，坐等 20:00 JST 发车！",
                        "Sniped three cheap maps off the marketboard too—ready for 20:00 JST!",
                        "我也剛去板子掃了三張便宜圖，坐等 20:00 JST 發車！"
                    ),
                    ZhMsg(
                        null,
                        true,
                        1,
                        21,
                        58,
                        0,
                        "这次一定要出稀有新时尚配饰盒！",
                        "Manifesting the rare new fashion accessory coffer tonight!",
                        "這次一定要出稀有新時尚配飾盒！"
                    ),
                    ZhMsg(
                        6,
                        false,
                        0,
                        7,
                        20,
                        0,
                        "早安各位挖宝人，记得提前清空背包和陆行鸟鞍囊格子哈。",
                        "Morning treasure hunters! Remember to clear bag & saddlebag slots ahead of time.",
                        "早安各位挖寶人，記得提前清空背包和陸行鳥鞍囊格子哈。"
                    ),
                    ZhMsg(
                        14,
                        false,
                        0,
                        7,
                        22,
                        0,
                        "已经清出两页空格了，准备满载而归！",
                        "Cleared two whole inventory pages—ready for loot!",
                        "已經清出兩頁空格了，準備滿載而歸！"
                    ),
                    ZhMsg(
                        null,
                        true,
                        0,
                        7,
                        24,
                        0,
                        "大家今晚优先打什么区？夏劳尼还是遗产之地？",
                        "Which zone first tonight? Shaaloani or Heritage Found?",
                        "大家今晚優先打什麼區？夏勞尼還是遺產之地？"
                    ),
                    ZhMsg(
                        6,
                        false,
                        0,
                        7,
                        26,
                        0,
                        "先从夏劳尼西部水晶出发顺时针绕一圈最快，19:55 开始组人。",
                        "Start west from Shaaloani clockwise—forming party at 19:55.",
                        "先從夏勞尼西部水晶出發順時針繞一圈最快，19:55 開始組人。"
                    ),
                    ZhMsg(
                        null,
                        true,
                        0,
                        7,
                        28,
                        0,
                        "收到，晚上准时上车！",
                        "Copy that, hopping on board tonight!",
                        "收到，晚上準時上車！"
                    ),
                ]
            ),
            // 20. Linkshell 2 (Bahamut Night Owls, China) - 10 messages
            new(
                FriendIndex: null,
                GroupTarget: ShowcaseTarget.Linkshell2,
                NativeLanguage: "zh",
                Replies: ZhSocialPresetReplies,
                Messages:
                [
                    ZhMsg(
                        9,
                        false,
                        1,
                        23,
                        5,
                        0,
                        "深夜党集合！金碟时尚品鉴这周 80 分只需要染色对吗？",
                        "Night owls assemble! Does Fashion Report this week hit 80 with dyes only?",
                        "深夜黨集合！金碟時尚品鑑這週 80 分只需要染色對嗎？"
                    ),
                    ZhMsg(
                        12,
                        false,
                        1,
                        23,
                        7,
                        0,
                        "对！武器和手套染煤烟黑，鞋子染卫月红就能直接拿满 6 万金碟币。",
                        "Yep! Soot Black on weapon/gloves and Dalamud Red on boots gets easy 60k MGP.",
                        "對！武器和手套染煤煙黑，鞋子染衛月紅就能直接拿滿 6 萬金碟幣。"
                    ),
                    ZhMsg(
                        null,
                        true,
                        1,
                        23,
                        9,
                        0,
                        "省心！顺便等下整点去抢一下喷风机会吗？",
                        "Easy! Wanna catch the top-of-the-hour Leap of Faith or Any Way the Wind Blows?",
                        "省心！順便等下整點去搶一下噴風機會嗎？"
                    ),
                    ZhMsg(
                        15,
                        false,
                        1,
                        23,
                        11,
                        0,
                        "每次喷风我都站最角落第三把就被吹下去，今晚来玄学站位。",
                        "Typhoon knocks me off round 3 every time—trying lucky corner strats tonight.",
                        "每次噴風我都站最角落第三把就被吹下去，今晚來玄學站位。"
                    ),
                    ZhMsg(
                        16,
                        false,
                        1,
                        23,
                        13,
                        0,
                        "刚打完深层迷宫 100 层，今天手气不错开出了一只黑猫。",
                        "Just cleared floor 100 Deep Dungeon and appraised a black cat minion!",
                        "剛打完深層迷宮 100 層，今天手氣不錯開出了一隻黑貓。"
                    ),
                    ZhMsg(
                        null,
                        true,
                        0,
                        6,
                        30,
                        0,
                        "欧皇啊！黑猫宠物现在板子上还挺贵的呢。",
                        "Lucky! That minion still sells for a nice chunk on the marketboard.",
                        "歐皇啊！黑貓寵物現在板子上還挺貴的呢。"
                    ),
                    ZhMsg(
                        16,
                        false,
                        0,
                        6,
                        32,
                        0,
                        "自己留着用啦，站在肩上超级可爱。",
                        "Keeping it for myself—it sits on my shoulder and looks adorable.",
                        "自己留著用啦，站在肩上超級可愛。"
                    ),
                    ZhMsg(
                        9,
                        false,
                        0,
                        6,
                        34,
                        0,
                        "今天晚上还打算去水都广场听演奏吗，听说十点有小型音乐会。",
                        "Heading to Limsa plaza tonight for the bard concert at 22:00?",
                        "今天晚上還打算去水都廣場聽演奏嗎，聽說十點有小型音樂會。"
                    ),
                    ZhMsg(
                        null,
                        true,
                        0,
                        6,
                        36,
                        0,
                        "去去去！带上荧光棒道具一起去捧场。",
                        "Totally! Bringing glowsticks to cheer in the front row.",
                        "去去去！帶上螢光棒道具一起去捧場。"
                    ),
                    ZhMsg(
                        12,
                        false,
                        0,
                        6,
                        38,
                        0,
                        "那今晚十点广场水池见，别忘了换好看的常服～",
                        "See you by the Limsa fountain at 22:00—wear something cozy~",
                        "那今晚十點廣場水池見，別忘了換好看的常服～"
                    ),
                ]
            ),
        ];

    private static ShowcaseMessageTemplate ZhMsg(
        int? senderIndex,
        bool outgoing,
        int daysAgo,
        int hour,
        int minute,
        int second,
        string zhHans,
        string enTranslation,
        string zhHant,
        MessageKind kind = MessageKind.Chat,
        TrilingualText? Detail = null
    ) =>
        new(
            senderIndex,
            outgoing,
            daysAgo,
            hour,
            minute,
            second,
            new(zhHans, zhHans, zhHant),
            kind,
            Detail,
            new(enTranslation, zhHans, zhHant)
        );

    private static ShowcaseMessageTemplate FxMsg(
        int? senderIndex,
        bool outgoing,
        int daysAgo,
        int hour,
        int minute,
        int second,
        string nativeText,
        string enTranslation,
        string zhHansTranslation,
        string zhHantTranslation
    ) =>
        new(
            senderIndex,
            outgoing,
            daysAgo,
            hour,
            minute,
            second,
            new(nativeText, nativeText, nativeText),
            MessageKind.Chat,
            null,
            new(enTranslation, zhHansTranslation, zhHantTranslation)
        );
}
#endif
