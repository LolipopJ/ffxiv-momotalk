# Tasks

## 1. 核心纯托管吸附算法与状态机

- [x] 1.1 新增 `src/FFXIVMomoTalk/Windows/WindowEdgeDock.cs`，实现无 ImGui 指针依赖的 `EdgeDockTarget`、`EdgeDockState`、16 组合边缘命中与优先级解析（`TR > BR > BL > TL`，否则 `T > R > B > L`）、跨轴相对比例锚定（`ComputeShownPos` / `ComputeHiddenPos`）、把手/角标绘制几何与唤醒热区（`ComputeHandleRect` / `ComputeWakeZone`），以及带离窗宽限、热区悬停确认、`easeOutCubic` 过渡与 `awaitingArm` 臂合标志的状态机；运行 Debug 构建确认零警告编译通过。
- [x] 1.2 新增离线回归测试 `tests/WindowEdgeDock.cs`，覆盖全部 16 种边命中组合（含相对双边 `T+B -> Top`、`L+R -> Right` 及三边/四边顶点优先级）、展开/隐藏坐标与折叠尺寸变更底边锚定、单边把手容错热区与顶点角区命中、离窗防抖、显式呼出臂合解除（移入再离开或外部点击）、按键拦截唤醒、阻塞条件阻止隐藏以及越界钳位；构建 Debug 后运行 `dotnet run --file tests/WindowEdgeDock.cs` 确认全部断言通过。

## 2. 配置项与六语言本地化

- [x] 2.1 在 `src/FFXIVMomoTalk/Configuration.cs` 新增默认 `true` 的 `EnableEdgeAutoHide` 属性（维持 `CurrentVersion = 2` 不变，无需配置迁移）；在 `tests/WindowEdgeDock.cs` 补充旧版 v2 JSON 缺失字段默认为 `true` 与显式 `false` 反序列化断言，运行 Debug 构建及 `dotnet run --file tests/WindowEdgeDock.cs` 验证通过。
- [x] 2.2 在 `src/FFXIVMomoTalk/Localization/Strings.resx` 及 `de`、`fr`、`ja`、`zh-Hans`、`zh-Hant` 全部 6 种语言资源文件同步新增 `EnableEdgeAutoHide` 键；运行 `dotnet run --file tests/Localization.cs` 确认六语言键集与格式占位符完全一致。
- [x] 2.3 在 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.Settings.cs` 的「常规 -> 行为」分组卡片中新增整行可点击的 `EnableEdgeAutoHide` 开关及过渡动画状态，并同步更新 `MeasureGeneralSettings` 高度计算以适配 `340x360` 滚动；关闭开关时调用解除吸附并立即滑回可见区域；运行 Debug 严格构建验证通过。

## 3. 主窗口集成、动画管线与前景绘制

- [x] 3.1 新增 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.EdgeDock.cs` 实现 ImGui 桥接：在 `PreDraw()` 中紧随 `UpdateCollapseBeforeDraw()` 执行 `UpdateEdgeDockBeforeDraw()`（按最新目标尺寸与 `ImGui.GetMainViewport()` 应用 `Position` / `PositionCondition` / `Flags` / `SetNextWindowViewport`），监听顶栏拖动与原生缩放并在松手时执行阈值吸附/脱离判定，同时实现防隐藏阻塞条件采集（窗内悬停、拖动/缩放、窗内 `WantTextInput`、`EditingNoteFor != null`、任意弹窗/右键菜单/调色板/筛选/彩蛋悬浮菜单/`Tab` 补全浮层打开、入场及彩蛋演出）与按住鼠标左/右键禁唤醒检查；运行 Debug 严格构建验证通过。
- [x] 3.2 在 `MomoTalkWindow.EdgeDock.cs` 中使用 `ImGui.GetForegroundDrawList()` 实现拖动边缘/顶点微光预览、隐藏态极简主题色贴边胶囊把手（单边）与贴角折角角标（顶点）（跟随当前主题及 `AliceTalk` 阶段色，含细白内缘高光、冷藏青投影、悬停微亮微扩与 `NoInputs`，不做未读提示）；隐藏态设 `RespectCloseHotkey = false` 并跳过非必要主体渲染（保留 `SyncSession` 与后台更新）；运行 Debug 严格构建验证通过。
- [x] 3.3 更新 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.cs`、`MomoTalkWindow.Collapse.cs` 与 `src/FFXIVMomoTalk/Plugin.cs`：接入 `UpdateEdgeDockBeforeDraw()` 与前景绘制，保证底边/底角吸附时折叠/展开横栏底边锚定不漂移；在 `Plugin.ToggleMainWindow()` 中优先调用 `RevealIfDockedHidden()`（隐藏态唤醒而非直接关闭）；在 `OnOpen()` / `OpenImmediate()` / 设置与右键入口呼出时设置 `awaitingArm = true`；运行 Debug 严格构建验证通过。

## 4. 现有特性联动与生命周期安全

- [x] 4.1 更新 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.AemeathIdle.cs`、`MomoTalkWindow.cs`（点击动效）与 `MomoTalkWindow.DebugTools.cs`：隐藏态及滑入/滑出动画期间暂停 `AemeathTalk` 待机漫游并收起小人、清空 `ClickEffectEngine` 残留粒子，截图前确保不混入拖动微光预览线；运行 Debug 严格构建验证通过。
- [x] 4.2 在 `MomoTalkWindow.OnClose()` 与 `Plugin.Detach()` 中补齐退出写回逻辑（若处于 `Hiding`、`DockedHidden` 或 `Showing` 则复原至 `shownPos` 供 `imgui.ini` 保存），并在主窗口首次打开观测位置时对越界坐标执行主视口钳位；运行 Debug 严格构建验证通过。

