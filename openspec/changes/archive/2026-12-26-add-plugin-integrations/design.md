# Design

## Context

动机与范围见 `proposal.md`，外部行为契约见 `specs/` 下的 4 份增量规格。

### 现有代码约束
- **原生右键菜单**：`Chat/GameContextMenu.cs` 监听 `IContextMenu.OnMenuOpened`，向游戏默认玩家菜单注入「打开 MomoTalk」，向 `_PartyList` / `PartyMemberList` / `SocialList` 注入「打开/创建固定队」。
- **窗口与菜单**。当前工作区已接入统一右键菜单、分隔线、房屋子菜单和「集成」页。复用 `ChatVisuals.Controls.cs` 的菜单控件及设置页的测量和绘制流程。
- **备注**。当前仅在好友资料卡缺少本地备注时按人查询，命中内存缓存后不会刷新。好友与群组共用单行输入框。现有 `CacheStore` 管理各角色 v4 缓存库，`NotesStore` 独立保存用户备注。
- **配置持久化**：`Configuration.cs`（`CurrentVersion = 2`）使用 Newtonsoft.Json 反序列化，已有字段缺省兼容模式（如 `ActiveEasterEgg`、`TempConversationRetentionDays` 等均在 `v2` 上增量扩展）。
- **昵称颜色与备注**：`MomoTalkWindow.Colors.cs` 的 `DrawInteractiveNameColor` 处理好友/群组名字点击改色与固定 tooltip（`EditNameColor`）；`MomoTalkWindow.Profiles.cs` 负责备注测量、编辑与 `NotesStore` 写入。

### 本机实测插件 IPC 契约
- **FFLogsViewer (`2.5.3.0`)**：
  - `FFLogsViewer.FetchCharacter`：`Func<string name, ushort worldId, bool>`（调用前打开主窗口并拉取角色数据）。
  - 命令：`/fflogs party`（刷新并打开当前小队视图）。
- **Lifestream (`2.6.1.10`)**：
  - `Lifestream.IsBusy`：`Func<bool>`
  - `Lifestream.CanVisitSameDC` / `Lifestream.CanVisitCrossDC`：`Func<string world, bool>`
  - `Lifestream.ChangeWorldById`：`Func<uint worldId, bool>`
  - `Lifestream.HasFreeCompanyHouse`：`Func<bool?>`
  - `Lifestream.TeleportToFC`：`Func<bool>`
  - `Lifestream.ExecuteCommand`：`Action<string arguments>`（支持 `fh <name>`、`fa <name>`、`ff <name>`）
- **PlayerTrack (`3.6.1.1`)**：
  - `PlayerTrack.GetPlayerNotes`：`Func<string name, uint worldId, string>`（注意：查无此人时 PlayerTrack 内部会打印 Warning 日志）。
  - `PlayerTrack.GetAllPlayerNameWorldHistories`：`Func<((string, uint), (string, uint)[])[]>`。
  - 无「打开指定玩家页面」的 IPC 或命令参数。
- **Dalamud.Tomestone (`0.4.0.14`)**：
  - 无 IPC；网页链接格式为 `https://tomestone.gg/character-name/{world}/{name}`。

## Goals / Non-Goals

**Goals:**
- 通过单一配置对象与单一集成服务层收口 4 个外部能力与 2 个内置入口，避免 UI 文件直接散落 IPC 订阅与字符串字面量。
- 严格遵守 Dalamud 框架线程约定：插件列表/游戏状态/IPC 调用走安全封装与异常处理，不因目标插件卸载或热重载导致崩溃。
- 通过接口抽象（`IPluginIntegrationService`）隔离真实 IPC，便于纯逻辑单元测试和 Debug Showcase 复用。

**Non-Goals:**
- 不实现「跳转打开 PlayerTrack 指定玩家页面」（上游 `3.6.1.1` 不提供对应公开接口）。
- 不改动 `notes.sqlite3` 结构，不向 PlayerTrack 回写，不把外部缓存传入 AI。曾用名继续只做会话缓存。
- 不在好友资料页或部队详情页正文堆放一排操作按钮（保持 MomoTalk 极简视觉）。
- 不引入新的 NuGet 依赖。

## Decisions

