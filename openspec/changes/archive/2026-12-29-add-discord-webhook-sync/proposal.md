# Proposal

## Why

玩家希望将游戏内固定队、部队、通讯贝以及好友私聊等实时消息单向同步到指定 Discord 频道（如固定队战报频道、部队桥接或挂机提醒），无需切出游戏即可跟进对话；同时，随着列表条目增多，置顶状态与同步状态需要更直观的视觉标识（参考《蔚蓝档案》MomoTalk 列表头像外侧角标），并保持严格的安全、限流与隐私边界。

## What Changes

- **「设置 → 集成」新增总开关与集中审计清单**：在 `IntegrationConfig`（「其他集成」分组）新增默认关闭的「Discord Webhook 同步」总开关，纳入一键「恢复默认」。关闭总开关时保留各角色独立绑定记录，但立即停止投递、清空内存待发队列并隐藏所有右键入口与状态角标；开启时在设置页下方展示当前角色全部已绑定会话概览清单，支持一键暂停/恢复或解绑。
- **角色隔离的独立绑定数据库**：新增 `characters/{ContentId:X16}/discord_sync.sqlite3`（独立 `PRAGMA user_version = 1` 与隔离报错），支持列表中出现的全部 7 类会话（好友私聊 `Tell`、部队 `FC`、普通通讯贝 `LS`、跨服通讯贝 `CWLS`、固定队 `Static`、临时小队 `TempParty`、临时团队 `TempAlliance`）按会话单独绑定 Webhook URL、启用状态、本人发言开关、系统消息开关与可选来源前缀。
- **实时单向同步与过滤控制**：仅同步启用后的实时新消息，不自动回补历史；主窗口隐藏或关闭时只要游戏内插件运行且总开关与会话同步均开启，后台仍正常投递。自动遵循现有 `SenderFilterRegex` / `MessageFilterRegex` 正则过滤（命中过滤的入站与本人出站回显均不同步）。每个会话独立支持「同步本人发言」（默认开启）与「包含系统消息」（默认关闭，单开关统一覆盖 `MessageKind.System` 与 `MessageKind.SilentSystem`）。临时团队（`TempAlliance`）内团队成员的 `Yell` / `Shout` 一并同步并附带 `[Yell]` / `[Shout]` 前缀。
- **Discord 身份覆写、头像复用与文本安全**：
  - 普通聊天使用 Webhook 身份覆写：`username` 默认为游戏角色名（跨服显示 `Name @ World`，本服/无服务器显示 `Name`，绝不使用本地好友备注），支持可选的每会话「来源前缀」，自动规避 Discord 禁词并截断至 80 字符；`avatar_url` 零延迟优先复用 `AvatarCache` 内存/磁盘已缓存的公开 Lodestone URL，未命中时先用默认头像即时发出并异步预热缓存供后续消息使用。
  - 系统消息使用 Webhook 默认身份与斜体引用 `> *...*`（含可选详情如交易明细时换行续引）。
  - 强制携带 `allowed_mentions: { "parse": [] }` 防止 `@everyone` / `@here` / 身份组误炸；清洗 FFXIV 私有区字符（定型文括号 `\uE040`/`\uE041` 转 `[`/`]`、跨服图标转 `@`、剥离其余私有区图标）；使用零三方依赖的纯 C# Markdown 转义并保留 `http(s)://` 链接可点击。
  - 统一复用 `MessageStore.MergeIntervalMs`（`500ms` 滑动合并窗口，最长封顶 `1500ms`）按 `\n` 合并同一发言者连续普通消息，并在缓冲窗内取消被服务器拒发的 `TellOutgoing`；单条正文超过 2000 字符时自动分段。
