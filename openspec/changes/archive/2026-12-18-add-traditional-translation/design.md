# Design

## Context

当前聊天消息翻译实现在 `AiReplyService.Translation.cs` 中，与 OpenAI 兼容回复生成共享 `IAiReplyService` 契约，且在入口处强依赖 `config.IsAiReplyConfigured`；翻译语言设置 `LlmTranslationLanguage` 位于设置弹窗的 `AI Settings` 标签页。变更动机见 `proposal.md` 的 Why 部分。

项目运行于 Windows x64 / .NET 10 / Dalamud API 15 环境：所有 HTTP 请求必须在 Dalamud 框架线程外异步执行，远程接口须使用 HTTPS 且禁用自动重定向，日志禁止泄露聊天正文与密钥，设置弹窗最大宽度 440px 且需支持六语种本地化。

## Goals / Non-Goals

**Goals:**
- 将聊天消息翻译职责从 `AiReplyService` 完整抽离至独立的 `IChatTranslationService` / `ChatTranslationService`，通过统一的 `ITranslationProvider` 接口承载多引擎。
- 接入 Google 翻译（默认、免 Key）、Bing 翻译（免 Key）、DeepL 翻译（有 API Key 走官方 API，无 Key 静默降级至网页接口），并保留现有 AI 翻译作为提供方之一；四种引擎共享内存缓存 `ChatTranslationCache`（单角色 1000 条 FIFO 上限）与按会话隔离的在途状态机。
- 按当前引擎实际批量能力采用差异化范围：仅原生支持批量请求的配置了 API Key 的 DeepL 官方 API 与 AI 翻译启用最多 10 条上下文窗口批量翻译（含总字符长度保护），Google 翻译、Bing 网页翻译与无 Key 的 DeepL 网页接口严格采用单条翻译。
- 引入 FFXIV 聊天文本预处理（PUA 符号清洗、批量噪音跳过）与基于响应源语言的同语种过滤，贴合游戏聊天翻译最佳实践。
- 支持右键菜单同时展示非 AI 翻译入口（带具体引擎名）与 AI 翻译入口（受 AI 配置完整性与手动开关共同控制），并将全部翻译设置集中整合至 `General` 标签页的翻译小节。
- 沿用 `Configuration` v2 向后兼容扩展，不破坏既有配置加载与已发布 v1→v2 迁移路径。

**Non-Goals:**
- 不在游戏原生聊天框集成翻译功能，所有翻译交互与结果均收纳在 MomoTalk 主窗口中。
- 暂不在主窗口底部输入区提供“发前译写 / 草稿翻译”功能（留待后续独立评估）。
- 不引入其余需申请商业密钥的云翻译服务（如 Google Cloud Translation、Azure Cognitive Services 付费密钥）。
- 不改变 AI 回复生成（`AiReplyService`）的提示词、预设、上下文组装或生成时附带译文的逻辑。
- 不将译文持久化到 SQLite 数据库，也不引入自动实时翻译整条聊天流的功能（仍由玩家右键主动触发）。

## Decisions

### 1. 服务解耦：独立 `IChatTranslationService` + `ITranslationProvider`
- **决策**：新建 `IChatTranslationService` 与 `ChatTranslationService`，接管 `ChatTranslationCache`、`ConversationTranslationState`、`SelectTranslationWindow`、语言同步、会话取消与切角清理。定义 `ITranslationProvider`：
  - `TranslationProviderKind` 枚举：`Ai`、`Google`、`Bing`、`DeepL`（配置侧以 `none` 表示禁用非 AI 引擎）。
  - `bool SupportsBatchTranslation` 动态能力属性：`Ai` 恒为 `true`；`Google` 与 `Bing`（`ttranslatev3` 单条表单接口）恒为 `false`；`DeepL` 在配置了非空 `DeepLApiKey` 时返回 `true`（走官方 API 批量），未配置密钥时返回 `false`（静默降级网页 `oneshot` 单条翻译）。`ChatTranslationService` 据此决定选取最多 10 条批量窗口还是仅选取当前锚点单条消息。
  - `TranslateAsync(TranslationBatchRequest request, CancellationToken ct)` 返回 `IReadOnlyDictionary<long, TranslationEntry>`（按 `ChatMessage.Id` 映射到清洗后的译文与可选的 `DetectedSourceLanguage` 源语言代码）。
