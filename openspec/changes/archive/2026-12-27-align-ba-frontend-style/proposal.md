# Proposal

## Why

仓库引入 `ba-frontend-style`（v3.4.0）技能后，审查现有前端发现若干视觉与交互一致性缺口：危险确认弹窗使用实心红底按钮、好友/群组资料卡圆形快捷对话按钮使用深灰蓝底且按下态与常态同色、`DrawSummaryError` 残留原生 `ImGui.SmallButton`、业务弹窗外壳缺少统一入场过渡与固定 Header/Body/Footer 分层、多处控件缺少手型光标与按压缩放反馈、窗口投影与外框基色偏紫且次要文字对比度偏低，同时宽屏设置页签拥挤、切换设置分类时弹窗高度跳动、中文字体下 `AI 配置` / `AI 設定` 页签宽度不均衡、空白画布单调、`AI Settings` 上下文窗口仅提供裸数字输入，且缺少轻快的 BA 风格点击视觉反馈。本变更旨在**完整保留 MomoTalk 原生外壳特征、原味列表交互与多角色主题体系**的前提下，系统对齐 BA 前端风格规范与交互品质。

## What Changes

- **Phase 1 — 基础控件规范、中性色阶与微交互统一**：
  - 移除实心红色危险按钮填充，解散固定队、彻底删除会话、删除消息等危险确认按钮统一改为白底 + 警示描边 + 警示粗体动词（保留二次确认）。
  - 好友与群组资料卡右下角圆形「发起对话」快捷按钮改为当前角色主题主色亮底 + 白色图标，补齐明确的悬停/按下态、手型光标与按压缩放。
  - 将 `DrawSummaryError` 中未换皮的原生 `ImGui.SmallButton` 替换为统一控件样式（`ChatVisuals.DrawCompactModalButton`）。
  - 补全全界面可点击控件的手型光标、轻快按压缩放（`~0.95x` / `~167ms`），并为耗时操作（`Test Connection`、异步保存/删除确认、时间线加载更早历史等）增加轻量加载指示；弹窗操作按钮补齐轻阴影、淡斜向高光棱面，次按钮改为通透浅蓝/白底细描边。
  - 校准中性色阶并采用**主题融合**策略：窗口投影与外框由偏紫基色 `#2D2342` 改为 BA 冷藏青 `#2D4C72`，主文字对齐 `#2D4664`，次要文字加深至 `#5A6B7C` 以提高冰灰底板可读性；主按钮、资料卡圆钮、开关、复选框、标签 Chip、分组竖条、分段切换与补全左竖条等继续跟随当前激活角色主题（含彩蛋主题覆盖色板），**弹窗标题短下划线**采用 BA 经典亮黄 `#FFEE00`（alpha ≈ `0.937`）。
  - 抽出统一复选框组件（区分悬停、选中与上限禁用态）；统一标签筛选弹窗、已选筛选条、好友资料卡与快捷添加标签弹窗中的 Chip 选中样式（不再借用绿色表示已选标签）；开关轨道增加细描边并支持整行点击切换。
  - 普通列表项回归 `https://u1805.github.io/momotalk/` 原味样式：默认 `#F3F7F8` 底色与 `#E1E7EC` 分隔线，悬停平滑过渡（`~0.4s`）至 `#E1E7EC`，选中态立即显示 `#E1E7EC` 且取消选中（且未悬停）时立即恢复 `#F3F7F8`，**不显示左侧高亮边框**（仅保留全员匹配固定队绿条、置顶行与好友纪念日既有特殊样式）；优化右键菜单、下拉选项、群组头像三段切换与定型文补全浮层的选中/悬停高亮。

