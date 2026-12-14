# Design

## Context

当前 `ThemeEasterEggs.All`（[ThemeEasterEggs.cs](file:///c:/Users/Yilan%20Wang/Documents/GitHub/ffxiv-momotalk/src/FFXIVMomoTalk/Windows/ThemeEasterEggs.cs)）共定义 13 个彩蛋主题，其中 `AliceTalk`（`my-dearest-one`）与 `AemeathTalk`（`aemeath`）已分别拥有独立的深度玩法，而其余 11 个主题仅在打开窗口或设置切换时更换顶栏图标、标题、静态标签及可选配色。现有架构约束如下：

- **顶栏生命周期**：[MomoTalkWindow.EasterEggReveal.cs](file:///c:/Users/Yilan%20Wang/Documents/GitHub/ffxiv-momotalk/src/FFXIVMomoTalk/Windows/MomoTalkWindow.EasterEggReveal.cs) 在触发/切换彩蛋时播放飞入展示，顶栏标签显示 `TagVisibleDuration = 10.0f` 秒后平滑淡出；[MomoTalkWindow.EasterEggs.cs](file:///c:/Users/Yilan%20Wang/Documents/GitHub/ffxiv-momotalk/src/FFXIVMomoTalk/Windows/MomoTalkWindow.EasterEggs.cs) 在后台每 `SpriteSwitchIntervalSeconds = 10.0` 秒为多立绘主题随机切换下一张差分，但不会重新弹出标签。
- **拖窗与点击**：[MomoTalkWindow.cs](file:///c:/Users/Yilan%20Wang/Documents/GitHub/ffxiv-momotalk/src/FFXIVMomoTalk/Windows/MomoTalkWindow.cs) 的 `DrawHeader` 用覆盖整个标题区（含左侧图标区域）的 `##header-drag` `InvisibleButton` 驱动窗口拖动。
- **本地化与字形采集**：插件 UI 支持 `en`、`ja`、`de`、`fr`、`zh-Hans`、`zh-Hant` 六种界面语言，而彩蛋台词与梗的国际化仅维护 `en`、`ja`、`zh-Hans`、`zh-Hant` 四种语言（`de`、`fr` 等非中日语言统一回退至 `en`）；目前 `Strings.*.resx` 中存在 6 组（12 个）彩蛋内部键（含 `EggTagAemeath`/`EggTipAemeath` 与 `EggTagMyDearestOne`/`EggTipMyDearestOne`），而 [AliceTalkTheme.cs](file:///c:/Users/Yilan%20Wang/Documents/GitHub/ffxiv-momotalk/src/FFXIVMomoTalk/Windows/AliceTalkTheme.cs) 已将低语与输入框文案内嵌于主题代码中；[Loc.cs](file:///c:/Users/Yilan%20Wang/Documents/GitHub/ffxiv-momotalk/src/FFXIVMomoTalk/Loc.cs) 的 `ChineseGlyphs()` 仅遍历 `Strings.zh-Hans.resx` 与 `Strings.zh-Hant.resx` 中 `>= '\u3000'` 的字符交给 `Plugin.cs` 构建 ImGui 中文字体图集；[tests/Localization.cs](file:///c:/Users/Yilan%20Wang/Documents/GitHub/ffxiv-momotalk/tests/Localization.cs) 在 Debug 构建后验证 6 语言 `.resx` 键集与占位符一致。
- **聊天输入框边界**：[MomoTalkWindow.Conversation.cs](file:///c:/Users/Yilan%20Wang/Documents/GitHub/ffxiv-momotalk/src/FFXIVMomoTalk/Windows/MomoTalkWindow.Conversation.cs) 的 `GetComposerHint` 负责在默认态提示当前发言频道（私聊/部队/跨服贝/通讯贝/固定队），本次设计保持该提示不变。
- **持久化约束**：[Configuration.cs](file:///c:/Users/Yilan%20Wang/Documents/GitHub/ffxiv-momotalk/src/FFXIVMomoTalk/Configuration.cs) 当前版本为 `CurrentVersion = 2`（使用 `Newtonsoft.Json` 序列化），按项目规则须保持现有 `v2` 配置直接兼容升级且不新增第三方依赖。

变更动机与用户需求背景见 `proposal.md`；可观测行为契约见 `specs/momotalk-ui/spec.md`。

## Goals / Non-Goals

**Goals:**
- 为除 `AliceTalk`、`AemeathTalk`、`ΦΡΕΝΑΠΑΤΗΣTalk` 外的 10 个彩蛋主题提供贴合人设（且对留空节日保持不 OOC）的情境化顶栏问候与悬浮台词，涵盖多立绘差分联动、本地四时段、已配置节日与角色专属日。
- 严格遵守 `ΦΡΕΝΑΠΑΤΗΣTalk`（`phrenapates`）完全静默约定：不展示任何文字标签、悬浮台词、时段或节日问候，仅响应轻点触发克制的色彩残影特效。
- 为全部 11 个其余主题提供严格限定在顶栏区域的轻量互动（防拖窗轻点图标刷新 + 1 项招牌微动效），不打扰聊天列表、时间线与输入框。
- 将所有彩蛋主题的内部四语言文案封装在各自主题的 C# 文件中（`Windows/EasterEggs/*.cs` 及既有 `AliceTalkTheme.cs`/`AemeathIdleTheme.cs`），移除 `Strings.*.resx` 全部 `EggTag*`/`EggTip*` 键并在迁入代码后删除过渡参考文件 `src/Data/easter-egg-greetings.json`，同时通过统一调度与绘制抽象避免重复代码，完成 `Loc.ChineseGlyphs()` 与 `tests/Localization.cs` 闭环。
- 以零版本破坏的方式在现有 `v2` 配置中记录当日首次节日/专属日触发状态并自动清理过期日期，并在 `#if DEBUG` 下提供清晰实用的模拟时段与节日调试开关。

**Non-Goals:**
- 不修改 `AliceTalk`（SAN 机制与多结局）与 `AemeathTalk`（闲置飞出与动作串演）的既有玩法机制（仅将两者的顶栏标签与悬浮提示从 `Strings.*.resx` 迁入各自主题代码 `AliceTalkTheme.cs` 与 `AemeathIdleTheme.cs`）。
- 不修改聊天输入框占位符、不向聊天记录/时间线/气泡注入伪造角色台词。
- 不新增图片、音频资源文件或第三方 NuGet 包依赖，不修改 `FFXIVMomoTalk.csproj`。
- 不刻意模糊化 `#if DEBUG` 调试面板的 `.resx` 文案：保留既有的 `DebugForceAliceTrueEnding` 并使用清晰直白的 6 语言 `Debug*` 开关标签，确保调试调用直观可用。

## Decisions

### 1. 文案归属与工程化分层：各主题声明文案 + 统一引擎调度

不在单个 JSON 或 `.resx` 中集中堆放所有彩蛋台词，而是采用**“轻量共享数据结构 + 按主题文件声明静态档案 + 统一调度引擎”**的分层方式：

- **共享文案数据结构**（定义于 `src/FFXIVMomoTalk/Windows/ThemeEasterEggGreetings.cs`）：
  - `EasterEggLocalizedText`：轻量 `readonly record struct` / 值类型，支持静态梗 `Static(string)` 与四语言 `Localized(en, ja, zhHans, zhHant)`；按 `Loc.Culture` 解析（`zh-Hant` -> `ZhHant`，其余 `zh*` -> `ZhHans`，`ja*` -> `Ja`，其余如 `en`/`de`/`fr` 统一回退 `En`），并提供 `EnumerateGlyphSources()` 输出 `Static` 或 `ZhHans`/`ZhHant` 文本供字形采集。
  - `EasterEggGreetingLine(EasterEggLocalizedText Tag, EasterEggLocalizedText? Tooltip = null)`：单条顶栏问候（无悬浮提示时 `Tooltip` 为 `null`）。
  - `ThemeEasterEggGreetingsProfile`：不可变档案记录，包含可选 `Sprites`（按立绘文件名 stem 映射 1..N 条台词）、`DefaultPool`、`TimeSlots`、`Holidays`、`SpecialDates`、`Interactions`（无独立控制流或继承体系，避免样板代码膨胀）。
- **按主题文件归属**（单文件约 15–150 行，远低于 600 行拆分阈值）：
  - 既有 [AliceTalkTheme.cs](file:///c:/Users/Yilan%20Wang/Documents/GitHub/ffxiv-momotalk/src/FFXIVMomoTalk/Windows/AliceTalkTheme.cs)：新增 `DefaultTag` / `DefaultTooltip`（迁自原 `EggTagMyDearestOne`/`EggTipMyDearestOne` 的四语言 `EasterEggLocalizedText`），并统一暴露既有内部中文低语/提示词供字形采集。
  - 既有 [AemeathIdleTheme.cs](file:///c:/Users/Yilan%20Wang/Documents/GitHub/ffxiv-momotalk/src/FFXIVMomoTalk/Windows/AemeathIdleTheme.cs)：新增 `DefaultTag` / `DefaultTooltip`（迁自原 `EggTagAemeath`/`EggTipAemeath` 的四语言 `EasterEggLocalizedText`）。
  - 新增 `src/FFXIVMomoTalk/Windows/EasterEggs/` 目录下的 11 个声明式主题文件，各自承载该主题的 `Profile`（与可选主题专属视觉常量）：
    - `AronaTalkTheme.cs`（`arona`）
    - `PlanaTalkTheme.cs`（`plana`）
    - `KeiNp0241TalkTheme.cs`（`kei-np0241`）
    - `KeiNp0269TalkTheme.cs`（`kei-np0269`）
    - `YuukaTalkTheme.cs`（`yuuka-100kg`）
    - `DoroTalkTheme.cs`（`doro`）
    - `ElizabethTalkTheme.cs`（`elizabeth`）
    - `PhoebeTalkTheme.cs`（`phoebe`，极简静态 `菲比啾比`）
    - `YuzuTalkTheme.cs`（`yuzusoft`，极简静态 `Ciallo～(∠・ω< )⌒☆`）
    - `PhrenapatesTalkTheme.cs`（`phrenapates`，显式声明静默空档案、零文字文案）
    - `NamelessPriestsTalkTheme.cs`（`nameless-priests`）
- **过渡文件清理、`.resx` 移除与 `ThemeEasterEggInfo` 瘦身**：
  - 开发期的本地参考文件 `src/Data/easter-egg-greetings.json` 不写入 `FFXIVMomoTalk.csproj`，**文案迁入各主题代码文件后立即删除**。
  - 从 6 份 `Strings.*.resx` 移除全部 6 组（12 个）`EggTag*`/`EggTip*` 键（`EggTagAemeath`/`EggTipAemeath`、`EggTagMyDearestOne`/`EggTipMyDearestOne`、`EggTagKeiNp0269`/`EggTipKeiNp0269`、`EggTagArona`/`EggTipArona`、`EggTagPlana`/`EggTipPlana`、`EggTagNamelessPriests`/`EggTipNamelessPriests`）。
  - 移除 [ThemeEasterEggs.cs](file:///c:/Users/Yilan%20Wang/Documents/GitHub/ffxiv-momotalk/src/FFXIVMomoTalk/Windows/ThemeEasterEggs.cs) 中 `ThemeEasterEggInfo` 已废弃的 `StaticTagText`、`TagLocKey`、`TooltipLocKey`、`GetTagText()`、`GetTooltipText()`。
- **字形与测试闭环**：
  - 扩展 `Loc.ChineseGlyphs()` 追加采集 `ThemeEasterEggGreetings.EnumerateChineseGlyphSources()` 返回的全部 `>= '\u3000'` 字符（覆盖全部 13 个主题，含 `AliceTalkTheme` 与 `AemeathIdleTheme` 的代码内嵌中文文本）。
  - 扩展 `tests/Localization.cs`：校验 `Strings.*.resx` 不存在任何 `EggTag*`/`EggTip*` 残留键；校验仓储中不再保留 `src/Data/easter-egg-greetings.json`；校验代码内聚的所有非 `static` 彩蛋文本均完整包含 `en`、`ja`、`zh-Hans`、`zh-Hant` 且非空白、`phrenapates` 保持零文案；校验上述中文字符全数收录于 `Loc.ChineseGlyphs()`。
- **备选方案比较**：
  - 独立内嵌 JSON（`src/Data/easter-egg-greetings.json`）：将所有彩蛋语料集中在单个文件内并引入运行时 JSON 反序列化，与“彩蛋文案归属各主题代码内部”要求相违 → 否决。
  - 写入 `Strings.*.resx`：既会在本地化资源文件集中暴露彩蛋内容，又需为 `de`/`fr` 维护冗余翻译 → 否决。
  - 11 个主题各自实现独立逻辑与绘制循环：产生大量重复状态机与 ImGui 样板代码 → 否决，改为“声明式主题档案 + 统一调度引擎与特效分发”。

### 2. 基于实图核验的多立绘差分映射（防 OOC 基线）

通过直接核对 `src/Data/bonus/` 全部 25 张多立绘贴图，将每张贴图文件名与真实视觉表情绑定（严禁把 `kei-np0241` 误当成人类形态），作为语料编写的硬性约束：

- **AronaTalk (`arona`, 7 张)**：
  - `arona_spr_00`：温和微笑（日常迎宾、欢迎回来）
  - `arona_spr_02`：小嘴微张好奇/惊讶（好奇观察、小发现）
  - `arona_spr_04`：微汗慌张张嘴（慌忙解释、手忙脚乱）
  - `arona_spr_08`：额头黑线呆滞张嘴（被打击/蓝色信封警告/受挫吐槽）
  - `arona_spr_12`：`><` 闭眼俏皮笑（得意邀功、撒娇求夸）
  - `arona_spr_13`：闭眼惬意微笑（偷闲摸鱼、打盹/安逸）
  - `arona_spr_21`：眼冒黄星流口水（草莓牛奶/青辉石诱惑）
- **PlanaTalk (`plana`, 7 张)**：
  - `NP0035_spr_01`：冷静平视无表情（常规系统汇报、状态确认）
  - `NP0035_spr_09`：眼中闪烁星光微红脸（悄然期待、默默关注）
  - `NP0035_spr_13`：晕眩蚊香眼微汗（算力过载/困惑待机）
  - `NP0035_spr_14`：`><` 羞涩微红（被突然戳到或表扬时的克制害羞）
  - `NP0035_spr_16`：闭眼温柔浅笑（肯定老师、安心汇报）
  - `NP0035_spr_18`：睁眼柔和微笑带微红（平静关怀、温柔提示）
  - `NP0035_spr_20`：额头阴影冷眼直视（纪律警告、熬夜或异常操作提示）
- **KeiTalk (`kei-np0241`, AMAS 方屏小机器人形态, 5 张)**：
  - `NP0241_spr_04`：方屏滴汗尴尬 `o_o'`（勉强维持输出、吐槽老师）
  - `NP0241_spr_11`：白底横纹无信号待机屏幕（待机静默/信号中断感）
  - `NP0241_spr_13`：屏幕大问号 `?`（无法理解老师的行为）
  - `NP0241_spr_17`：屏幕瀑布流泪 `ToT`（Tag 静态保留 `先生を殺して私も死にます！！`，Tooltip 使用官方战斗台词「これも全部、あなたたちのせいですから！」）
  - `NP0241_spr_21`：屏幕半睁死鱼眼 `-_-`（嫌弃凝视、毫无波动）
- **KeiTalk (`kei-np0269`, 人形形态, 6 张)**：
  - `NP0269_spr_03`：从容浅笑（维持优雅仪态、温和问候）
  - `NP0269_spr_05`：冷静认真凝视（严肃提醒、警惕审视）
  - `NP0269_spr_09`：紧闭双眼困窘抗议（嘴硬反驳/被迫妥协）
  - `NP0269_spr_11`：红着脸闭眼开朗大笑（极少数破防开心/温柔肯定，搭配「不会消失」等暖心台词）
  - `NP0269_spr_15`：皱眉咬牙不爽（别扭傲娇、嫌弃发言）
  - `NP0269_spr_17`：额头阴影大吼爆发（高能抗议——与 3 连点挠痒痒互动联动）

### 3. 统一四时段、节日与优先级解析引擎（`ThemeEasterEggGreetings.cs`）

拆分为独立纯逻辑静态调度引擎，统一消费 `Windows/EasterEggs/*.cs` 的静态注册档案以及 `AliceTalkTheme` / `AemeathIdleTheme` 的顶栏默认文案，不依赖 ImGui 上下文，便于在 `tests/EasterEggGreetings.cs` 直接做单元测试。

- **本地四时段划分**：
  - `Morning`：`05:00–11:59`
  - `Afternoon`：`12:00–17:59`
  - `Evening`：`18:00–22:59`
  - `LateNight`：`23:00–04:59`（含深夜催睡提醒）
- **节日与专属日判定**：
  - 节日键支持：元旦（公历 `1/1`，`newYear`）、农历春节（基于 .NET 标准库 `System.Globalization.ChineseLunisolarCalendar` 判定农历正月初一，`lunarNewYear`）、情人节（`2/14`，`valentines`）、愚人节（`4/1`，`aprilFools`）、万圣节（`10/31`，`halloween`）、圣诞节（`12/25`，`christmas`）。当前仅在角色拥有原作/官方节日内容时填入对应键（如 `arona` 含元旦/情人节/万圣节/圣诞节，`kei-np0269` 与 `yuuka-100kg` 含元旦/万圣节/圣诞节，`elizabeth` 含元旦）；其余未配置节日的节点保持留空并直接跳过，绝不硬编 OOC 台词。
  - 角色专属日：`yuuka-100kg` 绑定 `monthBoundary`（当月 1 日或当月最后一日，用于月底结算/月初预算审核）；`arona` 与 `plana` 绑定 `schaleAnniversary`（`2/4`，Blue Archive 纪念日）。
  - `phrenapates` 整个解析直接返回空。
- **触发优先级与概率**：
  1. **当日首次节日**（100% 必出）：命中主题已配置的节日且 `config.HasSeenHolidayToday(...)` 为 `false` 时必定选中并标记当日已见、保存配置。
  2. **当日首次专属日**（100% 必出）：未命中节日或节日未配置时，若命中未看过的专属日则必定选中并标记当日已见、保存配置。
  3. **后续节日 / 专属日**（概率 `0.35`）：同日已看过后再触发、切主题或点击刷新时以 35% 概率重现节日/专属日问候。
  4. **当前时段问候**（`LateNight` `0.45`，其余时段 `0.28`）：仅当主题配置了对应时段语句时参与掷骰。
  5. **回退池**：多立绘主题按当前 `IconResourceNames[spriteIndex]` 的文件名 stem 从 `sprites` 抽取；单图主题从 `defaultPool` 抽取（点击刷新时尽量避开上一条）。
- **静默与特殊互动 / 原有主题接管**：
  - `phrenapates` 固定返回 `null`（无 Tag、无 Tooltip）。
  - `AliceTalk` 与 `AemeathTalk` 由 `ThemeEasterEggGreetings` 统一从 `AliceTalkTheme` / `AemeathIdleTheme` 读取四语言默认顶栏 Tag 与 Tooltip（保留 `AliceTalk` SAN 标签与所有既有机制不变）。
  - `kei-np0269` 触发 3 连点挠痒痒时，强制切至高反应差分（`NP0269_spr_17` / `NP0269_spr_09`）并选用 `interactions.tickle` 专属语句。
  - `arona` 单击图标掷中低概率彩光（`0.05`）时，选用 `interactions.gachaRainbow` 语句并叠加彩光闪烁。

### 4. 顶栏防拖窗点击检测与统一微动效调度（`ThemeEasterEggEffects.cs` & `MomoTalkWindow.EasterEggInteractions.cs`）

由 `ThemeEasterEggEffects.cs` 统一管理单脉冲计时器、阻尼/缓动曲线、裁剪区安全约束与微动效分发调度，避免按主题编写重复动画状态与绘制样板；`MomoTalkWindow.EasterEggInteractions.cs` 负责防拖窗点击识别、点击计数与刷新联动。

- **不打断聊天的标签与轮换节奏**：
  - 保持 `TagVisibleDuration = 10.0f` 秒自动淡出逻辑。
  - 后台 `10s` 自动切换多立绘差分时，同步更新图标并静默刷新供“下次主动唤醒”或“重新打开”使用的语境状态，但 **MUST NOT** 重置 `easterEggTagElapsed`——已淡出的标签不会自己重新弹回。
  - 仅在首次激活、切换主题或玩家**主动单击顶栏图标**时将 `easterEggTagElapsed` 归零，重新亮出 10 秒标签。
- **防拖窗图标轻点判定**：
  - 在 `DrawHeader` 中保持 `##header-drag` 覆盖整段可拖动顶栏；新增图标点击状态跟踪：当鼠标左键按下起点位于 `logoPos`..`logoPos + logoSize` 矩形内，且释放时仍在图标内、位移平方 `(mousePos - pressPos).LengthSquared() <= (4f * scale) * (4f * scale)` 且未发生显著拖动时，视为一次轻点；若按住拖出阈值则正常走既有拖窗逻辑，互不抢占。
  - 当激活主题为 `AliceKey`、`AemeathKey` 或正在播放 `easterEggRevealActive` 入场时，轻点状态直接忽略以保护原有机制。
- **11 个主题各自 1 项极轻顶栏招牌微动效**（全数使用既有纹理 + ImGui `ImDrawListPtr` 绘制，限定在顶栏/标签周边）：
  1. `arona`：点击触发 0.40s 招募信封光晕——95% 为柔和天蓝闪光，5% 为微弱彩色虹光掠过图标外缘。
  2. `plana`：点击或出现时触发 0.48s Chroma 光学取景 HUD 微动效（银紫细角标平滑锁定收束 + 羽毛感银薰衣草光晕扫掠 + 微克制触感压沉），标签先完成 0.36s 两次光标预闪烁再逐字打出，定格后消除末尾光标。
  3. `kei-np0241`：点击触发 0.28s 机身水平高频微抖与一圈细微暗红脉冲外框。
  4. `kei-np0269`：普通点击切换差分并轻晃；1.5 秒内连续轻点满 3 次触发 0.45s 挠痒痒高频颤动与抗议台词。
  5. `yuuka-100kg`：点击触发 0.35s 沉重下沉回弹（先向下压沉 `3f * scale` 再阻尼回弹归位，外带微弱冲击波纹）。
  6. `elizabeth`：当当前解析出非空牌面文案时，将标签绘为白底黑框圆角木牌并在底部居中追加一小段木色举牌手柄，切换/点击时更新牌面内容（宽度仍受 `tagMaxX` 安全截断）。
  7. `yuzusoft`：点击触发图标轻快弹跳，并在顶栏裁剪区内向外飘散 4 颗 0.50s 淡出的 `☆` 小星粒。
  8. `doro`：点击触发轻弹跳并翻转水平镜像状态（`uv0.X` / `uv1.X` 对调），在左看/右看之间切换。
  9. `phoebe`：点击触发 0.45s 从图标外缘扩散淡出的柔和金色星芒光晕圆环。
  10. `phrenapates`：静默无文字；点击触发 0.45s 克制的色彩残影效果（图标左右瞬时错位叠加低透明紫蓝/绯红残影并随时间收敛消失）。
  11. `nameless-priests`：标签出现或点击时前 0.22s 用固定符号表逐字符解码出最终文本，营造低温解析质感。

### 5. `Configuration` v2 兼容记录与 Debug 模拟开关

- **配置持久化（无需升级版本号）**：在 `Configuration.cs` 新增可选属性 `EasterEggHolidaySeenDates`（`Dictionary<string, string>`，键为归一化主题 Key，值为 `yyyy-MM-dd` 本地日期字符串）。读取老 `v2` 配置缺失该字段时自动初始化为空字典；读写或判定时自动剔除不等于今天日期或未知主题的过期条目，防止配置膨胀。
- **Debug 模拟工具（`#if DEBUG`）**：在 `MomoTalkWindow.DebugSettings.cs` 现有彩蛋网格下方新增紧凑的「模拟时段」「模拟节日/专属日」切换按钮行与「清除今日首次节日记录」按钮（使用运行时字段 `debugSimulatedTimeSlot`、`debugSimulatedHoliday`，不污染正式配置），并在 6 份 `Strings.*.resx` 中保持清晰直白的 `Debug*` 键值（包含具体的时段、节日、专属日名称及既有 `DebugForceAliceTrueEnding`）以确保调试调用直观可用。

## Risks / Trade-offs

- **台词跨四语言易出现口吻偏差、漏键或 `.resx` 残留透出** → 在 `design.md` 明确 25 张贴图的逐张表情映射作为硬约束，并在 `tests/Localization.cs` 中把全部代码内聚档案纳入自动化四语言（`en`、`ja`、`zh-Hans`、`zh-Hant`）完整度与非空校验，同时断言 `Strings.*.resx` 不含任何 `EggTag*`/`EggTip*` 键且仓库已删除 `src/Data/easter-egg-greetings.json`。
- **中文字形遗漏导致游戏内显示方框** → 通过 `ThemeEasterEggGreetings.EnumerateChineseGlyphSources()` 将全部 13 个主题代码内部的中文字形（含 `AliceTalkTheme` 低语）接入 `Loc.ChineseGlyphs()`，并在 `tests/Localization.cs` 验证全量收录。
- **顶栏拖窗与图标轻点手感冲突** → 使用按下起点在图标内且释放位移 `< 4f * scale` 的单点判定，绝不拦截 `##header-drag` 的 `IsMouseDragging` 路径；窄窗口下过长标签与伊丽莎白木牌继续复用 `tagMaxX` 与 `TruncateSingleLine` 避免撞上设置按钮。
- **农历春节计算边界** → 使用 .NET 内置 `ChineseLunisolarCalendar` 取本地日期对应农历月与日（注意避开闰月仅判定 `GetMonth == 1 && !IsLeapMonth && GetDayOfMonth == 1`），无任何外部依赖且覆盖常见年份。
- **`AliceTalk` / `AemeathTalk` / 聊天功能回归风险** → `MomoTalkWindow.EasterEggInteractions.cs` 与 `ThemeEasterEggGreetings.cs` 明确跳过 `AliceKey`、`AemeathKey` 且不触碰 `GetComposerHint`，确保原有逻辑零影响。