- **替代方案**：
  - *在 `AiReplyService` 内部分支*：接线改动少，但未配置 AI 的翻译寄生在 AI 服务里，命名与锁边界混淆。
  - *双轨服务（AI 留原地 + 新建传统服务）*：两个服务间需协调同一会话的加载态与错误提示，易产生并发竞态。
- **理由**：统一状态机天然避免同时点击「使用 Google/Bing/DeepL 翻译」和「使用 AI 翻译」时的竞态，且四个 Provider 可各自独立做 HTTP 桩测试与协议热修。

### 2. FFXIV 聊天文本预处理与基于源语言的同语种过滤
- **FFXIV 聊天文本预处理（`ChatTranslationTextPreprocessor`）**：
  - 所有传统引擎（Google / Bing / DeepL）在提交外部接口前统一调用预处理，不影响内存中原始消息正文与 AI 翻译的原始上下文：
    - **PUA 游戏符号清洗**：识别并处理 FFXIV 私有区字符（`U+E000–U+F8FF`）——将定型文起止括号 `U+E040` / `U+E041` 替换为轻量括号 `[` / `]` 以保留词义，剥离非语义图标字形（如 HQ `U+E03C`、链接图标 `U+E0BB`、跨服图标 `U+E05D` 等），折叠多余连续空格但保留原有换行结构。
    - **批量窗口噪音过滤**：在传统批量窗口（DeepL 官方 API）构造请求列表时，跳过预处理后为空或纯非语义噪音（纯数字、纯标点符号、常见短颜文字/礼貌缩写如 `o/`、`+1`、`???` 等）的**非锚点消息**；若玩家主动右键点击该条作为锚点且预处理后非空，则仍正常提交翻译。
- **基于响应源语言的同语种过滤**：
  - Google（`response[2]`）、Bing（`detectedLanguage.language`）、DeepL 官方 API 与 DeepL 无 Key `oneshot` 接口（`detected_source_language`）均在解析响应时提取 `DetectedSourceLanguage`。
  - `ChatTranslationService` 将检测到的源语言归一化后与目标语言比对（如 `zh-CN`/`zh-Hans`/`zh` 归并匹配简体、`zh-TW`/`zh-Hant` 匹配繁体、`en-US`/`en-GB`/`en` 匹配英语，忽略大小写）：
    - 批量翻译中，若**非锚点消息**的检测源语言已与目标语言一致，直接跳过写入译文缓存，避免中英/中日混聊中出现“中文被微调改写成另一句中文”的噪音。
    - 所有消息（含锚点）均继续执行换行归一化、空白过滤以及与原文（忽略首尾空白与大小写）相同的同文过滤；若锚点消息检测源语言与目标语言一致且译文与预处理原文等价，同样不重复展示译文。

### 3. 传统引擎协议选型、差异化范围与批量长度保护
所有传统 Provider 共享无自动重定向的 `HttpClient` 配置（`AllowAutoRedirect = false`，单次请求超时 15s），全部请求走 HTTPS，支持注入 `HttpMessageHandler` 以便测试。

- **差异化翻译范围与批量长度保护**：
  - **原生批量引擎（有 Key 的 DeepL 官方 API / AI，`SupportsBatchTranslation = true`）**：选取「选中消息 + 最多前 5 条 + 后 4 条（总计最多 10 条）」非系统/非失败窗口，单次请求完成整批翻译。对传统批量引擎（DeepL 官方 API）额外执行**总字符长度保护**（默认上限 `4500` 字符）：预处理并过滤空白/噪音非锚点后，若累计字符数超过上限，从距锚点最远的两端依次裁剪非锚点消息，始终保留锚点消息并维护精确的请求下标到 `MessageId` 映射。
  - **单条翻译引擎（Google / Bing 网页版 / 无 Key 的 DeepL 网页接口，`SupportsBatchTranslation = false`）**：严格限定为**单条翻译**（仅提交玩家右键选中的单条锚点消息，不附带前后消息，无需并发信号量或整批总超时）；每次触发均重新提交该锚点消息，以支持跨引擎覆盖既有缓存。
- **Google 翻译（`GoogleTranslationProvider`，默认非 AI 引擎）**：
  - 端点：`GET https://translate.googleapis.com/translate_a/single?client=gtx&sl=auto&tl={lang}&dt=t&q={encoded}`（过长文本自动改 POST `application/x-www-form-urlencoded` 避免 URL 超长）。
  - 单条策略：每次仅对选中的单条锚点消息发起 1 次 HTTP 请求（15s 超时），解析译文片段并保留多行换行结构，同时提取响应中的检测源语言 `response[2]`；遇 429 限流或异常状态直接返回明确的本地化错误提示。
  - 语言代码映射：`en`→`en`、`ja`→`ja`、`de`→`de`、`fr`→`fr`、`zh-Hans`→`zh-CN`、`zh-Hant`→`zh-TW`。
