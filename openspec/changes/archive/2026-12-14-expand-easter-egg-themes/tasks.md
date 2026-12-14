# Tasks

## 1. 彩蛋代码内聚四语言文案、`.resx` 清理与字形闭环

- [x] 1.1 整理本地过渡语料参考文件 `src/Data/easter-egg-greetings.json`（含 `en`、`ja`、`zh-Hans`、`zh-Hant` 与 `static` 固定梗，覆盖 10 个有台词主题，不含 `phrenapates`）；仅作开发阶段搬运参考，不注册为嵌入资源，迁入代码后删除。
- [x] 1.2 建立共享文案数据结构（`EasterEggLocalizedText`、`EasterEggGreetingLine`、`ThemeEasterEggGreetingsProfile`）与各彩蛋主题代码文件：在 `src/FFXIVMomoTalk/Windows/EasterEggs/` 创建 11 个轻量化声明式主题文件（`AronaTalkTheme.cs`、`PlanaTalkTheme.cs`、`KeiNp0241TalkTheme.cs`、`KeiNp0269TalkTheme.cs`、`YuukaTalkTheme.cs`、`DoroTalkTheme.cs`、`ElizabethTalkTheme.cs`、`PhoebeTalkTheme.cs`、`YuzuTalkTheme.cs`、`PhrenapatesTalkTheme.cs`、`NamelessPriestsTalkTheme.cs`），将 `src/Data/easter-egg-greetings.json` 全部文案迁入对应主题文件（`phrenapates` 保持零文案）后删除 `src/Data/easter-egg-greetings.json`；将 `AliceTalk` 与 `AemeathTalk` 的顶栏标签/悬浮提示分别迁入既有 `AliceTalkTheme.cs` 与 `AemeathIdleTheme.cs`；从 6 份 `src/FFXIVMomoTalk/Localization/Strings.*.resx` 移除全部 6 组（12 个）`EggTag*`/`EggTip*` 键（保留 `EasterEggThemes` 与既有 `#if DEBUG` 键如 `DebugForceAliceTrueEnding`），并补齐清晰可用的 6 语言 Debug 模拟时段/节日/专属日 `Debug*` 键；扩展 `src/FFXIVMomoTalk/Loc.cs` 的 `ChineseGlyphs()` 通过统一枚举入口采集全部 13 个主题代码内部的简繁与静态中文字形（`>= '\u3000'`）。
- [x] 1.3 扩展 `tests/Localization.cs`：在现有 6 语言 `.resx` 校验基础上，断言 `Strings.*.resx` 不含任何 `EggTag*`/`EggTip*` 残留键，校验全部代码内聚彩蛋文案的四语言完整性（非 `static` 项均含非空 `en`/`ja`/`zh-Hans`/`zh-Hant`、`phrenapates` 零文案）与 `Loc.ChineseGlyphs()` 全量中文字形覆盖，并断言仓库中不再存在 `src/Data/easter-egg-greetings.json`；执行 `dotnet build .\FFXIVMomoTalk.slnx -c Debug -warnaserror` 与 `dotnet run --file tests/Localization.cs` 验证零错误通过。

## 2. 统一情境问候解析引擎与配置兼容持久化

- [x] 2.1 新增 `src/FFXIVMomoTalk/Windows/ThemeEasterEggGreetings.cs` 并更新 `src/FFXIVMomoTalk/Windows/ThemeEasterEggs.cs`：静态注册全部主题档案，统一实现按 `Loc.Culture` 四语言解析（非中日统一回退 `en`）、本地四时段、公历节日与 `ChineseLunisolarCalendar` 农历春节、角色专属日、优先级与概率调度（当日首次节日/专属日 100% 必出 → 后续 35% → 时段概率 → 差分/默认池）、`phrenapates` 恒返回空以及 `AliceTalk`/`AemeathTalk` 顶栏文案解析；彻底移除 `ThemeEasterEggInfo` 中已废弃的 `StaticTagText`/`TagLocKey`/`TooltipLocKey` 及旧取值方法。
- [x] 2.2 更新 `src/FFXIVMomoTalk/Configuration.cs`：在保持 `CurrentVersion = 2` 不变的前提下新增可选字典 `EasterEggHolidaySeenDates`（按主题记录 `yyyy-MM-dd` 本地日期，加载和写入时自动归一化主题键并清除过期非当日条目），提供 `HasSeenHolidayOrSpecialToday` 与 `MarkHolidayOrSpecialSeenToday` 辅助方法。
- [x] 2.3 新增最小单元测试脚本 `tests/EasterEggGreetings.cs` 并运行 `dotnet build .\FFXIVMomoTalk.slnx -c Debug -warnaserror` 与 `dotnet run --file tests/EasterEggGreetings.cs`，验证四时段划分、农历春节与公历节日日期判定、首次必出与同日转概率、无配置节日安全回退、`phrenapates` 恒静默、多立绘差分精确匹配、`AliceTalk`/`AemeathTalk` 代码内聚标签与 `de`/`fr` 回退 `en`，以及既有 `v2` 配置无字段兼容与过期日期清理逻辑全部通过。

