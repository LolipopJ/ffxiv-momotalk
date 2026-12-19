# Tasks

## 1. 数据模型、配置与数据库迁移

- [x] 1.1 在 `Chat/ChatModels.cs` 中为 `ConversationKind` 新增 `TempParty = 5` 与 `TempAlliance = 6`，补充 `ConversationKey` 工厂方法、会话起止时间与 `IsCustomNamed` 元数据字段，并在 `Configuration.cs` 新增 `TempConversationRetentionDays`（默认 `30`，最小 `0`）；验证 Debug 编译通过。
- [x] 1.2 实现 `Migrations/Messages/V3ToV4.cs`（升级前创建不覆盖的一致性快照 `messages.sqlite3.v3.bak`，事务内为 `conversations` 新增 `is_custom_named`、`started_at`、`ended_at`）与 `Migrations/Cache/V3ToV4.cs`（事务内为 `hidden_conversations` 新增 `hidden_at`），并同步更新 `MessageStore` 与 `CacheStore` 的读写接口；新增迁移回归测试脚本覆盖全新初始化、v3 升级数据保留、失败回滚重试并验证通过。

## 2. 团队成员快照与临时会话生命周期

- [x] 2.1 在 `Chat/SocialDirectory.Party.cs` 扩展读取团队全员快照 `ActiveAlliance`（融合 `GroupManager.Group` 的 `PartyMembers` + `AllianceMembers` 与 `InfoProxyCrossRealm.CrossRealmGroups`，兼容 `ContentId == 0` 的异队成员按角色名与服务器兜底匹配）；编写单元测试覆盖常规团队、跨服团队与异队成员匹配并验证通过。
- [x] 2.2 新增 `Chat/TempSessionCoordinator.cs` 管理 `TempParty` 与 `TempAlliance` 活跃状态、延迟建库、与固定队全员匹配/缺员的切换、结束自动更新 `ended_at` 与起止时间名称、零消息归档即时清除、未命名会话归档写入 `hidden_at` 或 `0` 天立删、恢复停计时与到期扫描批量清理；新增状态机与清理逻辑回归测试脚本并验证通过。

## 3. 消息采集、频道发送与 AI 上下文适配

- [x] 3.1 更新 `Chat/ChatCapture.cs`：非固定队小队消息路由至当前 `TempParty`；接入 `XivChatType.Alliance`、`XivChatType.Yell` 与 `XivChatType.Shout`，其中 `Yell`/`Shout` 仅放行当前 `ActiveAlliance` 成员消息写入 `TempAlliance`；复用既有极速连续消息合并与正则过滤规则，并验证采集回归测试通过。
- [x] 3.2 更新 `Chat/ChatSender.cs` 与 `SocialSnapshot.FindSendTarget`：活跃 `TempParty` 使用 `/p` 发送、活跃 `TempAlliance` 使用 `/a` 发送，已结束临时会话阻止发送并给出常驻不可发送状态提示；更新 `AiReplyService` 支持临时小队与临时团队的频道标签，并验证发送命令构造与状态判定测试通过。

## 4. 界面交互、到期提示与六语本地化

- [x] 4.1 更新 `Windows/MomoTalkWindow*.cs`：支持在「会话」与「已隐藏会话」列表右键重命名临时会话（非空升级为命名会话，留空重置回对应自动名称并恢复清理规则）；在设置页新增临时会话自动清除天数配置项（默认 30，最小 0 并说明归档立删）；在「已隐藏会话」列表中为待自动清除的未命名临时会话渲染显眼的到期删除时间提示（命名会话与其他非临时隐藏会话不显示），并同步清理 `MomoTalkWindow.Session.cs` 隐藏/恢复状态联动。
- [x] 4.2 在 `Localization/Strings*.resx` 全部 6 种语言目录同步新增临时小队/团队默认命名、起止区间格式、重命名清空提示、设置项标签与说明、不可发送提示及已隐藏会话到期删除提示键；运行 `dotnet build .\FFXIVMomoTalk.slnx --no-restore -c Debug -warnaserror` 验证资源键与编译无警告。

## 5. 集成验证与收尾

- [x] 5.1 运行 `dotnet csharpier check .`、`dotnet build .\FFXIVMomoTalk.slnx --no-restore -c Debug -warnaserror` 以及本次新增与相关回归测试脚本，确认全部通过。
- [x] 5.2 按 Keep a Changelog 同步更新 `CHANGELOG.md` 与 `CHANGELOG.zh.md` 的 `## [Unreleased]`，并在国际服 Dalamud 实机验收（非固定队小队、固定队凑齐/缺员切换、24 人团队 `Alliance`/`Yell`/`Shout` 采集与 `/p` `/a` 发送、到期提示与重命名重置；未实测项标为待验证）。

国际服 Dalamud 实机验收待验证。需在游戏内检查非固定队与固定队切换、24 人团队成员和非成员的频道消息过滤、/p 与 /a 发送及回显、归档到期提示和重命名重置。中英文变更日志已更新。