- **Webhook 传输安全与有界内存投递队列**：允许任意合法 `https://` URL（兼容 Cloudflare Worker 等自定义反代）及回环 `http://localhost` / `http://127.0.0.1`，强制禁止自动重定向，完整保留 `?thread_id=...` 等查询参数。按规范化后的 Webhook URL 维护纯内存有界串行队列，遵守 `X-RateLimit-*` 与 `429 retry_after`，对短暂网络抖动与 5xx 做有限退避重试；队列溢出、持续失败、切换角色或卸载插件时丢弃积压，不做磁盘离线补发。
- **永久失效与会话生命周期联动**：遇到 HTTP `401` / `404` 自动暂停该会话同步并标记异常态，停止继续请求直至用户修正 URL 或手动重开。解散固定队时保留 `discord_sync.sqlite3` 绑定记录但自动置为暂停，重建同成员固定队时不会静默恢复外发。已结束临时会话禁止新建绑定（若曾绑定仅允许查看/解绑）；零消息清除或到期自动清理临时会话时同步删除其绑定记录；永久删除已隐藏会话时同步删除其绑定记录。
- **配置弹窗、对话顶栏状态入口与 BA 风格列表角标**：
  - 总开关开启后，好友、群组、会话三主列表与对话顶栏右键菜单提供带图标的「Discord 同步...」入口，打开显式「保存/取消」配置弹窗（含启用开关、密码遮罩式 Webhook URL 及显隐切换、同步本人发言、包含系统消息、可选来源前缀、直测当前输入值的「测试发送」按钮、解绑按钮，以及隐私与「建议同群仅一人开启」提示）。
  - 对话顶栏为已绑定会话展示同步状态图标（同步中 / 手动暂停 / 异常），悬停显示状态或脱敏错误摘要，左键点击直接打开该会话配置弹窗。
  - 在好友、群组、会话三主列表（已隐藏会话不展示）的圆形头像外侧左上角新增 BA 风格小圆角标（带当前行底色描边切口环，避开全员匹配固定队左侧 3px 绿条，严格不使用紫色）：保留置顶行既有 `PinnedRowBg` 底纹并新增置顶图钉圆徽章；启用同步且处于同步中时显示青蓝/青绿徽章，投递异常（含 `401`/`404` 自动暂停）时显示红橙告警徽章并支持悬停查看脱敏错误，手动暂停时不显示列表角标；置顶与同步同时存在时**置顶在上、同步在下**。

## Capabilities

### New Capabilities
- `discord-webhook-sync`: 管理 Discord Webhook 同步总开关与角色隔离绑定库、实时消息过滤与方向/系统消息控制、身份覆写与 Lodestone 头像复用、文本清洗与纯 C# Markdown 转义、500ms 滑动合并与拒发取消、传输安全与有界内存限流队列，以及 `401`/`404` 自动暂停与会话生命周期联动。

### Modified Capabilities
- `plugin-integrations`: 在「集成」配置模型与「恢复默认」契约中纳入「其他集成」下的「Discord Webhook 同步」总开关（默认关闭，关闭时保留绑定数据）。
- `group-chat`: 在固定队解散与临时会话清理契约中补充 `discord_sync.sqlite3` 同步绑定记录的暂停与清理规则。
- `momotalk-ui`: 新增列表头像外侧左上角 BA 风格置顶与同步状态角标、Discord 同步配置弹窗与对话顶栏快捷状态入口；扩展统一右键菜单与「集成」设置页集中审计清单。

## Impact

- **配置与集成**：`src/FFXIVMomoTalk/Integrations/IntegrationConfig.cs`、`src/FFXIVMomoTalk/Plugin.cs`（接线与生命周期）。
- **同步核心与存储**：新增 `src/FFXIVMomoTalk/Chat/DiscordSyncStore.cs`、`src/FFXIVMomoTalk/Chat/DiscordSyncService.cs`（及接口/空实现、`DiscordWebhookUrlValidator`、`DiscordMarkdownEscaper`、`DiscordMessageFormatter`）。
- **既有采集、头像与生命周期**：`src/FFXIVMomoTalk/Chat/ChatCapture.cs`（暴露 `Rejected` 事件并标识/隔离被过滤的本人回显）、`src/FFXIVMomoTalk/Chat/ServiceContracts.cs` 与 `src/FFXIVMomoTalk/Chat/AvatarCache.cs`（暴露 `AvatarUrl` 缓存读取与异步预热）、`src/FFXIVMomoTalk/Chat/SocialDirectory.Statics.cs`（解散固定队暂停绑定）、`src/FFXIVMomoTalk/Chat/TempSessionCoordinator.cs`（临时会话清理时删绑定）。
- **界面与 Debug**：`src/FFXIVMomoTalk/Windows/ChatVisuals*.cs`、`MomoTalkWindow.Lists.cs`、`MomoTalkWindow.Conversation.cs`、`MomoTalkWindow.IntegrationSettings.cs`、`MomoTalkWindow.Statics.cs`、`MomoTalkWindow.HiddenChats.cs`、`StaticModalState.cs`、`WindowSessionState.cs`、新增 `MomoTalkWindow.DiscordSync.cs`、`src/FFXIVMomoTalk/Debug/ShowcaseHost.cs`。
- **本地化与测试**：`src/FFXIVMomoTalk/Localization/Strings*.resx`（全部 6 种语言）、新增与更新 `tests/` 下相关独立验证脚本。不新增任何 NuGet 依赖，不改动既有 SQLite 库的 schema。
