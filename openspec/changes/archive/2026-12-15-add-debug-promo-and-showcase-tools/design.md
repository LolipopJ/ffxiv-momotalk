# Design

## Context

当前 `FFXIVMomoTalk` 的窗口、存储与外部服务分层如下：

- **UI 窗口与 Debug 入口**：[MomoTalkWindow.cs](file:///c:/Users/Yilan%20Wang/Documents/GitHub/ffxiv-momotalk/src/FFXIVMomoTalk/Windows/MomoTalkWindow.cs) 负责主窗口绘制；仅两处向用户暴露 `#if DEBUG` 标识——顶栏 `DEV` 标签（[MomoTalkWindow.EasterEggs.cs](file:///c:/Users/Yilan%20Wang/Documents/GitHub/ffxiv-momotalk/src/FFXIVMomoTalk/Windows/MomoTalkWindow.EasterEggs.cs)）与设置弹窗第 5 个 `Debug` 标签页（[MomoTalkWindow.Settings.cs](file:///c:/Users/Yilan%20Wang/Documents/GitHub/ffxiv-momotalk/src/FFXIVMomoTalk/Windows/MomoTalkWindow.Settings.cs)、[MomoTalkWindow.DebugSettings.cs](file:///c:/Users/Yilan%20Wang/Documents/GitHub/ffxiv-momotalk/src/FFXIVMomoTalk/Windows/MomoTalkWindow.DebugSettings.cs)）。
- **尺寸与折叠控制**：[MomoTalkWindow.Collapse.cs](file:///c:/Users/Yilan%20Wang/Documents/GitHub/ffxiv-momotalk/src/FFXIVMomoTalk/Windows/MomoTalkWindow.Collapse.cs) 定义了宽屏默认尺寸 `DefaultExpandedWidth = 840f`、`DefaultExpandedHeight = 560f`、最小尺寸 `MinExpandedWidth = 340f`、`MinExpandedHeight = 360f`，并通过 `applyRestoredSizeOnce` 在单帧内以 `ImGuiCond.Always` 应用恢复尺寸后回退 `ImGuiCond.FirstUseEver`。窄屏阈值 `NarrowThreshold = 640f` 已存在，但尚无预设窄屏默认尺寸。
- **存储与外部边界解耦现状**：
  - 6 个 SQLite Store（`MessageStore`、`NotesStore`、`StaticStore`、`CacheStore`、`FriendProfileStore`、`GroupProfileStore`）仅依赖 `charactersRoot` 路径，完全不依赖任何 Dalamud 服务或游戏状态。
  - 窗口层仅依赖 5 个外部游戏/网络边界：[SocialDirectory.cs](file:///c:/Users/Yilan%20Wang/Documents/GitHub/ffxiv-momotalk/src/FFXIVMomoTalk/Chat/SocialDirectory.cs)、[AvatarCache.cs](file:///c:/Users/Yilan%20Wang/Documents/GitHub/ffxiv-momotalk/src/FFXIVMomoTalk/Chat/AvatarCache.cs)、[ChatSender.cs](file:///c:/Users/Yilan%20Wang/Documents/GitHub/ffxiv-momotalk/src/FFXIVMomoTalk/Chat/ChatSender.cs)、[AiReplyService.cs](file:///c:/Users/Yilan%20Wang/Documents/GitHub/ffxiv-momotalk/src/FFXIVMomoTalk/Chat/AiReplyService.cs) 以及 [ChatCapture.cs](file:///c:/Users/Yilan%20Wang/Documents/GitHub/ffxiv-momotalk/src/FFXIVMomoTalk/Chat/ChatCapture.cs) 上的 `FailedWriteOwner` / `ClearFailedWrite`。
- **图形与字体设施**：Dalamud 15 的 `ITextureProvider` 提供 `CreateFromImGuiViewportAsync` 与 `CreateFromImageAsync`，`IUiBuilder.DeviceHandle` 暴露 `ID3D11Device`，且运行时已包含 `TerraFX.Interop.DirectX` 绑定；[Loc.cs](file:///c:/Users/Yilan%20Wang/Documents/GitHub/ffxiv-momotalk/src/FFXIVMomoTalk/Loc.cs) 的 `ChineseGlyphs()` 负责为 ImGui 图集采集全量中文字形。

变更动机见 `proposal.md`；行为契约见 `specs/debug-promo-tools/spec.md`。

## Goals / Non-Goals

**Goals:**
- 将全部宣传拍摄辅助与 Showcase 逻辑严密限制在 `#if DEBUG` 下，确保 Release 构建零膨胀、零外部依赖变更且不改变任何玩家侧规范与配置 schema。
- Showcase 模式对 6 个 SQLite Store 及全部业务 UI 页面保持零改造、零 `if (showcase)` 分支，避免后续主逻辑开发与 Showcase 互相牵绊。
- 截图导出产出 10px 抗锯齿透明圆角 RGBA PNG，支持主窗口及内部弹窗所见即所得，且连拍不会把提示条拍入画面。

**Non-Goals:**
- 不新增任何第三方 NuGet 包，不修改 `FFXIVMomoTalk.csproj` 与 `packages.lock.json`，不向 `src/Data/` 添加打包资源。
- 不支持捕获超出主窗口矩形范围之外的独立系统/悬浮弹窗（如外伸的右键菜单边界之外部分）。
- 不修改 `Configuration.CurrentVersion`（保持 `v2`），不将「模拟 Release」或「Showcase 开启状态」持久化到玩家配置。

## Decisions

### 1. Showcase 隔离架构：独立沙箱窗口 + 5 个瘦边界接口

在 `src/FFXIVMomoTalk/Chat/ServiceContracts.cs` 抽取 5 个仅覆盖窗口所需成员的瘦 `internal interface`：
- `ISocialDirectory`：`Current`、`OpenNativeList`、`ReloadStatics`、`CreateStaticAsync`（双重载）、`RenameStaticAsync`、`DisbandStaticAsync`
- `IAvatarProvider`：`GetTexture`、`GetLodestoneUrl`（同步更新 `ChatVisuals.Avatar` 与 `MomoTalkWindow` 构造参数）
- `IChatSender`：`TrySubmit`、`TakeWarning`、`InvalidateConversation`
- `IAiReplyService`：在既有状态/生成/翻译/清理/测连成员外新增 `bool IsConfigured { get; }`——生产 `AiReplyService` 委托 `config.IsAiReplyConfigured`，而 `ShowcaseAiReplyService` 恒返回 `true`，使 Showcase 无需配置真实 API Key 即可展示聊天栏 AI 按钮、回复卡片与消息翻译
- `IChatWriteStatus`：`FailedWriteOwner`、`ClearFailedWrite`

开启 Showcase 时，由 `#if DEBUG` 目录下的 `ShowcaseHost` 在 `Path.Combine(Path.GetTempPath(), "FFXIVMomoTalk-Showcase", Guid.NewGuid().ToString("N"))` 中实例化一套真实的 6 个 SQLite Store，按当前 Showcase 语言灌入演示数据，并搭配内存化的 `ShowcaseSocialDirectory`、`ShowcaseAvatarProvider`、`ShowcaseChatSender`、`ShowcaseAiReplyService` 构造一个独立的 Showcase `MomoTalkWindow` 实例。

`Plugin` 在 `#if DEBUG` 下通过 `DebugPromoController` 协调原窗口与 Showcase 窗口在 `WindowSystem` 中的互斥切换：先 `RemoveWindow(old)` 再 `AddWindow(new)`（避免 Dalamud `WindowSystem` 禁止同名窗口双注册冲突），新窗口复用同一 ImGui 窗口名 `"FFXIV MomoTalk"` 以继承屏幕位置与尺寸，并以 `suppressNextIntro = true`（或等价内部打开入口）平滑接管；`FloatingEntryWindow`、`/momotalk`、`OpenMainUi` 与 `OpenConfigUi` 统一路由到 `ActiveMainWindow`。关闭 Showcase 或插件卸载时销毁沙箱 `MomoTalkWindow`、异步释放沙箱 Store 并递归删除临时目录，切回原窗口保持原有会话、草稿与滚动位置零污染。同时在 `DebugPromoController` 启动时清理遗留的过期临时沙箱目录。

**备选方案比较：**
- *单窗口内 `#if DEBUG` 旁路（不抽接口）*：必须在 `MomoTalkWindow` 各分部文件的读写与绘制分支插入十几处 `#if DEBUG` 判断，与「不干扰主逻辑开发」目标冲突 → 否决。
- *全部 10 个服务接口化 + 纯内存 Fake*：需要为 6 个 SQLite Store 全量定义并维护冗余接口，每次给 Store 加查询都要双处修改 → 否决。

### 2. Showcase 多语言与局部切换机制

Showcase 文案完整覆盖 `en`、`zh-Hans`、`zh-Hant` 三种语言（其余语言回退 `en`），内聚声明在 `src/FFXIVMomoTalk/Debug/ShowcaseDataset.cs`。在 `#if DEBUG` 下，[Loc.cs](file:///c:/Users/Yilan%20Wang/Documents/GitHub/ffxiv-momotalk/src/FFXIVMomoTalk/Loc.cs) 的 `ChineseGlyphs()` 追加采集 `ShowcaseDataset.EnumerateChineseGlyphSources()` 中 `>= '\u3000'` 的字符，确保所有简繁演示用字进入字体图集。

当 `Plugin.ApplyLanguage()` 触发且 Showcase 处于开启状态时，`DebugPromoController` 比对新旧 Showcase 规范化语言键（`zh-Hans` / `zh-Hant` / `en`）：若发生变化，则重建临时沙箱库并生成新的 `PlayerSession` 实例（`ShowcaseSocialDirectory` 发布新引用），在切语前记录并恢复当前 `activeTab`、`selected?.Key`、`inspectedFriend?.ContentId`、`inspectedGroup?.Key` 与 `narrowShowingDetail`，同时保留当前设置弹窗打开状态。

演示数据内容规划：
- **虚拟本人 + 8 位国际服冒险者好友**（使用 Mana/Elemental 国际服风格服务器如 `Bahamut`、`Chocobo`、`Tonberry`、`Ixion`、`Carbuncle`、`Titan`、`Hades`、`Asura`）。
- **动态好友纪念日**：根据 `DateTime.Now` 动态计算添加时间戳，确保始终命中 1 位「今天满 2 周年」与 1 位「距离 1 周年还有 3 天」的好友；另含置顶好友、自定义标签（如 `Raid` / `Craft` / `RP` 对应三语文案）、自定义铭牌颜色与三语备注。
- **全部 4 类群组**：部队（`FC`）、跨服通讯贝（`CWLS 1`）、通讯贝（`LS 1`）以及全员在队匹配的固定队（`Static`，含预设群头像背景色、自定义图标、图标颜色与群备注）。
- **多形态对话与交互**：多条私聊与群聊（包含连续气泡、跨天时间分隔、情感动作系统消息、含外文原句可一键翻译的消息、预置可点击生成的 AI 回复卡片含跨语言译文 tooltip）及 1 条已隐藏会话（用于展示「已隐藏会话」标签页、预览态与恢复按钮）。

### 3. Showcase 本地自定义头像目录与热重载陷阱规避

`ShowcaseAvatarProvider` 读取 `<PluginConfigDir>/showcase-avatars/` 下按约定名称存放的文件（`self.*`、`friend-1.*` 至 `friend-8.*`，扩展名按 `.png` > `.jpg` > `.jpeg` > `.webp` 优先级匹配）。点击「打开头像目录」时自动创建目录并写入简明 `README.txt` 说明（若不存在），再调用系统打开文件夹。

**关键实现约束**：不得使用 `ITextureProvider.GetFromFileAbsolute(path)` 加载 Showcase 头像，因为 Dalamud 会按路径字符串长期缓存纹理，导致开发者原地替换 `friend-1.png` 后点击「刷新头像」仍读到旧图。应改为后台读取文件字节后通过 `ITextureProvider.CreateFromImageAsync` 创建独立 `IDalamudTextureWrap` 并在加载完成前安全持有、刷新或释放时逐个 `Dispose()`。未匹配到文件时返回 `null`，由 `ChatVisuals.Avatar` 自然回退默认圆形剪影头像。

### 4. 透明圆角 PNG 截图流水线（`CreateFromImGuiViewportAsync` + D3D11 Readback + 零依赖 PNG）

采用 **Dalamud 视口区域捕获 + D3D11 Staging 读回 + 10px 抗锯齿圆角 Alpha 裁切**：
- **视口捕获与坐标归一**：在主窗口绘制尾声获取精确 `winPos`、`winSize` 与 `scale`，计算相对所属 `ImGuiViewportPtr`（`ImGui.GetWindowViewport()`）的归一化 `Uv0` / `Uv1`（夹紧至 `[0, 1]`，并同步记录窗口当前在主屏幕上的实际 `scale` 供圆角半径还原），调用 `ITextureProvider.CreateFromImGuiViewportAsync` 捕获视口对应区域（`AutoUpdate = false`、`TakeBeforeImGuiRender = false`、`KeepTransparency = false`）。
- **防止提示条入镜的帧时序**：按下 `Ctrl + Shift + F12` 时（仅当主窗口 `IsOpen` 且处于可响应快捷键状态时触发），当帧先清空当前正在显示的任何截图轻提示并标记「下一帧执行捕获」；下一帧画面不含提示条时发起 `CreateFromImGuiViewportAsync`；完成读回后才启动约 `2.5s` 的轻提示显示。
- **D3D11 Staging Texture 像素读回**：在主/框架线程获取 `IUiBuilder.DeviceHandle`（`QueryInterface` 为 `ID3D11Device`）与 `textureWrap.Handle`（`ID3D11ShaderResourceView` → `GetResource` → `ID3D11Texture2D`），创建 `D3D11_USAGE_STAGING` + `D3D11_CPU_ACCESS_READ` 临时纹理执行 `CopyResource` 与 `Map`，将像素数据拷贝至托管 `byte[]` 后立即 `Unmap` 并释放全部 COM 引用及 `textureWrap`。显式处理 `DXGI_FORMAT_B8G8R8A8_UNORM(_SRGB)`（B/R 交换为 RGBA）与 `DXGI_FORMAT_R8G8B8A8_UNORM(_SRGB)`，遇到不支持的 DXGI 格式时记录错误日志并提示失败，不静默输出损坏图片。
- **圆角 Alpha 裁切与纯托管 PNG 编码**：将像素数组、宽高及物理圆角半径交给后台 `Task.Run` 处理：对四角外侧区域像素计算圆角有向距离 `d = hypot(x + 0.5 - cx, y + 0.5 - cy) - radius`，抗锯齿覆盖率 `cov = Clamp(0.5f - d, 0f, 1f)`，设 `A = (byte)MathF.Round(255f * cov)`（`A == 0` 时同步清零 RGB 避免透明边缘溢色）。随后由 `PngEncoder.cs` 使用标准 `.NET` `ZLibStream` 与 IEEE CRC32 编码标准 32 位 RGBA PNG 写入 `<PluginConfigDir>/screenshots/momotalk-yyyyMMdd-HHmmss-fff.png`。

**备选方案比较：**
- *`IDrawListTextureWrap.ResizeAndDrawWindow` 离屏重绘*：虽可避免其它插件遮挡，但 ImGui 右键菜单、颜色选择器、标签筛选和彩蛋悬浮菜单属于独立 Popup 窗口而非主窗口 DrawList，离屏重绘会丢失所有弹窗画面 → 否决。

### 5. 模拟 Release、尺寸重置与重播开屏动画

- **模拟 Release**：在 `MomoTalkWindow` 新增 `#if DEBUG` 瞬态字段 `debugSimulateRelease`（不写入 `Configuration`），并在 `OnClose()` 中无条件重置为 `false`；对外暴露辅助属性 `IsDebugUiVisible`（Debug 下为 `!debugSimulateRelease`，Release 恒为 `false`）。顶栏 `DEV` 标签、设置栏 `tabCount`（4 vs 5）及 `Debug` 标签页绘制统一依据 `IsDebugUiVisible`；点击「模拟 Release」时若当前在 `SettingsTab.Debug` 先切回 `SettingsTab.General` 再调用 `CloseSettings()`。快捷键 `Ctrl + Shift + F12` 不受 `debugSimulateRelease` 限制，继续工作。
- **宽/窄屏默认尺寸重置**：在 `MomoTalkWindow.Collapse.cs` 补充 `DefaultNarrowWidth = 400f`、`DefaultNarrowHeight = 600f`（与既有的 `DefaultExpandedWidth = 840f`、`DefaultExpandedHeight = 560f` 对齐）。点击任一重置按钮时先调用 `ExpandWindowImmediate()` 退出折叠态，再赋值 `lastLogicalWidth` / `expandedLogicalHeight`，置 `hasObservedWindowSize = true` 与 `applyRestoredSizeOnce = true`，下一帧 `UpdateCollapseBeforeDraw()` 按当前 `scale` 应用一次后即刻恢复自由缩放。
- **重播开屏动画**：关闭设置弹窗后直接置 `playingIntro = true`、`introWaitingCover = coverTexture.GetWrapOrDefault() is null` 并 `introTimer.Restart()`，不受 `config.ShowIntroAnimation` 关闭影响。

## Risks / Trade-offs

- **多视口 / 非 100% 游戏 DPI 下截图裁剪偏移** → `Uv0`/`Uv1` 直接基于所属 `ImGuiViewportPtr.Pos` 与 `ImGuiViewportPtr.Size` 计算并夹紧，物理圆角半径由实际捕获宽高与 `winSize.X` 比例推导（`radiusPx = 10f * scale * (texWidth / MathF.Max(1f, winSize.X))`），保证任何缩放比下圆角严格对齐。
- **HDR 或非 BGRA8/RGBA8 交换链格式导致像素解码异常** → 在读回阶段显式校验 `DXGI_FORMAT`，仅放行 `B8G8R8A8_UNORM(_SRGB)` 与 `R8G8B8A8_UNORM(_SRGB)`，其余格式快速失败并记录格式枚举值以便后续按需扩展。
- **游戏异常崩溃残留临时 Showcase 沙箱目录** → 在沙箱目录根路径 `Path.Combine(Path.GetTempPath(), "FFXIVMomoTalk-Showcase")` 按 GUID 建子目录，并在插件启动初始化 `DebugPromoController` 时尝试清理已有残留子目录（忽略正被占用的文件锁）。
- **快捷键触发时被其它游戏/插件窗口遮挡** → 属于方案 A 的已知边界，在 Debug 页「截图快捷键」旁标明提示；无需引入额外复杂度。
