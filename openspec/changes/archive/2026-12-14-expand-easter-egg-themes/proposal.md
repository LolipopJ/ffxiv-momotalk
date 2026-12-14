# Proposal

## Why

目前插件内共 13 个彩蛋主题，其中 `AliceTalk` 与 `AemeathTalk` 已具备完整交互机制，而其余 11 个主题（`doro`、`elizabeth`、`phoebe`、`yuzusoft`、`yuuka-100kg`、`kei-np0241`、`kei-np0269`、`arona`、`plana`、`phrenapates`、`nameless-priests`）仍停留在顶栏图标、标题、静态标签或纯立绘轮换。为了让这些主题在日常聊天中提供轻量、贴合原作（不 OOC）且绝不打扰正常使用的陪伴感与娱乐性，需要为其补齐情境化顶栏问候（差分表情联动、早/午/晚/深夜四时段、核心节日与角色专属日）以及各自 1 项极克制的顶栏招牌微动效；同时将所有彩蛋主题的内部文案直接内聚在各自主题的代码文件中，共享统一的调度与渲染抽象，避免集中保存在独立数据文件 `src/Data/easter-egg-greetings.json` 或在 `src/FFXIVMomoTalk/Localization/Strings.*.resx` 中透出彩蛋内容。

## What Changes

- 将彩蛋内部四语言文案（`en`、`ja`、`zh-Hans`、`zh-Hant` 及 `static` 固定梗；法语与德语等其余界面语言统一回退至 `en`）直接内聚在对应彩蛋主题的 C# 文件中：新增 `src/FFXIVMomoTalk/Windows/EasterEggs/*.cs` 声明式承载 11 个主题的差分映射、四时段（早/午/晚/深夜）、已核验节日（无对应台词的节日留空自动回退）与角色专属日（`yuuka-100kg` 月初/月末对账、`arona`/`plana` 夏莱周年纪念日）台词；其中 `phoebe` 与 `yuzusoft` 保持极简静态梗（`菲比啾比`、`Ciallo～(∠・ω< )⌒☆`），`doro` 采用社区 Doro 魔性梗，`kei-np0241` 的 `NP0241_spr_17` 将静态名梗 `先生を殺して私も死にます！！` 与原句 Tooltip「这也是全部你们的错」结合。将 `AliceTalk` 与 `AemeathTalk` 的顶栏标签/悬浮提示分别迁入既有 [AliceTalkTheme.cs](file:///c:/Users/Yilan%20Wang/Documents/GitHub/ffxiv-momotalk/src/FFXIVMomoTalk/Windows/AliceTalkTheme.cs) 与 [AemeathIdleTheme.cs](file:///c:/Users/Yilan%20Wang/Documents/GitHub/ffxiv-momotalk/src/FFXIVMomoTalk/Windows/AemeathIdleTheme.cs)；开发期参考草稿 `src/Data/easter-egg-greetings.json` 不写入 `.csproj`，**在文案迁入各主题代码后删除**；从 6 份 `src/FFXIVMomoTalk/Localization/Strings.*.resx` 移除全部 6 组（12 个）彩蛋内部 `EggTag*`/`EggTip*` 键（保留 `EasterEggThemes` 与包括 `DebugForceAliceTrueEnding` 在内的 `#if DEBUG` 键），并通过统一枚举入口将全部彩蛋主题内嵌中文字形接入 `Loc.ChineseGlyphs()` 与 `tests/Localization.cs` 校验。
- 新增统一文案模型与纯逻辑情境问候调度引擎 `src/FFXIVMomoTalk/Windows/ThemeEasterEggGreetings.cs`：定义共享数据结构（`EasterEggLocalizedText`、`EasterEggGreetingLine`、`ThemeEasterEggGreetingsProfile`）并静态注册各主题声明档案（无运行时 JSON 解析、无按主题重复的选取逻辑），按本地时段、公历节日与农历春节、主题专属日及当前图标差分统一解析标签与悬浮文案；遵循「当天首次节日（必出）> 当天首次专属日（必出）> 后续节日/专属日（概率）> 当前时段（概率）> 当前差分/默认台词池」优先级；`ΦΡΕΝΑΠΑΤΗΣTalk`（`phrenapates`）保持完全静默，同时统一解析 `AliceTalk` 与 `AemeathTalk` 顶栏文案而不改变其既有玩法。
- 新增统一顶栏轻量互动与微动效模块 `src/FFXIVMomoTalk/Windows/ThemeEasterEggEffects.cs` 与 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.EasterEggInteractions.cs`：以共享状态步进与绘制辅助统一调度，避免各主题重复实现计时器与渲染样板；保持 `AliceTalk`、`AemeathTalk` 既有玩法及聊天输入栏频道占位符完全不变；顶栏标签展示 10 秒后自动淡出且后台 10 秒自动轮换差分时不反复重弹标签；支持不与顶栏拖窗冲突的图标轻点（位移 `< 4f * scale`）来手动刷新台词并触发全部 11 个主题各自专属的轻量顶栏微动效（含 `kei-np0269` 短时连点 3 次挠痒痒反应、`elizabeth` 木牌风格举牌标签、`phrenapates` 仅点击色彩残影特效等）。
- 在 `src/FFXIVMomoTalk/Configuration.cs` 新增向后兼容现有 `Version = 2` 配置的可选字典 `EasterEggHolidaySeenDates`（加载/写入时自动按当天日期归一化并清理过期日期），记录各主题当日是否已触发过「首次节日/专属日」必出问候，无需升级配置版本号。
- 在 `#if DEBUG` 下扩展 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.DebugSettings.cs`：提供模拟时段、模拟节日/专属日选择以及清除当日首次节日记录按钮，并在 `Strings.*.resx` 保持清晰明确的 6 语言 `Debug*` 开关标签以便调试调用。

