# plugin-integrations Specification

## Purpose

统一管理 MomoTalk 的内置集成、第三方插件 IPC 联动与外部网页资料集成的配置默认值、加载状态门控与行为契约，确保外部能力默认关闭、按需启用并安全降级。

## Requirements

### Requirement: 集成配置模型、默认值与恢复默认
插件 SHALL 在既有 `v2` 配置中兼容性保存全部集成开关（缺省字段自动补齐默认值而不触发破坏性迁移）。内置集成（游戏原生右键菜单总开关及两个子开关、Lodestone）默认启用；外部集成（FFLogsViewer、Lifestream、PlayerTrack 总开关及 Tomestone）默认关闭，多能力外部集成的子开关默认勾选以便开启总开关后立即可用。执行「恢复默认」SHALL 立即将全部集成开关重置为上述默认状态并持久化。

#### Scenario: 从既有 v2 配置平滑升级
- **WHEN** 插件加载不含集成配置字段的既有 `v2` 配置文件
- **THEN** 内置集成（游戏原生右键菜单与 Lodestone）默认启用，外部集成（FFLogsViewer、Lifestream、PlayerTrack、Tomestone）默认关闭，既有其余配置完整保留

#### Scenario: 多能力项总开关关闭时保留子开关勾选状态
- **WHEN** 玩家先修改 Lifestream、PlayerTrack 或游戏原生右键菜单下的子开关，随后关闭对应总开关并再次开启
- **THEN** 总开关关闭期间该集成的所有入口均不生效，重新开启总开关后此前保存的子开关勾选状态完整恢复

#### Scenario: 一键恢复集成默认设置
- **WHEN** 玩家在「集成」设置页点击「恢复默认」按钮
- **THEN** 游戏原生右键菜单（含全部子开关）与 Lodestone 恢复启用，FFLogsViewer、Lifestream、PlayerTrack 总开关与 Tomestone 恢复关闭，Lifestream 与 PlayerTrack 的子开关恢复默认勾选并立即保存

### Requirement: 第三方插件实时状态检测与可用性门控
插件 SHALL 实时检测 FFLogsViewer、Lifestream 与 PlayerTrack 三个第三方插件是否已安装并处于已加载状态。任一第三方插件未加载时，其配置开关仍保留在设置页供用户修改与保存；右键菜单与界面入口 MUST 仅在「对应开关已启用且目标插件当前已加载」时显示。对第三方插件的任一调用失败或异常 SHALL 被隔离记录而不得影响 MomoTalk 主流程。

#### Scenario: 第三方插件未加载时隐藏入口并保留用户配置
- **WHEN** 用户已开启某第三方插件集成开关，但该插件当前未安装、未启用或已卸载
- **THEN** MomoTalk 右键菜单与详情页不显示该插件入口（不展示置灰占位），设置页以状态图标表示不可用并完整保留用户已开启的配置

#### Scenario: 第三方插件热重载或调用异常时安全降级
- **WHEN** 第三方插件在游戏运行期间卸载、重新加载，或其 IPC 调用抛出异常
- **THEN** 入口可用性随插件实际加载状态更新，异常被捕获并记录本地错误日志，MomoTalk 聊天、列表与设置功能继续正常运行

### Requirement: FFLogsViewer 集成
FFLogsViewer 开关启用且插件已加载时，玩家菜单与符合条件的小队菜单 SHALL 统一使用「查询 FFLogs」。插件 MUST 按右键目标选择个人或小队视图。

#### Scenario: 查询个人 FFLogs
- **WHEN** 玩家在任一可用的玩家菜单点击「查询 FFLogs」
- **THEN** 插件按该角色的名字与有效公开所属服务器 ID 打开 FFLogsViewer 并查询个人记录

#### Scenario: 查询活跃小队 FFLogs
- **WHEN** 玩家在当前已匹配固定队或进行中临时小队的群组行、聊天行或会话标题栏菜单点击「查询 FFLogs」
- **THEN** 插件打开 FFLogsViewer 当前小队视图

