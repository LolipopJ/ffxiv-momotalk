# Proposal

## Why

玩家需要在聊天时快速找到资料、FFLogs 和传送入口，也需要在打开好友列表时直接看到 PlayerTrack 备注。现有的单人查询会遗漏尚未点开的好友，保存本地备注后也无法对照外部原文。

## What Changes

- **独立「集成」设置页与恢复默认**：设置弹窗新增 `Integrations`（「集成」）标签页，按「内置集成」「第三方插件」「其他集成」三组展示。单能力项直出单个开关，多能力项提供总开关与子能力开关（总开关关闭时子开关置灰/收起但保留勾选状态）；底部提供一键「恢复默认」按钮，将内置集成恢复启用、外部集成恢复关闭。
- **内置集成纳管（默认启用）**：
  - **游戏原生右键菜单**：总开关 + 2 个子开关（好友私聊入口「打开 MomoTalk 聊天」、小队固定队入口「打开/创建固定队」）。
  - **Lodestone**：单开关，控制 MomoTalk 内部玩家右键菜单中的「打开 Lodestone」。
- **第三方插件集成**默认关闭。设置页以状态图标表示插件是否加载，用户始终可配置开关。相关功能仅在已启用且插件已加载时可用。
  - **FFLogsViewer** 提供「查询 FFLogs」。玩家菜单查询个人记录，当前已匹配的固定队与进行中的临时小队菜单打开小队视图，覆盖群组行、聊天行与会话标题栏。
  - **Lifestream**：总开关 + 3 个子开关：
    - 前往玩家所在服务器：同大区跨服直接触发，跨大区在文案中标明并弹出二次确认弹窗（明确提示将会返回角色选择界面进行超域传送）；同服或不可达时隐藏；Lifestream 忙碌时置灰提示。
    - 前往好友房屋：仅对与当前角色同原始服务器的好友显示，展开二级子菜单（前往个人房 `/li fh` / 前往公寓 `/li fa` / 前往部队房 `/li ff`）；忙碌时置灰提示。
    - 前往部队房：在部队频道右键及部队详情页头像/名字右键显示（仅当 Lifestream 检测到存在部队房时可用）；忙碌时置灰提示。
  - **PlayerTrack**：总开关 + 2 个子开关：
    - **好友备注**生效时自动同步当前角色全部好友，每次点选好友再刷新该条。外部备注独立保存，本地备注优先显示，缺省时显示外部备注。保存本地备注后，悬停仍能查看 PlayerTrack 原文。只有玩家保存到 MomoTalk 的备注可进入 AI 回复上下文。
    - **曾用名**仅在有记录时随好友资料页名字悬停展示，历史数据只在会话内缓存。
- **多行备注**适用于好友与群组。`Shift+Enter` 换行并自动增高，`Enter` 保存，`Esc` 取消。列表保持单行预览。
- **其他集成（默认关闭，不校验插件是否存在）**：
  - **Tomestone**：单开关，控制 MomoTalk 内部玩家右键菜单中的「打开 Tomestone」（直接用系统浏览器打开 `https://tomestone.gg/character-name/{world}/{name}`）。
- **统一右键入口补齐与分组**：
  - 保留好友列表行、聊天列表私聊行与固定队成员右键菜单；新增聊天时间线发言者头像/名字、私聊与活跃小队/部队会话顶部标题栏、好友资料页头像/名字、部队详情页头像/名字、隐藏聊天列表私聊行的右键入口；详情页保持视觉简洁，不额外堆放操作按钮。
  - MomoTalk 内的集成菜单项和房屋子菜单项均在文字前显示对应图标。用分隔线区分本地操作、资料查询和传送，右键自己仅保留资料查询。游戏原生菜单保留已有前缀。
- **精简文案**。集成页用分组、缩进与开关表达层级，菜单和备注区保留必要名称、数据、错误与风险提示，去除宣传语、操作教学和重复副标签。六种界面语言同步调整。

## Capabilities

### New Capabilities
- `plugin-integrations`: 管理集成配置模型与默认值/恢复默认、第三方插件实时状态检测与可用性门控，以及 FFLogsViewer、Lifestream、PlayerTrack、Lodestone/Tomestone 的外部集成契约与边界规则。

### Modified Capabilities
- `friend-private-chat`: 新增按登录角色和好友身份隔离的 PlayerTrack 备注缓存及旧版升级验收。游戏原生玩家菜单打开好友私聊入口改为受「集成」页中的「游戏原生右键菜单」总开关与「好友私聊入口」子开关控制。
- `group-chat`: 游戏原生小队右键菜单创建/打开固定队入口改为受「集成」页中的「游戏原生右键菜单」总开关与「小队固定队入口」子开关控制（不影响窗口内创建入口）。
- `momotalk-ui`: 新增「集成」设置页签、跨大区超域传送二次确认弹窗；扩展统一 MomoTalk 风格右键菜单（新入口覆盖、前置图标、分隔线与二级子菜单、好友/非好友/本人边界）；扩展好友资料卡（头像/名字右键、双来源备注与预填编辑、名字悬停曾用名）与群组详情卡（部队头像/名字右键），两类资料卡共用多行备注编辑。

## Impact

- **配置与集成服务**：`Configuration.cs`（兼容性扩展 `v2` 配置）、新增 `Integrations/IntegrationConfig.cs` 与 `Integrations/PluginIntegrationService.cs`（含接口供 Debug Showcase 与测试隔离）、`Plugin.cs`。
- **原生菜单**：`Chat/GameContextMenu.cs`。
- **界面与弹窗**：`Windows/ChatVisuals.Controls.cs`、`Windows/StaticModalState.cs`、`Windows/WindowSessionState.cs`、新增 `Windows/MomoTalkWindow.Integrations.cs` 与 `Windows/MomoTalkWindow.IntegrationSettings.cs`，以及更新 `Lists.cs`、`HiddenChats.cs`、`StaticDetail.cs`、`Timeline.cs`、`Conversation.cs`、`Profiles.cs`、`Colors.cs`、`Settings.cs`、`MomoTalkWindow.cs`。
- **Debug 与本地化**：`Debug/ShowcaseHost.cs`（适配构造签名）、`Localization/Strings*.resx`（全部 6 种语言）。
- **存储与升级**。`Chat/CacheStore.cs` 与 `Migrations/Cache/V4ToV5.cs` 为 `cache.sqlite3` 增加独立表，支持从 v1–v4 直接升级。`notes.sqlite3` 结构和 `v2` 配置兼容性保持不变。
- **测试**。覆盖插件集成、原生菜单、六语资源、备注编辑与缓存库升级及失败重试。
