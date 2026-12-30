# AGENTS.md

FFXIV MomoTalk 是《最终幻想 XIV》国际服的好友私聊与群聊插件，目标为 Windows x64、.NET 10 和 Dalamud API 15。游戏内用 `/momotalk` 打开聊天窗口。

## 任务入口

以下路径相对 [src/FFXIVMomoTalk/](src/FFXIVMomoTalk/)。用 `rg` 或符号搜索定位声明和调用方，按需阅读。

| 改动范围 | 代码入口 | 相关文档 |
| --- | --- | --- |
| 插件加载、命令、配置 | `Plugin.cs`、`Configuration*.cs`、`ConfigurationSaveQueue.cs` | [使用与构建](README.zh.md) |
| 好友名单、私聊与回显 | `Chat/SocialDirectory.Friends.cs`、`Chat/ChatSender.cs`、`Chat/ChatCapture.cs` | [好友私聊](openspec/specs/friend-private-chat/spec.md) |
| 频道、小队与固定队 | `Chat/SocialDirectory.*.cs`、`Chat/StaticStore.cs` | [群聊](openspec/specs/group-chat/spec.md) |
| 窗口、会话与本地化 | `Windows/MomoTalkWindow*.cs`、`Loc.cs`、`Localization/Strings*.resx` | [界面](openspec/specs/momotalk-ui/spec.md) |
| AI 回复与翻译 | `Chat/AiReplyService*.cs`、`Chat/ChatTranslationCache.cs` | [AI 请求与隐私](openspec/specs/ai-reply/spec.md) |
| Debug 演示与截图 | `Debug/DebugPromoController.cs`、`Debug/Showcase*.cs` | [演示工具](openspec/specs/debug-promo-tools/spec.md) |

实施 OpenSpec 变更时，先用 `openspec list` 定位[变更](openspec/changes/)，读取 CLI 列出的产物。按[项目配置](openspec/config.yaml)用简体中文写正文，保留英文结构标题及 `SHALL`、`MUST` 等关键字。

## 实现约定

- **先打通最小可用流程**，再逐层扩展，保持现有入口可用。修改内部接口时同步更新调用方并删除旧路径。避免临时方案、预设抽象和推测性防御代码。
- **优先复用**现有代码、平台能力和依赖。先查文档与类型，再决定是否引入能简化实现或提高可靠性的成熟库。依赖变更时同步更新 `src/FFXIVMomoTalk/packages.lock.json`。
- **按职责组织代码**，经常一起修改的成员放在一起。文件接近 600 行时评估拆分。输入输出明确、可独立维护的逻辑优先提取为独立类型。共享状态和生命周期时可用 `partial`，主文件保留构造、生命周期和共享状态，分部文件命名为 `<类型>.<职责>.cs`。
- **界面文案**通过 `Loc.Text` 或 `Loc.Format` 读取。以 `Strings.resx` 为基准，同步各语言的键和格式占位符。
- **UI 组件规范**：涉及界面布局、按钮、选择控件、弹窗、配色、圆角/斜面与交互反馈的设计或改造时，遵循 `ba-frontend-style` 技能。按该技能的蔚蓝档案（Blue Archive）设计体系与组件变体结合 Dalamud Dear ImGui 绘制能力落地，不引入 WebView，也不套用与聊天插件无关的参考游戏业务。

## 游戏线程与聊天数据

- 只在 Dalamud 框架线程读写原生游戏状态。后台任务使用独立的托管快照，将 SQLite 读写、Lodestone 查询和 AI 请求放在框架线程外执行。
- Tell 由玩家主动提交，发送前重新核验当前角色和好友关系。仅将游戏的 `TellOutgoing` 回显记为本人发出的消息，拒发或超时按失败消息处理。
- 聊天记录按登录角色隔离并保存在本机。头像查询只用 Lodestone 公开资料。玩家触发 AI 回复或翻译时，按规范选取当前会话的上下文，候选回复和译文只保留在内存中。
- AI 请求使用 HTTPS 并禁用自动重定向，仅回环地址可用 HTTP。错误预览先遮盖密钥再截断，HTTP 失败日志只记录状态码和本地错误摘要。不要将密钥或真实聊天记录提交到仓库。

## 持久化与升级

[CharacterSqliteStore](src/FFXIVMomoTalk/Chat/CharacterSqliteStore.cs) 将各库按角色存放在 `<PluginConfigDir>/characters/{ContentId:X16}/`。新增持久化数据前评估可再生性、丢失代价和 schema 变更频率。用户手工录入、长期积累或不可重建的高价值数据必须按域独立建库。可重建缓存、临时状态和低影响 UI 标记归入 `cache.sqlite3`。

| 数据库 | 数据归属 |
| --- | --- |
| `messages.sqlite3` | 聊天记录、会话摘要、拒发原因 |
| `notes.sqlite3` | 好友和群组备注 |
| `friend_profiles.sqlite3` | 好友标签与列表名颜色 |
| `group_profiles.sqlite3` | 群组列表名颜色、头像背景色、图标与图标颜色 |
| `statics.sqlite3` | 固定队配置与成员名单 |
| `discord_sync.sqlite3` | Discord Webhook 同步绑定与状态 |
| `cache.sqlite3` | 好友与频道缓存、隐藏和置顶状态、同步元数据 |

