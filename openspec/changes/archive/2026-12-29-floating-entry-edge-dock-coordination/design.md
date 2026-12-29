# Design

## Context

参见 [proposal.md](proposal.md) 中的背景与目标。当前实现存在以下耦合点：
- `Plugin.ToggleMainWindow()` 同时服务于 `FloatingEntryWindow` 左键点击与 `/momotalk`（无参数），当前逻辑仅判断 `window.IsOpen && window.RevealIfDockedHidden()`，其余情况全部执行 `window.Toggle()`。
- `WindowEdgeDock.Update()` 在 `Hiding` 状态下，只要 `blocked` 为真（包括 `settingsOpen`、`IsStaticModalOpen`、`anyTextInput` 等）就会立刻将状态反转回 `Showing`。因此若单纯调用 `BeginSlide(Hiding)` 而不区分「自动隐藏」与「用户主动收起」，带有设置/固定队弹窗或输入焦点的窗口会被下一帧的 `blocked` 检查弹回。
- `FloatingEntryWindow` 目前只持有 `Action onToggleMain`，不感知主窗口的关闭/未停靠/停靠隐藏/停靠展开/折叠状态，Tooltip 硬编码为 `Loc.Text("AppName")`，右键菜单也只有 `HideFloatingEntry`。

## Goals / Non-Goals

**Goals:**
- 建立统一、无歧义的主窗口切换动作查询与执行入口，使悬浮入口 Tooltip、左键点击与 `/momotalk` 命令始终严格一致。
- 在 `WindowEdgeDock` 中引入「主动收起覆盖」状态，支持带设置/固定队弹窗暂隐至边缘并在下次呼出时完整恢复，同时不影响正常的自动隐藏防误触规则。
- 在六种界面语言下提供一致的单行动作 Tooltip 文案，并在悬浮入口右键菜单补充带图标的彻底关闭入口。

**Non-Goals:**
- 不改动悬浮入口 `entry.png` 的图形样式、透明度、角标或边缘把手的视觉与交互行为。
- 不引入新消息未读计数或提醒机制。
- 不改动配置文件 schema 或新增设置项。

## Decisions

### 1. 统一动作枚举 `MainWindowToggleAction` 驱动行为与 Tooltip

在 `MomoTalkWindow`（或同命名空间）定义枚举 `MainWindowToggleAction`：
- `Open`：`!IsOpen`
- `Close`：`IsOpen && !edgeDock.IsDocked && !windowCollapsed`
- `Expand`：`IsOpen && !edgeDock.IsDocked && windowCollapsed`
- `RevealFromEdge`：`IsOpen && edgeDock.IsDocked && edgeDock.State is (DockedHidden or Hiding)`
- `HideToEdge`：`IsOpen && edgeDock.IsDocked && edgeDock.State is (DockedShown or Showing)`

**理由**：由 `MomoTalkWindow.GetToggleAction()` 作为唯一真相源（Single Source of Truth），`FloatingEntryWindow` 的 Tooltip 文案与 `Plugin.ToggleMainWindow()` 的实际动作都从同一枚举派生，彻底消除「Tooltip 提示的动作与实际点击执行不一致」的风险。

**备选方案**：在 `FloatingEntryWindow` 中分别读取 `IsOpen`、`IsEdgeDockHidden`、`IsCollapsed` 拼接判断。该方案会在两处重复状态分支，后续演进容易漂移，故不采用。

### 2. `WindowEdgeDock` 主动收起与 `blocked` 的协同

在 `WindowEdgeDock` 中新增 `TryHideIfShown()` 与私有标记 `manualHideBypassBlocked`：
- 当 `State is (DockedShown or Showing)` 时，`TryHideIfShown()` 将 `manualHideBypassBlocked = true`、`AwaitingArm = false`、`UndockAfterShow = false`、`snapActive = false`，并调用 `BeginSlide(EdgeDockState.Hiding, targetProgress: 1f)`。
- 在 `EdgeDockState.Hiding` 的帧更新中：
  - 若 `manualHideBypassBlocked` 为真，则忽略 `blocked` 拦截（且在刚触发的当帧不因鼠标位置反向打断）；仅当玩家在后续帧主动将鼠标移入窗口或唤醒区（`!anyCameraButtonDown`）或调用 `TryRevealIfHidden()` / `OnExplicitReveal()` / `DisableAndReveal()` 时清除该标记并切回 `Showing`。
  - 滑入 `DockedHidden` 完成后清除 `manualHideBypassBlocked`，此后处于标准 `DockedHidden` 态（`NoInputs`），不会因 `blocked` 自动弹回；直到鼠标悬停边缘把手或再次点击悬浮入口呼出。
- 在 `MomoTalkWindow.HideIfDockedShown()` 中，调用 `edgeDock.TryHideIfShown()` 前先清理瞬态交互状态：`CommitActiveNote()`、`CloseColorPicker()`、`ResetCompletionState()`、`sessionState.ClearComposerFocus()`，并在存在打开中的 ImGui 右键菜单时不强行关闭 `settingsOpen` 与 `IsStaticModalOpen`，从而保留设置与固定队弹窗进度。
- 当 `MomoTalkWindow.Draw()` 在 `edgeDock.IsHidden` 状态下运行时，主窗口已经带 `ImGuiWindowFlags.NoInputs` 且移出视口外，设置弹窗与固定队弹窗作为窗口内自绘遮罩自然随主窗口一起不可见、不截获输入，待再次滑出后原样呈现。

**理由**：无需序列化或重建弹窗状态，改动最小且能无损保留表单草稿与滚动位置。