## 5. 集成检查、变更日志与实机验收

- [x] 5.1 执行完整离线检查：`dotnet restore .\FFXIVMomoTalk.slnx --locked-mode`、`dotnet csharpier check .`、`dotnet build .\FFXIVMomoTalk.slnx --no-restore -c Debug -warnaserror`，并逐项运行 `tests/WindowEdgeDock.cs`、`tests/Localization.cs`、`tests/ClickEffects.cs` 与 `tests/Themes.cs`，确认全部通过。
- [x] 5.2 按 Keep a Changelog 1.1.0 同步更新 `CHANGELOG.md` 与 `CHANGELOG.zh.md` 的 `## [Unreleased]`（简述主窗口边缘/顶点磁吸自动隐藏、极简主题色把手/角标与设置开关），运行 `openspec validate --all --strict` 与 `git diff --check` 确认通过。
- [ ] 5.3 在国际服 Dalamud 实机验收并记录未实测项：验证单边、相对双边、相邻双边与三/四边松手吸附与隐藏方向，拖动微光预览与拖离解除吸附，6 套基础主题与代表性彩蛋主题（如 `AliceTalk`、`AemeathTalk`）在浅/深背景下的把手与角标辨识度，单边把手容错区/顶点角区悬停唤醒与按住鼠标键转镜头防误触，多视口模式下拖往副屏不粘手且主视口边缘干净裁切，输入框聚焦/弹窗/补全浮层防误隐藏，`/momotalk` 与悬浮入口隐藏态优先唤醒及臂合逻辑，`Esc` 屏蔽、底边折叠横栏联动、关闭开关立即复位及重登/重载 `imgui.ini` 位置安全。

## Workflow follow-up

- 实现阶段全部任务完成后，对比代码改动与 `openspec/changes/window-edge-auto-hide/specs/momotalk-ui/spec.md`；如完全一致，运行 `/opsx:verify` 验收。
- 验收通过后运行 `/opsx:archive` 归档变更并将增量规格同步至 `openspec/specs/momotalk-ui/spec.md`。
