# Design

## Context

动机与范围见 `proposal.md`，外部行为契约见 `specs/` 下的 4 份增量规格。

### 现有代码约束
- **采集与拒发**：`Chat/ChatCapture.cs` 通过 `Captured` 事件广播归档消息；但 `Archive`（约第 718 行）在本人出站消息命中正则过滤时仍会触发 `Captured?.Invoke(captured, null)`（第二个参数 `write` 为 `null`），供发送端回显配对。`RecordRejection`（约第 35 行）目前未向外广播事件，无法通知同步层取消在途缓冲消息。
- **合并间隔**：`Chat/MessageStore.cs`（第 18 行）定义了 `MergeIntervalMs = 500` 作为本地连续消息合并窗口。
- **头像缓存**：`Chat/AvatarCache.cs`（约第 268 行）已在磁盘元数据 `CacheEntry.AvatarUrl` 中保存了公开 Lodestone 头像 URL，但内存 `Lookup` 目前仅暴露 `path` 与 `lodestoneId`；`Chat/ServiceContracts.cs` 的 `IAvatarProvider` 也只定义了 `GetTexture` 与 `GetLodestoneUrl`。
- **分域存储**：`Chat/CharacterSqliteStore.cs` 提供按角色目录（`characters/{ContentId:X16}/`）隔离的串行后台 SQLite 工作线程、版本检查、事务迁移、WAL 切换与单库错误隔离。
- **配置与集成**：`Integrations/IntegrationConfig.cs` 挂在 `Configuration.Integrations` 上（保持 `Configuration.CurrentVersion = 2` 向后兼容）；`Windows/MomoTalkWindow.IntegrationSettings.cs` 使用两阶段 `Measure*` + `Draw*` 渲染「内置集成 / 第三方插件 / 其他集成」卡片及底部「恢复默认」。
- **生命周期清理入口**：
  - `Chat/SocialDirectory.Statics.cs`（约第 111 行）的 `DisbandStaticAsync` 在删除 `statics.sqlite3` 后直接写入 `messages.RecordExistingOnlyAsync`。
  - `Chat/TempSessionCoordinator.cs`（约第 618 行）的 `DeleteMetadataAsync` 在零消息归档或到期自动清理临时会话时并发清理 `cache`、`notes` 与 `group_profiles`。
  - `Windows/MomoTalkWindow.HiddenChats.cs`（约第 433 行）的 `CompletePermanentDeleteChat` 负责在确认永久删除已隐藏会话后同步界面与清理元数据（由 `MomoTalkWindow.Statics.cs:160` 触发）。
- **列表与角标**：`Windows/MomoTalkWindow.Lists.cs` 的 `DrawListRow`（`rowHeight = 60f * scale`，`padX = 12f * scale`，`avatarSize = 40f * scale`，全员匹配固定队最左侧有 `3f * scale` 绿条）被好友、群组与会话三个主列表共用；`HiddenChats.cs` 独立绘制且不展示置顶/同步角标。项目遵循 `ba-frontend-style` 规范，界面不使用紫色，语义色仅用于文字、图标与状态角标。

## Goals / Non-Goals

**Goals:**
- 通过独立 `DiscordSyncStore` 与 `IDiscordSyncService` 收口存储、过滤、清洗、合并、限流投递与状态查询，不向既有 `ChatCapture`、`MessageStore` 或 UI 散落 HTTP 与并发状态。
- 严格遵守 Dalamud 框架线程约定：网络 I/O、SQLite 读写、URL 校验与 JSON 序列化均在框架线程外执行，UI 仅读取轻量内存快照。
- 零新增 NuGet 依赖：Markdown 转义、URL 校验、限流桶与脱敏均用纯 C# 实现，便于脱离 Dalamud 客户端在 `tests/` 中做独立回归。
- 提供 `NullDiscordSyncService` 供 Debug Showcase 与测试隔离使用。

**Non-Goals:**
- 不实现 Discord → 游戏内的双向消息回传。
- 不实现历史消息批量回补或磁盘持久化离线补发队列（Outbox）。
- 不实现跨玩家客户端的消息去重（通过弹窗提示建议同群仅一人开启）。
- 不引入 Windows DPAPI 机器绑定加密（与现有 `LlmApiKey` / `DeepLApiKey` 保持跨设备/备份/Wine 可迁移一致）。
- 不改动任何既有 SQLite 数据库（`messages.sqlite3`、`notes.sqlite3`、`friend_profiles.sqlite3`、`group_profiles.sqlite3`、`statics.sqlite3`、`cache.sqlite3`）的 schema。