### 1. 配置模型与向后兼容（`Integrations/IntegrationConfig.cs`）
- **决定**：新增 `IntegrationConfig` 挂在 `Configuration.Integrations` 属性上，并在 `Configuration` 中保持 `CurrentVersion = 2` 不变。属性定义与默认值：
  - 内置：`EnableNativeContextMenu = true`、`NativeContextMenuFriendChat = true`、`NativeContextMenuStaticGroup = true`、`EnableLodestone = true`。
  - 第三方插件（总开关默认 `false`，多能力子开关默认 `true`）：
    - `EnableFFLogsViewer = false`
    - `EnableLifestream = false`、`LifestreamWorldTravel = true`、`LifestreamFriendHousing = true`、`LifestreamFcHouse = true`
    - `EnablePlayerTrack = false`、`PlayerTrackFallbackNotes = true`、`PlayerTrackNameHistory = true`
  - 其他集成：`EnableTomestone = false`。
  - 提供 `ResetToDefaults()` 一键重置上述默认值，以及组合计算属性（如 `UseNativeFriendChat => EnableNativeContextMenu && NativeContextMenuFriendChat` 等）。
- **理由**：与本仓库既有 `v2` 配置增量扩展模式一致，老用户升级零风险，且多能力外部插件「总开关关、子开关默认勾」可在打开总开关时立即可用。
- **备选方案**：升配置版本至 `v3` 并写迁移器。因无破坏性字段变更且反序列化缺省自动取默认值，无需增加迁移复杂度。

### 2. 集成服务层（`Integrations/PluginIntegrationService.cs`）
- **决定**：定义 `IPluginIntegrationService` 与真实实现 `PluginIntegrationService`（由 `Plugin` 持有并注入 `GameContextMenu` 与 `MomoTalkWindow`；`ShowcaseHost` 使用空实现/演示实现）。
  - **实时插件状态检测**：通过 `IDalamudPluginInterface.InstalledPlugins` 匹配 `InternalName`（`FFLogsViewer`、`Lifestream`、`PlayerTrack`）及 `IsLoaded`，做低频节流缓存（如每 1~2 秒或打开设置页/右键菜单时刷新）避免每帧遍历插件列表。
  - **IPC 订阅与容错**：每次调用或按需获取 `GetIpcSubscriber<...>`，统一包裹 `try/catch`（捕获 `IpcNotReadyError` 及通用 `Exception`），失败记录 `log.Debug`/`log.Warning` 并返回安全默认值；切换插件热重载时不会持有失效状态。
  - **FFLogsViewer 执行**：个人查询先解析有效公开 `WorldId`（若 `PlayerIdentity.WorldId == 0` 且有服务器名，通过 `IDataManager` 公开 `World` 表反查）再调 `FetchCharacter(name, (ushort)worldId)`；小队视图通过 `ICommandManager.ProcessCommand("/fflogs party")` 触发。
  - **Tomestone URL 构造**：提取纯静态方法 `BuildTomestoneUrl(PlayerIdentity)`，使用 `Uri.EscapeDataString` 编码服务器名与角色名；不校验 `Dalamud.Tomestone` 是否存在。
  - **Lifestream 可达性与防误触**：
    - `GetWorldTravelKind(PlayerIdentity)`：在框架线程或快照中对比目标服务器与玩家**当前实际所在服务器**（`CurrentWorld`，而非仅 `HomeWorld`）；同服返回 `None`，否则依次检查 `CanVisitSameDC(world)` → `SameDataCenter`、`CanVisitCrossDC(world)` → `CrossDataCenter`，均不可达返回 `None`。
    - 跨大区确认弹窗：新增 `CrossDcTravelModal(PlayerIdentity Target)`（继承 `StaticModal`），复用既有模态遮罩与按钮样式，文案明确注明「将会返回角色选择界面进行超域传送」。
    - 好友房屋：`IsSameHomeWorldFriend` 校验目标为好友且 `target.WorldId != 0 && target.WorldId == session.Player.WorldId`；二级菜单项分别调用 `ExecuteCommand("fh " + name)` / `"fa " + name` / `"ff " + name`。
    - 部队房：检查 `HasFreeCompanyHouse() == true`，点击调用 `TeleportToFC()`。
    - 忙碌态：在打开菜单期间读取一次 `IsBusy()`，为 `true` 时将 Lifestream 项置灰并附带忙碌 tooltip。

### 3. PlayerTrack 备注同步与存储

