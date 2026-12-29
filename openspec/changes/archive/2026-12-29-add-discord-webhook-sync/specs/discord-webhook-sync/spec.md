# Spec Delta

## Purpose

提供将 MomoTalk 列表中的实时消息单向同步至指定 Discord Webhook 频道的能力，涵盖角色隔离绑定存储、过滤与方向控制、身份覆写与头像复用、文本安全与限流队列，以及永久失效与会话生命周期联动。

## ADDED Requirements

### Requirement: Discord Webhook 同步总开关与角色隔离绑定库
插件 SHALL 在「设置 → 集成」的「其他集成」分组中提供默认关闭的「Discord Webhook 同步」总开关，并将各会话绑定按登录角色隔离持久化至 `characters/{ContentId:X16}/discord_sync.sqlite3`（独立 `PRAGMA user_version = 1`）。支持好友私聊、部队、普通通讯贝、跨服通讯贝、固定队、临时小队与临时团队全部 7 类会话单独绑定 Webhook URL、启用状态、同步本人发言开关、包含系统消息开关与可选来源前缀。

#### Scenario: 总开关默认关闭且开启前不发送任何请求
- **WHEN** 玩家首次使用或升级至包含该功能的版本且未开启「Discord Webhook 同步」总开关
- **THEN** 所有同步入口与列表角标均隐藏，不向任何 Webhook 发起网络请求

#### Scenario: 关闭总开关保留绑定记录并立即停止投递
- **WHEN** 玩家在已绑定并启用多个会话同步的情况下关闭「Discord Webhook 同步」总开关
- **THEN** 插件立即停止投递并清空内存待发队列，隐藏全部右键入口与状态角标，同时完整保留 `discord_sync.sqlite3` 中的全部绑定配置供重新开启后恢复

#### Scenario: 切换角色时同步绑定严格隔离
- **WHEN** 玩家切换至同一账号下的另一名角色登录
- **THEN** 插件仅加载并应用新角色目录下的 `discord_sync.sqlite3` 绑定，旧角色待发队列被清空且不得将旧角色消息发往新角色或旧角色的 Webhook

#### Scenario: 绑定库版本未知时隔离报错而不阻塞其他数据库
- **WHEN** 某一角色的 `discord_sync.sqlite3` 遇到当前版本无法识别的 `PRAGMA user_version`
- **THEN** 插件明确报告该库错误并保留原文件不被覆盖或清空，停止该库的读写与同步，但聊天记录、备注、固定队、样式与缓存库均继续正常工作

### Requirement: 实时消息过滤、方向控制与系统消息转发
插件 SHALL 仅在总开关与对应会话同步均启用时实时转发新到达的消息（不自动回传历史记录，主窗口隐藏或关闭时后台照常工作）。命中现有 `SenderFilterRegex` 或 `MessageFilterRegex` 的入站与本人出站消息 MUST NOT 外发。每个会话 SHALL 提供独立的「同步本人发言」（默认开启）与「包含系统消息」（默认关闭）开关；临时团队会话中团队成员的 `Yell` 与 `Shout` 消息 SHALL 一并转发并附加 `[Yell]` 或 `[Shout]` 标记。

#### Scenario: 主窗口隐藏或关闭时仍实时转发新消息
- **WHEN** 总开关与某个会话的同步均已启用，且 MomoTalk 主窗口处于隐藏、折叠或关闭状态时收到新聊天消息
- **THEN** 插件在后台异步将该实时新消息转发至对应 Webhook，不自动回补开启前的历史消息

#### Scenario: 命中正则过滤的消息不转发（含本人被过滤回显）
- **WHEN** 某条入站消息或本人出站回显命中高级设置中的人名过滤正则或消息内容过滤正则
- **THEN** 插件跳过该条消息，不向 Discord Webhook 转发

#### Scenario: 关闭同步本人发言后仅转发他人消息
- **WHEN** 某会话将「同步本人发言」关闭
- **THEN** 本人在该会话发出的普通聊天消息不会转发至 Discord，其他成员发出的普通消息仍正常转发

#### Scenario: 包含系统消息单开关统一控制两类系统消息
- **WHEN** 某会话关闭「包含系统消息」（默认）或开启「包含系统消息」
- **THEN** 关闭时所有 `MessageKind.System` 与 `MessageKind.SilentSystem` 消息均不转发；开启后该会话归档的两类系统消息（含好友互动/交易及明细/决斗/好友与室友变动、固定队副本里程碑、部队公告与治理/成员变动、通讯贝变动）均以默认 Webhook 身份和斜体引用格式转发