## Decisions

### 1. 配置开关与独立分库 `discord_sync.sqlite3`
- **决定**：
  - 在 `Integrations/IntegrationConfig.cs` 新增 `public bool EnableDiscordWebhookSync { get; set; }`（默认 `false`），纳入 `IsAtDefaults()` 与 `ResetToDefaults()`，保持 `Configuration.CurrentVersion = 2`。
  - 新增 `Chat/DiscordSyncStore.cs`（继承 `CharacterSqliteStore`，文件名 `discord_sync.sqlite3`，域名称 `discord sync`，`SchemaVersion = 1`），表结构：
    ```sql
    CREATE TABLE IF NOT EXISTS discord_sync_bindings (
        kind INTEGER NOT NULL,
        stable_key TEXT NOT NULL,
        webhook_url TEXT NOT NULL,
        enabled INTEGER NOT NULL DEFAULT 1,
        include_self INTEGER NOT NULL DEFAULT 1,
        include_system INTEGER NOT NULL DEFAULT 0,
        source_prefix TEXT NOT NULL DEFAULT '',
        auto_paused_reason TEXT,
        updated_at INTEGER NOT NULL,
        PRIMARY KEY (kind, stable_key)
    );
    ```
  - 提供 `ReadAllAsync`、`UpsertAsync`、`SetEnabledAsync`、`AutoPauseAsync`、`PauseIfBoundAsync`、`DeleteAsync` 与 `Revision` 计数。
- **理由**：Webhook 绑定包含用户手工配置的凭据与策略，丢失代价高且与可重建缓存不同，按项目持久化约定必须独立建库；支持全部 7 类 `ConversationKey`（含临时会话）统一以 `(kind, stable_key)` 为主键。
- **备选方案**：写入 `cache.sqlite3` 或全局 `Configuration.json`。前者混淆高价值数据与可重建缓存；后者破坏按角色隔离，且换角时容易误串凭据。

### 2. 采集过滤隔离、拒发联动与生命周期钩子
- **决定**：
  - `ChatCapture.Captured` 订阅侧直接忽略 `archive is null` 的事件（该分支仅用于命中正则过滤但仍需供 `ChatSender` 配对回显的本人消息），防止被过滤的本人发言泄漏至 Discord。
  - 在 `ChatCapture` 新增 `public event Action<PlayerSession, ConversationKey, CapturedMessage, string>? Rejected`（或在 `RecordRejection` 内触发），供 `DiscordSyncService` 精准取消仍处于 `500ms` 合并缓冲窗内的对应 `TellOutgoing`。
  - `SocialDirectory.DisbandStaticAsync` 成功后回调/调用 `discordSync.PauseStaticBinding(owner, stableKey)`（持久化 `enabled = 0`，保留原 `webhook_url` 与偏好，不写入 `auto_paused_reason` 异常标记以免误显红橙告警）。
  - `TempSessionCoordinator.DeleteMetadataAsync` 追加 `discordSync.DeleteBindingAsync(id, key)`；`MomoTalkWindow.HiddenChats.cs` 的 `CompletePermanentDeleteChat` 同步触发删除绑定记录。
- **理由**：最小化对既有核心类职责的侵入，同时完整覆盖过滤隔离、拒发取消与全部生命周期边界。

### 3. URL 校验、凭据脱敏与传输安全
- **决定**：
  - 新增纯静态 `DiscordWebhookUrlValidator`：仅接受绝对 URI、非空 Host，且协议为 `https://` 或 `http://`（仅当 `uri.IsLoopback` 为真）；拒绝包含空白/控制字符的 URL；完整保留 `?thread_id=...` 等查询参数；生成规范化分桶键（小写 scheme/host、默认端口折叠、保留路径与 `thread_id` 等关键查询参数），以便绑定到同一频道/子区的多个会话共享同一限流队列。
  - 复用独立 `SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false }` 的 `HttpClient`（不跟随 3xx），设置合理请求超时（如 15s）。
  - 脱敏工具 `RedactWebhookSecret(string? text, string? webhookUrl)`：在折叠单行与截断前，先替换完整 URL、去掉查询参数的 URL 以及 `/webhooks/{id}/{token}` 或路径末尾疑似令牌片段，日志仅输出状态码、分桶摘要与本地错误摘要。
