# Tasks

## 1. 中性色阶、按钮规范与统一微交互基础设施

- [x] 1.1 更新 `src/FFXIVMomoTalk/Windows/ChatVisuals.cs` 与 `ChatVisuals.Themes.cs`：将 `Ink`、`Muted`、`Shadow`、`WindowBorder` 校准为 BA 冷藏青高对比色阶，新增 `Navy`、`ModalHeaderBg`、`ModalInsetBg`、`MenuHoverBg`、`OptionNoteBg`、`OptionNoteBorder` 及浅蓝 `ModalButton*` 常量，移除实心红 `DangerButton*` 填充；新增 `ThemeTint`、`ThemeSidebarBg`、`ThemeSelectedRowBg`、`ThemeChipBg` 与 `ThemeAccentOnLight` 派生辅助。运行 Debug 构建与 `dotnet run --file tests/Themes.cs` 确认编译零警告且既有主题反射断言全部通过。
- [x] 1.2 新增 `src/FFXIVMomoTalk/Windows/ChatVisuals.Motion.cs`（实现基于 `ImGui.GetID` 与 `TransformDrawVertices` 的轻量 `ButtonPressAnimator`、`0.95x` / `~167ms` 按压缩放与定期清理，以及 `DrawMiniSpinner` 旋转加载圆弧），并更新 `ChatVisuals.Controls.cs`：`DrawModalButton` 移除实心红底改为白底 + 警示描边 + 警示粗体动词，补齐轻阴影、淡斜向高光、按压缩放、`loading` 加载态与手型光标；`DrawProfileChatButtonVisuals` 改用当前主题主色亮底 + 白色图标并修复按下态与光标；`SkewButton` / `SkewSortOrderButton` 补手型光标、按压缩放与淡高光；`DrawToggleSwitch` 增加轨道细描边；`ContextMenuItem` / `SelectSettingsOption` 改为清爽浅蓝悬停高亮并在下拉选中项左侧加主题竖条。运行 Debug 严格构建验证通过。
- [x] 1.3 新增 `src/FFXIVMomoTalk/Windows/ChatVisuals.Steppers.cs`：抽出统一 `DrawCheckbox`（约 `16px * scale`，明确悬停、选中与上限禁用态）、统一标签 Chip 配色辅助 `GetTagChipColors`（主题淡底、强调边框、藏青字），以及紧凑整数步进器 `DrawIntStepper`（`− / 可直接键入数字框 / +`，支持 `Shift` 步进 5、自适应按钮宽度与上下限真实禁用）。运行 Debug 严格构建验证通过。

## 2. 统一 BA 融合弹窗外壳与业务弹窗改造

- [x] 2.1 新增 `src/FFXIVMomoTalk/Windows/ChatVisuals.Modals.cs`：实现 `DrawModalBackdrop`、`DrawModalCardShell`（含右下角渐淡矢量三角拼片）、`DrawModalHeaderBand`（浅灰蓝底 + 左侧渐淡三角拼片 + 居中粗体标题与短下划线 + 无外框透明底藏青关闭叉且悬停变色微缩放不画方块）、`DrawModalFooterBar`、`DrawSectionCardHeader`（`3px` 左主题竖条 + 粗体标题 + 虚线分隔）、`DrawOptionNote`（浅蓝说明条）、`DrawQuartetMotifs`（`△ × ＋ ○` 细线矢量点缀）与 `DrawEmptyCanvasBackdrop`（纯白底板 + 右下渐淡三角拼片，无网格与十字线框）。运行 Debug 严格构建验证通过。
- [x] 2.2 更新 `src/FFXIVMomoTalk/Windows/StaticModalState.cs`、`MomoTalkWindow.cs`、`MomoTalkWindow.Statics.cs`、`MomoTalkWindow.StaticFromFriends.cs`、`MomoTalkWindow.HiddenChats.cs` 与 `MomoTalkWindow.Integrations.cs`：为全部业务弹窗（创建固定队、好友多选建队、改名、解散确认、彻底删除会话确认、删除消息确认、跨大区超域传送确认）补齐 200ms 平滑入场过渡，迁移至统一 BA 融合外壳并分离固定 Header / 可独立滚动 Body / 固定 Footer，接入 `DrawCheckbox`、`DrawModalButton(..., loading: ...)` 与无实心红底危险确认按钮。运行 Debug 严格构建并验证 `340x360` 最小窗口下固定按钮布局测算无溢出。

## 3. 响应式设置弹窗与内页分组升级

