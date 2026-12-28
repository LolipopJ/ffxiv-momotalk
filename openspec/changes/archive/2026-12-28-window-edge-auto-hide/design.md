# Design

## Context

变更动机与用户范围见 [proposal.md](proposal.md)，可验收行为契约见 [specs/momotalk-ui/spec.md](specs/momotalk-ui/spec.md)。

当前主窗口基于 Dalamud API 15 的 Dear ImGui 自绘层实现，相关结构与约束如下：
- `src/FFXIVMomoTalk/Windows/MomoTalkWindow.cs` 为无原生标题栏自绘窗口，顶栏通过 `InvisibleButton("##header-drag")` 结合 `ImGui.SetWindowPos` 手动接管拖窗；未设置 `ForceMainWindow` 与 `NoSavedSettings`。
- `src/FFXIVMomoTalk/Windows/MomoTalkWindow.Collapse.cs` 已在 `PreDraw()` 中通过 `ImGuiCond.Always`、`Size` 与 `SizeConstraints` 驱动折叠高度平滑动画，证明同一套 `PreDraw()` 几何驱动模式稳定可靠。
- `src/FFXIVMomoTalk/Windows/FloatingEntryWindow.cs` 已使用 `ImGui.GetMainViewport()` 做视口边界计算与钳位。
- `src/FFXIVMomoTalk/Configuration.cs` 维持 `CurrentVersion = 2`，新布尔开关（如 `ShowClickEffects`）可直接追加默认值并保持旧版 v2 配置兼容。
- 现有 `MomoTalkWindow` 已包含 `AemeathTalk` 待机像素漫游（`MomoTalkWindow.AemeathIdle.cs`）、BA 点击动效（`ClickEffectEngine`）、彩蛋演出、设置弹窗、固定队弹窗、右键菜单与独立 `Tooltip` 类型的 `Tab` 定型文补全浮层。

## Goals / Non-Goals

**Goals:**
- 将边缘/顶点命中判定、优先级解析、坐标锚定、把手/角标几何与状态机解耦为纯托管模块，支持离线确定性回归测试。
- 在不干扰拖向副屏（多视口模式）的前提下，确保主视口边缘隐藏时干净裁切、不弹独立系统窗口、不因 `imgui.ini` 丢窗。
- 把手、角标与拖动微光预览遵循 `ba-frontend-style` 与 MomoTalk 主题融合规范，自动适配 6 套基础主题、13 套彩蛋主题及 `AliceTalk` 阶段色。
- 与折叠横栏、显式呼出入口、输入框聚焦、弹窗/浮层、`Esc` 关窗、镜头拖拽、`AemeathTalk` 和点击动效无缝协同。

**Non-Goals:**
- 不在隐藏态引入未读消息状态机或提醒动画。
- 不修改 `FloatingEntryWindow` 的停靠与拖动逻辑。
- 不引入原生 Win32 窗口钩子或针对副屏独立视口的边缘吸附。
- 不更改 `Configuration.Version` 或任何 SQLite schema。

## Decisions