## 3. 顶栏防拖窗点击互动与统一招牌微动效调度

- [x] 3.1 新增 `src/FFXIVMomoTalk/Windows/ThemeEasterEggEffects.cs`：统一管理 11 项顶栏轻量微动效的共享状态、缓动辅助与绘制分发，避免按主题重复编写状态机与绘制样板（涵盖 `arona` 蓝/彩信封光晕、`plana` 终端扫描线与光标、`kei-np0241` 微抖与暗红脉冲、`kei-np0269` 挠痒痒颤动、`yuuka-100kg` 沉重下沉回弹、`elizabeth` 白底黑框带木柄举牌样式、`yuzusoft` 弹跳与 4 颗瞬逝 `☆` 粒子、`doro` 水平翻面弹跳、`phoebe` 金色光晕波纹、`phrenapates` 仅点击色彩残影、`nameless-priests` 0.22s 乱码解析定格）。
- [x] 3.2 新增 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.EasterEggInteractions.cs` 并接入 `MomoTalkWindow.cs`、`MomoTalkWindow.EasterEggs.cs` 与 `MomoTalkWindow.EasterEggReveal.cs`：实现图标轻点判定（按下起点在图标内且释放位移 `< 4f * scale` 触发，不干扰 `##header-drag` 拖窗）、`kei-np0269` 1.5 秒内 3 连点挠痒痒触发、点击刷新台词与重显 10 秒标签、后台 10 秒轮换差分不重置标签淡出计时器，以及显式隔离 `AliceTalk`、`AemeathTalk` 与静默主题 `phrenapates`（不弹标签与提示、仅播点击残影）且保持聊天输入栏占位符不变；执行 `dotnet build .\FFXIVMomoTalk.slnx -c Debug -warnaserror` 验证零警告编译通过。

## 4. Debug 模拟时段与节日调试面板

- [x] 4.1 更新 `#if DEBUG` `src/FFXIVMomoTalk/Windows/MomoTalkWindow.DebugSettings.cs`：在彩蛋调试区块加入清晰可用的模拟时段（自动/早/午/晚/深夜）与模拟节日/专属日（自动/6 大节/专属日）切换入口及「清除今日首次节日记录」按钮，使打开或切入彩蛋主题与点击刷新可即时命中目标情境；执行 `dotnet build .\FFXIVMomoTalk.slnx -c Debug -warnaserror` 验证编译与布局测高正确。

## 5. 全量校验、变更日志与国际服实机验收

- [x] 5.1 按 Keep a Changelog 1.1.0 同步更新 `CHANGELOG.md`（英文）与 `CHANGELOG.zh.md`（简体中文）的 `## [Unreleased]` 条目，确认 `src/Data/easter-egg-greetings.json` 已删除、`Strings.*.resx` 无 `EggTag*`/`EggTip*` 残留，随后依次运行 `dotnet csharpier check .`、`dotnet build .\FFXIVMomoTalk.slnx -c Debug -warnaserror`、`dotnet build .\FFXIVMomoTalk.slnx -c Release`、`dotnet run --file tests/Localization.cs`、`dotnet run --file tests/EasterEggGreetings.cs` 与 `openspec validate "expand-easter-egg-themes" --type change --strict`，确认全部命令零错误通过。
- [x] 5.2 在《最终幻想 XIV》国际服 Dalamud 环境实机验收：逐一检查 11 个主题（含 Debug 模拟各时段/节日/专属日）的顶栏标签、悬浮提示、中文字形与 6 种界面语言切换（含 `AliceTalk`/`AemeathTalk` 顶栏标签与悬浮提示，验证 `de`/`fr` 彩蛋文本正确回退英文）；验证 `ΦΡΕΝΑΠΑΤΗΣTalk` 全程静默且点击仅播放色彩残影；验证 10 秒淡出后后台换图不再弹标签、轻点图标触发各自微动效且在图标上按住拖动窗口不受干扰；验证 `KeiTalk (NP0269)` 3 连点挠痒痒与 `AliceTalk`/`AemeathTalk` 原有功能无回归。

## Workflow follow-up

- 所有任务验收并勾选完成后，提示用户可执行 `/opsx:archive` 归档变更。