- [x] 3.1 在 `src/FFXIVMomoTalk/Localization/Strings.resx` 及 `de`、`fr`、`ja`、`zh-Hans`、`zh-Hant` 全部 6 种语言同步新增设置分组标题键（`SettingsSectionAppearance`、`SettingsSectionBehavior`、`SettingsSectionTranslation`、`SettingsSectionConnection`、`SettingsSectionMessageFilter`），运行 `dotnet run --file tests/Localization.cs` 确认六语言键集与格式占位符完全一致。
- [x] 3.2 更新 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.Settings.cs`：实现响应式外壳切换（宽屏 `>= 580px` 左侧淡蓝/淡主题分类栏 + 白色选中圆角胶囊、无左侧主题竖条 + 余白足够时左下展示 `△ × ＋ ○`；窄屏 `< 580px` 自动回退顶部横排页签并隐藏 `△ × ＋ ○`），接入 `DrawModalHeaderBand` 与 `DrawModalCardShell`，核对浮动彩蛋主题悬停菜单在宽/窄双外壳下仍按 `lastSettingsCardPos` / `lastSettingsCardSize` 正确限位。运行 Debug 严格构建验证通过。
- [x] 3.3 更新 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.Settings.cs`、`SettingsInputs.cs`、`AiPromptSettings.cs`、`IntegrationSettings.cs`、`AdvancedSettings.cs`、`AboutSettings.cs` 与 `DebugSettings.cs`：将设置内页内容包入浅灰内框 + 白色圆角分组卡片（`3px` 主题左竖条标题 + 虚线分隔），支持整行点击开关切换，将 `AI Settings` 的 `Minutes` / `Max` / `Min` 升级为 `DrawIntStepper`（保留 `Min <= Max` 联动与失焦校验），`Test Connection` 接入加载指示，`Advanced` 说明采用 `DrawOptionNote`，`Integrations` 保持精简文案与无冗余说明行，同步更新各页 `Measure*` 高度计算以适配 `340x360` 滚动；确认 `DebugSettings.cs` 中 `danger: true` 按钮同步使用白底警示描边。运行 Debug 严格构建及 `dotnet run --file tests/AiReplyConfiguration.cs` 验证通过。

## 4. 主界面细节、导航、列表与轻弹窗一致性

- [x] 4.1 更新 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.cs`（`DrawLoggedOut`）、`Profiles.cs` 与 `Conversation.cs`：在未登录、未选好友、未选群组与未选会话的空白画布渲染 `DrawEmptyCanvasBackdrop`，保持已选中资料卡与聊天时间线为纯白底板。运行 Debug 严格构建验证通过。
- [x] 4.2 更新 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.Navigation.cs`：保留深色导航基底、激活底色与白色选中图标（不绘制左侧或底部高亮短线），为窄屏底栏顶缘添加细高光线，补齐手型光标与按压缩放。运行 Debug 严格构建验证通过。
- [x] 4.3 更新 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.Lists.cs`、`HiddenChats.cs`、`Timeline.cs`、`Conversation.cs` 与 `MomoTalkWindow.Collapse.cs`：拉开列表选中行与悬停行视觉区分（选中行使用 `ThemeSelectedRowBg()` + 左 `3px` 主题竖条，保留全员匹配固定队绿条与置顶行优先规则）；将 `DrawSummaryError` 原生 `ImGui.SmallButton` 替换为 `ChatVisuals.DrawCompactModalButton`；补齐顶栏按钮、窄屏返回、恢复会话、发送、AI 生成与 `DrawCenteredPillButton` 的手型光标、按压缩放及加载禁用态（含 `DrawMiniSpinner`）。运行 Debug 严格构建与 `dotnet run --file tests/TimelineAnimations.cs` 验证通过。
- [x] 4.4 更新 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.FriendTagFilter.cs`、`FriendTags.cs`、`GroupAvatar.cs` 与 `Completion.cs`：标签筛选弹窗头部改为浅蓝横带并共用 `DrawCheckbox`；统一资料卡、已选筛选条与快捷添加标签弹窗中的 Chip 为主题强调选中态（不再借用绿色）；群组头像三段切换选中块增强主题淡底高亮与边框；定型文补全浮层选中行加左侧主题竖条并给 `<` / `>` 翻页按钮补手型光标。运行 Debug 严格构建与 `dotnet run --file tests/ChatTabCompletion.cs` 验证通过。

## 5. 回归验证、变更日志与实机验收

