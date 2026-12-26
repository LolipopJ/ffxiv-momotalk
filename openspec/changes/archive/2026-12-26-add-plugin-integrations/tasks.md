# Tasks

## 1. 配置模型与插件集成服务层

- [x] 1.1 新增 `src/FFXIVMomoTalk/Integrations/IntegrationConfig.cs` 并在 `src/FFXIVMomoTalk/Configuration.cs` 挂载 `Integrations` 属性（保持 `CurrentVersion = 2` 向后兼容、内置集成默认启用、外部总开关默认关闭且多能力子开关默认勾选，提供 `ResetToDefaults()` 与组合生效属性）；新增 `tests/PluginIntegrations.cs` 覆盖缺省反序列化、总/子开关组合判定、重置默认及 `ResetToDefaults()` 断言并运行通过。
- [x] 1.2 新增 `src/FFXIVMomoTalk/Integrations/PluginIntegrationService.cs`（含 `IPluginIntegrationService` 与供无插件环境使用的空实现），实现 `FFLogsViewer` / `Lifestream` / `PlayerTrack` 加载状态节流检测、`FFLogsViewer.FetchCharacter` 与 `/fflogs party`、`Lifestream` 可达性/忙碌态/跨服/`fh`/`fa`/`ff`/部队房调用、`PlayerTrack` 备注查询接口与曾用名懒加载缓存、`Tomestone` 纯函数 URL 编码构造（不校验插件是否存在），并在 `src/FFXIVMomoTalk/Plugin.cs` 接线生命周期与切角清理；在 `tests/PluginIntegrations.cs` 补充 Tomestone URL 构造、PlayerTrack 历史去重/过滤与本服好友判定测试并验证通过。
- [x] 1.3 在 `Chat/CacheStore.cs` 与 `Migrations/Cache/V4ToV5.cs` 新增角色隔离的 PlayerTrack 备注表、后台批量读写和清空单条记录的操作。更新 `tests/FriendProfileAndCacheMigration.cs`、`tests/TempMigration.cs` 与 `tests/TempSessions.cs` 的文件引用及相关版本断言。逐一运行脚本，覆盖全新 v5、v1–v4 直接升级、既有数据保留、失败回滚重试、未知版本隔离和回退时旧缓存快照恢复。
- [x] 1.4 更新 `Plugin.cs` 和集成服务，移除依赖资料卡绘制的查询路径。总开关、好友备注子开关和插件加载状态均生效后读取角色缓存，名单就绪时分帧同步全部好友。更新 `tests/PluginIntegrations.cs`，用模拟 IPC 验证延迟加载、名单变动、空值删除、异常保留、切角、关闭和重载，确认迟到结果不覆盖新数据。
- [x] 1.5 将每次主动点选好友接入优先刷新，覆盖好友行、私聊行、固定队成员和其他打开好友资料或私聊的入口。用 `tests/PluginIntegrations.cs` 验证重复点选、已有本地备注、外部缓存命中或查空后仍各查询一次，列表搜索、绘制与悬停不触发查询。

## 2. 游戏原生右键菜单开关接入

- [x] 2.1 更新 `src/FFXIVMomoTalk/Chat/GameContextMenu.cs`，接入 `config.Integrations` 的「游戏原生右键菜单」总开关及「好友私聊入口」「小队固定队入口」两个子开关，关闭任一对应层级开关时跳过对应菜单项注入；更新 `tests/GameContextMenuResolution.cs` 覆盖开关组合控制逻辑并运行通过。

## 3. 统一右键菜单控件、入口补齐与跨大区确认弹窗

- [x] 3.1 在 `src/FFXIVMomoTalk/Windows/ChatVisuals.Controls.cs` 新增 `ContextMenuSeparator` 与 `BeginContextSubMenu` 封装，保持 MomoTalk 白底圆角视觉一致与 ImGui 样式栈成对释放；验证 `dotnet build .\FFXIVMomoTalk.slnx --no-restore -c Debug -warnaserror` 编译通过。
- [x] 3.2 更新 `src/FFXIVMomoTalk/Windows/StaticModalState.cs` 与 `src/FFXIVMomoTalk/Windows/WindowSessionState.cs`（新增 `CrossDcTravelModal` 与 `ContextPlayer` / `ContextTitleConversation` 等菜单上下文状态），并新增 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.Integrations.cs`，实现按「MomoTalk 自身操作 / 资料查询 / 传送操作」分隔线分组的玩家与群组菜单绘制（含本服好友「前往好友房屋」二级子菜单、忙碌置灰与空分隔线防抖）及跨大区超域传送二次确认弹窗（明确提示将会返回角色选择界面进行超域传送）。
- [x] 3.3 更新 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.cs` 与 `src/FFXIVMomoTalk/Debug/ShowcaseHost.cs` 注入 `IPluginIntegrationService`，并将统一菜单接入 `Lists.cs`（好友行、会话行、群组行）、`HiddenChats.cs`（隐藏私聊行仅资料查询）、`StaticDetail.cs`（固定队成员区分好友/非好友）、`Timeline.cs`（发言者头像与名字，区分好友/非好友/自己）、`Conversation.cs`（私聊、当前已匹配固定队、进行中临时小队及部队的顶部标题栏右键）、`Profiles.cs` 与 `Colors.cs`（好友与部队详情卡头像/名字右键，保持左键改色且不堆放按钮）；验证 Debug 构建零警告通过。
- [x] 3.4 在 `Windows/ChatVisuals.Controls.cs` 与 `Windows/MomoTalkWindow.Integrations.cs` 为玩家、群组和房屋子菜单的集成操作添加前置图标。验证同级文字对齐、整行可点、忙碌时图文同步置灰、子菜单箭头与标签互不遮挡，原生菜单前缀不变。

