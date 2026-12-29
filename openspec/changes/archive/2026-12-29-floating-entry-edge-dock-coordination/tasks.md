# Tasks

## 1. 边缘停靠主动收起状态机

- [x] 1.1 在 `src/FFXIVMomoTalk/Windows/WindowEdgeDock.cs` 中新增 `TryHideIfShown()` 与主动收起覆盖标记，支持在 `DockedShown` / `Showing` 状态下平滑滑回 `DockedHidden`，在主动收起滑行期间忽略 `blocked` 与窗口内鼠标回拉拦截，并在滑入完成或显式呼出/解除停靠时正确复位状态；同步在 `tests/WindowEdgeDock.cs` 补充主动收起、带 `blocked` 暂隐不反弹、滑行中二次触发反转以及再次呼出等用例，构建 Debug 后运行 `dotnet run --file tests/WindowEdgeDock.cs` 验证全部通过。

## 2. 主窗口协同切换接口与命令对齐

- [x] 2.1 在 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.EdgeDock.cs` 与 `MomoTalkWindow.Collapse.cs` 中实现 `MainWindowToggleAction` 枚举与 `GetToggleAction()`、`HideIfDockedShown()`、`ExpandFromToggle()` 等方法（主动收起时清理输入框焦点与右键菜单/补全浮层/调色板等瞬态状态，同时保留设置弹窗与固定队弹窗状态；边缘隐藏且折叠时呼出同步展开），并更新 `src/FFXIVMomoTalk/Plugin.cs` 的 `ToggleMainWindow()` 统一按 `MainWindowToggleAction` 执行（使悬浮入口与 `/momotalk` / `/momo` 行为完全一致）；构建 Debug 确认无编译与分析告警（`dotnet build .\FFXIVMomoTalk.slnx --no-restore -c Debug -warnaserror`）。

## 3. 悬浮入口动态 Tooltip、右键关闭项与六语言本地化

- [x] 3.1 在 `src/FFXIVMomoTalk/Localization/Strings*.resx` 六份资源文件中同步新增 `FloatingEntryOpen`、`FloatingEntryClose`、`FloatingEntryExpand`、`FloatingEntryReveal`、`FloatingEntryHide` 键，运行 `dotnet run --file tests/Localization.cs` 验证六语言键完整性与占位符一致。
- [x] 3.2 在 `src/FFXIVMomoTalk/Windows/ChatVisuals.ContextMenuIcons.cs` 新增 `ContextMenuIcon.Close` 图标绘制，并更新 `src/FFXIVMomoTalk/Windows/FloatingEntryWindow.cs`：根据 `GetToggleAction()` 显示单行动态动作 Tooltip，且在主窗口已打开时于右键菜单「隐藏悬浮入口」上方显示带 `ContextMenuIcon.Close` 图标的「关闭 MomoTalk」项（点击直接关闭主窗口）；通过 Debug 构建与 `dotnet csharpier check .` 验证格式与编译。

## 4. 集成验证与变更日志

- [x] 4.1 同步更新 `CHANGELOG.md` 与 `CHANGELOG.zh.md` 的 `## [Unreleased]` 记录用户可感知的悬浮入口与边缘隐藏协同改进，执行 `dotnet csharpier check .`、`dotnet build .\FFXIVMomoTalk.slnx --no-restore -c Debug -warnaserror`、`dotnet run --file tests/WindowEdgeDock.cs`、`dotnet run --file tests/Localization.cs` 与 `openspec validate --all --strict`，确认全部通过，并列出需在游戏内实机验收的交互场景（边缘停靠呼出/收起、带弹窗暂隐恢复、横栏折叠展开、悬浮入口 Tooltip 与右键关闭）。