### 已发布版本

- 改动已发布的数据、配置、公开命令或接口时，明确受影响版本、读写方和调用方，在同一变更中更新 OpenSpec 契约与验收场景。确保用户能从任一受影响版本直接升级并保留原有数据和兼容用法。
- 优先扩展已有约定。移除公开命令或接口前，先提供替代入口，说明弃用和计划移除的版本。

### 迁移与失败处理

1. 在 [Migrations/](src/FFXIVMomoTalk/Migrations/) 按域和版本新增步骤，如 `Messages/V1ToV2.cs`、`Configuration/V1ToV2.cs`。保留已发布的升级路径，修正已迁移数据时新增后续步骤。
2. 配置加载器和各库初始化入口先检查版本，完成迁移后再正常读写。仅当数据确实不存在时初始化空状态。版本未知或超出支持范围时保留原文件并报错。
3. 对不可再生数据或配置执行不可逆升级前，先创建可恢复的本地备份并记录恢复步骤。SQLite 备份须取得[一致快照](https://sqlite.org/backup.html)。只重建受影响且确认可再生的缓存。
4. 每库按独立的 `PRAGMA user_version` 在后台串行升级。每步在[同一事务](https://sqlite.org/lang_transaction.html)中提交 schema、数据和版本号。配置按 `Configuration.Version` 逐版转换，完整校验后原子保存。
5. 失败时报告数据域、源版本、目标版本和失败步骤。回滚失败的事务，允许从最后提交的版本重试。版本或迁移错误仅停止受影响库的读写，其余库继续工作。

## 按改动范围验证

在仓库根目录运行命令。首次设置运行 `dotnet tool restore` 和 `dotnet husky install`。构建需要 .NET 10 SDK 和 Dalamud 开发程序集。

| 场景 | 命令或验收要求 |
| --- | --- |
| 仅文档 | 检查改动涉及的路径、链接和命令，运行 `git diff --check` |
| OpenSpec | `openspec validate --all --strict`，仅在对应验收通过后勾选任务 |
| C# 格式 | `dotnet csharpier check .`，需要格式化时运行 `dotnet csharpier format .` |
| 还原依赖 | `dotnet restore .\FFXIVMomoTalk.slnx --locked-mode` |
| 编译与分析 | 还原后运行 `dotnet build .\FFXIVMomoTalk.slnx --no-restore -c Debug -warnaserror` |
| 行为回归 | 参照 [CI](.github/workflows/lint.yml) 单独运行 [tests/](tests/) 中的相关脚本，如 `dotnet run --file tests/TellReconciliation.cs`。对加载插件 DLL 的脚本，先按文件头说明构建 Debug |
| 数据或配置迁移 | 验证全新初始化、从受影响版本直接升级、关键数据保留、失败后重试及涉及的备份恢复或回退路径 |
| 原生好友名单、实际频道收发、小队右键入口、插件加载 | 在国际服 Dalamud 实机验收，未实测的项目明确标为待验证 |
| 发布打包 | `dotnet build .\FFXIVMomoTalk.slnx -c Release`，产物为 `src/FFXIVMomoTalk/bin/Release/FFXIVMomoTalk/latest.zip` |

仅为复现已报告的回归或保护易被忽略的行为新增最小测试或支架。长日志先提取相关诊断和结果。汇报实际执行的检查及结果，说明未验证项与原因。

## OpenSpec 规范同步规则

- 禁止在未经人工确认的情况下，直接修改 `openspec/specs/` 下的主规格文件。
- 当实现阶段（`/opsx:apply`）的所有任务完成后，请对比代码改动与当前变更提案中的 `spec.md`：
  1. 如果实现与规格有偏差，列出差异点，询问我是修改代码还是更新提案中的增量规格。
  2. 如果实现完全符合规格，提醒我运行 `/opsx:verify` 进行验收，并在验收通过后执行 `/opsx:archive` 完成归档与主规格同步。
- 若本次为未走 OpenSpec 提案的临时小改动，但影响了已有功能行为，请在结束时指出受影响的 `openspec/specs/` 路径，并询问是否需要更新。

## 变更日志与提交

- 仅当修改包含**用户可感知的显著变化**时，按 [Keep a Changelog 1.1.0](https://keepachangelog.com/en/1.1.0/) 同步更新 `CHANGELOG.md` 和 `CHANGELOG.zh.md` 的 `## [Unreleased]`，并保持文末版本对比链接有效。纯重构、测试、文档、CI 或未发布功能的中间修复不写入日志。
- 分类标题：`CHANGELOG.md` 使用 `Added`、`Changed`、`Deprecated`、`Removed`、`Fixed`、`Security`；`CHANGELOG.zh.md` 对应使用 `新增`、`变更`、`弃用`、`移除`、`修复`、`安全`（不保留空分类）。
- 条目写法：发版时会转为纯文本写入 Dalamud 清单，每条用简短一句概括用户可感知的变化，省略实现细节，不使用嵌套列表或代码块。
- 破坏性变更：分别以 `**Breaking:**` 和 `**破坏性变更：**` 开头，在两份日志中说明升级、回退方法及限制。
- 提交消息：编码任务完成后，调用 `caveman-commit` 技能生成简短的 Conventional Commit 消息，不要自动执行 `git commit`。