#### Scenario: 目标不符合条件时隐藏查询入口
- **WHEN** 玩家目标缺少角色名或有效公开所属服务器，或群组目标为已结束的临时小队、临时团队或未全员匹配的固定队
- **THEN** 对应菜单隐藏「查询 FFLogs」

### Requirement: Lifestream 跨服与房屋传送集成
在 Lifestream 总开关启用且已加载时，插件 SHALL 按子开关提供三类传送能力：前往玩家所在服务器、前往好友房屋与前往部队房。前往玩家所在服务器 MUST 区分同大区跨服（直接触发）与跨大区超域传送（标明跨大区并经二次确认后再触发）；目标与当前角色实际所在服务器相同或不可达时 MUST 隐藏。Lifestream 正在执行传送任务时，全部 Lifestream 菜单项 MUST 置灰并提示忙碌。

#### Scenario: 同大区跨服直接触发传送
- **WHEN** 「前往玩家所在服务器」已启用、Lifestream 空闲且目标服务器与当前角色所在服务器不同、属于同大区可达范围
- **THEN** 玩家点击「前往服务器」后直接请求 Lifestream 切换至目标服务器，不弹出二次确认

#### Scenario: 跨大区超域传送须经二次确认
- **WHEN** 「前往玩家所在服务器」已启用、Lifestream 空闲且目标服务器需跨大区超域传送可达
- **THEN** 菜单文案明确标明跨大区，点击后弹出二次确认弹窗说明将会返回角色选择界面进行超域传送；仅在玩家确认后才请求 Lifestream 执行传送

#### Scenario: 本服好友提供前往好友房屋二级子菜单
- **WHEN** 「前往好友房屋」已启用、目标为与当前角色同一原始服务器的好友且 Lifestream 已加载
- **THEN** 右键菜单显示「前往好友房屋」二级子菜单，包含「前往个人房」「前往公寓」「前往部队房」三项；点击后分别请求 Lifestream 执行对应好友房屋传送指令，对跨服好友与非好友不显示该子菜单

#### Scenario: 有部队房时提供前往部队房入口
- **WHEN** 「前往部队房」已启用、Lifestream 已加载且检测到当前角色拥有部队房
- **THEN** 部队频道右键菜单与部队详情页右键菜单显示「前往部队房」，点击后直接触发传送；未检测到部队房时不显示该入口

#### Scenario: Lifestream 忙碌时置灰提示
- **WHEN** Lifestream 当前正在执行导航或传送任务
- **THEN** 所有可见的 Lifestream 传送菜单项呈禁用状态并显示忙碌提示，防止并发冲突

### Requirement: PlayerTrack 好友备注同步
PlayerTrack 已加载且总开关和「好友备注」子开关均开启时，插件 SHALL 自动获取当前角色全部好友的 PlayerTrack 备注，并在每次点选好友时重新获取该好友的备注。外部备注 MUST 按角色与好友隔离持久化，独立于 MomoTalk 备注。同步 MUST NOT 改写本地备注、编辑草稿或 PlayerTrack 数据，也不得将外部缓存直接加入 AI 回复上下文。

#### Scenario: 启用后无需逐人点击
- **WHEN** 玩家启用好友备注，或已启用时登录角色、重新加载 PlayerTrack，好友名单已就绪或稍后就绪
- **THEN** 名单与插件均可用后自动同步全部好友，包括已有本地备注的好友。无需打开个人资料，好友列表即可逐条展示可用的回退备注。名单新增好友时自动补查，滚动、搜索和重绘不重复查询

#### Scenario: 每次点选都刷新已缓存的好友
- **WHEN** 玩家从好友列表、私聊列表或固定队成员等入口点选好友进入资料或私聊，包括再次点选当前好友
- **THEN** 每次点选均主动查询该好友，即使已有缓存、上次结果为空或本地备注非空。成功后更新存储与展示，较早的同步结果不得覆盖较新的结果