- **启用条件**。保留配置键 `PlayerTrackFallbackNotes`，界面改称「好友备注」。仅当登录角色有效、总开关和子开关启用且 PlayerTrack 已加载时开始同步。曾用名仍由 `PlayerTrackNameHistory` 独立控制，首次需要时读取 `GetAllPlayerNameWorldHistories`，按名字与服务器去重、排除当前身份，只在资料卡名字悬停时展示。
- **独立持久化**。外部备注可从 PlayerTrack 重建，复用角色目录内的 `cache.sqlite3`。新增 `player_track_notes` 表，以好友 `content_id` 为主键，`note` 保存非空全文。不要将其作为 `cached_friends` 的列随整份名单重写。通过 `CacheStore` 后台串行读取、批量更新或删除，任务只携带所属角色和不可变数据。内存按当前角色维护好友备注索引，供列表、搜索和资料卡读取。
- **首次同步**。在 `Plugin.Update` 获取好友快照并刷新插件可用性后处理状态变化，无需打开窗口。每次生效先异步读取该角色缓存，名单就绪后按好友身份各排队一次，包括已有本地备注的好友。缺少有效姓名或公开所属服务器时待身份补全。名单变化只补查新增、改名或转服的好友。名单暂不可用不视作清空，确认移除好友后停止为其查询和展示。
- **控制调用量**。现有备注 IPC 每次只接受一个姓名和服务器。框架线程分帧消费队列，限制每帧自动查询次数，避免一次遍历时同步调用全部好友。每次显式点选好友进入资料或私聊均优先查询，即使选中项未变、已有值或曾查空。一次点选经过多个导航方法只触发一次，移除该好友尚未开始的自动查询。绘制、搜索、滚动和悬停只读缓存。
- **结果归属**。查询成功且有值时更新该好友的缓存，成功返回空白时删除其外部记录。异常保留上次成功值，下次点选仍可重试。异步初始读取不得覆盖本轮已刷新或已清空的条目。按会话和好友校验结果，旧请求不得覆盖新结果。关停、恢复默认、卸载或切角时撤销排队操作并清空相应内存视图，已提交写入始终绑定原角色。重启用时重新加载并刷新。
- **两份备注**。列表和资料卡先读 `sessionState.Notes`，缺省时取外部缓存。悬停两处的备注直接读取外部全文并标注 PlayerTrack，不依赖当前是否回退。编辑时有本地值就只用本地值初始化 `NoteEdit`，否则以外部原文预填，确保外部刷新不替换草稿。保留未修改预填内容失焦不导入的行为。保存仅经过 `NotesStore`，AI 仍只读取本地备注。

### 4. 统一右键菜单与入口补齐
- **决定**：
  - 在 `Windows/ChatVisuals.Controls.cs` 的 `ContextMenuItem` 和 `BeginContextSubMenu` 复用已有图标绘制能力。为集成项预留等宽图标列，图标与文字共用行的悬停、点击和禁用状态，右端单独预留子菜单箭头。按图标、间距、文字和箭头测量宽度，避免在本地化字符串中拼接图标字符。
  - 用角色资料页、外链、柱状图、地球、房屋、楼宇和部队旗帜等图形区分 Lodestone、Tomestone、FFLogs、跨服和各类房屋。相同入口复用同一图标，原生游戏菜单保留现有前缀。分组只画分隔线，不加二次标题。
  - 新增 `Windows/MomoTalkWindow.Integrations.cs`，收敛：
    - `DrawPlayerIntegrationMenuSections(snapshot, player, isSelf, isFriend, scale)`：按「资料查询」（Lodestone、Tomestone、FFLogsViewer「查询 FFLogs」）与「传送操作」（前往服务器/跨大区、本服好友「前往好友房屋」二级子菜单）分组绘制；按需要自动绘制分隔线，避免首尾或连续出现空分隔线。
    - `DrawGroupIntegrationMenuSections(snapshot, conversation, isHeaderOrActive, scale)`：按启用状态绘制 FFLogsViewer「查询 FFLogs」（仅当 `conversation.Key.Kind == TempParty && snapshot.TempParty?.Key == conversation.Key` 或 `conversation.Key.Kind == Static && snapshot.FindMatchedStatic()?.Key == conversation.Key`）以及 Lifestream「前往部队房」（仅 `conversation.Key.Kind == FreeCompany` 且 `HasFreeCompanyHouse == true`）。
    - `DrawCrossDcTravelModal(...)`：跨大区超域传送二次确认弹窗。
  - **补齐的入口**：
    1. `Lists.cs`：好友行、会话行（私聊/活跃小队/部队）、群组行（活跃小队/部队）接入统一分区。
    2. `HiddenChats.cs`：隐藏私聊行接入资料查询分组（不展示传送操作）。
    3. `StaticDetail.cs`：固定队成员菜单接入统一玩家集成项（区分好友/非好友）。
    4. `Timeline.cs`：发言者头像与名字区域支持右键，记录 `sessionState.ContextPlayer`（附带 `IsSelf` 与解析后的好友身份）并打开统一玩家菜单 `##player-context-menu`。
    5. `Conversation.cs`：`DrawSubHeader` 支持标题区域右键（私聊打开玩家菜单，活跃小队/部队打开群组菜单）。
    6. `Profiles.cs` & `Colors.cs`：好友资料页头像与名字支持右键打开玩家菜单（名字左键仍改色）；部队详情页头像与名字支持右键打开部队菜单。

