# Tasks

## 1. 外部服务瘦接口提取与主窗口解耦准备

- [x] 1.1 新增 `src/FFXIVMomoTalk/Chat/ServiceContracts.cs` 定义 5 个瘦 `internal interface`（`ISocialDirectory`、`IAvatarProvider`、`IChatSender`、`IAiReplyService` 含 `IsConfigured`、`IChatWriteStatus`），并让 `SocialDirectory`、`AvatarCache`、`ChatSender`、`AiReplyService`、`ChatCapture` 分别实现对应接口；执行 `dotnet build .\FFXIVMomoTalk.slnx -c Debug -warnaserror` 验证零警告编译。
- [x] 1.2 更新 `src/FFXIVMomoTalk/Windows/ChatVisuals.Icons.cs`（`Avatar` 接收 `IAvatarProvider`）与 `MomoTalkWindow` 及其相关部分类（`MomoTalkWindow.cs`、`Conversation.cs`、`Timeline.cs`、`Session.cs`、`Lists.cs`、`HiddenChats.cs`、`Statics.cs`、`StaticFromFriends.cs`、`StaticDetail.cs`、`Settings.cs`）改用上述瘦接口（AI 配置判断改用 `aiReply.IsConfigured`），保持 6 个 SQLite Store 与全部业务流程不变；执行 `dotnet build .\FFXIVMomoTalk.slnx -c Debug -warnaserror` 与 `dotnet build .\FFXIVMomoTalk.slnx -c Release` 验证零行为变化且零警告通过。

## 2. 模拟 Release、宽/窄屏默认尺寸重置与重播开屏动画

- [x] 2.1 在 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.Collapse.cs` 新增 `DefaultNarrowWidth = 400f`、`DefaultNarrowHeight = 600f` 与一次性重置逻辑尺寸方法（兼容折叠态先即时展开再应用尺寸且不锁定后续缩放）；在 `MomoTalkWindow.cs`、`MomoTalkWindow.Settings.cs` 与 `MomoTalkWindow.EasterEggs.cs` 增加 `#if DEBUG` 瞬态 `debugSimulateRelease`（于 `OnClose` 自动复位）及 `IsDebugUiVisible` 控制顶栏 `DEV` 标签与设置弹窗 4/5 标签栏切换，并实现「重播开屏动画」触发逻辑。
- [x] 2.2 新增 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.DebugTools.cs` 并更新 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.DebugSettings.cs` 与 6 份 `src/FFXIVMomoTalk/Localization/Strings.*.resx`：在 Debug 设置页布局「模拟 Release」「宽屏默认」「窄屏默认」「重播开屏动画」按钮及清晰明了的 6 语言 `Debug*` 本地化键；更新 `tests/Localization.cs` 并运行 `dotnet build .\FFXIVMomoTalk.slnx -c Debug -warnaserror` 与 `dotnet run --file tests/Localization.cs` 验证 6 语言键集与占位符完整通过。

## 3. 快捷键透明圆角 PNG 截图管线

- [x] 3.1 在 `#if DEBUG` 下新增 `src/FFXIVMomoTalk/Debug/PngEncoder.cs`：实现零第三方依赖的 32 位 RGBA PNG 编码器（`IHDR`、`ZLibStream` 压缩 `IDAT`、`IEND`、IEEE CRC32）与基于窗口逻辑圆角半径的四角抗锯齿 Alpha 裁切及全透明像素 RGB 清零；在最小单测脚本 `tests/DebugPromoTools.cs` 添加对应单元测试并运行 `dotnet run --file tests/DebugPromoTools.cs` 验证 PNG 签名、尺寸、四角全透明及中心不透明像素均符合预期。
- [x] 3.2 在 `#if DEBUG` 下新增 `src/FFXIVMomoTalk/Debug/WindowScreenshotCapture.cs`：使用 `ITextureProvider.CreateFromImGuiViewportAsync` 捕获主窗口视口区域，通过 `TerraFX.Interop.DirectX` D3D11 Staging Texture 在框架线程读回并校验 `B8G8R8A8`/`R8G8B8A8` 像素，后台裁切圆角并写入 `<PluginConfigDir>/screenshots/momotalk-yyyyMMdd-HHmmss-fff.png`；在 `MomoTalkWindow.DebugTools.cs` 与 `DebugSettings.cs` 接入 `Ctrl + Shift + F12` 快捷键、连拍清提示下一帧触发时序、完成后短暂轻提示及「打开截图目录」按钮，执行 `dotnet build .\FFXIVMomoTalk.slnx -c Debug -warnaserror` 验证通过。