- **Phase 2 — 弹窗体系、设置内页分组与导航细节升级**：
  - 建立统一的 BA 融合弹窗外壳，覆盖设置弹窗以及全部固定队创建/好友多选建队/改名/解散、彻底删除会话、删除消息与跨大区超域传送确认弹窗：浅灰蓝标题带 + 左侧矢量渐淡三角拼片 + 居中粗体标题与 BA 亮黄 `#FFEE00` 短下划线 + 右侧无外框透明底藏青关闭叉 + 内容区右下角渐淡矢量三角拼片 + 固定 Header / 独立滚动 Body / 固定 Footer + 统一约 200ms 轻快入场过渡。
  - 设置内页升级为浅灰内框 + 白色圆角分组卡片，分组标题使用左侧 `3px` 主题竖条 + 藏青粗体文字 + 底部低对比度虚线分隔；提示性说明（如高级过滤正则说明）采用浅蓝说明条；`Integrations` 页保持精简文案与无冗余说明行。
  - 宽屏左导航条与窄屏四格底栏保留 MomoTalk 深色基底、激活底色与白色选中图标（不绘制左侧/底部高亮短线；窄屏底栏顶缘保留淡青/浅白细高光线），并补齐手型光标与按压缩放反馈。

- **Phase 3 — 响应式设置侧栏、固定最大高度、全角 `ＡＩ`、空状态底纹、步进器与 BA 点击动效**：
  - 宽屏（逻辑宽度 `>= 580px`）下设置弹窗自动切换为左侧淡蓝/淡主题分类栏（白色圆角选中胶囊与粗体文字、不绘制左侧主题竖条，左下余白克制展示 `△ × ＋ ○` 细线装饰）+ 右侧浅灰内框与分组卡片；窄屏（`< 580px`，下探至 `340x360`）自动回退为顶部横排页签并隐藏 `△ × ＋ ○` 装饰。
  - 设置弹窗**恒定使用最大可用高度**（`maxCardHeight`），切换「常规」「ＡＩ」「集成」「高级」「关于」「调试」任一分类时窗口高度不再跳动，内容超出时在内部独立滚动。
  - 简体中文（`zh-Hans`）与繁体中文（`zh-Hant`）设置页的 `AiSettings` 页签文案同步改为全角 `ＡＩ`（`\uFF21\uFF29`），与其余两字全角中文页签（`常规` / `ＡＩ` / `集成` / `高级` / `关于`）保持视觉对齐。
  - 未登录、未选好友、未选群组、未选会话等空白画布仅保留纯白底板与右下角渐淡三角花纹（不绘制背景网格与交点十字）；实际资料卡与聊天时间线保持纯白阅读底板。
  - `AI Settings` 的 `Chat Context`（`Minutes` / `Max` / `Min`）升级为紧凑整数步进器（`− / 可直接键入的数字输入 / +`），在上下限真实禁用对应按钮，并保持 `Min <= Max` 约束与即时持久化。
  - 新增纯托管 C# 实现的 BA 风格鼠标点击与按住拖动动效（参考 `ba-click-fx` v1.3.9 时序与粒子模型，在 `ImGui.GetForegroundDrawList()` 绘制，不拦截输入、不抢焦点、仅作用于插件可见表面），**默认开启**，并在「常规」设置行为分组中提供 `Show Click Effects` 开关（关闭或隐藏窗口时立即清空残留粒子）。

- **Out of Scope（非目标）**：
  - 不替换 MomoTalk 角色主题主色顶栏、深色导航基底、双色气泡、6 套基础角色主题（含早濑优香）与 13 套彩蛋主题（含 `PlanaTalk`、`AliceTalk`）的原有色调设定。
  - 不替换 `momo-logo.png`、弹跳入场封面或多彩蛋动态标题，不引入 `bluearchive-logo` 生成图替换品牌区。
  - 不在聊天正文或高频列表引入全局呼吸背景或 30° 斜卡列表。
  - 不引入 WebView、原生 C++/GPU `ba-click-fx` 动态库、系统全局鼠标钩子或大体积内置 CJK 圆体包（点击动效以纯托管 C# + ImGui 前景层实现，仅作用于插件可见表面）。
  - 不升级 `Configuration.Version`（维持 `v2` 向后兼容，新增默认 `true` 的 `ShowClickEffects` 字段），不修改既有配置字段语义或任何 SQLite 数据库 schema。

## Capabilities

### New Capabilities

- 无（本次变更全部收敛于既有界面能力 `momotalk-ui`）。

### Modified Capabilities