#### Scenario: 临时团队的区域发言附带来源标记
- **WHEN** 已绑定并启用同步的临时团队会话收到团队成员发出的 `Yell` 或 `Shout` 消息
- **THEN** 转发给 Discord 的正文前自动附加 `[Yell]` 或 `[Shout]` 标记以区分普通 `/a` 团队发言

### Requirement: Discord 消息身份覆写、头像复用与文本清洗
普通聊天转发 SHALL 覆写 Webhook 的 `username` 为对应游戏角色名（跨服附带 `@ World`，绝不使用本地好友备注），有可选「来源前缀」时前置拼接，规避 Discord 禁词并截断至 80 字符；`avatar_url` SHALL 零延迟读取已缓存的公开 Lodestone URL，未命中时先用默认头像发出并后台异步预热。系统消息 SHALL 使用 Webhook 默认身份与 `> *...*` 斜体引用（含详情时换行续引）。

#### Scenario: 身份覆写不包含本地备注并处理禁词与长度限制
- **WHEN** 玩家为某好友设置了本地备注且在对应会话同步普通消息，或发言者名称/来源前缀包含 `discord`、`clyde`、`everyone`、`here` 或总长度超过 80 字符
- **THEN** Discord `username` 绝不包含本地备注内容，禁词被安全处理，总长度不超过 80 字符

#### Scenario: 头像 URL 未命中缓存时不阻塞发送并后台预热
- **WHEN** 某发言者首次在已启用同步的会话发言且本地尚未缓存其 Lodestone `avatar_url`
- **THEN** 插件不等待 Lodestone 查询，立即以 Webhook 默认头像发出该条消息，同时在后台异步触发一次头像缓存预热供后续消息附带 `avatar_url`

#### Scenario: 系统消息以默认身份和斜体引用发送
- **WHEN** 开启「包含系统消息」的会话产生系统消息（含带详情的交易完成记录）
- **THEN** 转发请求不覆写为玩家角色名与头像，正文以 `> *...*` 斜体引用发送，存在详情时以 `> ` 换行续引

### Requirement: 文本安全清洗、连发合并与超长分段
每条转发给 Discord 的请求 MUST 强制携带 `allowed_mentions: { "parse": [] }`，并将 FFXIV 定型文括号（`\uE040`/`\uE041`）转为 `[`/`]`、跨服符号转为 `@`、剥离其余私有区图标字符。正文 SHALL 执行纯本地 Markdown 控制字符转义同时保留 `http(s)://` 链接可点击。同一发言者相邻间隔小于 500 ms 的连续普通消息 SHALL 按 `\n` 合并发送（滑动窗口最长封顶 1500 ms），并在窗内取消已被服务器拒发的 `TellOutgoing`；单条正文超过 2000 字符时 SHALL 自动分段发送。

#### Scenario: 禁用一切 Discord 提及并清洗游戏私有区字符
- **WHEN** 游戏内消息包含 `@everyone`、`@here`、`<@&123>`、定型文括号 `\uE040`/`\uE041` 或跨服图标字符
- **THEN** 请求体携带 `allowed_mentions: { "parse": [] }` 防止触发提醒，定型文括号显示为 `[` 和 `]`，跨服符号显示为 `@`，其他私有区字符被剥离

#### Scenario: 转义 Markdown 语法并保留链接可点击
- **WHEN** 游戏内消息包含 `^_^`、`_(:3」∠)_`、`*动作*` 以及 `https://example.com/a_b`
- **THEN** 普通文本中的 Markdown 控制字符被转义而不产生意外排版，URL 内部字符保持原样且在 Discord 中仍可直接点击

#### Scenario: 500 ms 内连续发言合并并封顶 1500 ms
- **WHEN** 同一发言者以小于 500 ms 间隔连续发送多条普通消息（或持续刷屏超过 1500 ms）
- **THEN** 相邻连发消息按 `\n` 合并为单条 Discord 消息发送；持续连发达到 1500 ms 封顶时立即刷出当前批次而不无限延迟

#### Scenario: 缓冲窗内收到私聊拒发回执时取消转发
- **WHEN** 玩家发出的 `TellOutgoing` 在 500 ms 合并缓冲窗内收到游戏服务器拒发回执
- **THEN** 该条失败私聊从待发缓冲中剔除，不会转发至 Discord