- **理由**：兼顾 Cloudflare Worker 等自定义 HTTPS 反代与本地回环测试，同时与 `AiReplyService.Transport.cs` 的 HTTPS/禁重定向/先脱敏再截断安全标准完全一致。

### 4. 消息格式化、纯 C# Markdown 转义与头像 URL 复用
- **决定**：
  - **Markdown 转义（`DiscordMarkdownEscaper`）**：零三方依赖单遍扫描。先按正则/状态机识别并原样透传 `http(s)://` URL（剥离尾部常见标点不纳入 URL）；非 URL 文本中对 `\`、`*`、`_`、`~`、`` ` ``、`|`、`>`、`[`、`]` 逐字符前置 `\` 转义（保留普通换行 `\n`）。
  - **私有区字符清洗**：复用 `ChatTextExtractor` 提取结果，先将 `\uE040`/`\uE041`（定型文括号）转为 `[`/`]`、`SeIconChar.CrossWorld`（`\uE05D`）转为 `@`，再剥离剩余 `\uE000`–`\uF8FF` 私有区图标。
  - **禁提及**：请求 JSON 固定携带 `"allowed_mentions": { "parse": [] }`。
  - **普通聊天身份覆写**：
    - `username`：跨服成员（`WorldId != 0 && localWorldId != 0 ? WorldId != localWorldId : !string.IsNullOrEmpty(World) && !IgnoreCase(World, localWorld)`）为 `Name @ World`，否则为 `Name`；不使用任何本地备注。若会话设置了非空 `source_prefix` 则拼为 `"{prefix} {name}"`。对 Discord 禁词（`discord`、`clyde`、`everyone`、`here`，不区分大小写）插入零宽空格 `\u200B` 或替换为安全形式，折叠换行并截断至 80 字符（兼容代理对不劈开）。
    - `avatar_url`：扩展 `IAvatarProvider` 新增 `string? TryGetCachedAvatarUrl(PlayerIdentity player, bool triggerWarmup)`。`AvatarCache` 在 `Lookup` 中同步保存 `avatarUrl`；内存未命中时若磁盘元数据存在且含合法 `https://` Lodestone URL 则直接返回（或在异步加载器里同步读取，确保热路径零网络阻塞），同时在 `triggerWarmup == true` 且无在途任务时触发后台异步查询预热，当前这条消息先不带 `avatar_url` 即时发出。
  - **临时团队区域聊天**：`captured.IsAreaChat` 为真时在正文前附加 `[Yell] ` 或 `[Shout] `（按 `ChatType` 传入标记）。
  - **系统消息**：不设置 `username` 与 `avatar_url`（保持 Webhook 默认身份）；正文每行前置 `> ` 并包裹斜体 `*...*`（若含 `Detail` 则另起 `> ` 行附加详情文本，防止内部换行打破引用块）。
  - **超长分段**：按 2000 字符上限优先在 `\n`、其次在空白处切分；切分后仍无断点时按非代理对边界硬切，保证每段 `<= 2000` 字符（注意避免切在转义符 `\` 与被转义字符之间）。
- **理由**：`Discord.Net` 等三方 SDK 底层转义同样是字符扫描，自写零依赖纯 C# 模块避免引入数 MB SDK 及 Dalamud 程序集冲突，且可被单元测试精确覆盖。

### 5. 500ms 滑动合并与有界内存限流投递队列
- **决定**：
  - 定义 `IDiscordSyncService`、`DiscordSyncService` 与 `NullDiscordSyncService`（由 `Plugin` 持有并在 `Update` 中同步当前 `PlayerSession`，在 `DisposeAsync` 中取消并等待队列收尾）。
  - **合并缓冲器**：按 `(ConversationKey, SenderKey)` 维护待发普通消息缓冲（系统消息绕过合并直接入队，与 `MessageStore` 一致）。首条到达启动 `500ms`（复用 `MessageStore.MergeIntervalMs`）滑动定时器，连续同发言者普通消息以 `\n` 追加并重置滑动倒计时，但距首条到达总等待时间达到 `1500ms` 封顶时立即刷出。缓冲内每条 `TellOutgoing` 保留对应 `CapturedMessage` 引用/时间戳/正文键，收到 `ChatCapture.Rejected` 时剔除匹配项（全部剔除则取消该批次）。
  - **按规范化 URL 分桶的串行队列**：每桶使用有界队列（例如上限 `100` 条待发请求，`BoundedChannelFullMode.Wait` 配合 `TryWrite` 失败即丢弃并记录丢弃计数/告警），单工作协程严格串行发送：
    - 读取响应头 `X-RateLimit-Remaining` 与 `X-RateLimit-Reset-After` 动态睡眠避免触发 429。
    - 收到 HTTP `429` 时解析 JSON `retry_after` 或 `Retry-After` 响应头，有限次（最多 3 次）延迟重试。
    - 收到瞬态网络异常或 `5xx` 时按指数退避（如 1s / 2s / 4s，最多 3 次）重试；耗尽后丢弃该条并更新对应绑定运行态为异常（含脱敏摘要）。
    - 收到 HTTP `401` 或 `404` 时立即调用 `DiscordSyncStore.AutoPauseAsync` 将绑定置为 `enabled = 0` 并保存 `auto_paused_reason`，同时清空该绑定在内存中的待发消息并更新运行态告警。
  - **关闭总开关 / 切角 / 卸载**：立即取消当前代际 `CancellationTokenSource`、清空合并缓冲与全部待发队列，确保旧消息绝不跨角色或跨开关状态漏发。
  - **测试发送**：`TestWebhookAsync(rawUrl, messageText, cancellationToken)` 直接校验并向传入 URL 发起单次 POST（同样遵守禁重定向、禁提及、脱敏），返回往返耗时或脱敏错误，不触碰数据库。

### 6. UI 交互与 BA 风格头像左上角角标
- **决定**：
  - **列表头像角标（`ChatVisuals` + `MomoTalkWindow.Lists.cs`）**：
    - 在 `DrawListRow` 绘制完圆形头像后（不改动 `HiddenChats.cs`，符合已隐藏列表不显示角标契约），在头像外侧左上角计算徽章坐标：
      - `avatarPos` 左侧留有 `padX = 12f * scale`（匹配固定队占最左 `3f * scale`），头像半径 `20f * scale`，徽章半径约 `7f * scale`（直径 `14f * scale`），描边切口外环 `1.6f * scale`（颜色与当前行实际底色一致，保证视觉干净切割）。
      - 单独存在时中心位于头像左边缘偏外左上位置（如 `(avatarPos.X + 2f * scale, avatarPos.Y + 4f * scale)`，确保徽章左缘 `>= origin.X + 4f * scale`，完全避开 `3f * scale` 匹配绿条）。
      - 同时存在置顶与同步角标时：**置顶在上**（`avatarPos.Y + 3f * scale`），**同步在下**（紧邻下方 `avatarPos.Y + 18f * scale`，中心间距约 `15f * scale` 留出清晰间隙或轻微切口衔接，互不遮挡）。
    - 视觉配色（严格无紫色）：
      - 置顶徽章：暖黄（`#FFD340`）圆底 + 藏青描边/白或藏青图钉造型（延续 `ChatVisuals.ContextMenuIcons.cs` 的 `DrawPinIcon` 轮廓），与主题置顶底色 `PinnedRowBg` 协调并保留底色。
      - 同步中徽章：BA 青蓝/青绿语义色圆底 + 白色简洁双向/广播链环或播发图标。
      - 异常徽章：告警红橙语义色圆底 + 白色感叹号图标；鼠标悬停该徽章热区时弹出脱敏错误原因 tooltip（注意避免与行点击/行悬停冲突）。
      - 手动暂停（`enabled == false` 且无 `auto_paused_reason`）：列表不绘制同步角标。
    - 同步将 `EnableDiscordWebhookSync`、`DiscordSyncRevision` 与运行态错误版本纳入 `ContactsListCacheKey`、`ChatsListCacheKey` 与 `GroupsListCacheKey`（仅当总开关/状态变化时触发重排，绘制时直接按字典 O(1) 读取状态）。
  - **对话顶栏状态图标（`MomoTalkWindow.Conversation.cs`）**：
    - 扩展 `DrawSubHeader` 在标题右侧（窄屏/隐藏预览恢复按钮左侧）为已绑定且总开关开启的会话渲染紧凑状态图标（同步中 / 手动暂停 / 异常），悬停显示对应状态文案或脱敏错误，左键点击直接打开该会话的 `DiscordSyncModal`。
  - **配置弹窗（`Windows/StaticModalState.cs` + `Windows/MomoTalkWindow.DiscordSync.cs`）**：
    - 新增 `DiscordSyncModal(ConversationDescriptor target, DiscordSyncBinding? existing, bool isReadOnlyEndedTemp)`（继承 `StaticModal`），复用统一 BA 融合弹窗外壳。
    - 弹窗内包含：启用同步开关、密码遮罩式 Webhook URL 输入框 + 显隐切换按钮、「同步本人发言」（默认开）、「包含系统消息」（默认关）、可选「来源前缀」输入框、「测试发送」按钮与结果横幅（耗时/脱敏错误）、隐私与「建议同群仅一人开启」简短提示、底部「解除绑定」（白底警示描边，遵守 BA 禁红底按钮规则）、「取消」与「保存」。
    - 保存时校验 URL（启用或 URL 非空时必校），成功落库后更新缓存并关闭弹窗；若为已结束临时会话则禁用编辑与保存，仅允许查看状态与解除绑定。
  - **右键入口与设置页审计清单（`MomoTalkWindow.Lists.cs`、`Conversation.cs`、`IntegrationSettings.cs`）**：
    - 总开关启用时，好友、群组、会话三主列表与会话顶部标题栏右键菜单均在分隔线分组中加入带前置图标的「Discord 同步...」（`ContextMenuIcon.DiscordSync`）。已结束且无绑定的临时会话不显示入口。
    - `MomoTalkWindow.IntegrationSettings.cs` 在「其他集成」卡片内（Tomestone 下方）新增 `Discord Webhook 同步` 开关；开启时在其下方展开缩进子框列出当前角色已绑定会话概览（会话名、类型标签、状态、一键暂停/恢复、一键解绑，为空时显示空状态提示）。将清单高度精确计入 `MeasureIntegrationSettings`，保障 `340x360` 最小窗口正常滚动到底部「恢复默认」。

