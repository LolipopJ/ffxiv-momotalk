# Proposal

## Why

玩家在 FFXIV 游玩过程中常希望保持 MomoTalk 窗口随时收发消息，但大尺寸聊天窗常驻画面会遮挡视野，频繁开关窗口或折叠为顶栏横栏后仍占据固定屏幕空间。本变更在保留现有折叠横栏与多角色主题体系的前提下，为主窗口增加主游戏视口边缘与顶点磁吸自动隐藏能力，让窗口平时无干扰收纳至屏幕边角，悬停即可平滑滑出。

## What Changes

- **主窗口边缘与顶点磁吸判定（覆盖全部 16 种边命中组合）**：拖拽窗口使外框进入主游戏视口任意边缘阈值（含拖出视口负距离）时触发边缘预览；松手后平滑贴边进入吸附状态，拖离阈值松手即解除吸附。方向判定按两级固定优先级执行：
  1. 顶点优先（斜向隐藏）：`右上 (TR) > 右下 (BR) > 左下 (BL) > 左上 (TL)`，统一覆盖相邻双边、全部三边与四边组合。
  2. 单边与相对双边回退（正交平移隐藏）：`上 (T) > 右 (R) > 下 (B) > 左 (L)`（相对双边 `上+下` 收纳至 `上`，`左+右` 收纳至 `右`）。
- **拖动边缘微光预览与隐藏态极简主题色把手/角标**：拖动进入吸附阈值时在前景层绘制克制的主题色边缘或折角微光提示；隐藏时窗口本体完全滑出主游戏视口裁切，并在前景层绘制跟随当前角色主题（含彩蛋主题与 `AliceTalk` 阶段色）的极简主题色贴边胶囊把手（单边）或贴角折角角标（顶点），不拦截游戏点击（`NoInputs`），悬停微亮反馈，不做未读提示。
- **热区唤醒与 FFXIV 防误触保护**：单边隐藏仅在主题色把手区域（带适度外扩容错）悬停唤醒，顶点隐藏在角标所在顶点附近唤醒；按住鼠标左/右键（旋转镜头/拖动技能栏）扫过热区不误唤醒，未按键短暂悬停确认后平滑滑出；隐藏态锁定主游戏视口（多视口模式亦干净裁切）、禁用 `Esc` 关窗，暂停 `AemeathTalk` 待机漫游与点击动效。
- **防误隐藏与显式呼出保持展开**：鼠标在窗内、拖拽/缩放中、任意输入框聚焦（聊天输入框、好友/群组备注、搜索框、设置或弹窗输入框）、任意弹窗/右键菜单/调色板/标签筛选/彩蛋悬浮菜单/`Tab` 补全浮层打开、入场动画或彩蛋演出期间均阻止自动隐藏；鼠标正常离开后经短暂宽限防抖再平滑滑出；通过 `/momotalk`、悬浮入口、设置入口或游戏右键菜单显式打开/呼出已吸附窗口时保持展开，直到鼠标移入窗口再离开或玩家在窗口外点击画面后才恢复自动隐藏。
- **位置安全与既有功能联动**：关窗与插件卸载时将隐藏态坐标复原为展开位写回 `imgui.ini`，首次打开检测到坐标越界时自动钳位回主视口；隐藏态调用 `/momotalk` 或点击悬浮入口优先滑出显示而非直接关闭；支持顶栏折叠横栏模式同步磁吸（底边/底角折叠或展开时锚定底边不漂移）。
- **配置开关与六语言本地化**：在「常规 -> 行为」新增默认开启的「边缘磁吸自动隐藏」（`EnableEdgeAutoHide`）开关，关闭时若处于吸附或隐藏态立即滑回可见区域并解除吸附；维持 `Configuration.Version = 2` 向后兼容，无需配置迁移。

- **Out of Scope（非目标）**：
  - 不做隐藏态未读消息角标、闪烁或呼吸提醒。
  - 不改变 `FloatingEntryWindow` 的停靠与拖动逻辑。
  - 不将独立副屏视口作为吸附目标（仅对主游戏视口边缘吸附）。
  - 不修改任何 SQLite schema，不升级 `Configuration.Version`。

## Capabilities

### New Capabilities

- 无（本次变更全部收敛于既有界面能力 `momotalk-ui`）。

### Modified Capabilities

- `momotalk-ui`: 扩展主窗口外壳行为支持主游戏视口边缘/顶点磁吸自动隐藏；在设置弹窗「常规 -> 行为」新增默认开启的 `Enable Edge Auto-Hide` 开关；新增主窗口边缘与顶点磁吸自动隐藏需求与验收场景。

## Impact

- **配置与本地化**：`src/FFXIVMomoTalk/Configuration.cs`、`src/FFXIVMomoTalk/Localization/Strings.resx` 及 `de`、`fr`、`ja`、`zh-Hans`、`zh-Hant` 全部 6 种语言资源文件（新增 `EnableEdgeAutoHide` 键，维持 `Configuration.Version = 2`）。
- **窗口与生命周期**：新增 `src/FFXIVMomoTalk/Windows/WindowEdgeDock.cs`（纯托管几何与状态机）与 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.EdgeDock.cs`（ImGui 集成、前景微光与把手/角标绘制）；修改 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.cs`、`MomoTalkWindow.Collapse.cs`、`MomoTalkWindow.Settings.cs`、`MomoTalkWindow.AemeathIdle.cs`、`MomoTalkWindow.DebugTools.cs` 与 `src/FFXIVMomoTalk/Plugin.cs`。
- **测试与验收**：新增离线回归测试 `tests/WindowEdgeDock.cs`；需通过锁定还原、CSharpier、Debug 严格构建及相关 `tests/*.cs`；拖动微光预览、多视口裁切、镜头旋转防误触、`imgui.ini` 跨重启恢复及把手/角标手感需在国际服 Dalamud 实机验收。