#### Scenario: 超长消息自动分段发送
- **WHEN** 合并或转义后的单条消息正文超过 2000 字符
- **THEN** 插件按顺序将其切分为每段不超过 2000 字符的多条消息依次投递

### Requirement: Webhook 传输安全、连通性测试与有界内存投递队列
Webhook URL 校验 SHALL 允许任意合法 `https://` URL（兼容自定义反代）以及回环 `http://localhost` / `http://127.0.0.1`，MUST 禁止自动跟随重定向，并完整保留 `?thread_id=...` 等查询参数。界面中的 URL 输入框 MUST 默认密码遮罩；日志与错误提示 MUST 先遮盖完整 URL/Token 再截断。插件 SHALL 按规范化后的 Webhook URL 维护纯内存有界串行队列，遵守 `X-RateLimit-*` 与 `429 retry_after`，对短暂网络抖动与 5xx 有限退避重试，队列溢出或卸载时丢弃积压不做离线补发。

#### Scenario: 保留子区查询参数并拒绝非回环 HTTP 与重定向
- **WHEN** 用户配置带 `?thread_id=123456` 的 `https://` Webhook URL、配置非回环 `http://` URL，或服务端返回 HTTP 重定向
- **THEN** 带 `thread_id` 的 HTTPS URL 正常投递至对应子区；非回环 HTTP URL 被校验拒绝且不发起请求；HTTP 重定向按失败处理且不向跳转地址发请求

#### Scenario: 日志与错误预览不泄露完整 Webhook URL 或 Token
- **WHEN** 投递或连通性测试失败且错误消息中包含 Webhook URL 或 Token
- **THEN** 界面错误提示与本地日志均先遮盖凭据再截断，绝不输出完整 Webhook URL 或 Token

#### Scenario: 遵守 429 限流并丢弃溢出积压
- **WHEN** Webhook 返回 HTTP `429`（含 `retry_after`），或短时间消息涌入超出单队列内存上限
- **THEN** 投递器按 `retry_after` 延迟后重试而不丢弃当前可重试消息；队列满时丢弃溢出的消息并在运行态记录丢弃告警，不做磁盘离线队列补发

#### Scenario: 测试发送直接验证当前输入框中的 URL
- **WHEN** 用户在配置弹窗中输入或修改 Webhook URL（尚未点击保存）并点击「测试发送」
- **THEN** 插件直接向当前输入框中的 URL 发送一条轻量测试消息并在弹窗内展示成功耗时或脱敏失败原因，不影响已保存的绑定记录

### Requirement: 永久失效自动暂停与会话生命周期联动
当 Webhook 返回 HTTP `401` 或 `404` 时，插件 SHALL 自动暂停对应会话同步并记录异常状态，停止继续投递直至用户修改 URL 或手动重新开启。解散固定队时 SHALL 保留其绑定记录但自动置为暂停。已结束的临时小队/团队 MUST 禁止新建绑定（曾绑定仅允许查看与解绑），在零消息清除或到期自动清理时 SHALL 同步删除对应绑定记录。

#### Scenario: Webhook 返回 401 或 404 时自动暂停并标记异常
- **WHEN** 某会话绑定的 Webhook 在 Discord 端被删除或凭据失效，投递返回 HTTP `401` 或 `404`
- **THEN** 插件将该会话的 `enabled` 置为暂停并写入异常状态标记，停止向该地址继续发请求，列表中显示告警角标且悬停可见脱敏错误原因

#### Scenario: 解散固定队保留绑定但自动暂停
- **WHEN** 玩家解散一个已绑定且正在同步的固定队，随后以相同成员集合重新创建该固定队
- **THEN** 解散时 `discord_sync.sqlite3` 中的绑定配置得以保留但自动置为暂停；重建固定队后不会未经确认静默恢复外发，须由玩家手动重新开启

#### Scenario: 已结束临时会话禁止新建绑定并在清理时一并移除
- **WHEN** 临时小队或临时团队已结束，玩家尝试新建同步绑定，或该临时会话因零消息/到期保留天数被彻底删除
- **THEN** 未绑定的已结束临时会话禁止新建绑定（已绑定者仅可查看与解绑）；彻底删除临时会话或永久删除已隐藏会话时，其 `discord_sync.sqlite3` 中的绑定记录同步删除