**备选方案**：在主动收起时关闭设置与固定队弹窗。实现更简单，但玩家在打本间隙临时收起窗口会丢失正在编辑的 AI 设置或固定队创建表单，体验较差。

### 3. `RevealIfDockedHidden()` 与横栏折叠态的联动

当 `ToggleMainWindow()` 命中 `MainWindowToggleAction.RevealFromEdge` 时：
- 调用 `window.RevealIfDockedHidden()` 触发滑出并置前；
- 若此时 `window.IsCollapsed`（即 `windowCollapsed`）为真，同步调用 `SetWindowCollapsed(false)` 执行平滑展开。
- 当命中 `MainWindowToggleAction.Expand`（未停靠且横栏折叠）时，调用 `SetWindowCollapsed(false)` 并 `BringToFront()`。
- 当命中 `MainWindowToggleAction.HideToEdge`（已停靠且展开，无论是否横栏折叠）时，调用 `HideIfDockedShown()` 滑回边缘。

**注意**：在 `DockedShown` 刚通过 `HideIfDockedShown()` 开始收起时，由于悬浮入口位于主窗口之外，鼠标此时在悬浮入口上（`!isMouseInWindow`），不会误触发 `Hiding -> Showing` 的鼠标回拉；只有在窗口滑出且悬浮入口恰好与主窗口重叠的极端情况，因为鼠标移入判定在后续帧生效，需在 `HideIfDockedShown()` 记录 `explicitHideFrame = ImGui.GetFrameCount()` 并在同帧及离开前防止悬浮入口位置紧贴边缘把手时立刻重唤（若悬浮入口未覆盖边缘唤醒区，自然不会误唤）。

### 4. 悬浮入口右键菜单与图标

- 在 `FloatingEntryWindow` 中注入 `Func<MainWindowToggleAction> getToggleAction`、`Action onToggleMain`、`Action onCloseMain`（或直接注入 `Func<MainWindowToggleAction>` 与关闭回调）。
- 当 `getToggleAction() != MainWindowToggleAction.Open`（即主窗口已打开）时，在右键菜单顶部渲染 `Close MomoTalk` 项，使用新增的 `ContextMenuIcon.Close`（简洁的居中斜叉矢量图标，与现有 `ContextMenuIcon` 线宽和配色一致），其下保留原有的 `Hide Floating Entry`（`ContextMenuIcon.Hide`）。
- 菜单宽度按本地化文案自动适配或沿用现有统一菜单样式，确保六语言下不截断。

### 5. 本地化键命名

在 `Strings.resx` 及其余 5 份 `Strings.*.resx` 同步新增 5 个键：
- `FloatingEntryOpen`：`Open MomoTalk` / `打开 MomoTalk` / `開啟 MomoTalk` / `MomoTalk を開く` / `MomoTalk öffnen` / `Ouvrir MomoTalk`
- `FloatingEntryClose`：`Close MomoTalk` / `关闭 MomoTalk` / `關閉 MomoTalk` / `MomoTalk を閉じる` / `MomoTalk schließen` / `Fermer MomoTalk`
- `FloatingEntryExpand`：`Expand MomoTalk` / `展开 MomoTalk` / `展開 MomoTalk` / `MomoTalk を展開` / `MomoTalk ausklappen` / `Déplier MomoTalk`
- `FloatingEntryReveal`：`Show MomoTalk` / `呼出 MomoTalk` / `呼出 MomoTalk` / `MomoTalk を表示` / `MomoTalk einblenden` / `Afficher MomoTalk`
- `FloatingEntryHide`：`Hide MomoTalk` / `收起 MomoTalk` / `收起 MomoTalk` / `MomoTalk をしまう` / `MomoTalk ausblenden` / `Masquer MomoTalk`

右键菜单的「关闭 MomoTalk」直接复用 `FloatingEntryClose`，避免重复键。

## Risks / Trade-offs

- **[Risk] 悬浮入口摆放在主窗口区域上方时，点击悬浮入口触发 `HideToEdge` 后，下一帧鼠标仍落在正在滑走的主窗口矩形内，可能立即触发 `Hiding -> Showing` 反弹** → Mitigation：在 `WindowEdgeDock` 的 `manualHideBypassBlocked` 生效期间，忽略 `isMouseInWindow` 回拉（仅响应边缘唤醒区悬停在隐藏完成后的唤醒，或再次显式调用 `TryRevealIfHidden` / `OnExplicitReveal`），确保点击悬浮入口收起的过程一定平滑滑完并停在 `DockedHidden`，绝不因悬浮入口与主窗口重叠而弹回。
- **[Risk] 悬浮入口紧贴已停靠的边缘把手唤醒区时，收起完成进入 `DockedHidden` 后若鼠标仍停在悬浮入口上，可能 80ms 后立刻再次唤醒** → Mitigation：当悬浮入口处于悬停状态（`FloatingEntryWindow` 捕获鼠标）时，`isMouseInWindow` 为假但 `inWakeZone` 可能为真；不过这是极端摆位，常规下鼠标移开即可，保持边缘唤醒逻辑简单可预期，不引入跨窗口强耦合状态。
- **[Risk] 正在播放开场动画或爱丽丝黑屏结局时点击悬浮入口收起至边缘** → Mitigation：`manualHideBypassBlocked` 同样允许收起，或在 `IsAliceCinematicActive` 期间保持不打断；实际场景中黑屏结局仅在点击触发且持续数秒，普通弹窗（设置/固定队）由 `manualHideBypassBlocked` 覆盖即可。