## 4. 双来源备注与多行编辑

- [x] 4.1 完成好友资料页的外部备注回退与预填、好友列表读取缓存、曾用名悬停及 AI 上下文隔离。原始流程的 Debug 构建与相关测试通过。
- [x] 4.2 更新好友资料卡、列表和 `WindowSessionState.cs`。本地备注优先显示和编辑，保存后悬停两处仍显示 PlayerTrack 来源与全文。运行 `tests/PluginIntegrations.cs` 和 `tests/AiReplyConfiguration.cs`，验证空值回退、未改动失焦不导入、刷新不覆盖草稿、本地保存与外部缓存互不改写、外部备注不自动进入 AI。
- [x] 4.3 为好友和群组共用的备注编辑框实现 `Shift+Enter` 换行、自动增减高度、`Enter` 保存和 `Esc` 取消。验证粘贴、空行、特殊字符、窄窗滚动、列表单行预览、保存后重开及写入失败保留草稿。用 `tests/PluginIntegrations.cs` 回归多行与 Unicode 文本保存。

## 5. 「集成」设置页与六语本地化

- [x] 5.1 新增 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.IntegrationSettings.cs` 并在 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.Settings.cs` 的 `SettingsTabs` 中新增 `Integrations` 页签（位于 `AiSettings` 与 `Advanced` 之间），按「内置集成」「第三方插件」（标注实时加载态）「其他集成」三组渲染单开关与可折叠总/子开关，并在底部提供一键「恢复默认」按钮（同步开关动画与保存配置），确保 `340x360` 最小窗口高度测量准确并可完整滚动。
- [x] 5.2 同步更新 `src/FFXIVMomoTalk/Localization/Strings.resx` 及 `de`、`fr`、`ja`、`zh-Hans`、`zh-Hant` 全部 6 种语言资源文件，补齐「集成」页分组/标签/状态/提示/恢复默认、右键分组与菜单项、跨大区超域传送二次确认弹窗及 PlayerTrack 来源/曾用名文案；运行 `dotnet run --file tests/Localization.cs` 与 Debug 编译验证键名和格式占位符一致。
- [x] 5.3 在集成设置页改用状态图标和缩进布局，移除说明行、重复标签及对应占位高度，精简菜单和备注区提示。个人与小队操作统一为「查询 FFLogs」，设置页保留 FFLogsViewer 名称。同步六语资源并清理废弃键，运行 `dotnet run --file tests/Localization.cs`，逐语检查最小窗口布局和跨大区风险提示。
- [x] 5.4 核对 `CHANGELOG.md` 与 `CHANGELOG.zh.md` 的 Unreleased，补充用户可感知的多行备注与同步变化，合并未发布集成的重复描述，确认中英文一致且对比链接有效。

## 6. 集成验证与变更日志

- [x] 6.1 运行 `dotnet csharpier check .`、`dotnet build .\FFXIVMomoTalk.slnx --no-restore -c Debug -warnaserror`、`tests/PluginIntegrations.cs`、`tests/GameContextMenuResolution.cs`、`tests/Localization.cs` 及 `tests/AiReplyConfiguration.cs`，确认全部检查通过。
- [x] 6.2 按 Keep a Changelog 1.1.0 更新 `CHANGELOG.md` 与 `CHANGELOG.zh.md` 的 `## [Unreleased]`（简述「集成」设置页与内置/外部插件集成能力），并运行 `openspec validate --all --strict` 确认规格校验通过。
- [x] 6.3 在国际服 Dalamud 实机验收原生开关与恢复默认、个人和活跃小队的「查询 FFLogs」目标、Lifestream 同大区直达与跨大区确认、房屋子菜单、部队房、忙碌置灰、Tomestone 独立打开、插件热卸载、图标与窄窗集成页，记录实测结果和未验证项。
- [x] 6.4 实机验证启用后无需逐个点开即可看到备注，记录大名单同步耗时和上游警告。检查重复点选刷新、保存后双来源悬停、清空与失败、曾用名、切角及重登隔离，以及好友与群组多行编辑、光标和下方内容布局。
- [x] 6.5 对修订后的实现重新运行 `dotnet restore .\FFXIVMomoTalk.slnx --locked-mode`、`dotnet csharpier check .`、`dotnet build .\FFXIVMomoTalk.slnx --no-restore -c Debug -warnaserror`。用 `dotnet run --file` 逐项运行 1.3、4.2、5.3 和 6.1 涉及的脚本，再运行 `openspec validate --all --strict` 与 `git diff --check`，确认全部通过。

## Verification

2026-12-26 离线复验通过。ImGui 独立上下文验证了清空后新草稿无法撤销出旧文字，粘贴 😀 和 5,000、50,000 个 ASCII 字符后可继续编辑、撤销与重做。临时 SQLite 库用触发器阻止写入，解除后再次查询相同内容已成功补写。锁定还原、Debug 严格构建、CSharpier、6.5 所列七个脚本与 OpenSpec 严格校验通过。归档时未运行国际服客户端，6.3 与 6.4 保留待实机验收。

## Workflow follow-up

- 实现完成后对比代码与本变更 `spec.md`，确认无偏差后运行 `/opsx:verify` 验收，并在验收通过后执行 `/opsx:archive` 归档与同步主规格。
