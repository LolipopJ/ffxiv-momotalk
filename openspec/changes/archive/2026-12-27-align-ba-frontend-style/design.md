# Design

## Context

动机与变更范围见 [proposal.md](proposal.md)，可验收行为契约见 [specs/momotalk-ui/spec.md](specs/momotalk-ui/spec.md)。

当前界面基于 Dalamud API 15 的 Dear ImGui 自绘层实现，主要集中在 `src/FFXIVMomoTalk/Windows/`：
- `ChatVisuals.cs`、`ChatVisuals.Themes.cs`、`ChatVisuals.Controls.cs`、`ChatVisuals.Menus.cs`、`ChatVisuals.Motion.cs`、`ChatVisuals.Modals.cs`、`ChatVisuals.Steppers.cs` 以及 `ChatVisuals.AiCards.cs`（已实现矢量三角拼片 `DrawReplyCardFrame`）。
- `MomoTalkWindow.Settings.cs`、`MomoTalkWindow.Statics.cs`、`MomoTalkWindow.Lists.cs`、`MomoTalkWindow.Profiles.cs` 与 `MomoTalkWindow.Completion.cs` 负责设置页、固定队弹窗、列表、资料卡与补全浮层绘制。
- 现有 `tests/Themes.cs` 通过反射读取 `ChatVisuals.HeaderPink`、`CoverPink`、`RailBg`、`OutgoingBubble`、`InputFocus`、`ActivePalette`、`Themes` 等公共成员，以及验证 6 套主题与 13 套彩蛋资源；`tests/Localization.cs` 校验 6 种 `.resx` 的键集与格式占位符一致性。

约束：
- 仅在框架/绘制路径使用 Dear ImGui 原生绘制原语，不引入 WebView、外部图片依赖、原生 C++/GPU `ba-click-fx` 动态库、系统全局鼠标钩子或大体积内置 CJK 字体。点击动效采用纯托管 C# 模拟并通过 `ImGui.GetForegroundDrawList()` 绘制。
- 保留 `Configuration.Version = 2` 向后兼容（新增默认 `true` 的 `ShowClickEffects` 字段，无需配置迁移）与全部 SQLite schema 不变。
- 采用**主题融合**配色：主按钮、资料卡圆钮、开关、复选框、标签 Chip、分组竖条、分段切换与补全左竖条等继续跟随当前激活角色主题（`ChatVisuals.ActivePalette`，包含彩蛋主题覆盖色板 `ActivePaletteOverride`）；弹窗标题短下划线采用 BA 经典亮黄 `BaYellow`（`#FFEE00`，alpha ≈ `0.937`）；中性结构层统一对齐 BA 冷藏青/浅蓝体系。
- 新增与拆分的绘制代码遵循 `AGENTS.md` 按职责拆为独立分部文件（`ChatVisuals.<职责>.cs`）。

## Goals / Non-Goals

**Goals:**
- 以最少的文件耦合集中收敛 BA 融合视觉 token、弹窗外壳、按压微动效、加载指示、复选框、标签 Chip 与紧凑步进器到 `ChatVisuals.*` 原语层。
- 保持 6 套基础角色主题与 13 套彩蛋主题（含高暗度彩蛋）零额外色板字段即可协调适配。
- 将所有业务弹窗与设置弹窗统一为固定 Header / 可滚动 Body / 固定 Footer 结构，确保 `340x360` 最小窗口下所有按钮与控件可达。
- 宽屏（逻辑宽度 `≥ 580px`）设置弹窗切换为左侧分类栏 + 分组卡片，窄屏（`< 580px`）平滑回退顶部横排页签。
- 不破坏现有反射测试与六语言本地化一致性。

**Non-Goals:**
- 不重构 `MomoTalkWindow` 的业务状态机、异步 store 同步、定型文原子编辑或 AI/翻译服务逻辑。
- 不对 `MomoTalkWindow.Settings.cs` 做超出本次职责所需的全面解耦（仅迁移外壳/分组卡并保持接口清晰）。
- 不更改 `openspec/specs/` 下的主规格文件。