### 5. 「集成」设置页（`Windows/MomoTalkWindow.IntegrationSettings.cs`）
- **决定**：在 `SettingsTabs` 的 `AiSettings` 与 `Advanced` 之间插入 `SettingsTab.Integrations`（「集成」），遵循既有 `Measure*` + `Draw*` 两阶段高度测量模式，确保 `340x360` 最小窗口可完整滚动。
  - 按内置集成、第三方插件、其他集成排列。第三方插件名旁以形状可辨的状态图标代替文字胶囊，开关本身只表达用户设置。移除 Lodestone、FFLogsViewer、Tomestone 的说明行及其测量与留白，按实际可用宽度排布名称、状态和开关。
  - 设置页保留插件名 FFLogsViewer，个人与小队菜单共用「查询 FFLogs」本地化文案，目标由菜单上下文决定。PlayerTrack 子项简写为「好友备注」「曾用名」。六语资源同步移除冗余文案及未使用键，保留来源与正文、错误、忙碌反馈及跨大区确认信息。
  - 多能力项（游戏原生右键菜单、Lifestream、PlayerTrack）：总开关开启时展开子开关行（缩进视觉层次），总开关关闭时隐藏/收起子开关并保留内存与配置中的原值。
  - 底部渲染「恢复默认」次要按钮，点击后调用 `config.Integrations.ResetToDefaults()`、同步开关动画数组并 `saveConfig()`。

### 6. 好友与群组多行备注

- 复用 `MomoTalkWindow.Profiles.cs` 的测量、绘制及保存流程，将单行输入替换为多行输入。仅在编辑框拥有焦点时处理键盘事件。`Shift+Enter` 在选区或光标处插入换行并保持焦点，单按 `Enter` 只提交一次，`Esc` 优先取消。保留原有失焦保存、写入失败重试和补充平面字符保护。
- 高度从当前草稿计算，包含末尾空行、连续空行及内边距。键入、粘贴或删除时同步更新编辑框、下方标签或成员区和滚动范围。内容超过可用视口时保持光标可见并允许滚动。资料卡保留正文换行，列表在绘制预览时才将换行折为空格并按宽度截断，不截断存储和编辑文本。

## Risks / Trade-offs

- **[PlayerTrack 对未收录好友输出警告]** → 分帧处理且每轮自动同步按好友去重，不定时轮询。显式点选始终刷新。实机测量名单同步耗时与上游警告数量，日志中不记录备注正文。
- **[跨服游玩时误判同服/跨服]** → Lifestream 目标比对使用玩家**当前所在服务器**（`CurrentWorld`）判断可达性与是否同服；「前往好友房屋」使用**原始服务器**（`HomeWorld`）判断是否为本服好友，符合游戏原生好友房屋传送规则。
- **[Lifestream 好友房屋 `/li fh <name>` 同名或带空格角色名]** → 传入完整角色名（必要时核验 Lifestream 解析规则；当前 Lifestream `ProcessCommand` 支持部分/完整大小写不敏感匹配）；实机阶段重点验收含空格及同前缀好友名的表现。
- **[第三方插件热卸载/IPC 签名变化]** → 全部 IPC 调用包裹 `try/catch` 并记录摘要日志，单插件故障不影响其余插件和 MomoTalk 核心功能。
- **[设置页新增 Tab 后 `SettingsTabs` 在窄屏宽度变挤]** → 沿用既有均分宽度 + 文本截断逻辑，并在 6 种语言下实测 `340px` 最小宽度下的 Tab 显示。
- **[ImGui 二级子菜单与自定义圆角样式兼容]** → `BeginContextSubMenu` 复用 `BeginContextMenu` 的样式栈，并确保 `EndMenu` / `PopStyle*` 成对释放，避免样式泄漏。

## Migration Plan

- 按已发布标签，v1.0.0.0–v1.1.1.0 使用缓存库 v1，v1.2.0.0–v1.5.0.0 使用 v2，v1.6.0.0–v1.7.0.0 使用 v3，v1.8.0.0 使用 v4。保留现有升级链，在 `CacheStore` 注册 `Migrations/Cache/V4ToV5.cs`，新建库直接使用 v5。只新增空表，不转换或删除既有数据。
- 每步在后台独立事务中提交结构、数据与 `PRAGMA user_version`。失败回滚该步并报告域、版本与步骤，允许重试。未知版本保持原文件，隔离缓存库错误。旧版插件不能读写 v5 缓存，回退时保留 v5 文件，使用升级前的一致性快照恢复旧缓存或重新升级。不要删除含置顶和隐藏状态的缓存库。
- `Configuration.Integrations` 为 `v2` 配置增量字段：旧版配置文件加载时自动填充默认值（内置启用、外部关闭）；若用户回退至旧版本插件，Newtonsoft.Json 会忽略未知 `Integrations` 字段而不影响旧版运行。
