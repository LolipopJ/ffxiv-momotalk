# Design

## Context

参见 `proposal.md` 的背景说明。当前实现中：
- `SocialDirectory.Party.cs` 仅读取当前小队（`GroupManager.GetGroup()->PartyMembers` 与 `InfoProxyCrossRealm.CrossRealmGroups[LocalPlayerGroupIndex]`），尚未读取团队全员。
- `ChatCapture.cs` 仅将 `Party`/`CrossParty` 映射为 `ConversationKind.Static`，未精确匹配固定队时直接丢弃，且未接入 `Alliance`、`Yell`、`Shout`。
- `MessageStore`（`messages.sqlite3` v3）按 `(kind, stable_key)` 索引会话；`CacheStore`（`cache.sqlite3` v3）的 `hidden_conversations` 表仅存 `(kind, stable_key)`，不含隐藏时间戳。
- `MomoTalkWindow.HiddenChats.cs` 已提供「已隐藏会话」标签页、预览、恢复与彻底删除能力。

## Goals / Non-Goals

**Goals:**
- 原生扩展 `ConversationKind`、消息库与缓存库，低耦合支持临时小队（`TempParty`）与临时团队（`TempAlliance`）完整生命周期。
- 确保高价值的用户意图（重命名为「命名会话」）与消息同库持久化，不因缓存重建而导致误删。
- 在 Dalamud 框架线程读取原生团队/小队快照，SQLite 读写与定时清理全部在后台串行队列执行。

**Non-Goals:**
- 不将临时小队聊天记录合并进固定队会话。
- 不在「群组」标签页常驻列出已结束的临时会话（临时会话仅出现在「会话」或「已隐藏会话」列表中）。
- 不对任何非临时会话（私聊、部队、通讯贝、跨服通讯贝、固定队）引入自动清除机制。

## Decisions

### 1. 数据模型与分库归属（方案 1）
- **决定**：
  - `ConversationKind` 新增 `TempParty = 5`、`TempAlliance = 6`，`stable_key` 使用唯一会话标识（如 `{startedAtUnixMs:D13}-{GuidN8}`）。
  - `messages.sqlite3` 升 `v4`（`Migrations/Messages/V3ToV4.cs`，迁移前创建一致性备份 `messages.sqlite3.v3.bak`）：`conversations` 表新增 `is_custom_named INTEGER NOT NULL DEFAULT 0`、`started_at INTEGER NOT NULL DEFAULT 0`、`ended_at INTEGER NOT NULL DEFAULT 0`。
  - `cache.sqlite3` 升 `v4`（`Migrations/Cache/V3ToV4.cs`）：`hidden_conversations` 表新增 `hidden_at INTEGER NOT NULL DEFAULT 0`。
  - `Configuration` 新增 `TempConversationRetentionDays`（默认 `30`，最小 `0`，允许合理上限如 `3650`；JSON 缺省反序列化自动回落默认 `30`，无需破坏既有配置结构或可按约定校验夹紧）。
- **理由**：符合 `AGENTS.md` 分库职责——用户重命名保护属于高价值状态，放 `messages.sqlite3` 可防止清缓存时误删；`hidden_at` 属于 UI 归档时间状态，放 `cache.sqlite3` 自然复用现有 `hidden_conversations`。
- **备选方案**：
  - 新增独立 `temp_sessions.sqlite3`：会造成三库同步复杂化与列表拼装开销。
  - 全放 `cache.sqlite3`：缓存损坏/重建会丢失“命名会话”保护标记，存在误删风险。

### 2. 团队全员读取与呼喊/喊话过滤
- **决定**：在 `SocialDirectory.Party.cs` 新增 `ActiveAlliance` 快照模型（挂载于 `SocialSnapshot`），综合读取：
  - 副本/野外团队：`GroupManager.GetGroup()` 当 `IsAlliance || IsSmallGroupAlliance` 时读取 `PartyMembers` + `AllianceMembers`。
  - 跨服团队：`InfoProxyCrossRealm.Instance()` 当 `IsInAllianceRaid` 或 `GroupCount > 1` 时遍历 `0..GroupCount-1` 的 `CrossRealmGroups`。
  - 对 `AllianceMembers` 中可能出现 `ContentId == 0` 的异队成员，不视为解析失败，而是记录 `(ContentId = 0, Name, WorldId, World)` 供名称+服务器兜底匹配。
- **过滤规则**：
  - `XivChatType.Alliance`：当前存在 `ActiveAlliance` 时直接归入当前 `TempAlliance`。
  - `XivChatType.Yell` / `XivChatType.Shout`：仅当存在 `ActiveAlliance` 且发言者（本人或通过 `PlayerPayload`/缩略名解析匹配到 `ActiveAlliance.Members`）属于当前团队成员时，归入当前 `TempAlliance`。