## Decisions

### Decision 1: BA 冷藏青中性色阶与主题融合策略（角色主题 + BA 亮黄）
- **方案**：在 `ChatVisuals.cs` 中校准中性色常量、新增 BA 经典亮黄强调色并移除实心红危险按钮填充：
  - `BaYellow`: 新增 `#FFEE00 (0.937f)`（BA 经典亮黄强调色，仅用于**弹窗标题短下划线**）。
  - `Ink`: `#2A323E` → `#2D4664`（BA 藏青正文/标题墨色）
  - `Navy`: 新增 `#2D4C72`（BA 深蓝结构色）
  - `Muted`: `#87929E` → `#5A6B7C`（提升在 `#F3F7F8` 冰灰底上的可读对比度，达到 >4.5:1）
  - `Shadow`: `#2D2342 (0.16f)` → `#2D4C72 (0.16f)`（去紫偏冷藏青）
  - `WindowBorder`: `#2D2342 (0.20f)` → `#2D4C72 (0.20f)`（去紫偏冷藏青）
  - `ModalHeaderBg`: 新增 `#EEF3F4`
  - `ModalInsetBg`: 新增 `#EFF3F5`
  - `ModalButtonBg` / `Hover` / `Active`: `#EAF4FF` / `#D8EEFD` / `#C4E4FA`（由偏灰改为 BA 通透浅蓝）
  - `ModalButtonBorder` / `HoverBorder`: `#B9D4E6` / `#8FB8D6`
  - `MenuHoverBg`: 新增 `#E3F3FC`（菜单、下拉轻量悬停高亮）
  - `OptionNoteBg` / `OptionNoteBorder`: 新增 `#E8F6FE` / `#B9DCEE`
  - `ListBg` / `Divider` / `ListHover`: 保持 `#F3F7F8` / `#E1E7EC` / `#E1E7EC`，与 `https://u1805.github.io/momotalk/` 一致。
  - 删除 `DangerButton`、`DangerButtonHover`、`DangerButtonActive`（不再作为实心红填充）。`DrawModalButton(..., danger: true)` 统一走白底 + `AlertText` 描边 + 警示粗体文字 + 悬停 `DangerHoverBg`。
- **主题派生辅助**（保留 `MomoThemePalette` 现有构造签名不变）：
  - `ThemeTint(float t)`：`Vector4.Lerp(White, ActivePalette.Accent, t)`，用于弹窗淡主题侧栏、Chip 选中底等。
  - `ThemeSidebarBg()`：基于 `ModalButtonBg`（`#EAF4FF`）与 `ActivePalette.Accent` 微混（例如 `Lerp(ModalButtonBg, ActivePalette.Accent, 0.08f)`），兼顾 BA 浅蓝侧栏气质与角色主题协调。
  - `ThemeChipBg()`：`Lerp(White, ActivePalette.Accent, 0.14f)`。
  - `ThemeAccentOnLight()`：当 `ActivePalette.Accent` 相对亮度过高（如偏浅粉/亮黄）时适度与 `Ink` 或 `ActivePalette.AccentActive` 混合，确保用于分组左竖条、设置侧栏选中竖条、圆形快捷对话按钮及已选文字时在浅底/白图标上仍有清晰对比度。
  - 注：主按钮、资料卡圆钮、开关、复选框、标签 Chip、设置分组左竖条、群组头像三段切换与补全左竖条仍跟随角色主题；**仅**弹窗标题短下划线采用 `BaYellow`。普通列表行不使用 `ThemeSelectedRowBg()` 或左侧 `3px` 竖条，而是按 `u1805/momotalk` 使用 `ListHover`（`#E1E7EC`；悬停平滑过渡，选中立即切换、取消选中立即清除）。
- **备选方案与取舍**：曾考虑给 `MomoThemePalette` 新增 5–6 个硬编码字段覆盖 6 套主题与 4 套彩蛋色板。放弃原因：维护成本高、易遗漏彩蛋覆盖且容易破坏视觉统一；通过现有 `Accent` / `AccentActive` 派生即可零字段变更覆盖全部 19 种主题组合。

