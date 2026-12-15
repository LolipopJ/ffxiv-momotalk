#if DEBUG
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Debug;

internal static partial class ShowcaseDataset
{
    private static readonly PlayerIdentity SelfPlayer = new(SelfContentId, "Aoi Hoshino", 78, "Bahamut");

    private static readonly int[] StaticMemberIndices = [-1, 0, 1, 2, 3, 5, 6, 7];

    private static readonly FriendSeed[] FriendSeeds =
    [
        // 1-8 (7 static members use FFXIV role nameplate colors + 1 non-static violet)
        new(
            new(0x5C00_0000_0000_0101UL, "Kana Tachibana", 78, "Bahamut"),
            new(["Raid", "Healer"], ["高难", "治疗"], ["高難", "治療"]),
            0x1F8A5B,
            new(
                "Main SCH/AST co-healer. Prefers 21:00 JST raid prep and always brings extra raid food.",
                "主力学者/占星搭档，习惯晚上 9 点（JST）开打前集合，经常帮忙带满高难爆发药和料理。",
                "主力學者/占星搭檔，習慣晚上 9 點（JST）開打前集合，經常幫忙帶滿高難爆發藥與料理。"
            )
        ),
        new(
            new(0x5C00_0000_0000_0102UL, "Ren Takahashi", 70, "Chocobo"),
            new(["Japan", "Raid", "Tank"], ["日本", "高难", "防护"], ["日本", "高難", "防護"]),
            0x2E7AC5,
            new(
                "Japanese MT Paladin & craft mentor. Runs daily roulettes after work.",
                "日本固定队主坦骑士兼生产导师，下班后会清每日随机。",
                "日本固定隊主坦騎士兼生產導師，下班後會清每日隨機。"
            )
        ),
        new(
            new(0x5C00_0000_0000_0103UL, "Mina Serizawa", 72, "Tonberry"),
            new(["DPS", "Craft", "Housing"], ["输出", "生产", "装修"], ["輸出", "生產", "裝修"]),
            0xC0392B,
            new(
                "PCT/BLM caster in the static & housing designer on Elemental. Trades furniture & dyes on weekends.",
                "固定队绘灵/黑魔法系兼 Elemental 装修大师，周末经常互换家具和染剂。",
                "固定隊繪靈/黑魔法系兼 Elemental 裝修大師，週末經常互換家具與染劑。"
            )
        ),
        new(
            new(0x5C00_0000_0000_0104UL, "Leo Vance", 48, "Ixion"),
            new(["Raid", "DPS"], ["高难", "输出"], ["高難", "輸出"]),
            0xC0392B,
            new(
                "VPR/NIN melee DPS. Reliable callouts for mechanics.",
                "蝰蛇/忍者近战位，报机制超级稳定。",
                "蝰蛇/忍者近戰位，報機制超級穩定。"
            )
        ),
        new(
            new(0x5C00_0000_0000_0105UL, "Sora Kisaragi", 45, "Carbuncle"),
            new(["RP", "Glam"], ["拍照", "幻化"], ["拍照", "幻化"]),
            0x7C3AED,
            new(
                "GPose enthusiast & glamour collector. Usually hanging out in Limsa.",
                "重度幻化与摄影玩家，常驻利姆萨广场拍照。",
                "重度幻化與攝影玩家，常駐利姆薩廣場拍照。"
            )
        ),
        new(
            new(0x5C00_0000_0000_0106UL, "Hana Fujimoto", 61, "Titan"),
            new(["Raid", "Mentor"], ["高难", "导师"], ["高難", "導師"]),
            0xC0392B,
            new(
                "DNC/BRD phys ranged. Runs Unreal & Alliance raids.",
                "舞者/诗人远敏位，周末会一起打幻巧和团队任务。",
                "舞者/詩人遠敏位，週末會一起打幻巧與團隊任務。"
            )
        ),
        new(
            new(0x5C00_0000_0000_0107UL, "Elias Thorne", 49, "Hades"),
            new(["USA", "Tank", "Hunt"], ["美国", "防护", "狩猎"], ["美國", "防護", "狩獵"]),
            0x2E7AC5,
            new(
                "US ST Gunbreaker in the static; S-rank hunt scout and map portal enjoyer.",
                "美籍固定队副坦绝枪，平时也是 S 怪情报员兼藏宝图常客。",
                "美籍固定隊副坦絕槍，平時也是 S 怪情報員兼藏寶圖常客。"
            )
        ),
        new(
            new(0x5C00_0000_0000_0108UL, "Yuki Minase", 93, "Asura"),
            new(["UK", "DPS", "Craft"], ["英国", "输出", "生产"], ["英國", "輸出", "生產"]),
            0xC0392B,
            new(
                "UK RPR/SAM melee DPS in the static; omni-crafter and Ocean Fishing title hunter.",
                "英国固定队近战输出兼全能工匠，平时热衷出海垂钓冲称号。",
                "英國固定隊近戰輸出兼全能工匠，平時熱衷出海垂釣衝稱號。"
            )
        ),
        // 9-32 (24 new friends: China untagged, Japan, Vietnam, USA/AU/SG, France, Germany)
        new(
            new(0x5C00_0000_0000_0109UL, "Lin Yue", 78, "Bahamut"),
            new(["Raid", "Caster"], ["高难", "法系"], ["高難", "法系"]),
            null,
            new(
                "PCT/BLM caster who tracks every GCD timeline.",
                "绘灵/黑魔双修法系，每次开荒都会帮忙记时间轴。",
                "繪靈/黑魔雙修法系，每次開荒都會幫忙記時間軸。"
            )
        ),
        new(
            new(0x5C00_0000_0000_010AUL, "Zhou Ran", 70, "Chocobo"),
            new(["PvP", "Crystalline"], ["PVP", "水晶冲突"], ["PVP", "水晶衝突"]),
            null,
            new(
                "Queues ranked Crystalline Conflict every evening.",
                "每晚固定打几把水晶冲突段位赛。",
                "每晚固定打幾場水晶衝突段位賽。"
            )
        ),
        new(
            new(0x5C00_0000_0000_010BUL, "Su Nian", 72, "Tonberry"),
            new(["Gather", "Island"], ["采集", "无人岛"], ["採集", "無人島"]),
            null,
            null
        ),
        new(
            new(0x5C00_0000_0000_010CUL, "Gu Qing", 48, "Ixion"),
            new(["Ultimate", "Tank"], ["绝本", "防护"], ["絕本", "防護"]),
            null,
            new(
                "Cleared all 5 Ultimates; loves helping prog backups.",
                "五绝全通主坦，经常来救火补位。",
                "五絕全通主坦，經常來救火補位。"
            )
        ),
        new(
            new(0x5C00_0000_0000_010DUL, "Shen Mo", 45, "Carbuncle"),
            new(["Glam", "Bard"], ["幻化", "演奏"], ["幻化", "演奏"]),
            null,
            new(
                "Hosts weekend bard performances in Gridania.",
                "周末常在森都水车旁搞乐团合奏。",
                "週末常在森都水車旁辦樂團合奏。"
            )
        ),
        new(
            new(0x5C00_0000_0000_010EUL, "Lu Yao", 61, "Titan"),
            new(["Blue Mage", "Achievement"], ["青魔", "成就"], ["青魔", "成就"]),
            null,
            null
        ),
        new(
            new(0x5C00_0000_0000_010FUL, "Tang Qi", 49, "Hades"),
            new(["Eureka", "Bozja"], ["优雷卡", "博兹雅"], ["優雷卡", "博茲雅"]),
            null,
            new(
                "Field operation regular, always up for BA or DRS.",
                "优雷卡与博兹雅钉子户，随时可开 BA 和女王古殿。",
                "優雷卡與博茲雅常駐玩家，隨時可開 BA 與女王古殿。"
            )
        ),
        new(
            new(0x5C00_0000_0000_0110UL, "Bai Xi", 93, "Asura"),
            new(["Deep Dungeon", "Solo"], ["死宫", "单刷"], ["死宮", "單刷"]),
            null,
            null
        ),
        new(
            new(0x5C00_0000_0000_0111UL, "Wen Yan", 78, "Bahamut"),
            new(["Story", "Craft"], ["剧情", "生产"], ["劇情", "生產"]),
            null,
            new(
                "Lore enthusiast who reads every side quest dialogue.",
                "考据党，支线剧情一字不漏全看完。",
                "考據黨，支線劇情一字不漏全看完。"
            )
        ),
        new(
            new(0x5C00_0000_0000_0112UL, "Haruka Sato", 70, "Chocobo"),
            new(["Japan", "Healer"], ["日本", "治疗"], ["日本", "治療"]),
            null,
            new(
                "Japanese WHM main on Chocobo. Very polite in PF.",
                "Chocobo 服务器的日本白魔玩家，招募交流特别友善。",
                "Chocobo 伺服器的日本白魔玩家，招募交流特別友善。"
            )
        ),
        new(
            new(0x5C00_0000_0000_0113UL, "Kaito Nakamura", 48, "Ixion"),
            new(["Japan", "Craft", "Market"], ["日本", "生产", "板子"], ["日本", "生產", "板子"]),
            null,
            null
        ),
        new(
            new(0x5C00_0000_0000_0114UL, "Mei Kobayashi", 49, "Hades"),
            new(["Japan", "Housing", "RP"], ["日本", "装修", "拍照"], ["日本", "裝修", "拍照"]),
            null,
            new(
                "Runs a cozy Japanese cafe studio in Shirogane.",
                "在白银乡开了一间日系咖啡厅主题摄影棚。",
                "在白銀鄉開了一間日系咖啡廳主題攝影棚。"
            )
        ),
        new(
            new(0x5C00_0000_0000_0115UL, "Daichi Mori", 61, "Titan"),
            new(["Japan", "Ultimate"], ["日本", "绝本"], ["日本", "絕本"]),
            null,
            new(
                "Japanese DRG main who loves clean uptime strats.",
                "日本龙骑玩家，擅长分享高难近战贪输出解法。",
                "日本龍騎玩家，擅長分享高難近戰貪輸出解法。"
            )
        ),
        new(
            new(0x5C00_0000_0000_0116UL, "Yuna Aoki", 93, "Asura"),
            new(["Japan", "Maps"], ["日本", "挖宝"], ["日本", "挖寶"]),
            null,
            null
        ),
        new(
            new(0x5C00_0000_0000_0117UL, "Minh Nguyen", 72, "Tonberry"),
            new(["Vietnam", "Raid", "DPS"], ["越南", "高难", "输出"], ["越南", "高難", "輸出"]),
            null,
            new(
                "Vietnamese SAM/RPR main on Tonberry. Friendly PF regular.",
                "Tonberry 的越南武士/钐镰客玩家，高难招募常客。",
                "Tonberry 的越南武士/釤鐮客玩家，高難招募常客。"
            )
        ),
        new(
            new(0x5C00_0000_0000_0118UL, "Linh Pham", 45, "Carbuncle"),
            new(["Vietnam", "Glam", "Casual"], ["越南", "幻化", "休闲"], ["越南", "幻化", "休閒"]),
            null,
            new(
                "Vietnamese healer & glamour enthusiast on Carbuncle.",
                "Carbuncle 的越南治疗与幻化爱好者。",
                "Carbuncle 的越南治療與幻化愛好者。"
            )
        ),
        new(
            new(0x5C00_0000_0000_0119UL, "Tuan Tran", 72, "Tonberry"),
            new(["Vietnam", "Craft", "Maps"], ["越南", "生产", "挖宝"], ["越南", "生產", "挖寶"]),
            null,
            null
        ),
        new(
            new(0x5C00_0000_0000_011AUL, "An Le", 78, "Bahamut"),
            new(["Vietnam", "Trials"], ["越南", "讨伐"], ["越南", "討伐"]),
            null,
            new(
                "Vietnamese RDM mentor who helps sprout clear Extremes.",
                "越南赤魔导师，经常带豆芽打极神坐骑。",
                "越南赤魔導師，經常帶豆芽刷極神坐騎。"
            )
        ),
        new(
            new(0x5C00_0000_0000_011BUL, "Chloe Mercer", 72, "Tonberry"),
            new(["Australia", "Raid", "Tank"], ["澳大利亚", "高难", "防护"], ["澳大利亞", "高難", "防護"]),
            null,
            new(
                "Australian GNB main on Tonberry; active in GMT+10 evenings.",
                "澳大利亚绝枪战士玩家，GMT+10 晚间常在线。",
                "澳大利亞絕槍戰士玩家，GMT+10 晚間常在線。"
            )
        ),
        new(
            new(0x5C00_0000_0000_011CUL, "Marcus Tan", 72, "Tonberry"),
            new(["Singapore", "Mentor"], ["新加坡", "导师"], ["新加坡", "導師"]),
            null,
            null
        ),
        new(
            new(0x5C00_0000_0000_011DUL, "Camille Laurent", 63, "Moogle"),
            new(["France", "RP", "Glam"], ["法国", "拍照", "幻化"], ["法國", "拍照", "幻化"]),
            null,
            new(
                "French glamour designer & housing photographer.",
                "法国幻化设计师与房屋摄影师。",
                "法國幻化設計師與房屋攝影師。"
            )
        ),
        new(
            new(0x5C00_0000_0000_011EUL, "Julien Moreau", 63, "Moogle"),
            new(["France", "Raid"], ["法国", "高难"], ["法國", "高難"]),
            null,
            new(
                "French BLM main who enjoys blind prog runs.",
                "法国黑魔玩家，最喜欢初见盲开高难本。",
                "法國黑魔玩家，最喜歡初見盲開高難本。"
            )
        ),
        new(
            new(0x5C00_0000_0000_011FUL, "Lukas Weber", 42, "Shiva"),
            new(["Germany", "Raid", "Craft"], ["德国", "高难", "生产"], ["德國", "高難", "生產"]),
            null,
            new(
                "German WAR & culinaire crafter on Shiva.",
                "德国战士与烹调师玩家，战前必给大家发满HQ料理。",
                "德國戰士與烹調師玩家，戰前必給大家發滿 HQ 料理。"
            )
        ),
        new(
            new(0x5C00_0000_0000_0120UL, "Hannah Becker", 42, "Shiva"),
            new(["Germany", "Hunt"], ["德国", "狩猎"], ["德國", "狩獵"]),
            null,
            null
        ),
    ];