- **Bing 翻译（`BingTranslationProvider`）**：
  - 会话令牌获取与并发防重：因原 `edge.microsoft.com/translate/auth` 端点已退役返回 404，改为拉取 `GET https://www.bing.com/translator`（保留 `AllowAutoRedirect = false`，若遇同域 `*.bing.com` HTTPS 跳转则手动跟随 1 次并保留 Cookie），从页面解析 `IG`、`data-iid` 与 `params_AbusePreventionHelper`（`key`、`token`、有效期），在内存中缓存并预留 60s 安全余量。使用 `SemaphoreSlim(1, 1)` 实现 **single-flight** 刷新；收到 `401`/`403` 或 Bing 会话失效 JSON 时在锁内比对旧令牌，仅当仍一致时刷新会话并重试一次。
  - 单条翻译：`POST {origin}/ttranslatev3?isVertical=1&IG={IG}&IID={IID}`，使用表单字段 `fromLang=auto-detect`、`to={lang}`、`text={cleaned}`、`token`、`key`（配合标准 Chrome UA、`Origin`、`Referer`、`Accept-Language` 与 `X-Requested-With`），解析 `translations[0].text` 与 `detectedLanguage.language`；因表单端点仅支持单条文本，`SupportsBatchTranslation` 恒为 `false`。
  - 语言代码映射：`en`→`en`、`ja`→`ja`、`de`→`de`、`fr`→`fr`、`zh-Hans`→`zh-Hans`、`zh-Hant`→`zh-Hant`。
- **DeepL 翻译（`DeepLTranslationProvider`）**：
  - **官方 API 模式（`DeepLApiKey` 去除首尾空白后非空，`SupportsBatchTranslation = true`）**：
    - 端点自动路由：密钥以 `:fx` 结尾时请求 `POST https://api-free.deepl.com/v2/translate`，否则请求 `POST https://api.deepl.com/v2/translate`；请求头携带 `Authorization: DeepL-Auth-Key <key>`。
    - 批量与安全：请求体为 JSON `{"text": ["..."], "target_lang": "..."}`，支持最多 10 条窗口 + `4500` 字符总长度保护，按数组下标回填 `MessageId` 并提取 `detected_source_language`；日志与错误预览复用密钥脱敏逻辑，严禁泄露 `DeepLApiKey` 或聊天正文。
    - 语言代码映射：`en`→`EN`、`ja`→`JA`、`de`→`DE`、`fr`→`FR`、`zh-Hans`→`ZH-HANS`、`zh-Hant`→`ZH-HANT`。
  - **无 Key 网页静默降级模式（`DeepLApiKey` 为空，`SupportsBatchTranslation = false`）**：
    - 端点：因旧版 `www2.deepl.com/jsonrpc`（`LMT_handle_texts`）已返回旧版本升级提示，改为调用匿名 `POST https://oneshot-free.www.deepl.com/v1/translate`（JSON `{"text": ["..."], "target_lang": "..."}`），不弹配置报错，静默以单条模式翻译选中锚点消息并提取 `detected_source_language`；对可能返回的旧版本提示文本执行防御性拦截，遇 429 限流或格式异常返回明确本地化错误提示。
    - 语言代码映射：`en`→`en`、`ja`→`ja`、`de`→`de`、`fr`→`fr`、`zh-Hans`→`zh-Hans`、`zh-Hant`→`zh-Hant`。
- **AI 翻译（`AiTranslationProvider`）**：
  - 复用 `AiReplyService` 提取出的 OpenAI `/chat/completions` 请求与密钥脱敏/错误分类辅助方法，保留原有 `BuildTranslationSystemPrompt`、`BuildTranslationUserPrompt` 与 `AiTranslationParser`，行为与现状 100% 一致。

### 4. 配置模型与向后兼容
- **决策**：沿用 `Configuration.CurrentVersion = 2`，采用纯增量可兼容字段：
  - 保留既有 JSON 属性名 `LlmTranslationLanguage`（避免升级迁移与回退风险），对外复用 `EffectiveTranslationLanguage`。
  - 新增 `TraditionalTranslationEngine`（string，规范化为 `none` / `google` / `bing` / `deepl`，默认 `"google"`，未知值回退 `"google"`）。
  - 新增 `DeepLApiKey`（string，默认 `""`，供 DeepL 官方 API 使用，留空则静默降级网页接口）。
  - 新增 `EnableAiTranslation`（bool，默认 `true`）。