### Decision 2: 轻量按压缩放与加载微动画（新增 `Windows/ChatVisuals.Motion.cs`）
- **方案**：
  - 将微交互动效从 `ChatVisuals.Controls.cs`（已 675 行）拆出为 `Windows/ChatVisuals.Motion.cs`。
  - 实现轻量 `ButtonPressAnimator`（静态状态字典，以 `uint id = ImGui.GetID(idStr)` 为键，记录 `float Scale` 与 `int LastFrame`）：
    - `active == true` 时按 `~167ms` 速率向 `0.95f` 缓动；释放时按相同或略快速率回弹至 `1.0f`。
    - 每 600 帧清理超过 600 帧未访问且已回到 `1.0f` 的记录，防止长期运行残留。
    - 结合既有 `ChatVisuals.TransformDrawVertices(draw, vtxStart, center, Vector2.Zero, pressScale, 1f)` 实现零布局抖动的原地居中缩放。
    - 若目标为 `SkewButton` / `SkewSortOrderButton` / `DrawProfileChatButton` / 导航项 / 顶栏按钮，统一包裹 `vtxStart` → 绘制 → `TransformDrawVertices`，并在可用态自动设置 `ImGuiMouseCursor.Hand`。
  - 实现 `DrawMiniSpinner(ImDrawListPtr draw, Vector2 center, float radius, uint col, float timeSeconds, float thickness)`：使用 `PathArcTo` 绘制旋转圆弧（~240° 扫角，1.15 rad/s × 2π 或 0.8s/圈），用于 `DrawModalButton(..., loading: true)`（文字左移留出小圆弧或居中替换/并排显示，确保不裁切长译文）与 `DrawCenteredPillButton`（时间线加载更早历史）。
- **备选方案与取舍**：鼠标点击/拖动粒子动效单独拆分为纯托管 C# 的 `Windows/ChatVisuals.ClickEffects.cs`（见 Decision 6），不引入原生 C++/GPU 渲染钩子或全局鼠标钩子。

### Decision 3: 统一 BA 融合弹窗外壳与几何装饰（新增 `Windows/ChatVisuals.Modals.cs`）
- **方案**：新建 `Windows/ChatVisuals.Modals.cs` 集中提供：
  - `DrawModalBackdrop(draw, winPos, winSize, rounding, alpha)`
  - `DrawModalCardShell(draw, cardPos, cardSize, rounding, scale, alpha)`：阴影 + 白底/浅灰内框底 + 右下角 `DrawFadingCornerTriangles(..., bottomRight: true)` + 细外框。
  - `DrawModalHeaderBand(draw, cardPos, width, height, title, closeId, closeEnabled, scale, fontScale, alpha, out bool closeHovered, out bool closeClicked)`：
    - 背景 `ModalHeaderBg`（`#EEF3F4`）圆角仅上沿；
    - 左侧 `DrawFadingCornerTriangles(..., bottomRight: false)`（复用 `ChatVisuals.AiCards.cs` 的三角拼片思路，低透明度渐淡，不铺满正文）；
    - 标题居中 `AddBoldText`（`Ink`），下方居中绘制 `36f * uiScale × 3f * uiScale` 的 BA 亮黄 `BaYellow`（`#FFEE00`）圆角短线；
    - 右侧无外框透明底藏青（`Ink`）关闭叉，点击热区 `34f * uiScale`，悬停不绘制背景方块，改为颜色切换至 `ThemeAccentOnLight()` 并放大至 `1.10x`（按下 `0.95x`），附手型光标。
  - `DrawModalFooterBar(draw, pos, width, height, rounding, scale, alpha)`：顶部细分隔线 + 浅灰底圆角仅下沿，承载固定操作按钮。
  - `DrawSectionCardHeader(draw, pos, width, title, fontSize, scale, alpha)`：左侧 `3px` 主题圆角竖条 + 藏青粗体标题 + 底部低对比度虚线分隔（分段短线段 `AddLine` 实现）。
  - `DrawOptionNote(draw, pos, width, text, fontSize, scale, alpha)`：浅蓝圆角提示条（`OptionNoteBg` 底 + `OptionNoteBorder` 边 + `Ink`/`Muted` 正文）。
  - `DrawQuartetMotifs(draw, origin, width, height, scale, alpha)`：低对比度细线矢量绘制 `△ × ＋ ○` 四个小图案（宽约 `56f * scale`，透明度 `~0.45–0.55`），仅用于宽屏设置侧栏左下角余白，不接收鼠标输入。
  - `DrawEmptyCanvasBackdrop(draw, pos, size, scale, bottomCorners)`：纯白底 + 右下角淡几何三角拼片（不绘制背景网格线或交点十字，静态、无呼吸动画，不拦截输入）。
