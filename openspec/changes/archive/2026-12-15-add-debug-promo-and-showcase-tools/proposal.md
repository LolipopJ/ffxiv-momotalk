# Proposal

## Why

制作插件宣传文档与多语言预览图时，当前 Debug 构建存在四项明显痛点：窗口顶栏会露出 `DEV` 标签、设置弹窗会露出 `Debug` 标签页；缺乏快速精确切回宽屏与窄屏默认尺寸的入口；手工截图会连带 10px 圆角外的游戏背景一起截下，需要额外裁剪；使用真实游戏数据时好友名称、服务器、群名与聊天记录均须人工打码，且重拍多语言版本成本极高。为此需要在 `#if DEBUG` 下补齐一套低侵入的宣传拍图与隔离式 Showcase 演示工具集，同时确保 Showcase 逻辑与主业务彻底解耦、不干扰日常主逻辑开发，也不增加 Release 发行包体积。

## What Changes

- **Debug 模拟 Release 模式（`#if DEBUG`）**：在 Debug 设置页新增「模拟 Release」按钮；点击后关闭设置弹窗，隐藏顶栏 `DEV` 标签与设置弹窗 `Debug` 标签页（设置标签栏按 4 格均分，模拟线上 Release 视觉表现）；模拟期间保留已开启的 Showcase 模式、彩蛋时段/节日模拟状态及截图快捷键继续可用；关闭并重新打开 MomoTalk 主窗口后自动失效恢复 Debug 显示。
- **宽屏 / 窄屏默认尺寸重置与重播开屏动画（`#if DEBUG`）**：在 Debug 设置页提供「宽屏默认」（`840 × 560` 逻辑像素）与「窄屏默认」（`400 × 600` 逻辑像素）按钮，以及「重播开屏动画」按钮。点击尺寸重置按钮时若窗口处于折叠态或折叠过渡中则先即时展开，并一次性应用目标逻辑尺寸（不锁定后续手动缩放）；点击重播开屏动画则关闭设置弹窗并立即从头播放一次入场动画。
- **快捷键截取透明圆角主窗口 PNG（`#if DEBUG`）**：在 MomoTalk 主窗口打开时响应 `Ctrl + Shift + F12` 快捷键，捕获主窗口所在 ImGui 视口边界内的窗口画面（含窗口内打开的设置弹窗、右键菜单、颜色选择器、标签筛选等），按窗口当前 `10f * scale` 圆角半径对四个外角做抗锯齿透明裁切，零第三方依赖编码为 32 位 RGBA PNG 保存到 `<PluginConfigDir>/screenshots/`（按时间戳命名）；触发时避开旧轻提示防拍入新图，保存完成后在后续帧展示短暂轻提示，并在 Debug 设置页提供「打开截图目录」按钮。
- **隔离式 Showcase 演示模式与本地头像管理（`#if DEBUG`）**：在独立目录 `src/FFXIVMomoTalk/Debug/` 实现 Showcase 沙箱宿主；仅对 5 个外部游戏/网络边界抽取瘦接口（`ISocialDirectory`、`IAvatarProvider`、`IChatSender`、`IAiReplyService`、`IChatWriteStatus`），**6 个 SQLite Store 与全部业务 UI 页面保持零改造、零 `if (showcase)` 分支**。开启 Showcase 时，在临时沙箱目录实例化真实的 6 个 SQLite Store 并灌入 FFXIV 冒险者人设的全功能演示数据，挂载至独立的 Showcase `MomoTalkWindow` 实例接管显示；关闭时销毁沙箱实例、删除临时沙箱目录并无损切回原主窗口。演示文案完整覆盖 `en`、`zh-Hans`、`zh-Hant`（其余界面语言回退 `en`）并随语言切换即时更新；角色头像优先从 `<PluginConfigDir>/showcase-avatars/` 读取自定义图片（未放置时回退默认圆形剪影头像，零增大 Release 包体积），Debug 设置页提供「打开头像目录」与「刷新头像」按钮。
- **字形与本地化闭环（`#if DEBUG`）**：在 `#if DEBUG` 下将 Showcase 简繁中文字符纳入 `Loc.ChineseGlyphs()` 字形采集，并在 6 份 `Strings.*.resx` 补齐清晰的 `Debug*` 控制项文本。

## Capabilities

### New Capabilities
- `debug-promo-tools`: 仅在 `#if DEBUG` 编译期存在的宣传图拍摄与隔离式 Showcase 演示能力，涵盖模拟 Release 模式、宽/窄屏默认尺寸重置、重播开屏动画、快捷键透明圆角 PNG 截图以及沙箱隔离的多语言 Showcase 数据与本地自定义头像加载。

### Modified Capabilities
<!-- Release 玩家侧既有规范（momotalk-ui、friend-private-chat、group-chat、ai-reply）行为均无变更。 -->

## Impact

- **新增代码（全部置于 `#if DEBUG` 编译隔离下）**：
  - `src/FFXIVMomoTalk/Debug/DebugPromoController.cs`、`WindowScreenshotCapture.cs`、`PngEncoder.cs`、`ShowcaseHost.cs`、`ShowcaseDataset.cs`、`ShowcaseSocialDirectory.cs`、`ShowcaseAvatarProvider.cs`、`ShowcaseChatSender.cs`、`ShowcaseAiReplyService.cs`
  - `src/FFXIVMomoTalk/Windows/MomoTalkWindow.DebugTools.cs`
  - 最小单元测试脚本 `tests/DebugPromoTools.cs`
- **既有代码调整**：
  - 新增 `src/FFXIVMomoTalk/Chat/ServiceContracts.cs` 定义 5 个瘦 `internal interface`，由 `SocialDirectory`、`AvatarCache`、`ChatSender`、`AiReplyService`、`ChatCapture` 实现
  - 更新 `ChatVisuals.Icons.cs`（`Avatar` 接收 `IAvatarProvider`）、`MomoTalkWindow` 构造与相关部分类改用瘦接口；`MomoTalkWindow.Collapse.cs`（新增窄屏默认尺寸与一次性尺寸重置辅助）、`MomoTalkWindow.Settings.cs` / `MomoTalkWindow.EasterEggs.cs` / `MomoTalkWindow.DebugSettings.cs`（`#if DEBUG` 接入模拟 Release 与 Debug 工具面板）、`Plugin.cs`（`#if DEBUG` 接入 `DebugPromoController` 与语言重灌）、`Loc.cs`（`#if DEBUG` 采集 Showcase 中文字形）、6 份 `src/FFXIVMomoTalk/Localization/Strings.*.resx`、`tests/Localization.cs`、`CHANGELOG.md`、`CHANGELOG.zh.md`
- **依赖与兼容性**：不新增任何第三方 NuGet 包（截图读回复用 Dalamud 运行时自带 `TerraFX.Interop.DirectX` 与 `ITextureProvider`，PNG 编码纯托管实现）；不修改 `FFXIVMomoTalk.csproj` 与 `packages.lock.json`；不修改任何已发布数据 schema 与 `Configuration.Version`（保持 `v2`）；Release 构建零影响且不含任何 Showcase 或拍图工具代码。