### Decision 1: 纯托管几何与状态机解耦（`Windows/WindowEdgeDock.cs` + `Windows/MomoTalkWindow.EdgeDock.cs`）
- **方案**：
  - 新建 `src/FFXIVMomoTalk/Windows/WindowEdgeDock.cs`（不依赖 ImGui 句柄或原生指针，仅使用 `System.Numerics.Vector2`），封装：
    - `EdgeDockTarget` 枚举：`None`、`Top`、`Right`、`Bottom`、`Left`、`TopRight`、`BottomRight`、`BottomLeft`、`TopLeft`。
    - `EdgeDockState` 枚举：`Free`、`DockedShown`、`Hiding`、`DockedHidden`、`Showing`。
    - `ResolveTarget(winPos, winSize, viewportPos, viewportSize, threshold)`：判定四边命中（`dist <= threshold`，含负距离越界），先按 `TR > BR > BL > TL` 检查相邻双边组合（一次性覆盖相邻双边、全部三边与四边），否则按 `T > R > B > L` 返回命中的单边（自然处理 `T+B -> Top`、`L+R -> Right`）。
    - 跨轴相对比例锚定（`anchorRatio`）：单边吸附时记录窗口在另一轴可移动范围内的相对比例 `[0, 1]`（例如左右边记录 Y 比例、上下边记录 X 比例），视口分辨率变化或窗口尺寸变更（如折叠/展开）时通过 `ComputeShownPos` / `ComputeHiddenPos` 实时重算，避免底边/底角或缩放后漂移。
    - `ComputeHandleRect` / `ComputeWakeZone`：纯函数计算单边胶囊把手、顶点折角角标绘制几何与唤醒命中矩形/三角角区。
    - `Update(dt, ...)`：管理 `Free` / `DockedShown` / `Hiding` / `DockedHidden` / `Showing` 过渡曲线（`easeOutCubic` 滑出/滑入，约 `0.20–0.24s`）、离窗宽限防抖（约 `0.26s`）、热区悬停确认延迟（约 `0.08s`）与显式呼出臂合标志 `awaitingArm`。
  - 新建 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.EdgeDock.cs` 负责桥接 ImGui：监听顶栏拖动与原生缩放、每帧先由 `UpdateCollapseBeforeDraw()` 更新目标尺寸，再由 `UpdateEdgeDockBeforeDraw()` 基于最新尺寸与 `ImGui.GetMainViewport()` 应用 `Position` / `PositionCondition` / `Flags` / `SetNextWindowViewport`，并在 `ImGui.GetForegroundDrawList()` 绘制拖动微光预览与把手/角标。
- **备选方案与取舍**：曾考虑将逻辑直接并入 `MomoTalkWindow.cs`。放弃原因：`MomoTalkWindow.cs` 已达 732 行，拆为独立纯托管引擎 + `partial` 桥接符合 `AGENTS.md` 按职责组织与可离线测试的约定。

### Decision 2: 拖窗判定、多视口锁定与防丢窗策略
- **方案**：
  - 拖动阶段保持自由移动不强制贴边，仅记录 `isHeaderDragging` 状态；在拖动中若 `ResolveTarget != None`，前景层绘制微光预览。松手瞬间（`ImGui.IsItemDeactivated()` 或鼠标释放结束拖动）重新计算 `ResolveTarget`：命中则记录目标与相对比例、平滑过渡贴边并进入 `DockedShown`；未命中则清除吸附态回到 `Free`。
  - **多视口锁定**：仅当 `state != Free`（即处于 `DockedShown`、`Hiding`、`DockedHidden` 或 `Showing`）时调用 `ImGui.SetNextWindowViewport(mainViewport.ID)`。这样未吸附状态下用户仍可把窗口自由拖出主屏至副屏（多视口不粘手），而进入吸附/隐藏态后窗体严格受主游戏视口裁切，不会弹出成独立系统窗口。
  - **防丢窗与 `imgui.ini` 保护**：在 `OnClose()` 和 `Plugin.Detach()`（卸载/重登）中，若处于 `Hiding`、`DockedHidden` 或 `Showing`，立即将窗口位置复位写入 `shownPos` 供 `imgui.ini` 保存；窗口首次打开（首帧观测到 `imgui.ini` 恢复的位置）时，若窗体完全或大面积落于主视口外，则自动钳位回主视口可见区域。
- **备选方案与取舍**：曾考虑始终设置 `ForceMainWindow = true`。放弃原因：会剥夺多视口玩家把未吸附窗口拖到副屏的能力；按状态动态锁定主视口更兼顾两类玩家。

### Decision 3: BA 风格极简主题色把手、角标与拖动微光预览
- **方案**：
  - 颜色直接读取当前主题派生的 `ChatVisuals.HeaderPink` / `ChatVisuals.HeaderPinkHover`（随 6 套基础主题、13 套彩蛋主题及 `AliceTalk` 阶段色自动切换），配 `1px` 细 `White` 内缘高光与冷藏青 `ChatVisuals.Shadow` 柔和投影。
  - **拖动微光预览**：拖动命中目标边/顶点时，沿主视口对应边（窗口投影跨度）或对应直角顶点（两侧各 `44px * scale`）绘制低透明度渐变/双层光条（不挡视野、无闪烁）。
  - **单边隐藏把手**：完全贴合主视口边缘内侧的胶囊条，长约 `84px * scale`、常态厚 `6px * scale`、悬停热区时平滑扩至 `8px * scale` 并提亮；唤醒热区沿边两端各外扩 `16px * scale`、向视口内侧 `12px * scale`。
  - **顶点隐藏角标**：贴合主视口对应直角顶点内侧的简洁斜切/圆角直角折角（两翼各约 `28px * scale`、厚约 `6px * scale`，悬停微亮微扩）；唤醒热区为顶点附近约 `36px * scale` 的角区（兼容轻微斜向滑入）。
  - 全部通过 `ImGui.GetForegroundDrawList()` 绘制，隐藏态主窗口附加 `ImGuiWindowFlags.NoInputs`，保证不阻挡任何游戏操作或 HUD 点击。
- **备选方案与取舍**：曾考虑在屏外保留 6px 原生窗体露边。放弃原因：MomoTalk 白底与圆角在底边/右边缘对比度低，且容易在游戏画面边缘产生杂色残影；前景极简主题色把手/角标更具 BA 风格且各边辨识度一致。

### Decision 4: 防误隐藏、显式呼出臂合与游戏保护
- **方案**：
  - **隐藏阻塞条件**（任一为真即清零离窗宽限计时，保持展开）：
    - 鼠标位于主窗口矩形内，或正在顶栏拖动/边缘缩放；
    - 任意输入框聚焦（`ImGui.GetIO().WantTextInput` 且窗内聚焦，或 `sessionState.EditingNoteFor != null`）；
    - 任意弹窗/浮层打开（`ImGui.IsPopupOpen(string.Empty, ImGuiPopupFlags.AnyPopup)`、`completionPopup.IsOpen`、`isHoveringEggMenu`、`settingsOpen || settingsAnim > 0.001f`、`IsStaticModalOpen`）；
    - 演出期间（`playingIntro`、`easterEggRevealActive`、`IsAliceCinematicActive`）。
  - **显式呼出臂合（`awaitingArm`）**：
    - `OnOpen()`、`OpenImmediate()`、`/momotalk`（隐藏态唤醒）、悬浮入口点击（隐藏态唤醒）、设置入口或游戏右键菜单呼出已吸附窗口时，置 `awaitingArm = true` 并触发滑出显示，不立即进入自动隐藏计时。
    - 后续仅当检测到「鼠标进入窗内」或「玩家在窗外非弹窗区域点击鼠标左/右键」时清除 `awaitingArm`，恢复正常的离窗宽限隐藏判定。
  - **外部入口优先级**：在 `Plugin.ToggleMainWindow()` 中，若主窗口 `IsOpen` 且处于 `DockedHidden` 或 `Hiding`，改为调用 `RevealIfDockedHidden()` 滑出显示，而非把 `IsOpen` 翻转为 `false`。
  - **唤醒防误触**：热区唤醒要求 `ImGui.IsMouseDown(Left) == false && ImGui.IsMouseDown(Right) == false`（防止按住鼠标转镜头/拖拽技能栏时扫边误弹出），并经过约 `80ms` 悬停确认后才进入 `Showing`。
  - **隐藏态降耗与隔离**：处于 `DockedHidden` 时设置 `RespectCloseHotkey = false`、跳过非必要正文与弹窗绘制（保留 `SyncSession` 与后台数据更新）、暂停 `AemeathTalk` 漫游计时并立即收起漫游小人、清空 `ClickEffectEngine` 残留粒子。
  - **Debug 截图工具衔接**：`DebugPromoController` 在隐藏态或有拖动预览时确保截图不混入残留预览线。

### Decision 5: 配置开关、折叠联动与向后兼容
- **方案**：
  - 在 `Configuration.cs` 新增 `public bool EnableEdgeAutoHide { get; set; } = true;`，保持 `CurrentVersion = 2` 不变（既有 v2 JSON 缺失该字段自动反序列化为 `true`，无需配置迁移）。
  - 在 `MomoTalkWindow.Settings.cs`「常规 -> 行为」分组卡片中新增整行可点击开关（与 `ShowClickEffects`、`ShowIntroAnimation` 等保持一致样式与过渡动画），关闭时立即解除吸附并将隐藏/动画中的窗口滑回可见区域。
  - 在 `Localization/Strings.resx` 及 `de`、`fr`、`ja`、`zh-Hans`、`zh-Hant` 全部 6 种语言同步新增 `EnableEdgeAutoHide` 键。
  - 折叠横栏联动：折叠动画改变窗口高度期间，若窗口吸附于 `Bottom` / `BottomLeft` / `BottomRight`，每帧按当前实际高度重算 `shownPos.Y`，确保横栏始终锚定底边不漂移。

## Risks / Trade-offs

- **[Risk] 多视口环境下从主屏拖往副屏时经过主屏边缘出现预览光条，可能被误以为会被强行吸回** → Mitigation：仅在松手时执行吸附，拖动过程绝不强行改变坐标；若用户松手位置已大幅越界至另一视口（窗体中心已离开主视口且不在边缘阈值内），视作跨屏移动而不吸附。
- **[Risk] `ImGui.GetIO().WantTextInput` 可能因其他插件的独立 ImGui 输入框置位而误阻止 MomoTalk 自动隐藏** → Mitigation：结合 `ImGui.IsWindowFocused(ImGuiFocusedFlags.RootAndChildWindows)` 与 `sessionState.EditingNoteFor != null` 共同判定，仅在焦点位于 MomoTalk 主窗口或其子窗口/设置弹窗时阻塞自动隐藏。
- **[Risk] 隐藏态 `SetWindowPos` 与折叠动画 `SetWindowSize` 在同一帧互相覆盖或导致闪烁** → Mitigation：统一约定 `PreDraw()` 调用顺序为先 `UpdateCollapseBeforeDraw()` 更新尺寸约束，再 `UpdateEdgeDockBeforeDraw()` 基于该帧目标尺寸计算并设置位置，避免一帧滞后造成的底边抖动。
- **[Risk] 把手/角标在极亮背景（如雪原地图）或高暗度彩蛋主题（如 `AliceAwakened`）下辨识度偏低** → Mitigation：把手与角标叠加极细内缘高光与冷藏青微阴影，并在实机验收中抽查浅色/深色主题与高亮场景表现。
- **[Risk] 游戏重载或崩溃发生在 `DockedHidden` 时，`imgui.ini` 残留屏外坐标** → Mitigation：正常关闭/卸载写回 `shownPos`；且每次窗口打开首次检测时若坐标超出主视口可见范围则自动钳位恢复。

## Migration Plan

`Configuration.EnableEdgeAutoHide` 默认为 `true`，维持 `Configuration.Version = 2` 不变，既有配置缺失该键时自动反序列化为 `true`；无 SQLite schema 或迁移变更。如需回退，直接 revert 对应提交即可，用户配置与聊天数据不受影响。