- **业务弹窗统一入场与固定 Footer**：
  - 在 `StaticModal` 基类或 `MomoTalkWindow` 维护 `staticModalAnim`（200ms smoothstep，`0.96 -> 1.0` 缩放 + `8px -> 0` 上浮，与 `settingsAnim` 对齐）；关闭时或无动画需求时及时复位。
  - 所有 `StaticModal`（创建固定队、好友多选建队、改名、解散、删除会话、删除消息、跨区传送）全部改为：`HeaderBand`（固定）→ `ImRaii.Child("##static-modal-body", bodySize, ...)`（可独立滚动，含 `ModalInsetBg` 背景衬托或内容卡片）→ `FooterBar`（固定 Cancel + Confirm 按钮）。确保在 `340x360` 下无论正文/错误横幅多长，标题与按钮始终固定可见且正文可滚动。
- **备选方案与取舍**：相比引入 PNG 九宫格贴图（`Popup_Img_Deco_1/2.png`、`Common_Top_Menu_Bg.png`），直接复用矢量 `AddTriangleFilled` 渐淡拼片实现零包体增长、任意 DPI 清晰且天然跟随角色主题色与透明度过渡。

### Decision 4: 响应式设置窗口外壳（宽屏侧栏 / 窄屏横排页签、恒定最大高度与全角 `ＡＩ`）
- **方案**：
  - 阈值：`SettingsSidebarThreshold = 580f`（逻辑宽度，`winSize.X >= SettingsSidebarThreshold * scale`）。
  - **恒定最大高度**：`cardHeight = maxCardHeight`（`MathF.Max(240f * scale, winSize.Y - 28f * scale) * cardScale`），不再按各页自然高度 `MathF.Min(headerHeight + tabBarHeight + naturalBodyHeight, maxCardHeight)` 动态伸缩，彻底消除在 `General` / `ＡＩ` / `Integrations` / `Advanced` / `About` / `Debug` 间切换时的高度跳动；`naturalBodyHeight` 仍用于内部 `ImRaii.Child` 滚动视口高度计算。
  - **宽屏模式**：
    - 弹窗宽度：`MathF.Min(590f * scale, MathF.Max(460f * scale, winSize.X - 32f * scale)) * cardScale`。
    - Body 分为两栏：左侧分类栏宽 `138f * uiScale`（背景 `ThemeSidebarBg()`，底部圆角左下，右缘细分隔线），每项高 `40f * uiScale`；选中项使用白色圆角胶囊 + 粗体 `Ink`（不绘制左侧主题竖条）；未选中项透明底 + 悬停微亮 + `Muted` 偏深藏青文字；当分类栏剩余高度 `>= 36f * uiScale` 时在底部居中偏左绘制 `DrawQuartetMotifs`。
    - 右侧内容区背景 `ModalInsetBg`（`#EFF3F5`），内边距 `10f * uiScale`，内部 `ImRaii.Child` 滚动展示白色圆角分组卡片（`White` 底 + `InputBorder` 极细边框 + `8f * uiScale` 圆角）。
  - **窄屏模式（含 `340x360`）**：
    - 弹窗宽度：`MathF.Min(440f * scale, MathF.Max(280f * scale, winSize.X - 32f * scale)) * cardScale`。
    - 自动回退为顶部横排页签条（高度 `38f * uiScale`，选中项主题下划线 + 粗体 `Ink`），隐藏左侧栏与 `△ × ＋ ○`。
    - 内容区仍采用 `ModalInsetBg` + 白色圆角分组卡片，垂直滚动高度测量函数同步计入卡片内边距与组间距，确保 `340x360` 下全部控件完整可达。
  - **本地化更新**（6 种语言 `Strings*.resx` 同步）：
    - 已新增分组标题键：`SettingsSectionAppearance`、`SettingsSectionBehavior`、`SettingsSectionTranslation`、`SettingsSectionConnection`、`SettingsSectionMessageFilter`。
    - 新增开关键：`ShowClickEffects`（用于 `General` -> `SettingsSectionBehavior`，紧邻 `ShowIntroAnimation`）。
    - `Strings.zh-Hans.resx` 与 `Strings.zh-Hant.resx` 中 `AiSettings` 同步改为全角 `ＡＩ`（`\uFF21\uFF29`）；由于 `Loc.ChineseGlyphs()` 自动收集 `zh-Hans` / `zh-Hant` 中所有码位 `>= '\u3000'` 的字符喂给 CJK 字体图集，`Ａ` 与 `Ｉ` 会自动纳入而无需修改字体加载代码。
    - 注：`Integrations` 继续仅使用现有 `IntegrationGroupBuiltIn`、`IntegrationGroupThirdParty`、`IntegrationGroupOther` 三个分组键，严守极简文案规则，不添加说明行或冗余副标签。
  - **浮动彩蛋悬停菜单**：`DrawThemeSetting` 仍记录按钮 `btnPos` / `btnMax`，`DrawFloatingThemeEasterEggMenu` 依据更新后的 `lastSettingsCardPos` / `lastSettingsCardSize` 计算弹出与翻转位置，自动适配宽/窄双外壳。