#### Scenario: 清空与查询失败有不同结果
- **WHEN** PlayerTrack 成功返回空白备注，或查询因异常失败
- **THEN** 成功查空只移除对应好友的外部缓存。失败时保留上次成功结果，下次点选可重新查询。两种情况均保留本地备注与草稿

#### Scenario: 缓存写入失败后补写最新结果
- **WHEN** 当前角色的外部备注更新或删除因缓存不可用或写入失败而未持久化
- **THEN** 同步期间保留每位好友最新的待写结果，存储恢复后重试，再次查到相同值也可补写。较早的写入完成时不得丢弃更新的结果，切换角色后不得向新角色的库补写旧数据

#### Scenario: 关闭、卸载或切换角色
- **WHEN** 玩家关闭任一相关开关、恢复默认、卸载 PlayerTrack 或切换登录角色
- **THEN** 停止原会话的同步并撤下对应外部展示，迟到结果不得污染新会话。重新生效时只读取当前角色与当前好友匹配的缓存并同步

#### Scenario: 本地备注优先且可对照外部原文
- **WHEN** 好友同时具有本地备注与 PlayerTrack 备注，或玩家刚保存了本地备注
- **THEN** 资料卡和好友列表优先显示本地内容，悬停该备注仍显示带 PlayerTrack 来源的外部全文。清空本地备注后恢复外部回退，外部无内容时不显示空提示

#### Scenario: 预填外部备注后由玩家决定是否保存
- **WHEN** 玩家点击资料卡上回退显示的 PlayerTrack 备注
- **THEN** 输入框预填外部全文。按 `Esc` 或未改动直接离开时不写入，确认保存仅写入 MomoTalk。AI 只可使用已保存的本地备注

### Requirement: PlayerTrack 曾用名历史
PlayerTrack 已加载且总开关与「曾用名」子开关均开启时，插件 SHALL 仅在好友资料页名字悬停时展示存在的曾用名与原服务器记录。该能力与好友备注同步分别控制。

#### Scenario: 好友资料页名字悬停展示曾用名记录
- **WHEN** 「曾用名」已启用、PlayerTrack 已加载且当前好友在 PlayerTrack 历史记录中存在不同于当前名称或服务器的曾用名
- **THEN** 鼠标悬停在好友资料页名字上时，展示曾用名/原服务器列表；无历史记录或处于其他页面时不展示

### Requirement: 网页资料外链集成（Lodestone 与 Tomestone）
插件 SHALL 分别通过独立的单开关控制玩家右键菜单中的「打开 Lodestone」（内置，默认启用）与「打开 Tomestone」（其他集成，默认关闭）。「打开 Tomestone」MUST 不校验 `Dalamud.Tomestone` 插件是否安装或加载，点击后使用系统浏览器打开 `https://tomestone.gg/character-name/{world}/{name}`（对路径片段进行 URL 编码）；目标缺少角色名或有效服务器名时 MUST 隐藏该项。

#### Scenario: 关闭 Lodestone 开关后隐藏入口
- **WHEN** 玩家在「集成」设置页关闭 Lodestone 开关
- **THEN** MomoTalk 内部所有玩家右键菜单均不再显示「打开 Lodestone」，重新开启后恢复显示

#### Scenario: 未安装 Dalamud.Tomestone 也可独立开启并使用 Tomestone
- **WHEN** 玩家未安装或未加载 `Dalamud.Tomestone`，但在「集成」设置页「其他集成」中开启 Tomestone 并右键点击具有有效角色名与服务器的玩家
- **THEN** 右键菜单在「打开 Lodestone」位置旁（资料查询分组内）显示「打开 Tomestone」，点击后调用系统浏览器打开编码后的 Tomestone 角色页面