- [x] 5.1 执行完整离线检查：`dotnet restore .\FFXIVMomoTalk.slnx --locked-mode`、`dotnet csharpier check .`、`dotnet build .\FFXIVMomoTalk.slnx --no-restore -c Debug -warnaserror`，并逐项运行 `tests/Themes.cs`、`tests/Localization.cs`、`tests/AiReplyConfiguration.cs`、`tests/ChatTabCompletion.cs`、`tests/PluginIntegrations.cs` 与 `tests/TimelineAnimations.cs`，确认全部通过。
- [x] 5.2 按 Keep a Changelog 1.1.0 同步更新 `CHANGELOG.md` 与 `CHANGELOG.zh.md` 的 `## [Unreleased]`（简述 BA 融合弹窗外壳、响应式设置侧栏、无实心红危险按钮、步进器与微交互统一等用户可感知变化），运行 `openspec validate --all --strict` 与 `git diff --check` 确认通过。
- [ ] 5.3 在国际服 Dalamud 实机验收宽屏（`840x560`）与最小窄屏（`340x360`）：检查 6 套基础主题及代表性彩蛋主题（如 `AronaTalk`、`PlanaTalk`、`AliceTalk`）下顶栏/导航激活底色与无高亮短线/弹窗 BA 亮黄短下划线/普通列表行 `u1805/momotalk` `#E1E7EC` 悬停过渡与取消选中即时清除（无左边框）/空状态右下角三角花纹（无网格十字线框）、全部设置页恒定最大高度与响应式侧栏（无左侧主题竖条）/横排回退（含简/繁中文全角 `ＡＩ`、`Integrations`、`AI Settings` 步进器边界禁用）、浮动彩蛋悬停菜单限位、固定队/删除/跨区传送弹窗固定 Footer 与无实心红确认按钮、筛选弹窗与标签 Chip、全界面手型光标/按压缩放/加载指示，以及 BA 点击/拖动动效与关闭开关即时清空，记录未实测项。

## 6. 范围修订对齐（主题融合亮黄、列表原味样式、固定最大高度、全角 `ＡＩ` 与 BA 点击动效）

- [x] 6.1 更新 `src/FFXIVMomoTalk/Windows/ChatVisuals.cs` 新增 `BaYellow`（`#FFEE00`，alpha `0.937f`），并将 `ChatVisuals.Modals.cs` 的 `DrawModalHeaderBand` 短下划线改为 `BaYellow`（主导航经实机反馈移除高亮短线，仅保留深色基底、激活底色与窄屏底栏顶缘细高光线）。
- [x] 6.2 更新 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.Lists.cs`、`MomoTalkWindow.HiddenChats.cs` 与 `ChatVisuals.Motion.cs`：移除普通选中行的左侧 `3px` 高亮边框与独立主题底色，改为默认 `#F3F7F8`、悬停平滑过渡（`~0.4s`）至 `#E1E7EC`、选中立即高亮 `#E1E7EC` 且取消选中（且未悬停）时立即清除回到 `#F3F7F8`（保留全员匹配固定队绿条、置顶行与好友纪念日既有特殊样式）。
- [x] 6.3 更新 `src/FFXIVMomoTalk/Windows/MomoTalkWindow.Settings.cs`：将 `cardHeight` 固定为 `maxCardHeight`（不再随各页自然高度动态缩放），确保在宽屏与窄屏（`340x360`）切换设置页签时弹窗高度恒定不跳动，并核对内部滚动与浮动彩蛋主题悬停菜单限位。
- [x] 6.4 更新 `src/FFXIVMomoTalk/Localization/Strings.zh-Hans.resx` 与 `Strings.zh-Hant.resx` 将 `AiSettings` 同步改为全角 `ＡＩ`（`\uFF21\uFF29`）；在全部 6 种 `Strings*.resx` 同步新增 `ShowClickEffects` 键；在 `src/FFXIVMomoTalk/Configuration.cs` 新增默认 `true` 的 `ShowClickEffects` 属性（保持 `CurrentVersion = 2`）；在设置页 `General` -> 行为分组（紧邻 `ShowIntroAnimation`）添加整行可点击的 `ShowClickEffects` 开关，关闭时立即清空残留粒子。
- [x] 6.5 新增纯托管 C# 的 `src/FFXIVMomoTalk/Windows/ChatVisuals.ClickEffects.cs`（实现 `ba-click-fx` v1.3.9 的 200ms 蓝白光盘、600ms 双旋转溶解断环、600–700ms 4 枚随机正倒三角碎片、按住拖动碎片、固定样本、并发上限与 `ImGui.GetForegroundDrawList()` 多层柔和填充近似辉光），接入 `MomoTalkWindow.cs`（仅插件可见表面响应，关闭/隐藏窗口即清空），新增离线回归测试 `tests/ClickEffects.cs`；复跑 `dotnet restore .\FFXIVMomoTalk.slnx --locked-mode`、`dotnet csharpier check .`、`dotnet build .\FFXIVMomoTalk.slnx --no-restore -c Debug -warnaserror` 及全部相关 `tests/*.cs`，同步更新 `CHANGELOG.md` / `CHANGELOG.zh.md` 并运行 `openspec validate --all --strict`。

## Workflow follow-up

- 实现完成后对比代码与本变更 `spec.md`，若无偏差则提醒运行 `/opsx:verify` 验收，并在验收通过后执行 `/opsx:archive` 归档与同步主规格。