### Decision 5: 统一选择控件、紧凑整数步进器与界面细节打磨
- **新增 `Windows/ChatVisuals.Steppers.cs`**（避免继续膨胀 `ChatVisuals.Controls.cs`）：
  - `DrawCheckbox(draw, pos, boxSize, isChecked, hovered, disabled, scale, alpha)`：统一 `16f * scale` 圆角方框，选中态填充当前主题强调色 + 白色对勾；未选中态白底 + `BadgeBorder` 描边；禁用态明显降饱和度/浅灰底，与未选中明确区分。供 `StaticFromFriends.cs` 与 `FriendTagFilter.cs` 共用。
  - `DrawTagChip`（或统一颜色辅助 `GetTagChipColors(selected, hovered)`）：未选中白底 + `BadgeBorder` + `BadgeText`；选中 `ThemeChipBg()` + 主题强调边框 + `Ink` 文字。统一替换 `FriendTags.cs`（含快捷选择中原本借用 `MatchSuccessBg` 的已分配标签）与 `FriendTagFilter.cs`（已选筛选条）。
  - `DrawIntStepper(draw, id, pos, width, height, ref int value, int min, int max, string tooltip, float uiScale, float alpha, bool interactive, out bool deactivatedAfterEdit)`：
    - 布局：`[ − ]`（宽 `height`）+ 中间数字输入框（白底，允许直接键入 `%d`，沿用既有 `pendingContext*` 失焦校验逻辑）+ `[ + ]`（宽 `height`），间距 `2–3px * uiScale`。
    - 步长：默认 `1`，按住 `Shift` 点击为 `5`；点击后夹紧至 `[min, max]` 并立即返回 `changed = true`（`Minutes` / `Max` / `Min` 延续既有 `Min <= Max` 联动与即时保存逻辑）。
    - `value <= min` 时真实禁用 `−` 按钮，`value >= max` 时真实禁用 `+` 按钮（低对比灰底、无手型光标）。
    - 在窄屏 `340x360` 下 3 列均分时若单列较窄，步进按钮宽度可自适应缩至 `MathF.Min(height, MathF.Max(20f * uiScale, width * 0.28f))`，保证中间数字区始终可读（≥2 位数）。