## Capabilities

### New Capabilities

### Modified Capabilities

- `momotalk-ui`: 新增其余 11 个彩蛋主题的顶栏情境问候（差分联动、四时段、节日与角色专属日）、`ΦΡΕΝΑΠΑΤΗΣTalk` 静默约定、顶栏图标防拖窗点击互动与 11 项轻量微动效、当日首次节日记录的 `v2` 兼容持久化、各彩蛋主题代码内聚的四语言文案与统一调度引擎（开发后删除独立语料 JSON，且 `Localization` 不再存放彩蛋内部文案）、中文字形/校验闭环，以及 Debug 模拟控制。

## Impact

- 新增代码文件：`src/FFXIVMomoTalk/Windows/EasterEggs/*.cs`（11 个按主题声明的文件）、`src/FFXIVMomoTalk/Windows/ThemeEasterEggGreetings.cs`、`src/FFXIVMomoTalk/Windows/ThemeEasterEggEffects.cs`、`src/FFXIVMomoTalk/Windows/MomoTalkWindow.EasterEggInteractions.cs`、`tests/EasterEggGreetings.cs`。
- 开发后移除的过渡文件：`src/Data/easter-egg-greetings.json`（不写入 `FFXIVMomoTalk.csproj`）。
- 修改现有代码与配置：`src/FFXIVMomoTalk/Loc.cs`（`ChineseGlyphs()` 采集主题代码内中文字形）、`src/FFXIVMomoTalk/Configuration.cs`（`EasterEggHolidaySeenDates`）、`src/FFXIVMomoTalk/Windows/ThemeEasterEggs.cs`、`src/FFXIVMomoTalk/Windows/AliceTalkTheme.cs` 与 `src/FFXIVMomoTalk/Windows/AemeathIdleTheme.cs`（仅迁入顶栏标签/悬浮提示文案）、`src/FFXIVMomoTalk/Windows/MomoTalkWindow.cs`、`src/FFXIVMomoTalk/Windows/MomoTalkWindow.EasterEggs.cs`、`src/FFXIVMomoTalk/Windows/MomoTalkWindow.EasterEggReveal.cs`、`src/FFXIVMomoTalk/Windows/MomoTalkWindow.DebugSettings.cs`、`src/FFXIVMomoTalk/Localization/Strings.*.resx`（6 份资源文件）、`tests/Localization.cs`、`CHANGELOG.md`、`CHANGELOG.zh.md`。
- 不新增任何第三方 NuGet 依赖，问候语料在运行时不使用 `Newtonsoft.Json`（仅既有 `Configuration.cs` 继续使用）；对 `AliceTalk`、`AemeathTalk` 及现有 v2 配置文件保持完全兼容。