### 3. 临时会话状态机与延迟落盘
- **决定**：提取独立类型 `TempSessionCoordinator`（位于 `Chat/`）管理当前角色的活跃 `TempParty` 与 `TempAlliance` 实例：
  - **延迟建库**：状态机在内存中分配 `ConversationKey` 与 `startedAt`，但不立即写库；仅当首条消息落库或用户发送/重命名时才实际写入 `messages.sqlite3`，天然避免产生空会话壳。
  - **小队状态转换**：
    - 处于非固定队（`Party != null && MatchedStatic == null`）：无活跃 `TempParty` 时新建。
    - 凑齐固定队（`MatchedStatic != null`）：若存在活跃 `TempParty`，触发结束与归档（不合并消息）。
    - 固定队缺员（`Party != null && MatchedStatic == null`）：因凑齐时旧 `TempParty` 已结束，此时自然新建一个新的 `TempParty`。
    - 退队（`Party == null`）：结束并归档活跃 `TempParty`。
  - **团队状态转换**：进入团队（`Alliance != null`）新建活跃 `TempAlliance`，退出团队（`Alliance == null`）结束并归档。
  - **归档执行**：
    1. 记录 `endedAt`；若未落盘或消息数为 0，直接丢弃/删除（零消息即删）。
    2. 若已落盘且有消息：
       - 若未自定义命名，更新 `ended_at` 与默认展示名 `小队/团队 (MM-dd HH:mm — MM-dd HH:mm)`。
       - 若未自定义命名且 `TempConversationRetentionDays == 0`，立即执行彻底删除（含 `messages`、`notes`、`group_profiles`、`hidden_conversations`、`pinned_items`）。
       - 否则写入 `hidden_conversations(hidden_at = now)`（并从主列表折叠隐藏）。
  - **切换角色或插件卸载**：结束当前内存态活跃会话并按同规则归档，确保下次登录不悬挂过期活跃会话。

### 4. 自动命名、本地化与清空重置
- **决定**：
  - `conversations` 存储 `started_at`、`ended_at`（0 表示仍活跃）和 `is_custom_named`。
  - 界面展示时，若 `is_custom_named == 0`，由 `Loc.Format` 按当前界面语言与本地时区动态格式化 `started_at`（及 `ended_at > 0` 时的起止区间），同时在数据库 `display_name` 保持同步副本用于搜索与持久化。
  - 重命名弹窗对临时会话允许提交空字符串：非空则置 `is_custom_named = 1` 并写入自定义名；留空则置 `is_custom_named = 0` 并按 `started_at`/`ended_at` 重置 `display_name`。

### 5. 到期扫描与「已隐藏会话」到期提示
- **决定**：
  - 角色加载完成、设置页修改保留天数以及周期性低频检查（如每 10 分钟或切换至已隐藏页时）触发一次异步到期扫描：找出同时满足 `kind IN (TempParty, TempAlliance)`、`is_custom_named == 0`、存在于 `hidden_conversations` 且 `hidden_at > 0` 且 `now >= hidden_at + retentionDays * 86400_000` 的会话，批量彻底删除并同步清理其关联 `notes`、`group_profiles`、`pinned_items` 与 `hidden_conversations`。
  - 手动恢复隐藏会话时删除 `hidden_conversations` 行（自动停止计时）；再次隐藏时写入当前 `DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()` 重新计满 `N` 天。
  - 若 `retentionDays` 被改为 `0`，到期扫描中 `hidden_at > 0` 的未命名已隐藏临时会话也满足 `now >= hidden_at`，应注意明确语义或仅对归档时/已归档未命名临时会话生效（按规则 `now >= hidden_at + 0` 立即清理一致且无歧义）。
  - 在 `MomoTalkWindow.HiddenChats.cs` 渲染每一行时，对符合自动清除条件的未命名临时会话计算 `expireAt = hiddenAt + retentionDays * 1d`，在行内以醒目警示色标签显示到期删除时间（如「将于 MM-dd HH:mm 自动删除」或剩余天数）。

## Risks / Trade-offs

- **[跨服团队/切图瞬间快照短暂为空导致临时会话被误切分]** → 复用 `SocialDirectory` 现有的 `unresolved` 判定与短时防抖/宽限机制（仅在明确确认退出小队/团队而非加载切图未就绪时结束会话）。
- **[`AllianceMembers` 中异队成员 `ContentId == 0` 导致喊话/呼喊匹配失败]** → 成员匹配优先 `ContentId`，缺失时按归一化角色名 + `HomeWorld` 匹配，兼容游戏缩略名显示。
- **[用户修改系统时钟或跨设备同步导致 `hidden_at` 偏差]** → 使用 UTC Unix 毫秒时间戳存储 `hidden_at`，展示时转换为本地时区；`hidden_at == 0` 的历史旧记录永不参与自动清理。
- **[到期清理需跨库删除关联数据]** → 先删 `messages.sqlite3` 确认成功后再清理 `cache.sqlite3`、`notes.sqlite3`、`group_profiles.sqlite3`，单库失败时记录日志不影响其余库运行。

## Migration Plan

1. `messages.sqlite3` v3 → v4：迁移前创建一致性快照 `messages.sqlite3.v3.bak`（不覆盖已有备份），在单事务内执行 `ALTER TABLE conversations ADD COLUMN is_custom_named INTEGER NOT NULL DEFAULT 0`、`started_at INTEGER NOT NULL DEFAULT 0`、`ended_at INTEGER NOT NULL DEFAULT 0` 并更新 `PRAGMA user_version = 4`。
2. `cache.sqlite3` v3 → v4：在单事务内执行 `ALTER TABLE hidden_conversations ADD COLUMN hidden_at INTEGER NOT NULL DEFAULT 0` 并更新 `PRAGMA user_version = 4`。
3. 失败回滚：任一步骤失败回滚事务并保留原版本文件供重试，受影响库隔离报错，不影响其他分库。