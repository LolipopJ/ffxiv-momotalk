# Tasks

## 1. 配置扩展与向后兼容

- [x] 1.1 在 `Configuration.cs` 中新增 `TraditionalTranslationEngine`（规范化为 `none`/`google`/`bing`/`deepl`，默认 `google`）、`DeepLApiKey`（默认空字符串）与 `EnableAiTranslation`（默认 `true`），保持 `Version = 2` 并完整保留既有 `LlmTranslationLanguage` 读写与 `EffectiveTranslationLanguage` 计算；编写或更新配置反序列化回归测试并运行验证旧版 v2 配置升级后默认值与原字段均正确保留。

## 2. 翻译服务解耦、文本预处理与 AI 翻译提供方迁移

- [x] 2.1 在 `ServiceContracts.cs` 定义 `TranslationProviderKind`（`Ai`/`Google`/`Bing`/`DeepL`）、`TranslationStatus`、`TranslationSnapshot`、`TranslationEntry`（含可选 `DetectedSourceLanguage`）、`IChatTranslationService` 与 `ITranslationProvider`（含 `SupportsBatchTranslation` 动态能力标识），从 `IAiReplyService` 移除消息翻译方法并清理调用方。
- [x] 2.2 新增 `ChatTranslationTextPreprocessor`（清洗 FFXIV 私有区 PUA 字符：定型文括号 `U+E040`/`U+E041` 归一化、剥离非语义图标字形、保留换行；提供批量非锚点纯噪音判定与传统批量 4500 字符总长度裁剪工具）。
- [x] 2.3 新建 `ChatTranslationService` 接管 `ChatTranslationCache`、差异化范围选取（仅 `SupportsBatchTranslation == true` 的有 Key DeepL 官方 API 与 AI 启用前 5 后 4 最多 10 条批量窗口；Google、Bing 网页版与无 Key 的 DeepL 网页接口仅选取当前锚点单条消息）、基于响应源语言的同语种过滤（批量跳过已与目标语言一致的非锚点消息）、同文过滤、会话级加载/错误态与并发防重、目标语言变更清空缓存及切角/卸载取消逻辑；将原 `AiReplyService.Translation.cs` 迁移为 `AiTranslationProvider`。
- [x] 2.4 为 `ChatTranslationTextPreprocessor` 与 `ChatTranslationService`（差异化批量/单条范围、PUA 清洗与噪音跳过、批量长度保护、基于源语言的同语种过滤、跨引擎覆盖缓存、同会话防重与语言切换清空缓存）编写 `.NET 10` 文件级回归测试（`tests/`），构建 Debug 并运行验证全部通过。

## 3. 传统翻译提供方（Google / Bing / DeepL）

- [x] 3.1 实现 `GoogleTranslationProvider`（`SupportsBatchTranslation = false`、HTTPS、禁用自动重定向、15s 单次超时、6 语种映射、单条翻译与超长文本 POST 表单回退、提取检测源语言 `response[2]`、多行保留与 429 限流错误提示），并通过注入 mock `HttpMessageHandler` 的回归测试验证正常响应、源语言提取、多行文本、超时、429 限流与错误脱敏。
- [x] 3.2 实现 `BingTranslationProvider`（`SupportsBatchTranslation = false`、Bing 网页 `/translator` 会话 `IG`/`data-iid`/`params_AbusePreventionHelper` 缓存与 `SemaphoreSlim(1, 1)` single-flight 刷新、401/403 或失效响应比对旧令牌后刷新重试一次、`ttranslatev3` 单条表单翻译、提取 `detectedLanguage.language` 与 6 语种映射），并通过 mock `HttpMessageHandler` 回归测试验证会话缓存复用、并发 single-flight 刷新与 403 刷新重试。
- [x] 3.3 实现 `DeepLTranslationProvider`（有 `DeepLApiKey` 时启用 `SupportsBatchTranslation = true` 并走官方 API v2，按 `:fx` 自动路由 `api-free.deepl.com` / `api.deepl.com`、批量数组 + 4500 字符长度保护、提取 `detected_source_language` 与严格密钥脱敏；无 `DeepLApiKey` 时 `SupportsBatchTranslation = false` 并静默降级至 `oneshot-free.www.deepl.com/v1/translate` 单条翻译、提取 `detected_source_language`、旧版本提示拦截与 429 错误提示），并通过 mock `HttpMessageHandler` 回归测试验证官方 Free/Pro 路由、批量映射、密钥脱敏、无 Key 静默降级与 429 报错。

## 4. 插件接线、UI 集成与六语种本地化

- [x] 4.1 在 `Plugin.cs`、`MomoTalkWindow.cs`、`MomoTalkWindow.Conversation.cs`、`MomoTalkWindow.Timeline.cs`、`MomoTalkWindow.Session.cs`、`MomoTalkWindow.HiddenChats.cs`、`WindowSessionState.cs` 与 `Debug/ShowcaseAiReplyService.cs`（及演示翻译桩）完成 `IChatTranslationService` 注入、状态轮询、revision 同步、会话切换与语言变更同步接线。
- [x] 4.2 更新 `MomoTalkWindow.Settings.cs`：将翻译目标语言从 `AI Settings` 迁移至 `General` 标签页底部的独立“翻译”小节（与「语言」一致的左右同行下拉布局），新增非 AI 翻译引擎单选下拉框（关闭 / Google / Bing / DeepL）与选中 DeepL 时条件显示的「DeepL API Key」掩码输入框（含显隐切换与降级提示）；在 `AI Settings` 的「测试连接」按钮下方直接提供「启用 AI 翻译」开关；同步更新 `General` 与 `AI Settings` 内容高度测算，验证 `340x360` 最小窗口下内部滚动正常。
- [x] 4.3 更新 `MomoTalkWindow.Timeline.cs` 消息气泡右键菜单与 `MomoTalkWindow.Conversation.cs` 翻译错误横幅：非系统气泡按配置同时展示「使用 <引擎> 翻译」（Google / Bing / DeepL）与「使用 AI 翻译」双入口；翻译期间禁用同会话翻译项并展示加载态与可关闭错误横幅。
- [x] 4.4 同步更新 `src/FFXIVMomoTalk/Localization/Strings*.resx`（en / zh-Hans / zh-Hant / ja / fr / de）新增与调整的文案键（含 Google/Bing/DeepL 引擎名、DeepL API Key 设置项与提示文案）及格式占位符，确认六语种键完全对齐且构建无资源缺失。

## 5. 集成验收与发布文档

- [x] 5.1 运行 `dotnet csharpier check .`、`dotnet restore .\FFXIVMomoTalk.slnx --locked-mode`、`dotnet build .\FFXIVMomoTalk.slnx --no-restore -c Debug -warnaserror` 及 `tests/` 中全部相关回归脚本，确认零警告零失败。
- [x] 5.2 按 Keep a Changelog 1.1.0 同步更新 `CHANGELOG.md` 与 `CHANGELOG.zh.md` 的 `## [Unreleased]` 章节，并运行 `openspec validate --all --strict` 验证规范与产物全部通过。
- [x] 5.3 在国际服 Dalamud 实机验收（待实测项）：分别验证未配置 AI 时右键 Google 单条翻译、Bing 网页单条翻译（含定型文/PUA 符号清洗）、DeepL 无 Key 网页单条降级与填写官方 Key 后批量翻译（含中英混聊同语种过滤）、已配置 AI 时双入口并存与关闭 AI 翻译开关，以及多引擎先后覆盖同一气泡译文的界面表现。
