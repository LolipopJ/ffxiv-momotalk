# debug-promo-tools Specification

## Purpose

为插件提供仅在 Debug 构建中可用的宣传文档拍摄辅助工具与隔离式 Showcase 演示模式，包括模拟 Release 外观、宽窄屏默认尺寸重置、透明圆角快捷键截图以及不干扰主业务的沙箱化多语言演示环境。

## Requirements

### Requirement: Debug 模拟 Release 模式
仅在 Debug 构建中，设置弹窗的 Debug 标签页 SHALL 提供「模拟 Release」按钮。点击后系统 MUST 关闭设置弹窗并隐藏顶栏 `DEV` 标签与设置弹窗 `Debug` 标签页（标签栏按 4 格均分，与线上 Release 布局一致），同时保留已开启的 Showcase 模式、彩蛋模拟覆盖与截图快捷键可用；关闭并重开 MomoTalk 主窗口后该模式 MUST 自动失效。

#### Scenario: 开启模拟 Release 隐藏 Debug 痕迹并保留拍图能力
- **WHEN** 开发者在 Debug 构建的 Debug 设置页点击「模拟 Release」按钮
- **THEN** 设置弹窗立即关闭，窗口顶栏不再显示 `DEV` 标签，再次打开设置弹窗时仅显示 4 个常规标签页且不显示 `Debug` 标签页，而已开启的 Showcase 模式、彩蛋时段/节日模拟与 `Ctrl + Shift + F12` 截图快捷键继续生效

#### Scenario: 关闭并重开主窗口后自动退出模拟 Release
- **WHEN** 开发者在开启「模拟 Release」后关闭 MomoTalk 主窗口并重新打开
- **THEN** 模拟 Release 状态自动失效，顶栏恢复显示 `DEV` 标签，设置弹窗恢复包含 `Debug` 标签页

#### Scenario: Release 构建不包含任何 Debug 模拟或工具入口
- **WHEN** 以 Release 配置构建并运行插件
- **THEN** 窗口顶栏、设置弹窗、快捷键监听与构建产物中均不包含模拟 Release、尺寸重置、截图工具及 Showcase 演示模式代码

### Requirement: 宽屏与窄屏默认尺寸重置
仅在 Debug 构建中，Debug 设置页 SHALL 提供「宽屏默认」（`840 × 560` 逻辑像素）与「窄屏默认」（`400 × 600` 逻辑像素）两个尺寸重置按钮。点击后若主窗口处于折叠态或折叠过渡中，系统 MUST 先即时展开窗口，再一次性应用对应逻辑尺寸并保持后续可自由拖拽缩放。

#### Scenario: 点击宽屏默认按钮恢复标准宽屏尺寸
- **WHEN** 开发者将主窗口拉成任意尺寸后在 Debug 设置页点击「宽屏默认」按钮
- **THEN** 主窗口逻辑尺寸立即重置为 `840 × 560` 并呈现左导航、中列表、右画布的宽屏布局，且仍允许后续手动调整大小

#### Scenario: 点击窄屏默认按钮切换标准窄屏尺寸
- **WHEN** 开发者在 Debug 设置页点击「窄屏默认」按钮
- **THEN** 主窗口逻辑尺寸立即重置为 `400 × 600` 并触发窄屏底部导航与单栏布局，且仍允许后续手动调整大小

#### Scenario: 折叠横栏状态下重置尺寸自动展开窗口
- **WHEN** 窗口处于折叠横栏状态时开发者通过设置弹窗点击「宽屏默认」或「窄屏默认」按钮
- **THEN** 窗口先立即取消折叠状态并按目标默认尺寸完整展开显示

### Requirement: Debug 重播开屏动画
仅在 Debug 构建中，Debug 设置页 SHALL 提供「重播开屏动画」按钮。点击后系统 MUST 关闭设置弹窗并立即从头播放一次 MomoTalk 开屏入场动画，不受「显示开屏动画」设置开关关闭状态限制。

#### Scenario: 点击重播开屏动画立即预览入场效果
- **WHEN** 开发者在 Debug 设置页点击「重播开屏动画」按钮（无论「显示开屏动画」开关是否开启）
- **THEN** 设置弹窗立即关闭，主窗口按当前主题色彩从头播放一次完整的 MomoTalk 招牌开屏动画

### Requirement: 快捷键截取透明圆角主窗口 PNG
仅在 Debug 构建且 MomoTalk 主窗口打开时，按下 `Ctrl + Shift + F12` SHALL 触发一次主窗口截图，捕获当前窗口及其内部弹窗内容并按 `10px` 逻辑圆角半径对四角外侧做抗锯齿透明裁切，以带时间戳的 PNG 文件写入插件配置目录 `screenshots/`。截图触发 MUST 避开旧完成提示以防拍入新图，Debug 设置页 SHALL 提供「打开截图目录」按钮。

#### Scenario: 按快捷键保存干净透明圆角 PNG 到本地目录
- **WHEN** MomoTalk 主窗口处于打开状态（含主界面或窗口内打开设置弹窗、右键菜单、颜色板、标签筛选等），开发者按下 `Ctrl + Shift + F12`
- **THEN** 系统自动创建 `<PluginConfigDir>/screenshots/` 目录并写入带时间戳的 32 位 RGBA PNG 文件，窗口主区域及窗口内弹出控件完整保留，四个 `10px` 圆角外侧像素透明无游戏背景残留

