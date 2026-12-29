# Proposal

## Why

当前版本的 MomoTalk 同时提供「全局可拖动悬浮入口」、「主窗口边缘磁吸自动隐藏」与「顶栏横栏折叠模式」三种窗口显隐与收拢机制，但三者之间缺乏协同：当主窗口处于边缘隐藏状态时，点击悬浮入口会将其呼出，而再次点击悬浮入口却会直接关闭主窗口而非滑回边缘隐藏；同时在横栏折叠模式下点击悬浮入口也会直接关闭窗口。此外，悬浮入口的 Tooltip 始终静态显示 `MomoTalk`，玩家无法预判下一次点击会触发打开、呼出、展开、收起还是关闭。

## What Changes

- **协同切换状态机（悬浮入口与 `/momotalk` / `/momo` 共用）**：
  - 主窗口关闭时：点击悬浮入口或执行 `/momotalk` 打开主窗口（沿用现有入场动画逻辑）。
  - 主窗口已打开且未停靠（Free）：完整展开时关闭窗口；处于横栏折叠态时展开为完整窗口并置前。
  - 主窗口已打开且已停靠边缘（Docked）：处于边缘隐藏或隐藏过渡（`DockedHidden` / `Hiding`）时呼出并滑回可见区域，若同时处于横栏折叠态则一并展开为完整窗口；处于边缘展开或展开过渡（`DockedShown` / `Showing`）时主动滑回边缘隐藏，而不是关闭窗口。
- **带弹窗主动收起至边缘**：
  - 玩家通过悬浮入口或 `/momotalk` 主动将已停靠且展开的主窗口收起至边缘时，清除聊天输入框焦点并关闭右键菜单、定型文补全浮层、调色板等瞬态浮层，同时允许保留「设置弹窗」与「固定队弹窗」状态随窗口一同暂隐至边缘，下次呼出时继续保留编辑进度。
- **悬浮入口动态 Tooltip**：
  - 保持悬浮入口图标外观与边缘把手样式不变，仅将悬浮入口的 Tooltip 改为反映下一次点击动作的单行动态文案：
    - 窗口已关闭：`打开 MomoTalk`（`Open MomoTalk`）
    - 窗口未停靠且完整展开：`关闭 MomoTalk`（`Close MomoTalk`）
    - 窗口未停靠且横栏折叠：`展开 MomoTalk`（`Expand MomoTalk`）
    - 窗口已停靠且处于隐藏/隐藏过渡：`呼出 MomoTalk`（`Show MomoTalk`）
    - 窗口已停靠且处于展开/展开过渡：`收起 MomoTalk`（`Hide MomoTalk`）
  - 同步补齐六种界面语言（`en`、`ja`、`de`、`fr`、`zh-Hans`、`zh-Hant`）的本地化键。
- **悬浮入口右键菜单补充彻底关闭入口**：
  - 当主窗口已打开时，在悬浮入口右键菜单的「隐藏悬浮入口」上方增加带图标的「关闭 MomoTalk」选项，便于玩家在边缘隐藏状态下无需先呼出窗口即可彻底关闭主窗口。

## Capabilities

### New Capabilities

（无新增独立能力，全部改动归属既有 `momotalk-ui` 能力。）

### Modified Capabilities

- `momotalk-ui`: 修改「全局可拖动悬浮入口」与「MomoTalk 窗口外壳与响应式布局」相关要求，明确悬浮入口与 `/momotalk` 在边缘停靠与横栏折叠下的协同切换语义、主动收起至边缘时保留弹窗的暂隐行为、动态动作 Tooltip 以及主窗口打开时的右键「关闭 MomoTalk」菜单项。

## Impact

- **窗口与入口控制**：`src/FFXIVMomoTalk/Plugin.cs`、`src/FFXIVMomoTalk/Windows/FloatingEntryWindow.cs`、`src/FFXIVMomoTalk/Windows/MomoTalkWindow.EdgeDock.cs`、`src/FFXIVMomoTalk/Windows/WindowEdgeDock.cs`、`src/FFXIVMomoTalk/Windows/MomoTalkWindow.Collapse.cs`、`src/FFXIVMomoTalk/Windows/ChatVisuals.ContextMenuIcons.cs`
- **本地化资源**：`src/FFXIVMomoTalk/Localization/Strings*.resx`（六语言同步新增键）
- **自动化验证**：`tests/WindowEdgeDock.cs`、`tests/Localization.cs`
- **兼容性**：不涉及持久化数据 schema 或配置文件版本变更，无需迁移。