## 4. 隔离式 Showcase 演示模式、三语演示数据与本地头像管理

- [x] 4.1 在 `#if DEBUG` 下新增 `src/FFXIVMomoTalk/Debug/ShowcaseDataset.cs`：声明式定义虚构本人与 8 位国际服 FFXIV 冒险者好友（含置顶、标签、铭牌颜色、备注及基于 `DateTime.Now` 动态计算确保恒定命中当日与 3 天内纪念日的添加日期）、4 类群组（部队、CWLS、LS、全员匹配高亮固定队及自定义群头像配置）、多条对话与系统消息、跨语言消息与译文、AI 回复建议与 1 条已隐藏会话，完整覆盖 `en`、`zh-Hans`、`zh-Hant`（其余回退 `en`）；扩展 `Loc.ChineseGlyphs()` 在 `#if DEBUG` 下采集 Showcase 中文字形，并在 `tests/DebugPromoTools.cs` 中补充三语覆盖、动态纪念日与 `Loc.ChineseGlyphs()` 校验且运行通过。
- [x] 4.2 在 `#if DEBUG` 下实现 `ShowcaseSocialDirectory.cs`、`ShowcaseAvatarProvider.cs`（从 `<PluginConfigDir>/showcase-avatars/` 匹配 `self.*`/`friend-1..8.*`，使用 `CreateFromImageAsync` 支持热重载、自动生成 `README.txt`、无图回退默认剪影）、`ShowcaseChatSender.cs`（消息直写沙箱 `MessageStore`）与 `ShowcaseAiReplyService.cs`（预置回复卡片与翻译，零外部网络请求）；在 `tests/DebugPromoTools.cs` 验证头像文件匹配规则与回退逻辑。
- [x] 4.3 在 `#if DEBUG` 下实现 `ShowcaseHost.cs` 与 `DebugPromoController.cs` 并接入 `src/FFXIVMomoTalk/Plugin.cs` 与 `MomoTalkWindow.DebugSettings.cs`：在临时沙箱目录实例化真实 6 个 SQLite Store 灌数、管理主窗口与 Showcase 窗口在 `WindowSystem` 中的互斥切换、在 `ApplyLanguage()` 切换语言时保留浏览上下文重灌沙箱、支持 Debug 页「Showcase 模式」「打开头像目录」「刷新头像」按钮，以及退出 Showcase、启动残留清理与插件卸载时的完整沙箱目录删除；在 `tests/DebugPromoTools.cs` 补充真实 6 Store 沙箱灌数、语言重建与目录清理校验并运行通过。

## 5. 全量校验、构建隔离检查与国际服实机验收

- [x] 5.1 确认 Debug 与 Release 构建均通过且 Release 构建完全不含 `Debug/` 命名空间与 Debug UI 代码（检查符号或反编译确认）；同步检查 `CHANGELOG.md` 与 `CHANGELOG.zh.md` 是否需在 `## [Unreleased]` 补充说明（由于均为 `#if DEBUG` 内部开发工具，如不面向玩家发布则在变更日志保持精简或不写入玩家发版清单），随后依次执行 `dotnet csharpier check .`、`dotnet build .\FFXIVMomoTalk.slnx -c Debug -warnaserror`、`dotnet build .\FFXIVMomoTalk.slnx -c Release`、`dotnet run --file tests/Localization.cs`、`dotnet run --file tests/DebugPromoTools.cs` 与 `openspec validate "add-debug-promo-and-showcase-tools" --type change --strict` 确认全部零错误通过。
- [x] 5.2 在《最终幻想 XIV》国际服 Dalamud 实机验收：
  - 验证 Debug 设置页「模拟 Release」隐藏 `DEV` 与 `Debug` 标签页且重开 MomoTalk 后自动恢复；
  - 验证「宽屏默认」（`840×560`）与「窄屏默认」（`400×600`）按钮（含折叠横栏状态下自动展开）及「重播开屏动画」；
  - 验证 `Ctrl + Shift + F12` 在正常/模拟 Release/弹出菜单/连拍状态下生成干净 10px 透明圆角 PNG 到 `screenshots/` 且不含提示条；
  - 验证开启 Showcase 展示全部 4 类群组、动态纪念日、标签筛选、AI 回复卡片、消息翻译与已隐藏会话，切换 `English` / `简体中文` / `繁體中文` / `日本語` 无缺字，放置与替换 `showcase-avatars/` 头像点击刷新即时生效，关闭 Showcase 后无损回到真实角色数据且无任何游戏发言或真实库写入。

## Workflow follow-up

- 所有任务验收并勾选完成后，提示用户可执行 `/opsx:archive` 归档变更。
