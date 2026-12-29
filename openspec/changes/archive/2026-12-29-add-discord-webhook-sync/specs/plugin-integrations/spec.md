# Spec Delta

## MODIFIED Requirements

### Requirement: 集成配置模型、默认值与恢复默认
插件 SHALL 在既有 `v2` 配置中兼容性保存全部集成开关（缺省字段自动补齐默认值而不触发破坏性迁移）。内置集成（游戏原生右键菜单总开关及两个子开关、Lodestone）默认启用；外部集成（FFLogsViewer、Lifestream、PlayerTrack 总开关、Tomestone 及 Discord Webhook 同步）默认关闭，多能力外部集成的子开关默认勾选以便开启总开关后立即可用。执行「恢复默认」SHALL 立即将全部集成开关重置为上述默认状态并持久化；关闭 Discord Webhook 同步总开关时 MUST 保留各角色独立绑定库记录。

#### Scenario: 从既有 v2 配置平滑升级
- **WHEN** 插件加载不含集成配置字段（或不含 Discord Webhook 同步字段）的既有 `v2` 配置文件
- **THEN** 内置集成（游戏原生右键菜单与 Lodestone）默认启用，外部集成（FFLogsViewer、Lifestream、PlayerTrack、Tomestone 与 Discord Webhook 同步）默认关闭，既有其余配置完整保留

#### Scenario: 多能力项总开关关闭时保留子开关勾选状态
- **WHEN** 玩家先修改 Lifestream、PlayerTrack 或游戏原生右键菜单下的子开关，随后关闭对应总开关并再次开启
- **THEN** 总开关关闭期间该集成的所有入口均不生效，重新开启总开关后此前保存的子开关勾选状态完整恢复

#### Scenario: 一键恢复集成默认设置
- **WHEN** 玩家在「集成」设置页点击「恢复默认」按钮
- **THEN** 游戏原生右键菜单（含全部子开关）与 Lodestone 恢复启用，FFLogsViewer、Lifestream、PlayerTrack 总开关、Tomestone 与 Discord Webhook 同步恢复关闭（保留各角色已保存的 Discord 绑定记录），Lifestream 与 PlayerTrack 的子开关恢复默认勾选并立即保存