- **其他控件细节**：
  - `DrawToggleSwitch`：轨道增加 `1px` 细描边（关闭态 `BadgeBorder`，开启态 `ThemeAccentOnLight` 混合）；`DrawSettingToggleRow` 与 `IntegrationSettings` 的开关行允许点击左侧文字标签区域触发切换（与开关按钮热区合并或联动）。
  - `DrawProfileChatButtonVisuals`：底色由 `RailBg` 改为 `HeaderPink`（主题主色亮底），悬停 `HeaderPinkHover`，按下 `HeaderPinkActive`，图标纯白，补齐手型光标与按压缩放。
  - `DrawListRow` / `DrawHiddenChatRow`：遵循 `https://u1805.github.io/momotalk/` 原味样式，默认 `#F3F7F8`（`ListBg`）与 `#E1E7EC`（`Divider`）分隔线；普通列表行的悬停态按行 ID 平滑过渡（`~0.4s`）至 `#E1E7EC`（`ListHover`），选中态立即高亮为 `#E1E7EC`，从选中态变为非选中态且未悬停时**立即清除选中色**回到 `#F3F7F8`（若仍悬停则无缝交接给悬停态），**移除左侧 `3px` 高亮边框与独立主题底色**；全员匹配固定队绿条、置顶行与好友纪念日分区保持既有优先规则与特殊样式。
  - `Navigation.cs`：保留 `RailBg` 深底、`RailActive` 激活底色与白色选中图标（不绘制左侧/底部选中短指示条；窄屏底栏顶缘保留 `1px` 淡青/浅白高光线），补齐手型光标与按压缩放。
  - `Completion.cs`：选中行背景改用 `ThemeSelectedRowBg()` / `MenuHoverBg` 并加左侧 `2.5px` 主题竖条；`<`/`>` 翻页按钮补手型光标与悬停色。
  - `GroupAvatar.cs`：三段切换栏选中块改为 `ThemeChipBg()` + 主题强调边框（或底部细强调条），高于未选中态对比。
  - `ContextMenuItem` / `SelectSettingsOption`：悬停背景改为 `MenuHoverBg`；`SelectSettingsOption` 当前选中项左侧加 `2.5px` 主题竖条。
  - `DrawSummaryError`（`Lists.cs`）：将原生 `ImGui.SmallButton` 替换为 `ChatVisuals.DrawCompactModalButton`。

### Decision 6: 纯托管 C# BA 点击动效与配置兼容（新增 `Windows/ChatVisuals.ClickEffects.cs`）
- **方案**：
  - 参考 `ba-frontend-style` 的 `ba-click-fx` v1.3.9 时序与粒子模型，将核心仿真逻辑与 ImGui 绘制解耦：
    - **中心蓝白光盘（Circle）**：寿命 `200ms`，快速扩张（`0.326 → 0.716 @ 21.4% → 1.0`），色相由白向亮蓝 `#4CA7FF` 过渡并平滑淡出。
    - **双旋转溶解断环（Ring × 2）**：寿命 `600ms`，两个独立随机初始角度与转速的弧段溶解圆环（非整圆实线），扩张曲线 `0.42 → 0.716 → 1.0`。
    - **随机三角碎片（Triangle × 4）**：寿命 `600–700ms`，在圆周上随机生成角度并赋予独立随机速度方向与正/倒三角朝向，尺寸在 `15.45%` 附近达到峰值后收缩，配合错峰透明度闪烁消散。
    - **按住拖动轨迹碎片**：左键按住并移动时按位移（`rateOverDistance`）发射短寿命（`200–400ms`）小碎片。
    - **确定性与资源上限**：每次点击固定采样随机参数（不每帧重随）；设置并发上限（如最多 24 个点击爆发 / 36 个拖动碎片），超额时淘汰最老实例。
  - **渲染边界与输入安全**：
    - 仅在 MomoTalk 可见窗口/弹窗区域内响应左键点击与按住拖动，不使用系统全局鼠标钩子，不拦截任何 ImGui 输入、不抢夺焦点。
    - 通过 `ImGui.GetForegroundDrawList()` 以多层柔和径向圆/弧/三角填充近似辉光效果（显式记录其为 2D Dear ImGui 绘制近似，不同于 WebGL2/D3D11 全屏 Bloom 着色器）。
    - 关闭 `ShowClickEffects` 开关或主窗口关闭/隐藏时立即调用清空方法丢弃所有在途粒子。
  - **配置兼容性**：在 `Configuration.cs` 新增 `public bool ShowClickEffects { get; set; } = true;`，保持 `CurrentVersion = 2` 不变（既有 v2 JSON 缺少该键时反序列化默认为 `true`，无需配置迁移）。
  - **离线测试**：仿真核心不依赖原生 Dalamud / ImGui 指针，通过 `tests/ClickEffects.cs` 验证寿命推进、并发上限、拖动距离发射、禁用/隐藏清空与 `Configuration.ShowClickEffects` 默认值。
