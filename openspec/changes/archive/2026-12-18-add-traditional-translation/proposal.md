# Proposal

## Why

当前 MomoTalk 的聊天消息翻译强绑定于 OpenAI 兼容 LLM 配置，普通玩家必须自行准备接口端点、API 密钥与模型名称才能使用翻译，上手门槛过高。接入传统翻译服务并与现有 AI 翻译解耦共存，同时针对 FFXIV 游戏聊天符号与多语种混聊场景做预处理与过滤，可让新老玩家在 MomoTalk 主窗口内开箱即用，并允许已配置 AI 的用户按需关闭 AI 翻译以节省 token。

## What Changes

- 新增独立消息翻译服务 `IChatTranslationService` / `ChatTranslationService` 与统一提供方接口 `ITranslationProvider`，将聊天消息翻译职责从 `AiReplyService` 解耦。
- 接入三个传统翻译提供方：**Google 翻译**（默认启用、免 Key 单条）、**Bing 翻译**（免 Key 网页 `ttranslatev3` 单条 + 会话令牌 single-flight 刷新）与 **DeepL 翻译**（配置 `DeepLApiKey` 时走官方 API v2 原生批量并自动识别 `:fx` 免费端点；未配置密钥时静默降级至免 Key `oneshot` 网页接口执行单条翻译），并保留 **AI 翻译** 作为提供方之一（`AiTranslationProvider`），复用现有 LLM 配置与错误脱敏规则。
- 差异化批量/单条翻译范围与共享缓存：仅对当前模式下支持原生批量的提供方（**配置了 API Key 的 DeepL 官方 API** 以及 **AI 翻译**）启用「选中消息 + 前 5 条 + 后 4 条（最多 10 条非系统/非失败消息）」上下文窗口批量翻译，并对传统批量请求实施总字符长度保护；**Google 翻译**、**Bing 网页翻译**与**未配置 API Key 的 DeepL 网页接口**仅执行**单条翻译**（一次只翻译选中的单条锚点消息，不附带相邻消息）。所有引擎共享内存缓存 `ChatTranslationCache`（单角色 1000 条上限），后一次译文覆盖同条消息既有缓存。
- FFXIV 聊天文本预处理与基于源语言的同语种过滤：送翻前清洗 FFXIV 私有区（PUA）游戏符号（处理定型文括号、剥离非语义图标字形）并在批量窗口中跳过非锚点纯噪音消息；利用 Google、Bing、DeepL 响应返回的检测源语言代码，在批量翻译中跳过已与目标语言一致的非锚点消息，结合同文过滤避免重复展示译文。
- 升级消息气泡右键菜单：支持非 AI 翻译与 AI 翻译双入口并存——启用非 AI 引擎时显示「使用 Google/Bing/DeepL 翻译」，配置了 AI 且未手动关闭 AI 翻译开关时显示「使用 AI 翻译」。所有翻译交互与结果均收纳在 MomoTalk 主窗口中，不集成至游戏原生聊天框，也暂不做主窗口输入区“发前译写”。
- 调整设置弹窗结构：将「翻译目标语言」从 `AI Settings` 迁移至 `General`（「常规」）标签页的独立“翻译”小节，新增「翻译引擎」单选下拉框（关闭 / Google / Bing / DeepL，默认 Google）及选中 DeepL 时展示的可选「DeepL API Key」掩码输入框（留空自动降级网页接口）；并在 `AI Settings`（「AI 配置」）标签页的「测试连接」按钮下方新增「启用 AI 翻译」开关（默认开启，可手动关闭以节省 AI token）。
- 配置向后兼容：沿用 `Configuration` v2，保留既有 `LlmTranslationLanguage` 持久化键名以无缝兼容已发布配置，新增 `TraditionalTranslationEngine`（默认 `google`）、`DeepLApiKey`（默认空字符串）与 `EnableAiTranslation`（默认 `true`），不破坏现有配置升级路径。

## Capabilities

### New Capabilities
- `chat-translation`: 独立于 AI 回复的多引擎聊天消息翻译能力，涵盖 Google、Bing（网页 `ttranslatev3`）、DeepL（官方 API + 无 Key `oneshot` 网页静默降级）传统翻译与兼容的 AI 翻译提供方、差异化批量/单条翻译范围、DeepL 官方 API 批量总字符长度保护、FFXIV 聊天文本预处理、基于响应源语言的同语种过滤、共享内存译文缓存、按会话隔离的在途状态管理及配置兼容约束。

### Modified Capabilities
- `ai-reply`: 将聊天消息翻译能力、翻译目标语言配置与译文内存缓存从 `ai-reply` 规范中解耦移交至 `chat-translation`，`ai-reply` 聚焦 OpenAI 兼容 LLM 配置、风格预设、连通性测试与 AI 回复生成，并为 `AiTranslationProvider` 提供复用的请求与错误脱敏基础设施。
- `momotalk-ui`: 更新聊天气泡右键菜单以支持非 AI 翻译与 AI 翻译双入口并存（显示具体引擎名称并受开关控制），将翻译目标语言、非 AI 翻译引擎单选与 DeepL 可选 API Key 整合至 `General`（「常规」）设置标签页的翻译小节，并在 `AI Settings`（「AI 配置」）的「测试连接」按钮下方提供「启用 AI 翻译」开关。

## Impact

- **核心服务与契约**：`src/FFXIVMomoTalk/Chat/ServiceContracts.cs`、`AiReplyService.cs`、`AiReplyService.Translation.cs`、`ChatTranslationCache.cs`，新增 `ChatTranslationService`、`ChatTranslationTextPreprocessor` 及 `Google`/`Bing`/`DeepL`/`Ai` 翻译提供方实现。
- **配置与入口接线**：`src/FFXIVMomoTalk/Configuration.cs`、`Plugin.cs`、`Debug/ShowcaseAiReplyService.cs`（及必要时的演示翻译服务桩）。
- **界面与本地化**：`src/FFXIVMomoTalk/Windows/MomoTalkWindow.cs`、`MomoTalkWindow.Timeline.cs`（消息气泡右键菜单与译文渲染）、`MomoTalkWindow.Conversation.cs`（翻译状态轮询、revision 同步与错误横幅）、`MomoTalkWindow.Settings.cs`、`MomoTalkWindow.Session.cs`、`MomoTalkWindow.HiddenChats.cs`、`WindowSessionState.cs`，以及 `src/FFXIVMomoTalk/Localization/Strings*.resx` 六语种文案同步。
- **测试与文档**：在 `tests/` 中新增或更新翻译服务、FFXIV 文本预处理、同语种过滤与各提供方解析/批处理回归脚本，同步更新 OpenSpec 规范与双语变更日志（实施阶段）。