    private static readonly GroupSeed[] GroupSeeds =
    [
        new(
            ShowcaseTarget.FreeCompany,
            ConversationKind.FreeCompany,
            0x5F00_0000_0000_0001UL,
            0,
            "Astral Atelier",
            new(
                "FC Buffs: Heat of Battle II & Reduced Rates II every raid night.",
                "部队特效：每周高难日固定开启战斗经验提升 II 与传送优惠 II。",
                "部隊特效：每週高難日固定開啟戰鬥經驗提升 II 與傳送優惠 II。"
            ),
            new(0xC0392B, 0xE07A5F, GroupAvatarIcon.Lantern, 0xFFFDF5)
        ),
        new(
            ShowcaseTarget.Cwls1,
            ConversationKind.CrossWorldLinkshell,
            1700000001u,
            1,
            "Mana Raid Lounge",
            new(
                "Cross-world PF fill & clear helper channel on Mana.",
                "Mana 大区跨服招募补位与过本互助频道。",
                "Mana 大區跨服招募補位與過本互助頻道。"
            ),
            new(0x14848B, 0x2A9D8F, GroupAvatarIcon.CrossWorld, 0xFFFFFF)
        ),
        new(
            ShowcaseTarget.Cwls2,
            ConversationKind.CrossWorldLinkshell,
            1700000002u,
            2,
            "Elemental Hunt Relay",
            new(
                "Cross-world S-rank & A-rank hunt train relay.",
                "Elemental 跨服 S 怪与 A 怪狩猎列车报点频道。",
                "Elemental 跨服 S 怪與 A 怪狩獵列車報點頻道。"
            ),
            new(null, 0xD97706, GroupAvatarIcon.Flame, 0xFFFFFF)
        ),
        new(
            ShowcaseTarget.Cwls3,
            ConversationKind.CrossWorldLinkshell,
            1700000003u,
            3,
            "Eorzea Craft Market",
            new(
                "Japanese crafter chat for master recipes & marketboard prices.",
                "日服生产玩家交流新配方、搓线宏与板子行情。",
                "日服生產玩家交流新配方、製作巨集與市場行情。"
            ),
            new(null, 0x8B5A2B, GroupAvatarIcon.Hammer, 0xFFFDF5)
        ),
        new(
            ShowcaseTarget.Cwls4,
            ConversationKind.CrossWorldLinkshell,
            1700000004u,
            4,
            "Tonberry Casual Hub",
            new(
                "Vietnamese & SEA casual roulette, trial & mount farm channel.",
                "东南亚与越南玩家日常随机、极神坐骑刷本交流贝。",
                "東南亞與越南玩家日常隨機、極神坐騎刷本交流貝。"
            ),
            new(null, 0x1F8A5B, GroupAvatarIcon.Coffee, 0xFFFFFF)
        ),
        new(
            ShowcaseTarget.Linkshell1,
            ConversationKind.Linkshell,
            0x5D00_0000_0000_0001UL,
            1,
            "Eorzea Treasure Maps",
            new(
                "Saturday 20:00 JST Elpis & Urqopacha treasure map runs.",
                "周六晚 8 点（JST）固定组织厄尔庇斯与图莱尤拉挖宝。",
                "週六晚 8 點（JST）固定組織厄爾庇斯與圖萊尤拉挖寶。"
            ),
            new(0x4F46E5, 0x4F46E5, GroupAvatarIcon.Compass, 0xFDE047)
        ),
        new(
            ShowcaseTarget.Linkshell2,
            ConversationKind.Linkshell,
            0x5D00_0000_0000_0002UL,
            2,
            "Bahamut Night Owls",
            new(
                "Late-night Bahamut social chat, glam & Gold Saucer.",
                "巴哈深夜闲聊摸鱼、金碟游乐场与幻化分享。",
                "巴哈深夜閒聊摸魚、金碟遊樂場與幻化分享。"
            ),
            new(null, 0x7C3AED, GroupAvatarIcon.Moon, 0xFDE047)
        ),
        new(
            ShowcaseTarget.Static,
            ConversationKind.Static,
            0,
            0,
            "Arcadion Savage Prog",
            new(
                "Tue/Thu/Sun 21:00-23:00 JST. Loot sheet pinned in Discord.",
                "周二/周四/周日 21:00-23:00（JST）活动，装备分配表已置顶。",
                "週二/週四/週日 21:00-23:00（JST）活動，裝備分配表已置頂。"
            ),
            new(0xC0267A, 0x4A8AC6, GroupAvatarIcon.Crown, 0xFDE047)
        ),
    ];
}
#endif