- `momotalk-ui`: 统一 BA 融合弹窗外壳（固定 Header/Footer 与独立滚动、BA 亮黄 `#FFEE00` 标题短下划线、无外框关闭叉、几何拼片装饰与统一入场过渡）、移除实心红底危险按钮、修复资料卡圆形发起对话按钮与原生 `SmallButton`、新增统一控件规范与中性色阶/微交互反馈、采用主题融合配色（弹窗标题短下划线使用 BA 亮黄，主导航保留深色基底与选中底色、无高亮短线）、普通列表行回归 `u1805/momotalk` 原味 `#E1E7EC` 悬停/选中样式（取消选中立即清除，无左侧高亮边框）、支持设置弹窗宽屏左侧分类栏（无左侧主题竖条）/窄屏顶部页签响应式切换与恒定最大高度及分组卡片、简/繁中文 `AiSettings` 改为全角 `ＡＩ`、空白画布仅保留右下角渐淡三角花纹、`AI Settings` 紧凑整数步进器与默认开启的 BA 风格鼠标点击动效及设置开关。

## Impact

- **界面绘制与控件原语**：`src/FFXIVMomoTalk/Windows/ChatVisuals.cs`、`ChatVisuals.Themes.cs`、`ChatVisuals.Controls.cs`，新增分部文件 `ChatVisuals.Motion.cs`、`ChatVisuals.Menus.cs`、`ChatVisuals.Modals.cs`、`ChatVisuals.Steppers.cs`、`ChatVisuals.ClickEffects.cs`。
- **主窗口、导航、列表与轻弹窗**：`MomoTalkWindow.cs`、`MomoTalkWindow.Navigation.cs`、`MomoTalkWindow.Lists.cs`、`MomoTalkWindow.HiddenChats.cs`、`MomoTalkWindow.Profiles.cs`、`MomoTalkWindow.StaticDetail.cs`、`MomoTalkWindow.GroupAvatar.cs`、`MomoTalkWindow.FriendTags.cs`、`MomoTalkWindow.FriendTagFilter.cs`、`MomoTalkWindow.Timeline.cs`、`MomoTalkWindow.Conversation.cs`、`MomoTalkWindow.Completion.cs`、`MomoTalkWindow.Collapse.cs`。
- **业务弹窗与设置页**：`StaticModalState.cs`、`MomoTalkWindow.Statics.cs`、`MomoTalkWindow.StaticFromFriends.cs`、`MomoTalkWindow.Integrations.cs`、`MomoTalkWindow.Settings.cs`、`MomoTalkWindow.SettingsInputs.cs`、`MomoTalkWindow.AiPromptSettings.cs`、`MomoTalkWindow.IntegrationSettings.cs`、`MomoTalkWindow.AdvancedSettings.cs`、`MomoTalkWindow.AboutSettings.cs`、`MomoTalkWindow.DebugSettings.cs`。
- **本地化资源**：`src/FFXIVMomoTalk/Localization/Strings.resx` 及 `de`、`fr`、`ja`、`zh-Hans`、`zh-Hant` 全部 6 种语言同步新增设置分组标题键与 `ShowClickEffects` 开关键；`Strings.zh-Hans.resx` 与 `Strings.zh-Hant.resx` 的 `AiSettings` 同步改为全角 `ＡＩ`（`\uFF21\uFF29`）。
- **数据、配置与依赖**：`src/FFXIVMomoTalk/Configuration.cs` 新增默认 `true` 的 `ShowClickEffects` 布尔字段（维持 `CurrentVersion = 2` 向后兼容，无需配置迁移）；无 SQLite schema 或迁移变更、无新增 NuGet 依赖。
- **验证与实机范围**：需通过锁定还原、CSharpier、Debug 严格构建及 `tests/Themes.cs`、`tests/Localization.cs`、`tests/AiReplyConfiguration.cs`、`tests/ChatTabCompletion.cs`、`tests/PluginIntegrations.cs`、`tests/TimelineAnimations.cs`、`tests/ClickEffects.cs`；涉及的视觉效果、响应式切换、列表悬停过渡与点击动效手感需在国际服 Dalamud 实机验收。