- **理由**：`Newtonsoft.Json` 反序列化旧版 v2 配置时缺失字段自动使用属性默认值，老用户无缝保留 `LlmTranslationLanguage` 与 AI 翻译入口，同时获得默认开启的 Google 翻译；无需新增 v2→v3 迁移步骤，降低发布风险。

### 5. UI 集成与设置页布局
- **设置弹窗（`General` 与 `AI Settings` 标签页）**：
  - 在 `General` 基础开关下方以水平分割线引出「翻译」小节：
    1. 翻译目标语言下拉框（与上方「语言」项一致的左右同行布局：左侧标签 + 右侧 40% 宽下拉框，从 `AI Settings` 移入）。
    2. 非 AI 翻译引擎下拉框（同样采用左侧标签 + 右侧 40% 宽下拉框同行布局：`关闭` / `Google 翻译` / `Bing 翻译` / `DeepL 翻译`）。
    3. 当选中 `DeepL 翻译` 时，条件展示「DeepL API Key」掩码输入框（带明文/掩码显隐切换及简短说明：填写官方免费/Pro Key 启用批量翻译，留空自动使用网页单条接口）。
  - 在 `AI Settings` 的「测试连接」按钮（及其结果横幅）下方直接提供「启用 AI 翻译」开关（不额外加「AI 翻译」小标题；默认开启，启用且 AI 配置完整时在聊天气泡右键菜单展示「使用 AI 翻译」）。
  - 同步更新 `General`（含 DeepL Key 条件行高度）与 `AI Settings`（含「启用 AI 翻译」开关行高度）的内容高度测算，确保 `340x360` 最小窗口下滚动正常。
- **聊天气泡右键菜单（`MomoTalkWindow.Timeline.cs`）**：
  - 非系统气泡按顺序展示：`Copy Text` → `Copy Translation`（有译文时）→ `使用 <引擎> 翻译`（当 `TraditionalTranslationEngine != "none"`，展示 Google / Bing / DeepL）→ `使用 AI 翻译`（当 `IsAiReplyConfigured && EnableAiTranslation`）。
  - 翻译中该会话的两个翻译项均呈禁用态（防止并发触发）。
- **Demo / 演示桩**：
  - 为 `DebugPromoController` / `ShowcaseAiReplyService` 同步提供 `IChatTranslationService` 实现（或拆分 `ShowcaseChatTranslationService`），确保 Debug 演示模式与截图流程不受破坏。

## Risks / Trade-offs

- **[非官方免 Key 端点协议变动或限流（Google / Bing / DeepL 网页降级）]** → 每个传统引擎封装在独立 Provider 文件中，对外统一暴露 `ITranslationProvider`；遇到 429/格式异常时返回清晰的本地化错误提示并引导用户切换引擎或填写 DeepL 官方 API Key。
- **[DeepL 双模式行为差异]** → 有 `DeepLApiKey` 时启用官方 API 批量窗口，无 Key 时静默降级为网页单条翻译；在设置页 DeepL API Key 输入框下方以简洁说明告知差异，避免玩家困惑。
- **[FFXIV PUA 清洗与同语种过滤的边界]** → 仅对非锚点批量消息跳过纯噪音与同语种条目，玩家手动右键选中的锚点消息始终尝试翻译（除非清洗后为空），既降低群聊噪音又保证点哪条翻哪条的可预期性。
- **[缓存跨引擎覆盖的可感知性]** → 后一次翻译（如 Google → AI 或 DeepL）直接覆盖 `ChatTranslationCache` 对应条目并递增 `TranslationRevision`，保证气泡即时刷新；不额外在气泡上堆叠引擎徽标以保持 MomoTalk 视觉简洁。

## Migration Plan

1. 本次配置为 `Configuration` v2 的纯增量兼容扩展，无需数据迁移脚本或备份重建。
2. 已发布用户升级后：
   - 既有 `LlmTranslationLanguage`、`LlmEndpoint`、`LlmApiKey`、`LlmModel` 完整保留。
   - 未显式配置新字段时自动获得 `TraditionalTranslationEngine = "google"`、`DeepLApiKey = ""` 与 `EnableAiTranslation = true`。
3. 回退兼容：若用户回退至旧版本插件，旧版 `Newtonsoft.Json` 默认忽略未知 JSON 属性，既有配置仍可正常读取。