#### Scenario: 模拟 Release 与连拍状态下截图不含 Debug 标签与提示条
- **WHEN** 开发者在开启「模拟 Release」或刚完成一次截图并正显示完成提示期间再次按下 `Ctrl + Shift + F12`
- **THEN** 新保存的 PNG 中既不包含 `DEV` 标签，也不会把上一次截图的完成提示拍入画面；保存完成后的后续帧才短暂显示本次已保存文件名的轻提示（失败时显示错误提示）

#### Scenario: 在 Debug 设置页打开截图目录
- **WHEN** 开发者在 Debug 设置页点击「打开截图目录」按钮
- **THEN** 系统自动确保 `<PluginConfigDir>/screenshots/` 目录存在并在系统文件管理器中打开该目录

### Requirement: 隔离式 Showcase 演示模式与多语言演示数据
仅在 Debug 构建中，Debug 设置页 SHALL 提供 Showcase 演示模式开关。开启时系统 MUST 在独立沙箱中加载基于 FFXIV 冒险者人设的全功能演示数据与模拟交互。演示数据与模拟交互 MUST NOT 读写真实角色数据库、发送游戏内聊天或发起外部网络请求。真实社交同步和聊天记录服务 MUST 继续在后台运行。演示文案 MUST 覆盖英语、简体中文与繁体中文并随界面语言实时更新（其余语言回退英语）。关闭或卸载时系统 MUST 清理沙箱并无损恢复真实窗口状态。

#### Scenario: 开启 Showcase 展示全功能演示数据且零污染真实数据
- **WHEN** 开发者在 Debug 设置页开启 Showcase 演示模式
- **THEN** 窗口切换为独立 Showcase 沙箱实例并展示虚构 FFXIV 冒险者好友（含置顶、自定义标签、自定义铭牌颜色、备注及基于当前日期动态命中的当日与 3 天内好友纪念日）、全部四类群组（部队、跨服通讯贝、通讯贝、全员匹配高亮固定队及自定义群头像/配色/图标）、含连续气泡/跨天分隔/情感动作系统消息/跨语言消息的多条会话、可触发的 AI 回复建议卡片与消息译文以及 1 条已隐藏会话。加载演示数据不改变真实角色的聊天记录和游戏社交状态

#### Scenario: 演示期间继续记录真实聊天
- **WHEN** Showcase 开启期间，游戏收到一条符合正常记录条件的真实消息
- **THEN** 后台服务将消息保存到当前真实角色的聊天库，演示会话中不显示该消息，退出 Showcase 后可在真实会话中查看

#### Scenario: 在 Showcase 中交互发消息与触发 AI 回复或翻译
- **WHEN** 开发者在 Showcase 模式下于任意会话发送消息、点击 AI 回复建议按钮（含右键指定语言）或触发消息翻译、修改备注/标签/配色/隐藏恢复
- **THEN** 所有交互仅在临时沙箱内生效并实时反映在界面上，不向游戏频道发送任何指令，也不发起任何外部 LLM HTTP 请求

#### Scenario: 切换界面语言时 Showcase 演示文案按三语规则即时更新
- **WHEN** 在 Showcase 模式下将插件语言切换为 `English`、`简体中文`、`繁體中文` 或其它受支持语言（如 `日本語`）
- **THEN** Showcase 演示数据在英语、简体中文与繁体中文下即时刷新为对应语言文案（其它语言回退英语）并保留当前浏览上下文，且所有简繁中文字形均可正常渲染无缺字方块

#### Scenario: 关闭 Showcase 或卸载插件后清理沙箱并恢复真实状态
- **WHEN** 开发者在 Debug 设置页关闭 Showcase 开关，或插件执行卸载清理
- **THEN** 沙箱实例被销毁且临时沙箱目录被清理；关闭 Showcase 时原真实角色主窗口完整恢复显示且原有会话与草稿状态不受影响

### Requirement: Showcase 本地自定义头像目录与热重载
仅在 Debug 构建的 Showcase 模式下，虚拟本人与虚拟好友头像 MUST 优先按约定文件名（`self.*`、`friend-1.*` 至 `friend-8.*`）从插件配置目录 `showcase-avatars/` 读取本地图片，未放置对应文件时自动回退默认圆形剪影头像，且 MUST NOT 将头像打包进 Release 产物。Debug 设置页 SHALL 提供「打开头像目录」与「刷新头像」按钮。

#### Scenario: 放置自定义头像并刷新后立即生效
- **WHEN** 开发者在 `<PluginConfigDir>/showcase-avatars/` 放入或替换 `self.png`、`friend-1.png` 等约定命名的图片文件并在 Debug 设置页点击「刷新头像」
- **THEN** 对应虚拟角色与本人的圆形头像立即重载并展示新图片，无需重新启动或重载插件

#### Scenario: 未放置本地头像时安全回退默认剪影
- **WHEN** `<PluginConfigDir>/showcase-avatars/` 目录为空或缺少某个虚拟角色的头像文件
- **THEN** 对应角色直接显示插件默认圆形剪影头像，且不发起任何 Lodestone 网络查询

#### Scenario: 打开 Showcase 头像目录自动创建目录与命名说明
- **WHEN** 开发者在 Debug 设置页点击「打开头像目录」按钮
- **THEN** 系统自动创建 `<PluginConfigDir>/showcase-avatars/` 目录，若不存在 `README.txt` 则写入包含 `self` 与 `friend-1` 至 `friend-8` 命名规则的说明文件，并在系统文件管理器中打开该目录