## Risks / Trade-offs

- **[多人同时为同一固定队开启同一 Webhook 导致重复发言]** → 纯客户端直推无法跨玩家协调去重；在配置弹窗内以简短提示建议同一固定队/群聊仅由一名成员开启同步。
- **[允许自定义 HTTPS 反代带来的误填风险]** → 仅允许 `https://` 与回环 `http://`，禁用自动重定向与 Cookie，并默认密码遮罩与脱敏日志。
- **[`401`/`404` 自动暂停可能因反代临时故障误触发]** → 仅针对明确的 `401 Unauthorized` 与 `404 Not Found` 触发自动暂停并保留原 URL 与清晰红橙异常角标；`5xx`、`429` 和网络超时只做有限退避重试。
- **[高频频道短时涌入导致内存队列满]** → 有界队列上限防止内存无限增长，溢出时丢弃最新/多余消息并在该绑定运行态记录轻量丢弃提示，避免拖慢游戏或积压过期消息。
- **[头像未命中缓存时首条消息用默认头像]** → 以零延迟发信优先，同步触发后台预热供后续消息自动附带 Lodestone 头像；同时避免对无 `ContentId` 且缺服务器名的无效身份重复查 Lodestone。
- **[`340x360` 窄窗口下设置页绑定清单过长]** → 集成页本身支持内部垂直滚动，清单行采用紧凑单行或双行折行测量，确保每个操作都可触达。
- **[列表头像左上角角标与左侧绿条或高缩放重叠]** → 所有偏移与切口环厚度均按 `scale` 等比计算，并保证角标左边界不侵占 `3f * scale` 匹配绿条；在常规与窄窗下核对单角标/双角标间距。

## Migration Plan

- `Configuration.Integrations.EnableDiscordWebhookSync` 为 `v2` 配置增量字段，缺省反序列化默认为 `false`；回退旧版插件时 Newtonsoft.Json 自动忽略未知字段，零迁移风险。
- `characters/{ContentId:X16}/discord_sync.sqlite3` 为全新独立 v1 数据库，不修改任何现有数据库；旧版插件忽略该文件，升级与回退均不损失既有聊天数据、备注、固定队或缓存状态。