- **备选方案与取舍**：曾评估引入 `ba-click-fx` 原生 C++20 / D3D11 SDK DLL，放弃原因：会破坏纯 `dotnet build` / Dalamud 插件分发简洁性并引入 CMake 工具链与跨平台维护成本。

## Risks / Trade-offs

- **[Risk] `340x360` 最小窗口下设置页分组卡片高度测算偏差导致内容裁切或底部留白异常** → Mitigation：为每个设置标签页保持统一的 `Measure*` 与 `Draw*` 共用卡片内边距常量；并在实现时逐个验证 `General`（含 DeepL 密钥展开与保留天数为 0 提示）、`AI Settings`（含多组自定义示例）、`Integrations`（展开全部子开关）、`Advanced`（含双正则报错横幅）、`About` 与 `Debug` 高度。
- **[Risk] 暗色或高饱和彩蛋主题（如 `AliceAwakened`、`Chroma`、`Yuuka`）下派生浅底/强调色对比度不足** → Mitigation：统一通过 `ThemeAccentOnLight()` 与相对亮度检查处理浅底强调文字/短线与亮底白图标的对比度；实机验收重点抽查 `momoi`、`aris`、`yuuka`、`arona`、`plana` 与 `alice`。
- **[Risk] `ButtonPressAnimator` 在高频列表或窗口关闭时残留或产生微抖** → Mitigation：仅对独立按钮、圆钮、导航项与斜切按钮启用按压缩放，不对整行列表项缩放；使用 `ImGui.GetID` 键控并在帧计数周期内淘汰过期项。
- **[Risk] `AI Settings` 三列步进器在 `340x360` 下宽度偏紧（约 85–90px/列）** → Mitigation：步进按钮宽度随列宽自适应收缩，同时保证至少 2–3 位数字清晰展示；若极窄宽度仍显拥挤，可在步进器内略减水平内边距。
- **[Risk] 点击动效在高频连点或长期挂机时残留/影响帧率** → Mitigation：限制并发实例上限（24 次点击 / 36 枚拖动碎片），使用固定随机样本并在开关关闭或窗口隐藏/关闭时立即清空粒子列表。
- **[Risk] 2D ImGui 前景多层填充与 WebGL2/D3D11 Bloom 光晕观感有差异** → Mitigation：通过精调透明层叠、半径曲线与蓝白配色逼近 `ba-click-fx` v1.3.9 节奏，并在实机验收中微调亮度与尺寸比例。

## Migration Plan

`Configuration.ShowClickEffects` 默认值为 `true`，保持 `Configuration.Version = 2` 不变，既有 v2 JSON 配置缺失该键时自动反序列化为 `true`；无 SQLite schema 或迁移变更。如需回退，直接 revert 对应提交即可，用户配置与历史记录完全兼容。
