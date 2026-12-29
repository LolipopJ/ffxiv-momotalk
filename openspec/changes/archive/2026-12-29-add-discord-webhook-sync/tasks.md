# Tasks

## 1. 配置模型、独立 SQLite 存储与生命周期钩子

- [x] 1.1 在 `src/FFXIVMomoTalk/Integrations/IntegrationConfig.cs` 新增默认值为 `false` 的 `EnableDiscordWebhookSync` 属性并纳入 `IsAtDefaults()` 与 `ResetToDefaults()`（保持 `Configuration.CurrentVersion = 2`）；同步更新 `tests/PluginIntegrations.cs` 覆盖缺省反序列化、启用/关闭与恢复默认断言并运行通过。
- [x] 1.2 新增 `src/FFXIVMomoTalk/Chat/DiscordSyncStore.cs`（继承 `CharacterSqliteStore`，管理 `characters/{ContentId:X16}/discord_sync.sqlite3` v1、`discord_sync_bindings` 表、WAL 模式与单库隔离错误），实现 `ReadAllAsync`、`UpsertAsync`、`SetEnabledAsync`、`AutoPauseAsync`、`PauseIfBoundAsync`、`DeleteAsync` 及 `Revision`；编写存储测试验证全新初始化、7 类会话键读写、换角隔离、未知版本保留原文件并隔离报错。
- [x] 1.3 接线生命周期清理与暂停钩子：在 `src/FFXIVMomoTalk/Chat/SocialDirectory.Statics.cs` 的 `DisbandStaticAsync` 成功后调用 `PauseIfBoundAsync`（保留原绑定并自动置为暂停，不写异常标记）；在 `src/FFXIVMomoTalk/Chat/TempSessionCoordinator.cs` 的 `DeleteMetadataAsync` 及 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.HiddenChats.cs` 的 `CompletePermanentDeleteChat` 中同步调用 `DeleteAsync` 删除绑定；运行对应测试（含 `tests/TempSessions.cs` 与新增生命周期断言）确认行为正确。

## 2. URL 校验、文本清洗、纯 C# Markdown 转义与头像 URL 复用

- [x] 2.1 新增纯静态 `DiscordWebhookUrlValidator` 与凭据脱敏工具（支持任意合法 `https://` 与回环 `http://localhost` / `http://127.0.0.1`、保留 `?thread_id=...` 查询参数、拒绝空白/控制字符与非回环 HTTP、生成分桶规范化键、先遮盖完整 URL/Token 再折叠截断）；编写单元测试覆盖合法/非法 URL、子区参数保留、规范化分桶与脱敏截断边界。
- [x] 2.2 新增零三方依赖的纯 C# `DiscordMarkdownEscaper` 与 `DiscordMessageFormatter`：清洗 FFXIV 定型文括号（`\uE040`/`\uE041` → `[`/`]`）、跨服符号（→ `@`）并剥离其余私有区图标；转义 Markdown 控制字符同时保留 `http(s)://` 链接可点击；构建 `username`（跨服带 `@ World`、禁用本地备注、可选来源前缀、禁词处理、80 字符代理对安全截断）、系统消息 `> *...*`（含详情续引）、临时团队 `[Yell]`/`[Shout]` 标记、`allowed_mentions: { "parse": [] }` 以及 2000 字符安全分段；编写单元测试覆盖上述全部边界并运行通过。
- [x] 2.3 扩展 `src/FFXIVMomoTalk/Chat/ServiceContracts.cs` 的 `IAvatarProvider` 与 `src/FFXIVMomoTalk/Chat/AvatarCache.cs`（含内存 `Lookup` 与必要的测试/Showcase 替身），提供 `TryGetCachedAvatarUrl(PlayerIdentity player, bool triggerWarmup)`：零延迟读取已缓存公开 Lodestone URL（内存或磁盘元数据），未命中时返回 `null` 并按需后台异步触发预热；验证 Debug 构建零警告通过。

## 3. 后台同步引擎与有界限流队列

- [x] 3.1 更新 `src/FFXIVMomoTalk/Chat/ChatCapture.cs`，暴露 `Rejected` 事件（在 `RecordRejection` 记录拒发时触发）供同步服务在 500 ms 缓冲窗内取消被服务器拒发的 `TellOutgoing`，并在事件消费规范中明确忽略 `archive is null` 的被正则过滤本人回显；运行 `tests/TellReconciliation.cs` 验证既有回显与拒发行为不回退。
- [x] 3.2 新增 `IDiscordSyncService`、`DiscordSyncService` 与 `NullDiscordSyncService`（位于 `src/FFXIVMomoTalk/Chat/`）：按 `ConversationKey` + 发言者实现 500 ms 滑动合并窗（复用 `MessageStore.MergeIntervalMs`，最长封顶 1500 ms）与窗内拒发剔除；按规范化 URL 分桶维护纯内存有界串行 `Channel` 队列；使用禁用自动重定向与 Cookie 的独立 `HttpClient`；遵守 `X-RateLimit-*` 与 `429 retry_after`，对瞬态网络/5xx 有限指数退避，对 `401`/`404` 自动调用 `AutoPauseAsync` 并更新运行态异常摘要；队列溢出、关闭总开关、切角或卸载时丢弃积压不做离线补发；提供直测当前输入 URL 的 `TestWebhookAsync`。
- [x] 3.3 在 `src/FFXIVMomoTalk/Plugin.cs`、`src/FFXIVMomoTalk/Windows/MomoTalkWindow.cs` 与 `src/FFXIVMomoTalk/Debug/ShowcaseHost.cs` 接线 `IDiscordSyncService` 生命周期（随 `Update` 同步会话、关闭总开关立即停发清队、`DisposeAsync` 优雅收尾）；新增本地回环 HTTP 模拟测试脚本验证实时转发（含本人/系统/过滤隔离）、500 ms 合并与 1500 ms 封顶、窗内拒发取消、429 重试、401/404 自动暂停、重定向拒绝、队列溢出丢弃、`?thread_id=` 保留与测试发送耗时/脱敏错误并运行通过。

## 4. 列表头像左上角 BA 风格置顶/同步角标与对话顶栏状态图标

- [x] 4.1 在 `src/FFXIVMomoTalk/Windows/ChatVisuals*.cs` 新增 BA 风格列表头像外侧角标绘制工具（遵循无紫色原则，带与当前行底色一致的切口外环，置顶为暖黄/主题主色图钉徽章，同步中为青蓝/青绿徽章，异常为红橙告警徽章，手动暂停不绘制，单独时居左上角、并存时置顶在上同步在下，避开匹配固定队左侧 3px 绿条）以及 `ContextMenuIcon.DiscordSync` 菜单图标；验证 Debug 构建零警告通过。
- [x] 4.2 更新 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.Lists.cs` 的 `DrawListRow`（仅影响好友、群组、会话三主列表，不改动 `HiddenChats.cs`）与 `WindowSessionState.cs` 的列表缓存键，接入置顶角标与 Discord 同步状态角标（保留既有 `PinnedRowBg` 底纹，异常徽章支持悬停查看脱敏错误摘要）；验证 Debug 构建零警告通过。
- [x] 4.3 更新 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.Conversation.cs` 的 `DrawSubHeader`，在已绑定且总开关启用时于对话顶栏右侧渲染紧凑同步状态图标（同步中 / 手动暂停 / 异常），支持悬停查看状态或脱敏错误摘要以及左键点击直接打开该会话配置弹窗；验证 Debug 构建零警告通过。

## 5. 右键入口、配置弹窗与「设置 → 集成」集中审计清单

- [x] 5.1 在 `src/FFXIVMomoTalk/Windows/StaticModalState.cs` 新增 `DiscordSyncModal`（继承 `StaticModal`），并新增 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.DiscordSync.cs` 实现统一 BA 融合弹窗外壳配置界面（显式保存/取消、启用开关、密码遮罩式 Webhook URL 及显隐切换、同步本人发言默认开、包含系统消息默认关、可选来源前缀、直测当前输入值的「测试发送」按钮与结果横幅、白底警示描边「解除绑定」按钮、隐私与「建议同群仅一人开启」提示、已结束临时会话只读/解绑态），并在 `MomoTalkWindow.Statics.cs` 挂接弹窗更新与绘制。
- [x] 5.2 在 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.Lists.cs`（好友行、群组行、会话行）与 `MomoTalkWindow.Conversation.cs`（会话顶部标题栏）右键菜单中接入带图标的「Discord 同步...」入口（受总开关门控，跳过已结束且未绑定的临时会话）；验证 Debug 构建零警告通过。
- [x] 5.3 更新 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.IntegrationSettings.cs`，在「其他集成」卡片新增「Discord Webhook 同步」开关（同步更新动画数组与 `MeasureIntegrationSettings` 高度计算），并在开启时于开关下方展示当前角色已绑定会话概览清单（会话名、类型标签、状态、一键暂停/恢复、一键解绑，空列表显示提示），确保 `340x360` 最小窗口完整可滚动至底部「恢复默认」按钮。

## 6. 六语本地化资源同步

- [x] 6.1 同步更新 `src/FFXIVMomoTalk/Localization/Strings.resx` 及 `de`、`fr`、`ja`、`zh-Hans`、`zh-Hant` 全部 6 种语言资源文件，补齐 Discord 同步总开关、右键入口、配置弹窗字段/按钮/提示/校验与脱敏错误、顶栏与角标状态悬停文案、设置页审计清单文案；运行 `dotnet run --file tests/Localization.cs` 确认全部键名与格式占位符一致。

## 7. 综合验证、变更日志与实机验收

- [x] 7.1 运行 `dotnet restore .\FFXIVMomoTalk.slnx --locked-mode`、`dotnet csharpier check .`、`dotnet build .\FFXIVMomoTalk.slnx --no-restore -c Debug -warnaserror`、全部相关测试脚本（`tests/PluginIntegrations.cs`、`tests/TellReconciliation.cs`、`tests/TempSessions.cs`、`tests/Localization.cs` 及新增 Discord 同步测试脚本）、`openspec validate --all --strict` 与 `git diff --check`，确认全部通过。
- [x] 7.2 按 Keep a Changelog 1.1.0 同步更新 `CHANGELOG.md` 与 `CHANGELOG.zh.md` 的 `## [Unreleased]`（简述 Discord Webhook 单向同步与列表头像置顶/同步角标变化），确认中英文一致且文末对比链接有效。
- [x] 7.3 在国际服 Dalamud 实机验收：7 类会话绑定与后台转发（含窗口关闭时转发）、个人/跨服身份覆写与 Lodestone 头像预热、临时团队 `Yell`/`Shout` 标记、子区 `?thread_id=` 投递、`401`/`404` 自动暂停与告警角标悬停、固定队解散暂停与重建不自启、临时会话清理联动、列表头像左上角单/双角标对齐（含匹配固定队左侧 3px 绿条与分数缩放）、对话顶栏图标直达弹窗及 `340x360` 设置页清单滚动；记录实测结果与未验证项。

## Workflow follow-up

- 实现阶段所有任务完成后，对比代码改动与本变更提案中的 `specs/`，确认无偏差后运行 `/opsx:verify` 验收，并在验收通过后执行 `/opsx:archive` 完成归档与主规格同步。
