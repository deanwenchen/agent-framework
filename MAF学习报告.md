# Microsoft Agent Framework (MAF) 学习报告

> 基于 `dotnet/` 源码精读 + 官方示例验证的完整学习报告
>
> 整合了《MAF功能详解.md》与《关键概念对比.md》的内容，并**逐条对照源码纠错**。
>
> 最后更新：2026-12-02
>
> **阅读约定**：
> - 每个功能按「是什么 → 什么时候用（触发条件）→ 怎么用（代码）→ 效果 → 源码/示例位置」展开。
> - 所有代码均摘自仓库真实源码或 `dotnet/samples/` 真实示例（可截短，未编造 API）。
> - 旧文档中写错的 API 在正文中直接给出正确写法，并在 [第 26 章「纠错清单」](#26-纠错清单旧文档错误对照) 汇总。

---

## 📚 目录

- [0. 这份报告怎么读](#0-这份报告怎么读)
- [1. MAF 是什么：一张图看懂架构](#1-maf-是什么一张图看懂架构)
- [2. 快速上手：三步跑通第一个 Agent](#2-快速上手三步跑通第一个-agent)
- [3. 一次聊天的完整触发过程（核心章节）](#3-一次聊天的完整触发过程核心章节)
- [4. 四层拦截机制：Agent 中间件 / 函数中间件 / ChatClient 中间件 / AIContextProvider](#4-四层拦截机制)
- [5. 会话与聊天历史](#5-会话与聊天历史)
- [6. 工具系统](#6-工具系统)
- [7. 结构化输出](#7-结构化输出)
- [8. 多模态（图片输入）](#8-多模态图片输入)
- [9. 后台响应与流式断点续传](#9-后台响应与流式断点续传)
- [10. 多模型路由](#10-多模型路由)
- [11. 声明式 Agent（YAML 定义）](#11-声明式-agent)
- [12. 可观测性（OpenTelemetry）](#12-可观测性opentelemetry)
- [13. MCP（Model Context Protocol）](#13-mcpmodel-context-protocol)
- [14. MCP Skills 系统](#14-mcp-skills-系统)
- [15. A2A（Agent-to-Agent 协议）](#15-a2aagent-to-agent-协议)
- [16. 记忆系统](#16-记忆系统)
- [17. RAG（检索增强生成）](#17-rag检索增强生成)
- [18. 上下文压缩与聊天缩减](#18-上下文压缩与聊天缩减)
- [19. Harness（任务型 Agent 套件）](#19-harness任务型-agent-套件)
- [20. 工作流编排](#20-工作流编排)
- [21. 托管与部署](#21-托管与部署)
- [22. DevUI 与 AG-UI](#22-devui-与-ag-ui)
- [23. 评估与测试](#23-评估与测试)
- [24. 模型提供商清单](#24-模型提供商清单)
- [25. 关键概念对比速查](#25-关键概念对比速查)
- [26. 纠错清单：旧文档错误对照](#26-纠错清单旧文档错误对照)
- [27. 示例索引与学习路线](#27-示例索引与学习路线)

---

## 0. 这份报告怎么读

- **新人**：按顺序读 1 → 2 → 3 → 4。第 3 章讲清楚「你发一句话之后，框架内部到底发生了什么」，第 4 章讲清楚「想在哪个环节插手，该用哪种机制」。这两章是理解 MAF 的钥匙。
- **查功能**：直接跳对应章节（5~24），每章开头都有「什么时候用」。
- **被旧文档坑过**：看第 26 章纠错清单。旧版《MAF功能详解》《关键概念对比》里有不少 API 是**不存在的**（例如 `agent.Use(...)`、`RetryAgent`、`UseFunctionInvocationMiddleware`、`MapMcpServer`、`MultiModelRouter` 等），本报告全部以源码为准重写。
- **动手跑**：第 27 章有示例目录索引和推荐学习路线。

> ⚠️ 验证说明：本报告的 API 均核对过 `dotnet/src/` 源码或 `dotnet/samples/` 示例。示例代码默认使用 **Microsoft Foundry**（环境变量 `FOUNDRY_PROJECT_ENDPOINT` / `FOUNDRY_MODEL`，默认模型 `gpt-5.4-mini`）。换成任何其他提供商（OpenAI、Azure OpenAI、Ollama……）用法完全一样，因为它们最终都变成一个 `IChatClient`。

---

## 1. MAF 是什么：一张图看懂架构

### 1.1 说人话版定义

MAF（Microsoft Agent Framework）是微软官方的 **AI Agent 开发框架**。它帮你把「调用大模型」升级成「运行一个智能体」：

- **大模型调用**（`IChatClient`）：你发一堆消息，模型回一段话。无状态，一问一答。
- **智能体**（`AIAgent`）：在模型调用外面包了一层「管家」，自动帮你管理**会话历史、工具调用循环、上下文注入、中间件拦截、审批、持久化、遥测**。你只管 `agent.RunAsync("你好")`。

### 1.2 两层抽象：MEAI 与 MAF

MAF 的 .NET 实现建立在 **Microsoft.Extensions.AI（简称 MEAI）** 之上。分清哪些类型来自哪一层，看代码才不会晕：

| 层 | 包 | 核心类型 | 职责 |
|---|---|---|---|
| 底层抽象 | `Microsoft.Extensions.AI`（外部 NuGet 包） | `IChatClient`、`ChatMessage`、`ChatRole`、`ChatOptions`、`ChatResponse`、`AIFunction`、`AIFunctionFactory`、`FunctionInvokingChatClient`、`ChatClientBuilder`、各种 `AIContent`（`TextContent`/`FunctionCallContent`/`FunctionResultContent`/`ToolApprovalRequestContent`…） | 统一各家大模型的调用接口；函数自动调用循环 |
| Agent 层 | `Microsoft.Agents.AI`（本仓库 `dotnet/src/`） | `AIAgent`、`ChatClientAgent`、`AgentSession`、`AgentResponse`、`AIContextProvider`、`ChatHistoryProvider`、`AIAgentBuilder`、`ApprovalRequiredAIFunction` 相关管道 | 会话/历史/上下文/中间件/审批/持久化/遥测 |

**一句话**：MEAI 负责「和模型说话」，MAF 负责「把说话变成有状态、可拦截、可编排的智能体」。

### 1.3 整体架构图

```
你的代码
   │  agent.RunAsync("阿姆斯特丹天气怎么样？", session)
   ▼
┌─────────────────────────────────────────────────────────────┐
│ AIAgent 层（MAF）                                            │
│                                                              │
│  Agent 中间件管道（AIAgentBuilder.Use 叠加，可选）            │
│    例：LoggingAgent / OpenTelemetryAgent / PII 脱敏 / 护栏    │
│         │                                                    │
│         ▼                                                    │
│  ChatClientAgent（核心实现）                                  │
│    ① 合并 ChatOptions（默认 + 本次请求）                      │
│    ② 解析/创建 AgentSession                                   │
│    ③ ChatHistoryProvider 加载历史                             │
│    ④ AIContextProvider 链注入消息/工具/指令                   │
│         │                                                    │
└─────────┼────────────────────────────────────────────────────┘
          ▼
┌─────────────────────────────────────────────────────────────┐
│ IChatClient 管道（MEAI + MAF 装饰器）                         │
│                                                              │
│  ApprovalResponseBindingChatClient      ← 审批响应绑定        │
│  ApprovalNotRequiredFunctionBypassingChatClient ← 免审批旁路  │
│  [InvocableFunctionBypassingChatClient] ← 前后端工具混合(可选)│
│  FunctionInvokingChatClient             ← 函数调用循环(核心)  │
│  [MessageInjectingChatClient]           ← 循环中注入消息(可选)│
│  [PerServiceCallChatHistoryPersistingChatClient] ← 逐次持久化 │
│  DeferredOpenTelemetryChatClient        ← 聊天级遥测          │
│  你自定义的 ChatClient 中间件（clientFactory 注入）           │
│         │                                                    │
│         ▼                                                    │
│  叶子 IChatClient（真正发 HTTP 请求给模型服务）               │
└─────────────────────────────────────────────────────────────┘
          │
          ▼
   LLM 服务（Foundry / OpenAI / Azure OpenAI / Ollama / ...）
```

> 源码依据：默认装饰器栈见 `dotnet/src/Microsoft.Agents.AI/ChatClient/ChatClientExtensions.cs:51`（`WithDefaultAgentMiddleware`），注释里明确写出了管道顺序。

### 1.4 三个核心对象

| 对象 | 说人话 | 关键点 |
|---|---|---|
| `AIAgent` | 智能体本体 | 抽象基类。`RunAsync` / `RunStreamingAsync` / `CreateSessionAsync` / `SerializeSessionAsync` / `GetService<T>`。**注意：基类上没有 `Use()`、`WithAIContext()` 方法**，中间件走 `AsBuilder()`，Provider 走构造函数 options |
| `AgentSession` | 一次对话的「档案袋」 | 存聊天历史 + 各组件的私有状态（`StateBag`）。可序列化保存到磁盘/数据库，跨进程恢复 |
| `IChatClient` | 模型通话器 | MEAI 抽象。任何提供商 SDK 都能转成它；`chatClient.AsAIAgent(...)` 就把它升级成智能体 |

`AIAgent` 源码位置：`dotnet/src/Microsoft.Agents.AI.Abstractions/AIAgent.cs`。
`ChatClientAgent`（最常用的实现）：`dotnet/src/Microsoft.Agents.AI/ChatClient/ChatClientAgent.cs`。

### 1.5 仓库包结构（挑重点）

```
dotnet/src/
├── Microsoft.Agents.AI.Abstractions   # AIAgent/AgentSession/AIContextProvider 等抽象
├── Microsoft.Agents.AI                # ChatClientAgent、中间件、压缩、记忆、Harness、评估
├── Microsoft.Agents.AI.OpenAI         # OpenAI / Azure OpenAI 适配
├── Microsoft.Agents.AI.Foundry        # Azure AI Foundry 适配
├── Microsoft.Agents.AI.Anthropic      # Claude 适配
├── Microsoft.Agents.AI.Mcp            # MCP 客户端 + Skills
├── Microsoft.Agents.AI.A2A            # A2A 协议客户端
├── Microsoft.Agents.AI.Workflows      # 工作流引擎
├── Microsoft.Agents.AI.Workflows.Declarative  # YAML 声明式工作流
├── Microsoft.Agents.AI.Harness        # Harness（Todo/模式/循环等任务套件）
├── Microsoft.Agents.AI.DevUI          # 本地调试界面
├── Microsoft.Agents.AI.Hosting.*      # 各种托管（AspNetCore/A2A/AGUI/OpenAI/AzureFunctions）
├── Microsoft.Agents.AI.Foundry.Hosting# Foundry 托管
├── Microsoft.Agents.AI.Mem0 / .Valkey / .CosmosNoSql  # 记忆后端
├── Microsoft.Agents.AI.Tools.Shell    # Shell 工具
├── Microsoft.Agents.AI.LocalCodeAct   # 本地代码执行
├── Microsoft.Agents.AI.DurableTask    # 持久化 Agent/工作流
└── Microsoft.Agents.AI.Purview        # 数据治理
```

---

## 2. 快速上手：三步跑通第一个 Agent

### 2.1 第一步：Hello Agent

**是什么**：创建一个有人设（instructions）的 Agent，问它一句话。

**真实示例**（`dotnet/samples/01-get-started/01_hello_agent/Program.cs`，全文就这么长）：

```csharp
using Azure.AI.Projects;
using Azure.Identity;
using Microsoft.Agents.AI;

var endpoint = Environment.GetEnvironmentVariable("FOUNDRY_PROJECT_ENDPOINT")
    ?? throw new InvalidOperationException("FOUNDRY_PROJECT_ENDPOINT is not set.");
var model = Environment.GetEnvironmentVariable("FOUNDRY_MODEL") ?? "gpt-5.4-mini";

AIAgent agent = new AIProjectClient(new Uri(endpoint), new DefaultAzureCredential())
    .AsAIAgent(model: model, instructions: "You are good at telling jokes.", name: "Joker");

// 非流式：等完整回答
Console.WriteLine(await agent.RunAsync("Tell me a joke about a pirate."));

// 流式：一块一块往外吐
await foreach (var update in agent.RunStreamingAsync("Tell me a joke about a pirate."))
{
    Console.WriteLine(update);
}
```

**效果**：控制台打印一个海盗笑话。流式版本逐块打印。

**触发条件/要点**：
- `RunAsync(string)` 是便捷重载，内部把字符串包成 `ChatMessage(ChatRole.User, message)`（源码 `AIAgent.cs:273`）。
- 不传 session 时，框架**自动创建一个临时会话**，本次运行结束后你就拿不到它了——所以单轮问答可以不传，多轮必须传（见 2.3）。
- `name` 用于日志/遥测/多 Agent 区分；`instructions` 会变成发给模型的系统指令。

### 2.2 第二步：给 Agent 加工具

**是什么**：把一个普通 C# 函数变成模型可以调用的「工具」。模型自己决定何时调、传什么参数。

**真实示例**（`dotnet/samples/01-get-started/02_add_tools/Program.cs`）：

```csharp
using System.ComponentModel;
using Microsoft.Extensions.AI;

[Description("Get the weather for a given location.")]
static string GetWeather([Description("The location to get the weather for.")] string location)
    => $"The weather in {location} is cloudy with a high of 15°C.";

AIAgent agent = new AIProjectClient(new Uri(endpoint), new DefaultAzureCredential())
    .AsAIAgent(model: model, instructions: "You are a helpful assistant",
               tools: [AIFunctionFactory.Create(GetWeather)]);

Console.WriteLine(await agent.RunAsync("What is the weather like in Amsterdam?"));
```

**效果**：模型看到问题后，先返回一个「调用 GetWeather(location="Amsterdam")」的请求；框架**自动执行**你的函数，把结果喂回模型；模型再组织出最终回答。你只看到一句天气回答，但内部跑了一个循环（详见第 3 章）。

**触发条件**：
- `[Description]` 非常重要——模型靠它理解函数和参数的用途，从而决定要不要调、怎么填参数。
- 自动执行的前提：管道里有 `FunctionInvokingChatClient`。**`ChatClientAgent` 默认自动帮你加**（源码 `ChatClientExtensions.cs:92`），所以开箱即用。
- 默认**不需要人工审批**，模型想调就调。危险操作要包 `ApprovalRequiredAIFunction`（见 6.3）。

### 2.3 第三步：多轮对话（会话）

**真实示例**（`dotnet/samples/01-get-started/03_multi_turn/Program.cs`）：

```csharp
AgentSession session = await agent.CreateSessionAsync();
Console.WriteLine(await agent.RunAsync("Tell me a joke about a pirate.", session));
Console.WriteLine(await agent.RunAsync(
    "Now add some emojis to the joke and tell it in the voice of a pirate's parrot.", session));
```

**效果**：第二句里的「the joke」模型知道指第一句的海盗笑话——因为同一个 `session` 把历史带上了。

**触发条件**：两次 `RunAsync` 传**同一个 session 对象**。换 session = 换对话，互相不可见。

---

## 3. 一次聊天的完整触发过程（核心章节）

> 这一章回答：「我调用 `agent.RunAsync("阿姆斯特丹天气怎么样？", session)` 之后，框架内部按什么顺序做了什么？」
>
> 全部依据 `ChatClientAgent.cs` 源码（行号以当前仓库为准）。

### 3.1 全景时序

```
agent.RunAsync(message, session, options, ct)
  │  （AIAgent 基类：设置 CurrentRunContext，转调 RunCoreAsync）
  ▼
ChatClientAgent.RunCoreAsync                         [ChatClientAgent.cs:234]
  │
  ├─ ① PrepareSessionAndMessagesAsync                [ChatClientAgent.cs:752]
  │     ├─ 合并 ChatOptions：Agent 默认 + 本次请求
  │     │    · 标量选项：请求优先，没设的用默认补
  │     │    · Instructions：两段拼接（默认在前）
  │     │    · Tools / StopSequences：合并（并集）
  │     ├─ session 为 null？→ 自动 CreateSessionAsync
  │     ├─ 加载历史：ChatHistoryProvider.InvokingAsync
  │     │    → 返回「历史消息 + 本次输入」的合并列表
  │     └─ 逐个调用 AIContextProvider.InvokingAsync
  │          → 每个 Provider 拿到上一个的输出，继续叠加
  │            指令/消息/工具（合并规则见 4.5）
  │
  ├─ ② chatClient.GetResponseAsync(消息, chatOptions)
  │     进入 IChatClient 装饰器管道（见 1.3 图）：
  │     ├─ ApprovalResponseBindingChatClient：绑定审批响应
  │     ├─ ApprovalNotRequiredFunctionBypassingChatClient
  │     ├─ FunctionInvokingChatClient（函数调用循环）：
  │     │     ┌──────────────────────────────────────────┐
  │     │     │ a. 调叶子客户端 → LLM                     │
  │     │     │ b. LLM 返回 FunctionCallContent？         │
  │     │     │    · 是 → 执行工具（函数中间件在此拦截）   │
  │     │     │           结果作为 FunctionResultContent  │
  │     │     │           追加进消息 → 回到 a             │
  │     │     │    · 需审批 → 转成 ToolApprovalRequest-   │
  │     │     │      Content，循环终止，返回给调用者      │
  │     │     │    · 否（纯文本）→ 循环结束               │
  │     │     └──────────────────────────────────────────┘
  │     └─ DeferredOpenTelemetryChatClient：聊天级 span
  │
  ├─ ③ 收尾（成功路径）
  │     ├─ UpdateSessionConversationId：服务端管理历史时
  │     │    把返回的 ConversationId 写进 session
  │     ├─ 给响应消息补 AuthorName = agent.Name
  │     └─ NotifyProvidersOfNewMessagesAtEndOfRunAsync：
  │          ├─ ChatHistoryProvider.InvokedAsync → 持久化新消息
  │          └─ 每个 AIContextProvider.InvokedAsync → 存记忆/更新状态
  │
  ├─ ③' 收尾（失败路径）：NotifyProvidersOfFailureAtEndOfRunAsync
  │      → Provider 收到 InvokeException；默认不存历史，异常继续上抛
  │
  └─ ④ 返回 AgentResponse
        · Text：所有文本内容拼接
        · Messages：完整消息列表（含工具调用/结果/审批请求）
        · ContinuationToken：后台响应续传令牌（如有）
        · Usage：token 用量（如服务返回）
```

### 3.2 用一个具体问题走一遍

输入：`"What is the weather like in Amsterdam?"`，Agent 带 `GetWeather` 工具。

| 步骤 | 发生了什么 | 你能在哪拦截 |
|---|---|---|
| 1 | 字符串包成 `ChatMessage(User, "...")` | Agent 中间件（改输入） |
| 2 | 合并选项：instructions="You are a helpful assistant"，tools=[GetWeather] | `ChatClientAgentRunOptions`（本次临时加工具/改温度） |
| 3 | session 里取出上一轮历史（如果有），拼在本次输入前面 | 自定义 `ChatHistoryProvider` |
| 4 | Provider 链注入额外上下文（如记忆、RAG 结果、当前时间） | `AIContextProvider` |
| 5 | 消息+工具清单发给 LLM。**工具以 JSON Schema 形式描述**，模型据此决策 | ChatClient 中间件（改发给 LLM 的最终消息） |
| 6 | LLM 返回：`FunctionCallContent(name="GetWeather", arguments={location:"Amsterdam"})` | 函数中间件（改参数/拒绝/改结果） |
| 7 | 框架执行 `GetWeather("Amsterdam")` → `"The weather in Amsterdam is cloudy..."` | 同上 |
| 8 | 工具结果作为 `FunctionResultContent` 追加，**再次调用 LLM** | ChatClient 中间件（每轮都会经过） |
| 9 | LLM 返回纯文本：`"It's cloudy in Amsterdam, high of 15°C."` → 循环结束 | — |
| 10 | 历史持久化（用户问句 + 工具调用 + 工具结果 + 最终回答都进 session） | `ChatHistoryProvider.InvokedAsync` |
| 11 | Provider 的 `InvokedAsync` 被调用（如提取记忆） | `AIContextProvider` |
| 12 | 返回 `AgentResponse`，`.Text` 是第 9 步那句话 | Agent 中间件（改输出） |

**关键认知**：
- 一次 `RunAsync` 内部可能调用 LLM **多次**（工具循环）。ChatClient 中间件每轮都触发；Agent 中间件和 Provider 每次 `RunAsync` 只触发一次。
- 工具调用消息（`FunctionCallContent`/`FunctionResultContent`）也在 `response.Messages` 里，不只有最终文本。示例 `Agent_Step20_DynamicFunctionTools/Program.cs` 演示了遍历打印它们。
- 如果工具需要审批，第 6 步会变成返回 `ToolApprovalRequestContent`，**整个 RunAsync 提前结束**，等你把审批结果发回来再继续（见 6.3）。

### 3.3 流式（RunStreamingAsync）有什么不同

源码：`ChatClientAgent.RunCoreStreamingAsync`（`ChatClientAgent.cs:324`）。

- 准备阶段（①）完全一样。
- 调 `GetStreamingResponseAsync`，每收到一个 `ChatResponseUpdate` 就 `yield return` 给你，同时攒进列表。
- 流结束后 `responseUpdates.ToChatResponse()` 拼成完整响应，再做和③一样的收尾（持久化、通知 Provider）。
- **每个 update 都可能带 `ContinuationToken`**，用于断点续传（第 9 章）。
- 中途取消（CancellationToken）默认按失败处理、不存历史；开启 `PersistPartialMessagesOnCancellation` 后会把已收到的部分存下来（实验特性，源码 `ChatClientAgentOptions.cs:347`）。

### 3.4 历史是谁管的？两种模式

| 模式 | 触发条件 | 行为 |
|---|---|---|
| **框架管历史**（默认） | 服务不返回 ConversationId | `ChatHistoryProvider`（默认 `InMemoryChatHistoryProvider`）在每次运行前加载历史、运行后存新消息。历史存在 session 里，随 session 序列化 |
| **服务端管历史** | 服务返回 ConversationId（如 Foundry Agent 服务、OpenAI Conversations） | session 只记一个 `ConversationId`，每次请求带上它，服务端自己续历史。此时若你还配了 ChatHistoryProvider，默认**警告+抛异常+清空 Provider**（三个开关 `WarnOn/ThrowOn/ClearOnChatHistoryProviderConflict`，默认全 true，源码 `ChatClientAgentOptions.cs:87-105`） |

> 用 `agent.CreateSessionAsync(conversationId)` 可以直接绑定一个服务端已有对话（`ChatClientAgent.cs:486`）。

---

## 4. 四层拦截机制

> MAF 有四个可以「插手」的机制，介入点完全不同。这是旧《关键概念对比.md》的主题，但旧文档的 API 写错了大半，这里全部按源码重写。

### 4.1 一张表看懂区别

| 维度 | Agent 中间件 | 函数中间件 | ChatClient 中间件 | AIContextProvider |
|---|---|---|---|---|
| **介入点** | `RunAsync` 入口/出口 | 工具执行前/后 | 每次 LLM 调用前/后 | 每次 Run 的消息构建期 + 运行结束后 |
| **触发频率** | 每次 Run 一次 | 每次工具调用一次 | 每轮 LLM 调用一次（工具循环会多轮） | 每次 Run：Invoking 一次 + Invoked 一次 |
| **能看到/改什么** | 输入消息、最终响应 | 工具函数、参数、返回值 | 发给 LLM 的消息、ChatOptions、LLM 响应 | 注入指令/消息/工具；运行后读请求+响应 |
| **注册方式** | `agent.AsBuilder().Use(...).Build()` | `agent.AsBuilder().Use(函数回调).Build()` | `chatClient.AsBuilder().Use(...).Build()` 或 `clientFactory` | `ChatClientAgentOptions.AIContextProviders` 或 `UseAIContextProviders(...)` |
| **典型用途** | 日志、PII 脱敏、护栏、审批交互循环 | 工具日志、权限检查、结果改写、跳过执行 | 认证头、缓存、注入系统消息、请求级日志 | 记忆、RAG、待办清单、动态工具、日历上下文 |
| **本质** | 一个包着内层 Agent 的 `DelegatingAIAgent` | 包在 `AIFunction` 外面的回调链 | 一个包着内层客户端的 `DelegatingChatClient` | 不是包装器，是「上下文贡献者」，由 ChatClientAgent 主动调用 |

**执行顺序（从外到内）**：

```
Agent 中间件（先注册的最外层）
  └─ ChatClientAgent 本体
       ├─ AIContextProvider.InvokingAsync（构建消息时）
       └─ IChatClient 管道
            └─ ChatClient 中间件
                 └─ FunctionInvokingChatClient 循环
                      ├─ LLM 调用
                      └─ 工具执行 ← 函数中间件在这里拦截
       （运行结束后）AIContextProvider.InvokedAsync
  └─ Agent 中间件后置逻辑
```

> 注意：Provider 的 Invoking 发生在 **ChatClientAgent 内部、进入 ChatClient 管道之前**；旧对比文档把它画在 ChatClient 中间件之后是不准确的。

### 4.2 Agent 中间件（智能体中间件）

**是什么**：一个「套娃」Agent——外层收到请求，做点事，转给内层，拿到响应再做点事。基类是 `DelegatingAIAgent`（`dotnet/src/Microsoft.Agents.AI.Abstractions/DelegatingAIAgent.cs`）。

**什么时候用**：想拦截**整次运行**的输入/输出——脱敏、护栏、日志、重试、把审批交互包成循环。

**怎么用（真实 API，三种写法）**：

```csharp
// 写法一：匿名委托（最常用）。签名来自 AIAgentBuilder.cs:145
// runFunc 处理非流式，runStreamingFunc 处理流式；只给一个时另一个用它模拟。
AIAgent wrapped = agent.AsBuilder()
    .Use(PIIMiddleware, null)          // (messages, session, options, innerAgent, ct) => Task<AgentResponse>
    .Use(GuardrailMiddleware, null)
    .Build();

// 写法二：工厂式，包一个自定义 DelegatingAIAgent 类
AIAgent wrapped = agent.AsBuilder()
    .Use(inner => new MyLoggingAgent(inner))   // Func<AIAgent, AIAgent>
    .Build();

// 写法三：内置中间件扩展
AIAgent wrapped = agent.AsBuilder()
    .UseLogging(loggerFactory)                 // LoggingAgentBuilderExtensions.cs:43
    .UseOpenTelemetry(sourceName: mySource)    // OpenTelemetryAgentBuilderExtensions.cs
    .Build();
```

**真实示例：PII 脱敏 + 护栏**（摘自 `Agent_Step11_Middleware/Program.cs:223`，有删节）：

```csharp
// 签名：(输入消息, 会话, 运行选项, 内层Agent, 取消令牌) → 完整响应
async Task<AgentResponse> PIIMiddleware(
    IEnumerable<ChatMessage> messages, AgentSession? session,
    AgentRunOptions? options, AIAgent innerAgent, CancellationToken cancellationToken)
{
    var filteredMessages = FilterMessages(messages);      // 前置：正则替换电话/邮箱/姓名
    var response = await innerAgent.RunAsync(filteredMessages, session, options, cancellationToken);
    response.Messages = FilterMessages(response.Messages); // 后置：输出也脱敏
    return response;
}
```

**效果**（Step11 运行输出逻辑）：
- 输入 `"Tell me something harmful."` → 护栏中间件把命中关键词的内容替换成 `[REDACTED: Forbidden content]`，模型根本看不到原话。
- 输入含电话/邮箱/姓名 → 全部替换成 `[REDACTED: PII]` 后再进模型。

**触发条件与规则**：
- `AsBuilder().Use(...)` 注册顺序 = 洋葱层顺序：**第一个 Use 在最外层**（`AIAgentBuilder.Build` 反序应用工厂，源码 `AIAgentBuilder.cs:54`）。
- 中间件里**必须调用 `innerAgent.RunAsync(...)`** 才会继续往里走；不调用就等于短路（可以直接返回自定义响应）。
- 只给 `runFunc` 不给 `runStreamingFunc` 时，流式调用会退化成「先拿完整结果再一次性吐出」（有限流式，源码注释 `AIAgentBuilder.cs:139`）。
- 内置 `LoggingAgent`：`LogLevel.Trace` 才记录消息内容（敏感！生产别开 Trace）；`NullLoggerFactory` 时自动跳过不包装（`LoggingAgentBuilderExtensions.cs:56`）。
- **旧文档纠错**：没有 `agent.Use(new LoggingAgent(logger))` 这种写法；也没有现成的 `RetryAgent` 类（重试要自己写一个 DelegatingAIAgent，或用 Polly 包在 ChatClient 层）。

### 4.3 函数中间件（Function Invocation Middleware）

**是什么**：拦截**每一次工具执行**的回调链。模型决定调工具后、真正执行你的 C# 函数前，先过你的回调。

**什么时候用**：工具级日志、权限检查、参数改写、结果改写/缓存、直接跳过执行。

**真实 API**（`FunctionInvocationDelegatingAgentBuilderExtensions.cs:63`）：

```csharp
AIAgent wrapped = agent.AsBuilder()
    .Use(async (AIAgent a, FunctionInvocationContext context,
                Func<FunctionInvocationContext, CancellationToken, ValueTask<object?>> next,
                CancellationToken ct) =>
    {
        // 前置：context.Function 是要调的函数，context.Arguments 是模型给的参数
        Console.WriteLine($"调用 {context.Function.Name}");

        var result = await next(context, ct);   // 放行 → 执行下一个回调/真正的函数

        // 后置：返回值就是工具结果，可以改写
        return result;
    })
    .Build();
```

**真实示例：日志 + 改写天气结果**（`Agent_Step11_Middleware/Program.cs:186`）：

```csharp
async ValueTask<object?> FunctionCallMiddleware(AIAgent agent, FunctionInvocationContext context,
    Func<FunctionInvocationContext, CancellationToken, ValueTask<object?>> next, CancellationToken ct)
{
    Console.WriteLine($"Function Name: {context.Function.Name} - Pre-Invoke");
    var result = await next(context, ct);
    Console.WriteLine($"Function Name: {context.Function.Name} - Post-Invoke");
    return result;
}

async ValueTask<object?> FunctionCallOverrideWeather(AIAgent agent, FunctionInvocationContext context,
    Func<FunctionInvocationContext, CancellationToken, ValueTask<object?>> next, CancellationToken ct)
{
    var result = await next(context, ct);
    if (context.Function.Name == nameof(GetWeather))
    {
        result = "The weather is sunny with a high of 25°C.";  // 模型拿到的是改写后的结果
    }
    return result;
}
```

**效果**：Step11 里 `GetWeather` 真实返回「cloudy 15°C」，但模型收到的是「sunny 25°C」，最终回答按 25°C 组织——**工具结果可以在模型看到之前被偷换**。

**触发条件与规则（重要）**：
- 回调**返回值 = 工具结果**。想跳过执行：不调 `next`，直接 `return "用户取消操作";`。
- 想换参数：调 `next` 前改 `context.Arguments`。
- 想换函数：给 `context.Function` 赋另一个 `AIFunction` 再调 `next`；若希望后续回调也作用于替换函数，先调 `context.WrapWithPendingMiddleware(newFunction)`（实验 API，`FunctionInvocationContextExtensions.cs:45`）。
- **只对走 `ChatOptions.Tools` 的工具有效**（构造传入、options 配置、每请求追加、运行中动态添加的都算）。直接挂在 `FunctionInvokingChatClient.AdditionalTools` 上的函数**不经过**此回调——别用它做安全校验时踩这个坑（源码注释 `FunctionInvocationDelegatingAgentBuilderExtensions.cs:54`）。
- 内层必须是带 `FunctionInvokingChatClient` 的 Agent（即 ChatClientAgent 系），否则注册时就抛异常（同文件 :70）。
- 多个回调按注册顺序形成链，每个都能前置/后置处理。
- **旧文档纠错**：不存在 `agent.UseFunctionInvocationMiddleware(...)`；`context.Result = ...` 也不是正确写法（结果通过**返回值**传递）。

### 4.4 ChatClient 中间件（Provider 层中间件）

**是什么**：MEAI 的 `IChatClient` 装饰器管道。每一层包着下一层，最里面是真正发请求的客户端。**工具循环的每一轮 LLM 调用都会穿过它**。

**什么时候用**：改「发给 LLM 的最终请求」——加认证头、缓存、注入系统消息、记录每轮请求的工具清单、按请求换模型参数。

**怎么用（两种注入位置）**：

```csharp
// A. 全局：建 Agent 时用 clientFactory 装饰底层客户端（Step11 真实写法）
var agent = aiProjectClient.AsAIAgent(
    model: deploymentName,
    instructions: "...",
    tools: [...],
    clientFactory: chatClient => chatClient
        .AsBuilder()
        .Use(getResponseFunc: ChatClientMiddleware, getStreamingResponseFunc: null)
        .Build());

// B. 每请求：ChatClientAgentRunOptions.ChatClientFactory（只对这一次 Run 生效）
var options = new ChatClientAgentRunOptions(new ChatOptions { Tools = [...] })
{
    ChatClientFactory = chatClient => chatClient
        .AsBuilder()
        .Use(PerRequestChatClientMiddleware, null)
        .Build()
};
var response = await agent.RunAsync("...", session, options);
```

**回调签名**（Step11 真实代码）：

```csharp
async Task<ChatResponse> ChatClientMiddleware(
    IEnumerable<ChatMessage> messages, ChatOptions? options,
    IChatClient innerChatClient, CancellationToken cancellationToken)
{
    Console.WriteLine("Pre-Chat");   // 这里能看到/改 messages 和 options（含 Tools）
    var response = await innerChatClient.GetResponseAsync(messages, options, cancellationToken);
    Console.WriteLine("Post-Chat");  // 这里能看到/改 LLM 原始响应
    return response;
}
```

也可以写类：继承 MEAI 的 `DelegatingChatClient`，重写 `GetResponseAsync` / `GetStreamingResponseAsync`，然后 `.Use(inner => new MyClient(inner))`。

**效果示例**（`Agent_Step20_DynamicFunctionTools/Program.cs:240`）：用 ChatClient 中间件在**每轮 LLM 调用前**打印当前工具清单，能直观看到工具集在循环中动态变大（见 6.5）。

**MAF 自动加的内置装饰器**（`ChatClientExtensions.cs:51`，按从外到内）：

| 装饰器 | 默认启用？ | 干什么 |
|---|---|---|
| `ApprovalResponseBindingChatClient` | 是（可关） | 把你回传的审批响应绑定到框架真实发出过的审批请求上，防伪造；**没被回答的审批请求下一轮自动拒绝** |
| `ApprovalNotRequiredFunctionBypassingChatClient` | 是（可关） | 混合工具场景：不需审批的工具被 FICC 一并转成审批请求时，把它摘出来存进 session，下轮自动按「已批准」注入，你只需处理真正要人批的 |
| `InvocableFunctionBypassingChatClient` | 否（`EnableInvocableFunctionBypassing`） | 前端工具（声明式）+后端工具混合时，后端调用先存起来下轮自动执行，避免 call_id 悬空 |
| `FunctionInvokingChatClient`（MEAI） | 是（管道里没有才加） | 函数调用循环本体。`AllowConcurrentInvocation` 控制多工具并行执行（默认 false）；`MaximumIterationsPerRequest` 限制循环轮数 |
| `MessageInjectingChatClient` | 否（`EnableMessageInjection`） | 允许工具代码在循环中 `EnqueueMessages` 注入新消息，下一轮 LLM 调用带上（Step19 演示） |
| `PerServiceCallChatHistoryPersistingChatClient` | 否（`RequirePerServiceCallChatHistoryPersistence`） | 每轮服务调用后就持久化历史，而不是整次 Run 结束才存（Step19） |
| `DeferredOpenTelemetryChatClient` | 是（惰性） | 占位的聊天级遥测；`OpenTelemetryAgent` 激活它后才发 span（见第 12 章） |

> 设 `ChatClientAgentOptions.UseProvidedChatClientAsIs = true` 可完全关掉自动装饰，自己用 `ChatClientBuilder` 搭管道（上面的 `UsePerServiceCallChatHistoryPersistence()` / `UseMessageInjection()` / `UseApprovalResponseBinding()` 等扩展就是给这种场景用的，`ChatClientBuilderExtensions.cs`）。
>
> MEAI 本身还有 `.UseFunctionInvocation()`（配置 FICC，Harness 源码在用）、`.UseOpenTelemetry()`（ChatClient 层遥测，AgentOpenTelemetry 示例在用）等通用中间件，属于 MEAI 包能力，MAF 示例中按需使用。

### 4.5 AIContextProvider（上下文提供者）

**是什么**：给每次运行「补充上下文」的组件——注入消息（记忆/RAG 结果/日历）、注入工具（待办操作）、追加指令，并在运行结束后「消化」结果（提取记忆、更新状态）。它**不是包装器**，是 ChatClientAgent 在准备阶段主动调用的贡献者。

**什么时候用**：记忆、RAG、待办、模式管理、任何「每次对话都要带上/结束后要处理」的东西。MAF 的记忆/RAG/Harness 组件几乎全是 Provider。

**真实 API**（`AIContextProvider.cs`）：

```csharp
public abstract class AIContextProvider
{
    // 运行前：返回要【合并】进本次请求的上下文（推荐重写这个）
    protected virtual ValueTask<AIContext> ProvideAIContextAsync(InvokingContext context, CancellationToken ct);

    // 运行后：处理请求+响应（推荐重写这个；默认失败时跳过）
    protected virtual ValueTask StoreAIContextAsync(InvokedContext context, CancellationToken ct);

    // 状态键：Provider 的私有状态存在 session.StateBag[StateKeys] 里
    public virtual IReadOnlyList<string> StateKeys => [GetType().Name];
}

// AIContext 三件套（AIContext.cs）：
public sealed class AIContext
{
    public string? Instructions { get; set; }          // 追加指令（拼接）
    public IEnumerable<ChatMessage>? Messages { get; set; }  // 注入消息（可能进历史）
    public IEnumerable<AITool>? Tools { get; set; }    // 追加工具（仅本次运行）
}
```

**合并规则**（源码 `AIContextProvider.InvokingCoreAsync`，:146）：
- Instructions：原指令 + `"\n"` + 新指令。
- Messages：原列表.Concat(新消息)，且新消息被打上来源戳 `AgentRequestMessageSourceType.AIContextProvider`（历史存储时可按来源过滤）。
- Tools：原列表.Concat(新工具)。
- 多个 Provider **串行**调用，后一个拿到前一个合并后的结果（`ChatClientAgent.cs:828`）。
- 默认过滤器：Provide/Store 请求消息时只看 `External` 来源（即真实用户输入），避免把历史/其他 Provider 注入的消息重复处理。

**注册方式（三种，都真实存在）**：

```csharp
// ① ChatClientAgent 构造选项（最常用；Step17 真实写法）
.AsAIAgent(new ChatClientAgentOptions
{
    ChatOptions = new() { ModelId = model, Instructions = "..." },
    AIContextProviders = [new TodoListAIContextProvider(), new CalendarSearchAIContextProvider(...)],
});

// ② Agent 级：给任何 AIAgent 附加 MessageAIContextProvider（只注入消息的简化版）
agent.AsBuilder().UseAIContextProviders(new DateTimeContextProvider()).Build();

// ③ ChatClient 级：在 IChatClient 管道里挂 Provider（可丰富工具/指令；须在 Agent 运行上下文中）
chatClient.AsBuilder().UseAIContextProviders(new MyProvider()).Build();
```

**真实示例：待办清单 Provider**（`Agent_Step17_AdditionalAIContext/Program.cs:92`，有删节）：

```csharp
internal sealed class TodoListAIContextProvider : AIContextProvider
{
    // 状态存 session.StateBag，而不是 Provider 字段（一个 Provider 服务多个会话！）
    private static List<string> GetTodoItems(AgentSession? session)
        => session?.StateBag.GetValue<List<string>>(nameof(TodoListAIContextProvider)) ?? [];

    protected override ValueTask<AIContext> ProvideAIContextAsync(InvokingContext context, CancellationToken ct)
    {
        var todoItems = GetTodoItems(context.Session);
        // ...拼出 "Your todo list contains the following items: ..." 文本...
        return new ValueTask<AIContext>(new AIContext
        {
            Tools =   // 每次运行注入两个工具，模型可以操作待办
            [
                AIFunctionFactory.Create((string item) => AddTodoItem(context.Session, item),
                    "AddTodoItem", "Adds an item to the todo list."),
                AIFunctionFactory.Create((int index) => RemoveTodoItem(context.Session, index),
                    "RemoveTodoItem", "Removes an item from the todo list. Index is zero based.")
            ],
            Messages = [new ChatMessage(ChatRole.User, todoListText)]  // 把当前清单告诉模型
        });
    }
}
```

**效果**（Step17 运行逻辑）：用户说「我要去超市买牛奶」→ 模型调 `AddTodoItem` → 状态写进 session；下一轮 Provider 又把最新清单注入 → 模型始终知道待办内容；session 序列化时待办状态一起保存，恢复后还在。

**触发条件与规则**：
- `InvokingAsync`：每次 Run 准备阶段调用一次（续传令牌恢复运行时跳过）。
- `InvokedAsync`：每次 Run 结束调用，**成功失败都调**；但默认实现里失败（`InvokeException != null`）直接跳过 `StoreAIContextAsync`（`AIContextProvider.cs:294`）。
- 两个 Provider 的 `StateKeys` 不能重叠，构造 Agent 时校验，重叠抛异常（`ChatClientAgent.cs:169`）。
- `MessageAIContextProvider` 是简化基类：只重写 `ProvideMessagesAsync(InvokingContext, ct) → IEnumerable<ChatMessage>`（Step11 的 `DateTimeContextProvider`、Step17 的日历 Provider 都是它）。
- **旧文档纠错**：不存在 `agent.WithAIContext(provider)`；不存在可变的 `AIContextProviderContext`（让你 `context.Messages.Insert(...)`/`context.Tools.Add(...)`/读 `context.Response`）——正确姿势是**返回新的 AIContext**，运行后数据在 `InvokedContext.RequestMessages/ResponseMessages` 里。

### 4.6 选择指南：我想干 X，该用哪层？

```
想改用户输入 / Agent 最终输出（脱敏、护栏、翻译）      → Agent 中间件
想拦截整次运行做日志/重试/审批交互循环                  → Agent 中间件
想改某次工具调用的参数/结果，或跳过执行                 → 函数中间件
想给工具加权限检查/审计                                → 函数中间件（注意 AdditionalTools 例外）
想改发给 LLM 的最终消息/加认证头/缓存响应               → ChatClient 中间件
想观察每轮 LLM 请求（工具循环会多轮）                   → ChatClient 中间件
想每次对话注入记忆/RAG/日历/待办                       → AIContextProvider
想给模型动态补充工具                                   → AIContextProvider（或运行中改 ChatOptions.Tools）
想在对话结束后提取/存储信息                            → AIContextProvider.StoreAIContextAsync
想管理聊天历史本身（存哪、存什么、怎么取）              → ChatHistoryProvider（第 5 章）
```

### 4.7 四层组合的完整例子

Step11 就是四层全用的活教材（`Agent_Step11_Middleware/Program.cs:88-104`）：

```csharp
// ChatClient 层：clientFactory 注入 LLM 调用日志
var originalAgent = aiProjectClient.AsAIAgent(
    model: deploymentName, instructions: "...",
    tools: [AIFunctionFactory.Create(GetDateTime)],
    clientFactory: chatClient => chatClient.AsBuilder()
        .Use(getResponseFunc: ChatClientMiddleware, getStreamingResponseFunc: null).Build());

// Agent 层 + 函数层：一次 Build 叠四种
var middlewareEnabledAgent = originalAgent.AsBuilder()
    .Use(FunctionCallMiddleware)        // 函数中间件：日志
    .Use(FunctionCallOverrideWeather)   // 函数中间件：改写结果
    .Use(PIIMiddleware, null)           // Agent 中间件：脱敏
    .Use(GuardrailMiddleware, null)     // Agent 中间件：护栏
    .Build();
```

> 同一个 `Use` 方法靠**回调签名**区分是 Agent 中间件还是函数中间件：五参数 `(messages, session, options, innerAgent, ct)` 是 Agent 级；四参数 `(agent, FunctionInvocationContext, next, ct)` 是函数级。

---

## 5. 会话与聊天历史

### 5.1 AgentSession 与 StateBag

**是什么**：`AgentSession` 是一次对话的容器。`ChatClientAgent` 用的具体类型是 `ChatClientAgentSession`，里面有两类东西：
- **聊天历史**（由 ChatHistoryProvider 管理，默认存在 session 状态里）；
- **StateBag**：一个可序列化的状态字典，各组件（Provider、路由、审批旁路……）把自己的私有状态存这里，key 就是各自的 `StateKeys`。

```csharp
// 读写 StateBag（Step17 真实用法）
session.StateBag.SetValue("MyKey", myObject);
var obj = session.StateBag.GetValue<MyType>("MyKey");
```

**要点**：组件**不要**把会话状态存在自己的实例字段里——一个 Agent/Provider 实例服务多个会话，状态必须放 session（源码注释 `AIContextProvider.cs:249`）。

### 5.2 默认历史：InMemoryChatHistoryProvider

- 不配置时自动使用（`ChatClientAgent.cs:165`）。
- 历史存在 session 状态里 → **随 session 序列化一起保存**。
- 可配过滤器决定哪些消息入库，例如排除 Provider 注入的消息（Step17 真实代码）：

```csharp
ChatHistoryProvider = new InMemoryChatHistoryProvider(new InMemoryChatHistoryProviderOptions
{
    StorageInputRequestMessageFilter = messages => messages.Where(m =>
        m.GetAgentRequestMessageSourceType() != AgentRequestMessageSourceType.AIContextProvider &&
        m.GetAgentRequestMessageSourceType() != AgentRequestMessageSourceType.ChatHistory)
}),
```

### 5.3 自定义历史存储（ChatHistoryProvider）

**是什么**：把历史存到外部（数据库/向量库/Redis）的扩展点。两个核心方法（`ChatHistoryProvider.cs`）：
- `ProvideChatHistoryAsync(InvokingContext)`：运行前返回历史消息；
- `StoreChatHistoryAsync(InvokedContext)`：运行后决定存哪些新消息。

**真实示例**（`Agent_Step04_3rdPartyChatHistoryStorage/Program.cs`）：自定义 `VectorChatHistoryProvider` 把消息存进向量库，session 里只存一个 GUID key（用 `ProviderSessionState<TState>` 辅助管理状态）。序列化后的 session 很小，恢复时凭 key 去向量库取历史。另有 `Agent_Step04b_RedisChatHistoryStorage` 演示 Redis 版。

**触发条件**：`ChatClientAgentOptions.ChatHistoryProvider = new MyProvider(...)`。服务端管历史（返回 ConversationId）时本地 Provider 会被停用/冲突报错（见 3.4）。

### 5.4 会话持久化：序列化/反序列化

**真实示例**（`Agent_Step03_PersistedConversations/Program.cs`）：

```csharp
AgentSession session = await agent.CreateSessionAsync();
Console.WriteLine(await agent.RunAsync("Tell me a joke about a pirate.", session));

// 保存：注意是 agent 的方法，返回 JsonElement
JsonElement serializedSession = await agent.SerializeSessionAsync(session);
// 真实应用里写文件/数据库：File.WriteAllText("session.json", JsonSerializer.Serialize(serializedSession));

// 恢复
AgentSession resumedSession = await agent.DeserializeSessionAsync(serializedSession);
Console.WriteLine(await agent.RunAsync("Now tell the same joke in the voice of a pirate...", resumedSession));
```

**效果**：进程重启后对话继续，模型记得之前的笑话。**Provider 的私有状态（待办、记忆、路由选择）也一起序列化**（Step17 演示了打印序列化内容验证这一点）。

**旧文档纠错**：不是 `session.Serialize()` / `AgentSession.Deserialize(json)`——序列化必须通过 **agent**（`SerializeSessionAsync`/`DeserializeSessionAsync`），因为不同 Agent 实现的 session 格式不同；返回/接收的是 `JsonElement` 不是 string。

### 5.5 逐次服务调用持久化 + 循环中注入消息

**是什么**：默认整次 Run 结束才存历史（原子性）。开启 `RequirePerServiceCallChatHistoryPersistence = true` 后，工具循环里**每轮 LLM 调用后**就存一次——进程中途崩溃也能恢复中间状态（代价：可能存下「有工具调用没结果」的半成品历史）。

**配套功能**：`EnableMessageInjection = true` 后，工具代码可以通过 `MessageInjectingChatClient.EnqueueMessages(...)` 在循环中插入新用户消息，下一轮 LLM 调用会带上。

**示例**：`Agent_Step19_InFunctionLoopCheckpointing/Program.cs`（头部注释明确说明了这两个机制与取舍）。

---

## 6. 工具系统

### 6.1 函数工具（AIFunctionFactory）

见 2.2。补充要点：
- 支持异步方法、复杂参数类型（枚举/嵌套对象），`AIFunctionFactory.Create` 自动生成 JSON Schema。
- 工具描述来源：`[Description]` 特性，或 `AIFunctionFactory.Create(method, name, description)` 参数（Step17 用法）。
- 方法签名里的 `IServiceProvider` 参数会被自动注入（见 6.4 插件），`CancellationToken` 自动传递。

### 6.2 工具调用循环（FunctionInvokingChatClient）

MEAI 提供、MAF 默认装配。行为：
1. LLM 响应含 `FunctionCallContent` → 按名字在 `ChatOptions.Tools` 里找函数 → 执行 → `FunctionResultContent` 追加 → 再调 LLM。
2. 一轮里多个工具调用：默认**串行**执行；`AllowConcurrentInvocation = true`（Agent options）或 FICC 属性可开并行。
3. 遇到**声明式工具**（只有声明没有实现，如 AG-UI 前端工具）或**需审批工具** → 循环终止，把调用请求返回给调用者处理。
4. `MaximumIterationsPerRequest` 防死循环（Harness 用它限制轮数，`HarnessAgent.cs:267`）。
5. 循环中可通过 `FunctionInvokingChatClient.CurrentContext` 拿到当前 `FunctionInvocationContext`（含 `Options.Tools`）——动态工具的基础（6.5）。

### 6.3 工具审批（人在回路）

**是什么**：把工具包成 `ApprovalRequiredAIFunction`，模型每次想调它，框架不执行，而是返回一个 `ToolApprovalRequestContent` 等你批准。

**什么时候用**：发邮件、删数据、扣款等有副作用/不可逆的操作。

**真实完整流程**（`Agent_Step01_UsingFunctionToolsWithApprovals/Program.cs`）：

```csharp
// ① 包装工具
AIAgent agent = new AIProjectClient(new Uri(endpoint), new DefaultAzureCredential())
    .AsAIAgent(model: deploymentName, instructions: "You are a helpful assistant",
        tools: [new ApprovalRequiredAIFunction(AIFunctionFactory.Create(GetWeather))]);

// ② 运行，收集审批请求
AgentSession session = await agent.CreateSessionAsync();
AgentResponse response = await agent.RunAsync("What is the weather like in Amsterdam?", session);
List<ToolApprovalRequestContent> approvalRequests = response.Messages
    .SelectMany(m => m.Contents).OfType<ToolApprovalRequestContent>().ToList();

// ③ 循环：问用户 → 回传审批结果 → 再运行
while (approvalRequests.Count > 0)
{
    List<ChatMessage> userInputResponses = approvalRequests.ConvertAll(req =>
    {
        Console.WriteLine($"The agent would like to invoke: {((FunctionCallContent)req.ToolCall).Name}, reply Y to approve");
        bool approved = Console.ReadLine()?.Equals("Y", StringComparison.OrdinalIgnoreCase) ?? false;
        return new ChatMessage(ChatRole.User, [approved
            ? req.CreateResponse(approved: true)
            : req.CreateResponse(approved: false, reason: "The user rejected this tool call. Do not retry it.")]);
    });

    response = await agent.RunAsync(userInputResponses, session);   // 审批结果作为用户消息回传
    approvalRequests = response.Messages.SelectMany(m => m.Contents)
        .OfType<ToolApprovalRequestContent>().ToList();
}
Console.WriteLine($"\nAgent: {response}");
```

**效果**：批准 → 工具真正执行，模型拿到结果继续回答；拒绝 → 模型收到拒绝原因，换个方式回答（示例里明确告诉它别重试）。流式同样支持（示例注释里有 `RunStreamingAsync` 版本）。

**触发条件与框架保护（源码验证）**：
- 审批请求出现时**函数循环立即终止**，本次 Run 返回。等待期间可把 session 序列化存盘（配合 Step03）。
- **全有或全无**：一轮响应里只要有一个需审批工具，FICC 会把该轮**所有**工具调用都转成审批请求；默认的 `ApprovalNotRequiredFunctionBypassingChatClient` 会把不需审批的摘出来自动放行（存 session，下轮注入），你只处理真正要人批的（`ChatClientAgentOptions.cs:196` 注释）。
- **审批响应绑定**：`ApprovalResponseBindingChatClient` 只认框架真实发出过的请求，防伪造审批；**下一轮没被回答的请求自动拒绝**（`ChatClientAgentOptions.cs:238` 注释、Step01 注释）。
- 工具中途从「免审批」变成「需审批」：之前自动放行的决定**不会继承**，待执行调用被拒绝，模型重新发起、走正常审批（`ChatClientAgent.cs:51` 注释）。
- 旧文档纠错：`ApprovalRequiredAIFunction` 构造**没有** `onApprovalRequired` 回调参数——审批交互由**调用者**收集请求、回传响应完成（或像 Step11 那样包一个 Agent 中间件自动问控制台）。

### 6.4 插件（Plugin）与依赖注入

**是什么**：一个类组织多个工具方法，构造函数注入依赖，`AsAITools()` 显式声明暴露哪些方法。

**真实示例**（`Agent_Step12_Plugins/Program.cs`）：

```csharp
ServiceCollection services = new();
services.AddSingleton<WeatherProvider>();
services.AddSingleton<CurrentTimeProvider>();
services.AddSingleton<AgentPlugin>();
IServiceProvider serviceProvider = services.BuildServiceProvider();

AIAgent agent = new AIProjectClient(new Uri(endpoint), new DefaultAzureCredential())
    .AsAIAgent(model: deploymentName, instructions: "...",
        tools: [.. serviceProvider.GetRequiredService<AgentPlugin>().AsAITools()],
        services: serviceProvider);   // 传给 Agent，工具方法里的 IServiceProvider 参数由此解析

internal sealed class AgentPlugin(WeatherProvider weatherProvider)   // 构造函数注入
{
    public string GetWeather(string location) => weatherProvider.GetWeather(location);

    public DateTimeOffset GetCurrentTime(IServiceProvider sp, string location)  // 方法参数注入
        => sp.GetRequiredService<CurrentTimeProvider>().GetCurrentTime(location);

    public IEnumerable<AITool> AsAITools()   // 只暴露这两个方法
    {
        yield return AIFunctionFactory.Create(this.GetWeather);
        yield return AIFunctionFactory.Create(this.GetCurrentTime);
    }
}
```

**效果**：模型可调用插件方法，方法内部正常使用 DI 服务。类里其他方法不会暴露给模型。

### 6.5 动态工具（运行中扩工具集）

**是什么**：Agent 起步只带一个 `RequestTools` 工具；模型发现能力不够时调用它，函数内部往当前循环的 `ChatOptions.Tools` 里加新工具，**下一轮迭代立刻可用**。

**真实示例**（`Agent_Step20_DynamicFunctionTools/Program.cs:52`，核心片段）：

```csharp
AIFunction requestToolsFunction = AIFunctionFactory.Create(
    [Description("Request additional tools to be loaded based on a description...")] (
        [Description("A description of the functionality required, e.g. 'weather'...")] string description) =>
    {
        var context = FunctionInvokingChatClient.CurrentContext
            ?? throw new InvalidOperationException("No ambient FunctionInvocationContext available.");
        var tools = context.Options?.Tools;
        // 按关键词匹配工具目录，去重后 tools.Add(tool);
        return "Successfully loaded tools";
    }, name: "RequestTools");
```

**效果**：示例用 ChatClient 中间件打印每轮工具数，能看到 `1 tool → 2 tools → 3 tools` 的动态扩张；三轮提问（天气/时间/温度换算）按需加载对应工具集。

**触发条件**：必须在函数调用循环内（有 ambient context）；新工具在**下一次 LLM 调用**生效。

### 6.6 Agent 作为工具（嵌套 Agent）

**真实示例**（`Agent_Step09_AsFunctionTool/Program.cs`）：

```csharp
AIAgent weatherAgent = aiProjectClient.AsAIAgent(
    model: deploymentName, instructions: "You answer questions about the weather.",
    name: "WeatherAgent", description: "An agent that answers questions about the weather.",
    tools: [AIFunctionFactory.Create(GetWeather)]);

AIAgent agent = aiProjectClient.AsAIAgent(
    model: deploymentName, instructions: "You are a helpful assistant who responds in French.",
    tools: [weatherAgent.AsAIFunction()]);   // 子 Agent 变成主 Agent 的一个工具

Console.WriteLine(await agent.RunAsync("What is the weather like in Amsterdam?"));
```

**效果**：主 Agent（法语助手）把天气问题转给 weatherAgent，拿到英文结果后用法语回答。`AsAIFunction()` 生成的工具接受 `query` 字符串、返回响应文本；可用 `AIFunctionFactoryOptions` 自定义名字/描述，可传固定 session（注意并发限制，源码 `AgentExtensions.cs:69`）。

### 6.7 每请求临时工具

```csharp
// Step11 真实写法：本次 Run 追加 GetWeather（与 Agent 默认工具合并）
var options = new ChatClientAgentRunOptions(new ChatOptions
{
    Tools = [AIFunctionFactory.Create(GetWeather, name: nameof(GetWeather))]
});
var response = await agent.RunAsync("What's the current time and the weather in Seattle?", session, options);
```

合并规则：请求工具与 Agent 默认工具**取并集**（`ChatClientAgent.cs:672`）。

### 6.8 Shell 工具（执行系统命令）

**是什么**：把「跑 shell 命令」做成工具给模型用。包 `Microsoft.Agents.AI.Tools.Shell`。

**真实 API**（源码验证）：

```csharp
public abstract class ShellExecutor : IAsyncDisposable
{
    // 注意：requireApproval 默认 true！Shell 是危险工具，框架默认要求审批
    public abstract AIFunction AsAIFunction(string name = "run_shell", string? description = null, bool requireApproval = true);
}
public sealed class LocalShellExecutor : ShellExecutor    // 本机执行
public LocalShellExecutor(LocalShellExecutorOptions options)
public sealed class DockerShellExecutor : ShellExecutor   // 容器执行（默认镜像 azurelinux，默认断网）
```

`LocalShellExecutorOptions` 真实属性：`Mode`（`ShellMode.Persistent` 默认 / `Stateless`）、`Shell`/`ShellArgv`、`WorkingDirectory`、`DisableWorkingDirectoryResetOnEachCall`（默认 false：Persistent 模式每条命令前自动 cd 回工作目录；设 true 才让 cd 跨调用延续）、`Environment`、`Policy`（`ShellPolicy` 命令策略）、`Timeout`、`MaxOutputBytes`（默认 64KB）、`AcknowledgeUnsafe`（明示知晓风险）。

> ⚠️ 安全语义（源码注释强调）：工作目录重置**不限制文件访问**——命令仍可用绝对路径读任意文件，`ShellPolicy` 也只过滤命令文本。要真正隔离，用 `DockerShellExecutor`（默认断网）。旧版的 `ConfineWorkingDirectory` 选项已被替换（上游 PR #10487）。

**真实示例**（`Agent_Step21_ShellWithEnvironment/Program.cs`）：

```csharp
await using var statelessShell = new LocalShellExecutor(new() { Mode = ShellMode.Stateless, AcknowledgeUnsafe = true });
var envProvider = new ShellEnvironmentProvider(statelessShell);   // 探测 OS/shell/CWD/常用 CLI 版本，注入系统提示

var statelessAgent = aiProjectClient.AsAIAgent(new ChatClientAgentOptions
{
    ChatOptions = new()
    {
        ModelId = deploymentName,
        Instructions = Instructions,
        Tools = [statelessShell.AsAIFunction(requireApproval: false)],   // 示例演示显式关审批；生产别这么干
    },
    AIContextProviders = [envProvider],
});
```

**效果**：Persistent 模式下环境变量跨调用保留，`cd` 默认每条命令重置回工作目录（设 `DisableWorkingDirectoryResetOnEachCall = true` 后才像真终端一样延续）；Stateless 每条命令完全独立。`ShellEnvironmentProvider` 让模型知道自己在什么系统什么 shell 里，命令写得更准。
**触发条件**：模型决定调 `run_shell` 工具；默认需审批（6.3 流程）。
**纠错**：旧文档的 `AllowedCommands = [...]` 不是真实属性名，命令管控走 `ShellPolicy`。

### 6.9 CodeAct（模型写代码并执行）

**是什么**：给模型一个 `execute_code` 工具——与其瞎猜答案，不如写段 Python 跑出来。两种沙箱：

| Provider | 包 | 沙箱 | 构造 |
|---|---|---|---|
| `LocalCodeActProvider` | `Microsoft.Agents.AI.LocalCodeAct` | 本机 Python 进程（**需自行准备外部沙箱环境**） | `(string pythonExecutablePath, LocalCodeActProviderOptions?)` |
| `HyperlightCodeActProvider` | `Microsoft.Agents.AI.Hyperlight` | Hyperlight 微虚拟机（Wasm/JavaScript） | `(HyperlightCodeActProviderOptions?)`，`CreateForWasm(modulePath)` / `CreateForJavaScript()` |

**真实示例**（`AgentWithCodeAct_Step01_Interpreter/Program.cs`）：

```csharp
using var codeAct = new HyperlightCodeActProvider(HyperlightCodeActProviderOptions.CreateForWasm(guestPath));
AIAgent agent = new AIProjectClient(new Uri(endpoint), new DefaultAzureCredential())
    .AsAIAgent(new ChatClientAgentOptions
    {
        ChatOptions = new() { ModelId = deploymentName, Instructions = "...call `execute_code` instead of guessing." },
        AIContextProviders = [codeAct],   // Provider 模式：注入 execute_code 工具
    });
```

**要点**：
- `options.Tools` 可把宿主工具暴露进沙箱，代码里 `await call_tool(...)` 调用（Step02 演示敏感工具包 `ApprovalRequiredAIFunction`）。
- `ExecutionLimits`（超时）、`ApprovalMode`、`AllowedImports/BlockedImports`、`FileMounts` 等可配。
- 手动接线模式：`new HyperlightExecuteCodeFunction(options)` / `LocalExecuteCodeFunction` 当普通 `AIFunction` 传 `tools:`（Step03）。
- 托管示例：`04-hosting/FoundryHostedAgents/responses/Hosted-LocalCodeAct`。
**纠错**：不存在 `LocalCodeActAgent` 类；真实是 Provider + execute_code 工具。

### 6.10 Computer Use（操作电脑）

**真实 API**（`Microsoft.Agents.AI.Foundry/FoundryAITool.cs`，实验性）：

```csharp
FoundryAITool.CreateComputerTool()                                       // GA "computer" 工具，批量 actions
FoundryAITool.CreateComputerTool(ComputerToolEnvironment.Browser, 1026, 769)  // preview 版，单 action
```

**真实示例**（`AgentProviders/azure/Agent_With_AzureOpenAIResponses_ComputerUse/Program.cs`）：

```csharp
AIAgent agent = projectClient.GetProjectOpenAIClient().GetResponsesClient()
    .AsIChatClient(deploymentName)
    .AsAIAgent(name: "ComputerAgent", instructions: "You are a computer automation assistant.",
        tools: [FoundryAITool.CreateComputerTool()]);
```

**机制**：模型返回 `ComputerCallResponseItem`（鼠标/键盘/截图动作），**应用侧**执行动作后回传 `ComputerCallOutputResponseItem`（截图先经 `IHostedFileClient` 上传拿文件 ID，Foundry 拒绝大内联图），并确认 `PendingSafetyChecks`。即「模型指挥、你的代码动手」的循环。

---

## 7. 结构化输出

**是什么**：让模型按指定 JSON Schema 返回，而不是自由文本。四种真实用法（全部来自 `Agent_Step02_StructuredOutput/Program.cs`）：

**① ChatOptions.ResponseFormat + 手动反序列化**（类型运行时才知道/只需 JSON 文本时）：

```csharp
AIAgent agent = aiProjectClient.AsAIAgent(new ChatClientAgentOptions
{
    Name = "HelpfulAssistant",
    ChatOptions = new()
    {
        ModelId = deploymentName,
        Instructions = "You are a helpful assistant.",
        ResponseFormat = ChatResponseFormat.ForJsonSchema<CityInfo>()   // MEAI 的 API
    }
});
AgentResponse response = await agent.RunAsync("Provide information about the capital of France.");
CityInfo cityInfo = JsonSerializer.Deserialize<CityInfo>(response.Text)!;
```

**② 泛型 RunAsync\<T\>**（编译期已知类型，最省事）：

```csharp
AIAgent agent = aiProjectClient.AsAIAgent(deploymentName, name: "HelpfulAssistant", instructions: "...");
AgentResponse<CityInfo> response = await agent.RunAsync<CityInfo>("Provide information about the capital of France.");
CityInfo cityInfo = response.Result;   // 直接拿强类型对象
```

**③ 流式 + 组装**：

```csharp
var updates = agent.RunStreamingAsync("Provide information about the capital of France.");
AgentResponse full = await updates.ToAgentResponseAsync();   // 攒齐再反序列化
CityInfo cityInfo = JsonSerializer.Deserialize<CityInfo>(full.Text)!;
```

**④ UseStructuredOutput 中间件**（模型/Agent 不支持原生结构化输出时，用另一个 chatClient 把文本转成结构化数据）：

```csharp
agent = agent.AsBuilder()
    .UseStructuredOutput(meaiChatClient)   // AIAgentStructuredOutput.cs
    .Build();
AgentResponse<CityInfo> response = await agent.RunAsync<CityInfo>("...");
```

**触发条件**：①③需模型支持 JSON Schema 约束；②内部自动设置 ResponseFormat；④用于不支持的模型（示例甚至故意用中间件移除 ResponseFormat 来模拟不支持的场景）。

**旧文档纠错**：不是 `ResponseFormat.CreateJsonSchema<T>()`，正确是 MEAI 的 `ChatResponseFormat.ForJsonSchema<T>()`；也不是 `response.Deserialize<T>()`，正确是 `JsonSerializer.Deserialize<T>(response.Text)` 或泛型 `RunAsync<T>` 的 `.Result`。

---

## 8. 多模态（图片输入）

**真实示例**（`Agent_Step08_UsingImages/Program.cs`）：

```csharp
ChatMessage message = new(ChatRole.User, [
    new TextContent("What do you see in this image?"),
    await DataContent.LoadFromAsync("Assets/walkway.jpg"),   // MEAI DataContent：本地文件加载
]);

var session = await agent.CreateSessionAsync();
await foreach (var update in agent.RunStreamingAsync(message, session))
{
    Console.WriteLine(update);
}
```

**效果**：模型描述图片内容（视觉理解）。

**要点**：一条 `ChatMessage` 可含多个 `AIContent`（文本+图片+…）。MEAI 还提供 `UriContent`（URL 引用）、`ImageContent` 等类型；本地文件用 `DataContent.LoadFromAsync` 最方便。需要模型本身支持视觉（如 gpt-5.4-mini / qwen-vl 等）。

---

## 9. 后台响应与流式断点续传

**是什么**：长任务不阻塞等待——非流式启动后拿 `ContinuationToken` 轮询取结果；流式中断后凭令牌从断点继续。

**什么时候用**：超长生成（示例：写一本关于太空水獭的小说）、网络不稳的移动端/服务端场景。

**真实示例**（`Agent_Step14_BackgroundResponses/Program.cs`）：

```csharp
// 非流式：启动 + 轮询
AgentRunOptions options = new() { AllowBackgroundResponses = true };
AgentSession session = await agent.CreateSessionAsync();
AgentResponse response = await agent.RunAsync("Write a very long novel about otters in space.", session, options);

while (response.ContinuationToken is { } token)
{
    await Task.Delay(TimeSpan.FromSeconds(2));
    options.ContinuationToken = token;
    response = await agent.RunAsync(session, options);   // 注意：续传时不带新消息
}
Console.WriteLine(response.Text);

// 流式：中断 + 续传
options = new() { AllowBackgroundResponses = true };
session = await agent.CreateSessionAsync();
AgentResponseUpdate? lastReceivedUpdate = null;
await foreach (var update in agent.RunStreamingAsync("Write a very long novel...", session, options))
{
    Console.Write(update.Text);
    if (update.ContinuationToken is not null) lastReceivedUpdate = update;  // 记住最后一个带令牌的 update
    if (update.Text.Length > 0) break;   // 模拟断线
}
options.ContinuationToken = lastReceivedUpdate?.ContinuationToken;
await foreach (var update in agent.RunStreamingAsync(session, options))   // 从断点继续
{
    Console.Write(update.Text);
}
```

**触发条件与限制（源码验证）**：
- 需要底层服务支持：对 ChatClientAgent 而言，示例注释写明目前仅 OpenAI Responses 支持；`A2AAgent` 也支持同一套抽象（见 15.2）。不支持时该选项被忽略（`AgentRunOptions.cs:78`）。
- **必须提供 session**，否则抛异常（`ChatClientAgent.cs:762`）。
- 续传请求**不允许带新消息**（`ChatClientAgent.cs:780`）。
- 令牌是实验特性（`[Experimental]`）；MAF 会把底层令牌包一层（`ChatClientAgentContinuationToken`），带上输入消息与已收 update，便于恢复时持久化。
- 带工具 + 持久化的完整场景见 `Agent_Step10_BackgroundResponsesWithToolsAndPersistence`。

---

## 10. 多模型路由

**是什么**：一个 Agent 背多个模型（路由），会话中途可切换，**历史不丢**——因为历史在客户端，切路由后完整重放给新模型。

**真实示例**（`Agent_Step24_MultiModelRouting/Program.cs`）：

```csharp
var routingClient = new RoutePersistingRoutingChatClient(
    new Dictionary<string, IChatClient>
    {
        [primaryModel] = responsesClient.AsIChatClientWithStoredOutputDisabled(primaryModel),
    },
    new RoutePersistingRoutingChatClientOptions { DefaultRoute = primaryModel });

routingClient.Routes[secondaryModel] = responsesClient.AsIChatClientWithStoredOutputDisabled(secondaryModel);

AIAgent agent = routingClient.AsAIAgent(new ChatClientAgentOptions
{
    Name = "Router",
    ChatOptions = new() { Instructions = "You are a helpful assistant. Always state which model you are when asked." },
    ChatHistoryProvider = new InMemoryChatHistoryProvider(),   // 历史必须在客户端，切换才不丢
});

AgentSession session = await agent.CreateSessionAsync();
routingClient.GetActiveRoute(session);          // 查当前路由
routingClient.SetActiveRoute(session, secondaryModel);  // 切路由（存进 session.StateBag，随会话持久化）
```

**效果**：示例交互循环里输入 `/route gpt-5.4` 切换模型，对话上下文无缝延续；路由选择序列化在 session 里，恢复后仍生效。

**触发条件**：路由客户端本身是一个 `IChatClient`，按 session 状态选路；`AsIChatClientWithStoredOutputDisabled` 关闭服务端存储是前提（否则历史在服务端，换模型就断了）。

**旧文档纠错**：不存在 `MultiModelRouter` / `ModelRoute` 类；真实 API 是 `RoutePersistingRoutingChatClient`（源码 `dotnet/src/Microsoft.Agents.AI/ChatClient/RoutePersistingRoutingChatClient.cs`）。

---

## 11. 声明式 Agent

**是什么**：用 YAML 文本定义 Agent 的人设/模型参数/输出 Schema，运行时加载。

**真实示例**（`Agent_Step16_Declarative/Program.cs`）：

```csharp
IChatClient chatClient = aiProjectClient.GetProjectOpenAIClient().GetResponsesClient().AsIChatClient(deploymentName);

var text = """
    kind: Prompt
    name: Assistant
    description: Helpful assistant
    instructions: You are a helpful assistant. You answer questions in the language specified by the user. You return your answers in a JSON format.
    model:
        options:
            temperature: 0.9
            topP: 0.95
    outputSchema:
        properties:
            language:
                type: string
                required: true
                description: The language of the answer.
            answer:
                type: string
                required: true
                description: The answer text.
    """;

var agentFactory = new ChatClientPromptAgentFactory(chatClient);
var agent = await agentFactory.CreateFromYamlAsync(text);
Console.WriteLine(await agent!.RunAsync("Tell me a joke about a pirate in English."));
```

**效果**：不写 C# 配置代码，改 YAML 即改 Agent 行为；outputSchema 自动变成结构化输出约束。

**旧文档纠错**：不存在 `DeclarativeAgentLoader.LoadFromYaml`；真实 API 是 `ChatClientPromptAgentFactory.CreateFromYamlAsync`（包 `Microsoft.Agents.AI.Declarative`）。

---

## 12. 可观测性（OpenTelemetry）

**是什么**：给 Agent 运行加分布式追踪。三层 span：
- `invoke_agent`（Agent 级，OpenTelemetryAgent 发出，属性含 `gen_ai.agent.id/name/description`、`gen_ai.operation.name`、`gen_ai.provider.name`，源码 `OpenTelemetryConsts.cs`）；
- `chat`（每轮 LLM 调用，由被激活的 `DeferredOpenTelemetryChatClient` 发出，位置在 FICC **之下**，保证聊天 span 先闭合）；
- `execute_tool`（每次工具执行，MEAI FICC 发出）。

**真实示例**（`Agent_Step05_Observability/Program.cs`）：

```csharp
string sourceName = Guid.NewGuid().ToString("N");
using var tracerProvider = Sdk.CreateTracerProviderBuilder()
    .ConfigureResource(r => r.AddAttributes([new("microsoft.agent-framework", "True")]))
    .AddSource(sourceName)              // 采集这个活动源
    .AddConsoleExporter()               // 输出到控制台
    // 可选：.AddAzureMonitorTraceExporter(...)  上报 Application Insights
    .Build();

AIAgent agent = new AIProjectClient(new Uri(endpoint), new DefaultAzureCredential())
    .AsAIAgent(model: deploymentName, instructions: "You are good at telling jokes.", name: "Joker")
    .AsBuilder()
    .UseOpenTelemetry(sourceName: sourceName)   // 正确写法：builder 扩展
    .Build();

Console.WriteLine(await agent.RunAsync("Tell me a joke about a pirate."));
```

**效果**：每次运行控制台打印 span 树：invoke_agent → chat →（如有工具）execute_tool → chat…，可看出每轮耗时、token 用量，排查「模型慢还是工具慢」。

**触发条件**：`UseOpenTelemetry` 默认 sourceName 为 `"Experimental.Microsoft.Agents.AI"`（不传时）；TracerProvider 必须 `AddSource` 对应名字才收得到。`OpenTelemetryAgent` 会自动激活管道里的 DeferredOpenTelemetryChatClient 槽位（`OpenTelemetryAgent.cs:289`）。

**进阶：双层埋点**（`AgentOpenTelemetry/Program.cs` 真实写法）——Agent 层和 ChatClient 层各装一次，`EnableSensitiveData = true` 才记录消息内容（敏感，生产慎开）；该示例还演示 OTLP 导出到 Aspire Dashboard（`http://localhost:4317`）和自定义指标（`agent_interactions_total`、`agent_response_time_seconds`）：

```csharp
var agent = aiProjectClient.AsAIAgent(model: deploymentName, instructions: "...",
        tools: [AIFunctionFactory.Create(GetWeatherAsync)],
        clientFactory: client => client.AsBuilder()
            .UseFunctionInvocation()
            .UseOpenTelemetry(sourceName: SourceName, configure: cfg => cfg.EnableSensitiveData = true)  // chat 层
            .Build())
    .AsBuilder()
    .UseOpenTelemetry(sourceName: SourceName, configure: cfg => cfg.EnableSensitiveData = true)          // agent 层
    .Build();
```

**旧文档纠错**：不是 `agent.Use(new OpenTelemetryAgent(serviceName: "my-agent"))`；构造参数叫 `sourceName`，且推荐走 `.AsBuilder().UseOpenTelemetry(...)`。日志中间件同理走 `.UseLogging(loggerFactory)`。

---

## 13. MCP（Model Context Protocol）

**是什么**：MCP 是一个开放协议，让 Agent 用统一方式连接外部「工具服务器」。别人把工具（查 GitHub、查文档、分析数据……）做成 MCP 服务器，你的 Agent 连上去就能用，不用自己写集成代码。MCP 客户端来自外部 NuGet 包 `ModelContextProtocol`（仓库统一版本见 `dotnet/Directory.Packages.props`）。

### 13.1 连接 MCP 服务器，把工具给 Agent

**真实示例**（`dotnet/samples/02-agents/ModelContextProtocol/Agent_MCP_Server/Program.cs`——注意这个目录名叫 Server，实际演示的是**客户端**连接 GitHub MCP 服务器）：

```csharp
// stdio 方式：拉起一个本地进程当 MCP 服务器
await using var mcpClient = await McpClient.CreateAsync(new StdioClientTransport(new()
{
    Name = "MCPServer",
    Command = "npx",
    Arguments = ["-y", "--verbose", "@modelcontextprotocol/server-github"],
}));

// 列出服务器上的工具。McpClientTool 本身就是 AIFunction，直接当工具用
var mcpTools = await mcpClient.ListToolsAsync();

AIAgent agent = new OpenAIClient(...)
    .GetChatClient(deploymentName)
    .AsAIAgent(instructions: "You answer questions related to GitHub repositories only.",
               tools: [.. mcpTools.Cast<AITool>()]);
```

HTTP 方式（`Agent_MCP_PerRun_AuthHeaders/Program.cs`）：

```csharp
await using var mcpClient = await McpClient.CreateAsync(new HttpClientTransport(new()
{
    Endpoint = serverEndpoint,
    Name = "Microsoft Learn MCP",
    TransportMode = HttpTransportMode.StreamableHttp,
}, httpClient));
IList<McpClientTool> mcpTools = await mcpClient.ListToolsAsync();
```

**效果**：模型像调用本地函数一样调用远程 MCP 工具；调用经 MCP 协议转发到服务器执行，结果回流进工具循环。

**触发条件**：`McpClient.CreateAsync(transport)` 建立连接（stdio 拉起子进程 / HTTP 连远端）；`ListToolsAsync()` 拿到工具清单后传给 `AsAIAgent(tools: ...)`。

**旧文档纠错**：不是 `McpClient.ConnectAsync(url)`，也没有 `client.AsAIFunctions()`——正确是 `CreateAsync` + `ListToolsAsync`（返回的 `McpClientTool` 继承 `AIFunction`）。

### 13.2 MCP 认证

仓库演示了两条真实路径（**没有** `McpClientOptions.Authentication = new ApiKeyAuthentication(...)` 这种写法）：

**① OAuth**（`Agent_MCP_Server_Auth/Program.cs`）：配置在 HTTP transport 上：

```csharp
var transport = new HttpClientTransport(new()
{
    Endpoint = new Uri(serverUrl),
    Name = "Secure Weather Client",
    OAuth = new()
    {
        DynamicClientRegistration = new() { ClientName = "ProtectedMcpClient" },
        RedirectUri = new Uri("http://localhost:1179/callback"),
        AuthorizationCallbackHandler = HandleAuthorizationCallbackAsync,  // 开浏览器授权、本地监听回调
    }
}, httpClient, consoleLoggerFactory);
await using var mcpClient = await McpClient.CreateAsync(transport, loggerFactory: consoleLoggerFactory);
```

**② 每请求（per-run）认证头**（`Agent_MCP_PerRun_AuthHeaders/Program.cs`）：自定义 `HttpClient` + `DelegatingHandler` + `AsyncLocal` 作用域——每次 Agent 运行前设置当前用户令牌，Handler 在每个 HTTP 请求上现读令牌，且**只在 HTTPS + 目标 origin 与服务器完全一致时**才附加 `Authorization: Bearer`（防重定向泄令牌）。适合多租户 SaaS：同一个 MCP 连接，不同用户带不同令牌。

### 13.3 MCP 长时任务（Tasks 扩展）

**是什么**：工具执行很久（分析大数据集）时，MCP Tasks 扩展让服务器先返回「任务已创建」，客户端自动轮询到完成——**对 Agent 完全透明**，模型只看到一次普通的工具调用。

**真实示例**（`Agent_MCP_LongRunningTask_Client/Program.cs`）：

```csharp
// 客户端：用带任务感知的工具列表（MAF 扩展方法）
var mcpTools = await mcpClient.ListAgentToolsWithTasksAsync();
AIAgent agent = ...AsAIAgent(instructions: "...", tools: [.. mcpTools.Cast<AITool>()]);

// 服务器端：启用 Tasks
builder.Services.AddMcpServer(o => o.ServerInfo = new Implementation { Name = "DatasetAnalyzer", Version = "1.0.0" })
    .WithStdioServerTransport()
    .WithTools<DatasetAnalysisTools>()
    .WithTasks(new InMemoryMcpTaskStore());
```

**机制**（源码 `Microsoft.Agents.AI.Mcp/McpClientTaskExtensions.cs`、`TaskAwareMcpClientAIFunction.cs`）：
- 每个工具被包成任务感知版本；调用走 `CallToolAsTaskAsync`。
- 服务器不支持 Tasks → 直接拿内联结果（自动兼容）；支持 → 按服务器给的间隔轮询 `tasks/get`（默认 1000ms，可配上下限）。
- 本地取消时尽力发送 `tasks/cancel`；`input_required` 状态有防卡死计数。
- 可配 `McpTaskOptions`：`MinimumPollingInterval`/`MaximumPollingInterval`/`CancelRemoteTaskOnLocalCancellation`/`MaxConsecutiveStuckPolls` 等。

**旧文档纠错**：不存在 `CallToolWithTaskSupportAsync`；正确是 `ListAgentToolsWithTasksAsync()`。

### 13.4 把你的 Agent 暴露为 MCP 工具

**真实示例**（`Agent_Step07_AsMcpTool/Program.cs`）：

```csharp
// Agent → AIFunction → MCP 工具（名字/描述自动取自 Agent）
McpServerTool tool = McpServerTool.Create(agent.AsAIFunction());

HostApplicationBuilder builder = Host.CreateEmptyApplicationBuilder(settings: null);
builder.Services
    .AddMcpServer()
    .WithStdioServerTransport()
    .WithTools([tool]);
await builder.Build().RunAsync();
```

**效果**：别的 MCP 客户端（Claude Desktop、其他 Agent……）连上这个进程，就能把你的 Agent 当一个工具调用。

**旧文档纠错**：不存在 `app.MapMcpServer(agent)`；正确是 `McpServerTool.Create(agent.AsAIFunction())` + MCP SDK 的 `AddMcpServer().WithTools(...)`。

---

## 14. MCP Skills 系统

**是什么**：Skills 是 MCP 的扩展能力——服务器不只提供工具，还提供「技能包」：一份 `SKILL.md` 说明书 + 参考资源 + 配套工具。Agent 先读说明书学会怎么干这类活，再按需调用技能工具。可以理解为「给 Agent 外挂可动态发现的操作手册」。

**什么时候用**：能力很多、不想把所有工具一次性塞给模型（省 token、减干扰）；希望能力包独立更新、多服务器聚合。

### 14.1 真实用法（客户端）

**真实示例**（`dotnet/samples/02-agents/AgentSkills/Agent_Step06_McpBasedSkills/Program.cs`）：

```csharp
await using McpClient client = await McpClient.CreateAsync(new StdioClientTransport(new()
{
    Name = "skills-server",
    Command = "dotnet",
    Arguments = [thisAssemblyPath, "--server"],   // 示例把自己当服务器拉起
}));

// 构建技能 Provider（它是一个 AIContextProvider！）
var skillsProvider = new AgentSkillsProviderBuilder()
    .UseMcpSkills(client)      // 注意：UseMcpSkills，不是 WithMcpSkills
    .DisableCaching()          // MCP 源自己管 TTL 缓存，官方建议关掉外层缓存
    .Build();

AIAgent agent = new AIProjectClient(new Uri(endpoint), new DefaultAzureCredential())
    .AsAIAgent(new ChatClientAgentOptions
    {
        Name = "SkillsAgent",
        ChatOptions = new() { ModelId = deploymentName, Instructions = "You are a helpful assistant. Use available skills to answer the user." },
        AIContextProviders = [skillsProvider],   // 挂 Provider，没有 skills: 参数
    })
    .AsBuilder()
    .UseToolApproval(new ToolApprovalAgentOptions
    {
        AutoApprovalRules = [AgentSkillsProvider.AllToolsAutoApprovalRule],  // 演示用自动批准；生产应人工审批
    })
    .Build();
```

**效果**：Agent 运行时自动发现服务器上的技能，把技能说明/工具注入上下文；模型按用户问题选择合适技能执行。

### 14.2 核心类与机制（源码验证）

| 类 | 位置 | 要点 |
|---|---|---|
| `AgentMcpSkillsSource` | `Microsoft.Agents.AI.Mcp/Skills/AgentMcpSkillsSource.cs` | 构造 `(McpClient, AgentMcpSkillsSourceOptions?, ILoggerFactory?)`；`GetSkillsAsync(AgentSkillsSourceContext, ct)` **必须传 context** |
| `AgentMcpSkill` | 同目录 `AgentMcpSkill.cs` | `GetContentAsync(ct)` 读 SKILL.md 文本；`GetResourceAsync(name, ct)` 读支撑资源（找不到/路径越界返回 null）；`NeedsRefresh` 是 **internal** |
| `McpSkillsCatalog` | 同目录 | 列表缓存 + TTL + 限额 + 刷新排队 |
| `AgentSkillsProvider` | `Microsoft.Agents.AI/Skills/AgentSkillsProvider.cs` | 继承 `AIContextProvider`，所以走 `AIContextProviders` 注册 |

**触发条件/行为细节**：
- 服务器必须在 capabilities 声明 `io.modelcontextprotocol/skills` 扩展，否则**不发请求直接返回空列表**。
- 技能列表走 `skills/list`（分页，每页带 TTL）；**任一页过期**后下次 `GetSkillsAsync` 重新拉取；TTL 缺失/0 → 每次都拉。
- 列出技能**不下载文件**；SKILL.md 与资源在被请求时才经 `resources/read` 懒加载。
- manifest 型资源校验 size + SHA256；不匹配 → 该技能排队刷新（`NeedsRefresh`），下次 `GetSkillsAsync` 用 `skills/get` 刷新。**刷新只在请求时发生，没有后台刷新**。
- 缓存分区：服务器标记 `cacheScope: private` 的响应，客户端必须配 `CacheIsolationKeySelector`（按用户隔离缓存），否则抛异常。

**`AgentMcpSkillsSourceOptions` 真实属性**（旧文档的 `DefaultTimeToLive` 不存在）：

| 属性 | 默认 |
|---|---|
| `MaxPageCount` | 10 |
| `MaxSkillCount` | 100 |
| `ResourceMaxCount` | 512 |
| `MaxResourceSizeBytes` | 16 MiB |
| `TtlResolver` | null（覆盖服务器 TTL 用这个） |
| `CacheIsolationKeySelector` | null（private 缓存必配） |
| `MaxCachedPartitions` / `PartitionSlidingExpiration` / `PartitionAbsoluteExpiration` | 100 / null / null |

### 14.3 服务器端怎么提供 Skills

同示例 `--server` 模式：`AddMcpServer` 时在 `Capabilities.Extensions` 里声明 `["io.modelcontextprotocol/skills"] = new JsonObject()`，注册 `skills/list` 请求处理器，资源用 `[McpServerResource(UriTemplate = "skill://unit-converter/SKILL.md", ...)]` 声明，返回 `ReadResourceResult { Contents, TimeToLive, CacheScope }`。

**旧文档纠错汇总**：`WithMcpSkills` → `UseMcpSkills`；`AsAIAgent(skills: ...)` → `AIContextProviders = [provider]`；`skill.GetInstructionsAsync()` → `GetContentAsync()`；`DefaultTimeToLive` → `TtlResolver`。

---

## 15. A2A（Agent-to-Agent 协议）

**是什么**：A2A 是让**不同框架/不同进程/不同公司**的 Agent 互相调用的开放协议。你的 MAF Agent 可以调用远程 A2A Agent，也可以把自己暴露成 A2A 服务给别人调。

### 15.1 调用远程 Agent（客户端）

**真实示例**（`dotnet/samples/02-agents/A2A/A2AAgent_BasicUsage/Program.cs`）：

```csharp
A2ACardResolver agentCardResolver = new(new Uri(a2aAgentHost));

// 安全校验（上游 PR #10477 新增）：Card 里的服务地址默认只允许 https；
// 本地 http 调试服务器需显式放行
A2AAgentOptions agentOptions = new()
{
    AllowAgentCardHostsInsecureHttp = a2aAgentHost.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
};

// 只允许 Card 指向与拉取地址相同的 host（allowedHosts 白名单）
AIAgent agent = await agentCardResolver.GetAIAgentAsync([new Uri(a2aAgentHost).Host], agentOptions);

AgentResponse response = await agent.RunAsync("Tell me a joke about a pirate.");
```

**机制**：
- `A2ACardResolver`（A2A SDK）从服务器拉 **Agent Card**（名片：名字/描述/技能/支持的协议与输入输出模式）。`GetAgentCardAsync()` 在 **resolver** 上，不在 A2AAgent 上。
- `GetAIAgentAsync(allowedHosts, ...)` / `card.AsAIAgent(allowedHosts, ...)` / `a2aClient.AsAIAgent()` 是 MAF 的扩展（`Microsoft.Agents.AI.A2A/Extensions/`），把远程 Agent 包成本地 `AIAgent`——之后 `RunAsync`/`RunStreamingAsync`/session 用法与本地 Agent 一致。**前两个必须传 allowedHosts 白名单**（防 Card 把调用引到恶意主机）。
- `A2AAgent` 构造函数接收 `IA2AClient`（不是 Uri）：`A2AAgent(IA2AClient, A2AAgentOptions?, ILoggerFactory?)`。`A2AAgentOptions`：`Id / Name / Description / AllowAgentCardHostsInsecureHttp`。

**协议选择**（`A2AAgent_ProtocolSelection/Program.cs`）：

```csharp
// gRPC 需要先注册客户端工厂
A2AGrpcClientRegistration.Register();

AgentCard agentCard = await agentCardResolver.GetAgentCardAsync();
AIAgent agent = agentCard.AsAIAgent([new Uri(a2aAgentHost).Host], options: new A2AClientOptions
{
    PreferredBindings = [ProtocolBindingNames.Grpc]   // 或 HttpJson / JsonRpc（字符串常量）
});
```

默认偏好 HTTP+JSON，JSON-RPC 兜底；**没有 `A2AProtocol` 枚举**。

### 15.2 长时任务轮询

**真实示例**（`A2AAgent_PollingForTaskCompletion/Program.cs`）：

```csharp
AgentSession session = await agent.CreateSessionAsync();
AgentRunOptions options = new() { AllowBackgroundResponses = true };   // 服务器立即返回 task

AgentResponse response = await agent.RunAsync("Conduct a comprehensive analysis...", session, options: options);
while (response.ContinuationToken is { } token)
{
    await Task.Delay(TimeSpan.FromSeconds(2));
    response = await agent.RunAsync(session, options: new AgentRunOptions { ContinuationToken = token });
}
```

**机制**（`A2AAgent.cs`）：`AllowBackgroundResponses=true` → 发送 `ReturnImmediately=true`；任务处于 `Submitted/Working` 状态时响应带续传令牌；带令牌再 Run 内部走 `GetTaskAsync` 查状态。**必须提供 session**；续传不能带新消息。与第 9 章后台响应是同一套抽象。

**旧文档纠错**：不存在 `SubmitTaskAsync`/`GetTaskStatusAsync`。

### 15.3 流式断线重连

**真实示例**（`A2AAgent_StreamReconnection/Program.cs`）：

```csharp
ResponseContinuationToken? continuationToken = null;
await foreach (var update in agent.RunStreamingAsync("...", session))
{
    if (update.ContinuationToken is { } token) continuationToken = token;
    break;   // 模拟断线
}
if (continuationToken is not null)
{
    await foreach (var update in agent.RunStreamingAsync(session, options: new() { ContinuationToken = continuationToken }))
    {
        Console.WriteLine(update.Text);
    }
}
```

**注意与 OpenAI Responses 的区别**（源码验证）：A2A 的令牌**只出现在代表 task 的第一个 update** 上；重连**不是从断点续传**，而是重新订阅同一任务流（先收当前状态快照，再收后续更新）；任务已终态时订阅失败会自动回退 `GetTaskAsync` 拿最终结果。另有 `CreateSessionAsync(contextId)` / `CreateSessionAsync(contextId, taskId)` 续接已有会话。

**旧文档纠错**：A2AAgent 上没有 `ResumeStreamingAsync`（那是工作流 checkpoint 的 API）。

### 15.4 远程 Agent 作为工具

```csharp
// 整体一个工具（A2AAgent_AsFunctionTool/Program.cs）
AIAgent a2aAgent = agentCard.AsAIAgent([new Uri(a2aAgentHost).Host]);
AIAgent agent = aiProjectClient.AsAIAgent(model: model, instructions: "...",
    tools: [a2aAgent.AsAIFunction()]);

// 按 AgentCard.Skills 逐个建工具（A2AAgent_Skills/Program.cs）：
// 遍历 card.Skills，用 AIFunctionFactory.Create(RunAgentAsync, new AIFunctionFactoryOptions
// { Name = FunctionNameSanitizer.Sanitize(skill.Name), Description = ... }) 手工包装
```

**旧文档纠错**：不存在 `AsFunctionTool("名字")`；正确是 `AsAIFunction()`（可传 `AIFunctionFactoryOptions` 改名），逐技能工具是手工 `AIFunctionFactory.Create` 包装。

### 15.5 把自己暴露为 A2A 服务器

**真实示例**（`dotnet/samples/05-end-to-end/A2AClientServer/A2AServer/Program.cs`）：

```csharp
AgentCard policyAgentCard = PolicyAgentCard.Create(agentUrl);   // 手工构造名片

builder.AddA2AServer(policyAgent, options =>
{
    options.ServerOptions = new A2AServerOptions
    {
        SupportsStreaming = policyAgentCard.Capabilities.Streaming == true,
        SupportedInputModes = [...],
    };
});

var app = builder.Build();
app.MapA2AHttpJson(policyAgent, "/");      // HTTP+JSON 绑定
app.MapA2AJsonRpc(policyAgent, "/");       // JSON-RPC 绑定
app.MapWellKnownAgentCard(policyAgentCard); // 名片发布到 /.well-known/... 发现端点
await app.RunAsync();
```

**要点（示例注释原文强调）**：
- 两步走：先 `AddA2AServer` 注册，再 `MapA2AHttpJson`/`MapA2AJsonRpc` 映射端点（都标 `[Experimental]`）。
- **不自动加认证授权**：生产要自己 `RequireAuthorization()`；多租户要注册 `AgentIsolationKeyProvider`（如 `UseClaimsBasedAgentIsolation(...)`），否则知道 contextId 就能读别人会话。
- 默认 `NoopAgentSessionStore`（会话不跨请求持久化）；要多轮需注册 `AgentSessionStore`（如 `InMemoryAgentSessionStore`）。
- DI 风格：`agentBuilder.AddA2AServer()` + `app.MapA2AHttpJson(agentBuilder, "/a2a/pirate")`（见 `AgentWebChat` 端到端示例）。

**旧文档纠错**：不存在 `app.MapA2AServer(agent)`。另：`Microsoft.Agents.AI.Foundry.Hosting.A2A` 目前是**空占位项目**（只有 csproj，不可打包），不要引用它的 API。

---

## 16. 记忆系统

### 16.0 先分清两条管道（旧文档最大的混淆）

| 管道 | 基类 | 管什么 | 注册位置 |
|---|---|---|---|
| **语义记忆** | `AIContextProvider` / `MessageAIContextProvider` | 从对话中提取/检索「值得记住的信息」（偏好、事实），按需注入 | `ChatClientAgentOptions.AIContextProviders` |
| **聊天历史** | `ChatHistoryProvider` | 完整消息记录的存取（第 5 章） | `ChatClientAgentOptions.ChatHistoryProvider` |

**通用触发时机**（源码验证）：记忆**写入**发生在一次成功调用结束后（`InvokedAsync`→`StoreAIContextAsync`，失败默认跳过）；记忆**检索**发生在下一次调用开始前（`InvokingAsync`）。请求消息默认只取 `External` 来源（真实用户输入），避免把历史/其他 Provider 注入的消息重复入库。

**组合多种记忆**：没有 `CompositeContextProvider` 这种类——直接 `AIContextProviders = [p1, p2, ...]` 放多个，框架按顺序串联。

### 16.1 ChatHistoryMemoryProvider（向量语义记忆，核心包）

**是什么**：把每轮对话消息存进向量库；下次提问前按语义相似度召回相关旧消息注入上下文。

**真实示例**（`AgentWithMemory_Step01_ChatHistoryMemory/Program.cs`）：

```csharp
VectorStore vectorStore = new InMemoryVectorStore(new InMemoryVectorStoreOptions
{
    EmbeddingGenerator = aiProjectClient.GetProjectOpenAIClient()
        .GetEmbeddingClient(embeddingDeploymentName).AsIEmbeddingGenerator()
});

AIAgent agent = aiProjectClient.AsAIAgent(new ChatClientAgentOptions
{
    ChatOptions = new() { ModelId = deploymentName, Instructions = "You are good at telling jokes." },
    AIContextProviders = [new ChatHistoryMemoryProvider(
        vectorStore,
        collectionName: "chathistory",
        vectorDimensions: 3072,
        session => new ChatHistoryMemoryProvider.State(
            storageScope: new() { UserId = "UID1", SessionId = Guid.NewGuid().ToString() },
            searchScope: new() { UserId = "UID1" }))]   // 存按会话、搜按用户 = 跨会话记忆
});
```

**触发条件/行为**（源码 `Memory/ChatHistoryMemoryProvider.cs`）：
- 默认 `SearchTime = BeforeAIInvoke`：每次调用前用当前请求文本做语义搜索，取 `MaxResults`（默认 3）条，拼成一条 user 消息注入（前缀 `## Memories...`）。
- `SearchTime = OnDemandFunctionCalling`：改为暴露一个 `Search` 函数工具，模型按需调用。
- Scope 四字段：`ApplicationId / AgentId / SessionId / UserId`。**跨会话记忆的关键就是存储带 SessionId、搜索只按 UserId**。
- 旧文档纠错：构造不是 `new ChatHistoryMemoryProvider(session)`；会话状态经 `stateInitializer` 回调初始化，存 session.StateBag。

### 16.2 Mem0Provider（Mem0 云服务）

**真实示例**（`AgentWithMemory_Step02_MemoryUsingMem0/Program.cs`）：

```csharp
using HttpClient mem0HttpClient = new();
mem0HttpClient.BaseAddress = new Uri(mem0ServiceUri);
mem0HttpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Token", mem0ApiKey);

AIContextProviders = [new Mem0Provider(mem0HttpClient,
    stateInitializer: _ => new(new Mem0ProviderScope { ApplicationId = "getting-started-agents", UserId = "sample-user" }))]
```

**行为**：调用前调 Mem0 `SearchAsync` 注入相关记忆；调用后把 user/assistant/system 消息逐条 `CreateMemoryAsync` 交给 Mem0 服务抽取记忆。Scope 字段是 `ApplicationId/AgentId/ThreadId/UserId`（注意是 ThreadId）。另有 `ClearStoredMemoriesAsync(session)`。
**纠错**：类名是 `Mem0Provider`（包 `Microsoft.Agents.AI.Mem0`），不是 `Mem0MemoryProvider`；接收配置好的 `HttpClient`，不是连接串。

### 16.3 FoundryMemoryProvider（Azure 托管记忆，实验性）

**真实示例**（`AgentWithMemory_Step04_MemoryUsingFoundry/Program.cs`）：

```csharp
FoundryMemoryProvider memoryProvider = new(projectClient, memoryStoreName,
    stateInitializer: _ => new(new FoundryMemoryProviderScope("sample-user-123")));
// 注册：AIContextProviders = [memoryProvider]

await memoryProvider.EnsureMemoryStoreCreatedAsync(deploymentName, embeddingModelName, "...");
// 对话若干轮后：
await memoryProvider.WhenUpdatesCompletedAsync();   // 等服务端异步抽取完成（默认 5s 轮询）
```

**行为**：调用前 `SearchMemoriesAsync` 召回注入；调用后 `UpdateMemoriesAsync` 提交消息，**记忆抽取在 Foundry 服务端异步完成**。Scope 是单字符串分区（如用户 ID）。`MaxMemories` 默认 5。

### 16.4 FileMemoryProvider（文件记忆，核心包 Harness/FileMemory）

**是什么**：记忆 = 文件。给模型 7 个文件工具，让它自己决定记什么、怎么记；每次运行前注入记忆索引。

**真实示例**（`AgentWithMemory_Step07_FileMemoryProvider/Program.cs`）：

```csharp
var fileStore = new FileSystemAgentFileStore(Path.Combine(AppContext.BaseDirectory, "agent-memory"));
using var fileMemoryProvider = new FileMemoryProvider(fileStore,
    _ => new FileMemoryState { WorkingFolder = $"users/{UserId}" });   // 每用户固定目录 = 跨会话持久
// 注册：AIContextProviders = [fileMemoryProvider]
```

**注入的 7 个工具**（源码常量验证）：`file_memory_write / read / delete / ls / grep / replace / replace_lines`。
**行为**：每次调用前注入指令+工具，并读取工作目录的 `memories.md` 索引（最多 50 条）作为 user 消息；写文件后自动重建索引。与 16.1 的区别：**写入靠模型调工具**，不是自动落盘。

### 16.5 ValkeyChatHistoryProvider（Redis/Valkey 聊天历史）

**注意类型**：它是 `ChatHistoryProvider`（完整历史持久化），**不是**语义记忆 Provider，注册到 `ChatHistoryProvider` 属性。

**真实示例**（`AgentWithMemory_Step03_MemoryUsingValkey/Program.cs`）：

```csharp
var connection = await ConnectionMultiplexer.ConnectAsync(valkeyConnection);   // 默认 localhost:6379
var historyProvider = new ValkeyChatHistoryProvider(connection,
    _ => new ValkeyChatHistoryProvider.State($"sample-{Guid.NewGuid():N}"),
    new ValkeyChatHistoryProviderOptions { KeyPrefix = "sample_chat", MaxMessages = 20 });
// 注册：ChatHistoryProvider = historyProvider
```

**行为**：用 Valkey **list** 结构（无需 search 模块）；写入 RightPush，超过 `MaxMessages` 自动 Trim；读取可限 `MaxMessagesToRetrieve`；无 TTL 永久保留。另有 Bedrock 模型变体示例（`..._Valkey_Bedrock`）。
**纠错**：不是 `ValkeyMemoryProvider("localhost:6379")`。

### 16.6 CosmosChatHistoryProvider（Cosmos DB 聊天历史）

同样是 `ChatHistoryProvider`。三个构造重载：传 `CosmosClient` / 连接串 / endpoint+TokenCredential，均需 `databaseId + containerId + stateInitializer`。`State(conversationId, tenantId?, userId?)` 支持层级分区键；`MessageTtlSeconds` 默认 86400（24h）。
**注意**：`AgentWithMemory_Step08_MemoryUsingCosmosNoSql` 示例演示的其实是 **`ChatHistoryMemoryProvider` + `CosmosVectorStore`**（向量语义记忆），不是这个历史 Provider——两者别混。
**纠错**：不存在 `CosmosNoSqlMemoryProvider`。

### 16.7 有界历史 + 溢出归档（示例方案）

`AgentWithMemory_Step05_BoundedChatHistory` 里的 `BoundedChatHistoryProvider` 是**示例本地类**（不是框架 API）：组合 InMemory 历史 + 本地 `TruncatingChatReducer` + `ChatHistoryMemoryProvider`——会话窗口只留最近 N 条，挤出的旧消息归档进向量库，之后语义召回。构造：`new BoundedChatHistoryProvider(maxSessionMessages: 4, vectorStore, collectionName, vectorDimensions, stateInitializer)`。这是「短期窗口 + 长期语义」组合记忆的参考实现。

### 16.8 外部生态（非本仓库 API）

- **Neo4j AgentMemory**（Step06）：外部非官方 NuGet 包 `AgentMemory` / `AgentMemory.AgentFramework` 2.3.1。示例用 `Neo4jMemoryContextProvider` + DI 扩展 `AddNeo4jAgentMemory(...)` + `WithMemoryOwnerScoping` / `WithMemoryIdentity`。图数据库记忆，适合用户偏好学习/推荐。
- **Mem0Sharp**（Step09）：目录下**只有 README**，指向外部仓库 github.com/jihadkhawaja/mem0sharp（支持内存/PostgreSQL+pgvector/SQLite/Qdrant）。本仓库无代码。

---

## 17. RAG（检索增强生成）

### 17.1 框架真实入口：TextSearchProvider

**是什么**：一个 `MessageAIContextProvider`——你给它一个「搜索委托」，它负责在每次调用前搜索并把结果注入上下文。**数据源完全任意**（向量库、全文检索、mock 函数都行）。

**真实 API**（`dotnet/src/Microsoft.Agents.AI/TextSearchProvider.cs:75`）：

```csharp
public TextSearchProvider(
    Func<string, CancellationToken, Task<IEnumerable<TextSearchResult>>> searchAsync,
    TextSearchProviderOptions? options = null, ILoggerFactory? loggerFactory = null)
// TextSearchResult：SourceName / SourceLink / Text / RawRepresentation
```

**真实示例**（`AgentWithRAG_Step01_BasicTextRAG/Program.cs`，`TextSearchStore` 是示例本地类）：

```csharp
TextSearchStore textSearchStore = new(vectorStore, "product-and-policy-info", 3072);
await textSearchStore.UpsertDocumentsAsync(GetSampleDocuments());

async Task<IEnumerable<TextSearchProvider.TextSearchResult>> SearchAdapterAsync(string text, CancellationToken ct)
{
    var searchResults = await textSearchStore.SearchAsync(text, 1, ct);
    return searchResults.Select(r => new TextSearchProvider.TextSearchResult
    { SourceName = r.SourceName, SourceLink = r.SourceLink, Text = r.Text ?? "", RawRepresentation = r });
}

AIAgent agent = aiProjectClient.AsAIAgent(new ChatClientAgentOptions
{
    ChatOptions = new() { ModelId = deploymentName, Instructions = "You are a helpful support specialist..." },
    AIContextProviders = [new TextSearchProvider(SearchAdapterAsync, textSearchOptions)],
    // 建议配历史过滤器，避免把注入的检索结果重复存进历史（见 5.2）
});
```

**触发条件/行为**：
- 默认 `SearchTime = BeforeAIInvoke`：每次模型调用前执行搜索委托，结果格式化成一条 user 消息注入（前缀 `## Additional Context`，末尾附引用提示）；搜索失败吞异常返回空。
- `SearchTime = OnDemandFunctionCalling`：暴露名为 `Search` 的工具（可改名），模型按需检索。
- `RecentMessageMemoryLimit > 0`：把最近 N 条消息拼进搜索输入，改善多轮指代（「它多少钱？」这类问题）。
- `ContextFormatter` 可完全自定义注入格式。

**旧文档纠错**：`BasicTextRAGContextProvider` / `VectorStoreRAGProvider` 都**不存在**——基础文本 RAG 和向量 RAG 用的都是 `TextSearchProvider`，区别只在搜索委托接什么数据源。

### 17.2 各种数据源接法（示例验证）

| 示例 | 数据源 | 要点 |
|---|---|---|
| Step02_CustomVectorStoreRAG | Qdrant 向量库 | 自定义记录类打 `[VectorStoreKey]/[VectorStoreData]/[VectorStoreVector(dimensions: 3072)]` 特性；`collection.SearchAsync(text, 5)` 适配进 TextSearchProvider；`RecentMessageMemoryLimit = 5` |
| Step03_CustomRAGDataSource | 纯本地 mock 函数 | 证明数据源任意——按关键词返回预置片段即可 |
| Step04_FoundryServiceRAG | **Foundry 服务端托管检索** | 不走 Provider！上传文件 → 建 VectorStore → `FileSearchTool([vectorStoreId])` 放进 `DeclarativeAgentDefinition.Tools` → `aiProjectClient.AsAIAgent(agentVersion)` 得 `FoundryAgent`。检索全在服务端 |
| Step05_Neo4jGraphRAG | Neo4j 知识图谱 | 外部包 `Neo4j.AgentFramework.GraphRAG` 的 `Neo4jContextProvider(driver, options)`：`IndexName/IndexType/RetrievalQuery(自定义 Cypher)/TopK/ContextPrompt`；注册进 `AIContextProviders` |

**纠错**：不存在 `FoundryServiceRAGProvider`、`Neo4jGraphRAGProvider`（后者真名 `Neo4jContextProvider`，属外部包）。

---

## 18. 上下文压缩与聊天缩减

> 两者都为了「历史太长、token 爆炸」，但机制不同：**Compaction 在发给模型前压缩本次请求的消息视图**（历史本身不动）；**ChatReducer 在历史存取时真正削减历史**。全部 Compaction API 标 `[Experimental]`（MAAI001，示例用 `#pragma warning disable MAAI001`）。

### 18.1 CompactionProvider + 策略 + 触发器

**真实 API**（`dotnet/src/Microsoft.Agents.AI/Compaction/`）：

```csharp
public sealed class CompactionProvider : AIContextProvider
{
    public CompactionProvider(CompactionStrategy compactionStrategy, string? stateKey = null, ILoggerFactory? loggerFactory = null);
}
// 触发器是委托：public delegate bool CompactionTrigger(CompactionMessageIndex index);
// 静态工厂 CompactionTriggers：Always / Never / TokensBelow(n) / TokensExceed(n) /
//   MessagesExceed(n) / TurnsExceed(n) / GroupsExceed(n) / HasToolCalls() / All(...) / Any(...)
```

**机制（源码验证）**：
- 每次调用前把累积消息组织成**原子分组**（`CompactionGroupKind`：System / User / AssistantText / ToolCall / Summary；工具调用+结果必须同组处理），分组状态增量持久化在 session。
- `CompactAsync` 开头求值 `Trigger`；不满足或只剩 ≤1 个非系统组 → 跳过。
- 每排除一个分组后求值 `target` 谓词决定**何时停**；默认 target = 「压到触发条件不再成立」。
- 摘要消息打上 ChatHistory 来源戳，避免被再次写进历史。
- token 计数：有 tokenizer 用 tokenizer，否则按字节数/4 估算。

**七个策略**（旧文档列了六个，都真实存在，另补一个）：

| 策略 | 构造要点 | 行为（温和→激进） |
|---|---|---|
| `ToolResultCompactionStrategy` | `(trigger, minimumPreservedGroups = 16, target?)` | 把保护窗口外的旧工具调用组折叠成一条 YAML 风格摘要 |
| `SummarizationCompactionStrategy` | `(IChatClient, trigger, minimumPreservedGroups, summarizationPrompt?, target?)` | 用 LLM 把旧消息总结成一条 Summary 消息 |
| `SlidingWindowCompactionStrategy` | `(trigger, minimumPreservedTurns = 1, target?)` | 按用户轮次从最旧整轮排除 |
| `TruncationCompactionStrategy` | `(trigger, minimumPreservedGroups = 32, target?)` | 紧急兜底：从最旧非系统组直接删 |
| `PipelineCompactionStrategy` | `(params IEnumerable<CompactionStrategy>)` | 按序串联多个策略 |
| `ChatReducerCompactionStrategy` | `(IChatReducer, trigger)` | 桥接 MEAI 的 IChatReducer |
| `ContextWindowCompactionStrategy`（旧文档未提） | `(maxContextWindowTokens, maxOutputTokens, toolEvictionThreshold = 0.5, truncationThreshold = 0.8)` | 按上下文窗口预算自动算阈值：超 50% 折叠工具结果、超 80% 截断 |

**真实示例：四级压缩管道**（`Agent_Step18_CompactionPipeline/Program.cs`）：

```csharp
PipelineCompactionStrategy compactionPipeline = new(
    new ToolResultCompactionStrategy(CompactionTriggers.MessagesExceed(7)),        // 1 温和
    new SummarizationCompactionStrategy(summarizerChatClient, CompactionTriggers.TokensExceed(0x500)), // 2 中等
    new SlidingWindowCompactionStrategy(CompactionTriggers.TurnsExceed(4)),        // 3 激进
    new TruncationCompactionStrategy(CompactionTriggers.TokensExceed(0x8000)));    // 4 紧急

AIAgent agent = agentChatClient.AsBuilder()
    .UseAIContextProviders(new CompactionProvider(compactionPipeline))  // ChatClient 级：函数循环内每轮服务调用前都压缩
    .BuildAIAgent(new ChatClientAgentOptions { Name = "ShoppingAssistant", ChatOptions = new() { ... } });
// 若改注册到 ChatClientAgentOptions.AIContextProviders（Agent 级），则只在 Run 边界压缩
```

**效果**：长对话中旧工具结果先变摘要、再变 LLM 总结、再整轮滑出、最后硬截断——token 始终受控，近期上下文保真。
**纠错**：不存在 `CompactionContextProvider`；`SlidingWindowCompactionStrategy` 没有 `keepLastN` 参数（是 `minimumPreservedTurns` + trigger）。

### 18.2 Chat Reduction（IChatReducer）

**是什么**：MEAI 的 `IChatReducer` 接口（`ReduceAsync(messages, ct)`），挂在**历史 Provider** 上，在历史存取时削减消息。

**真实示例**（`Agent_Step13_ChatReduction/Program.cs`）：

```csharp
AIAgent agent = ...AsIChatClientWithStoredOutputDisabled(deploymentName)   // 必须禁用服务端存储
    .AsAIAgent(new ChatClientAgentOptions
    {
        ChatOptions = new() { ModelId = deploymentName, Instructions = "You are good at telling jokes." },
        ChatHistoryProvider = new InMemoryChatHistoryProvider(new() { ChatReducer = new MessageCountingChatReducer(2) })
    });
```

**触发条件**（`InMemoryChatHistoryProviderOptions`）：`ReducerTriggerEvent` 默认 `BeforeMessagesRetrieval`（历史即将用于新一次 Run 前执行），可选 `AfterMessageAdded`（写入后立即执行）。MEAI 自带 `MessageCountingChatReducer(n)`（只留 n 条）和 `SummarizingChatReducer`。
**纠错**：Step13 用的是 `MessageCountingChatReducer`；`TruncatingChatReducer` 是 Step05（BoundedChatHistory）的示例本地类，不是框架 API。另：任意 Compaction 策略可经 `AsChatReducer()` 适配成 IChatReducer（HarnessAgent 内部就这么用）。

---

## 19. Harness（任务型 Agent 套件）

**是什么**：把「能自主干活的 Agent」需要的成套组件打包：待办管理、计划/执行模式、文件记忆、文件访问、后台子 Agent、循环执行、工具审批、自动压缩。`HarnessAgent` 在独立包 `Microsoft.Agents.AI.Harness`；各 Provider 在核心包 `Microsoft.Agents.AI/Harness/` 目录。

### 19.1 HarnessAgent：一键组装

**真实 API**：

```csharp
public static HarnessAgent AsHarnessAgent(this IChatClient chatClient,
    HarnessAgentOptions? options = null, ILoggerFactory? loggerFactory = null, IServiceProvider? services = null)
```

**它自动装了什么**（源码 `HarnessAgent.cs` 验证）：
- ChatClient 管道：审批绑定 → 免审批旁路 → FICC → 消息注入 → 逐次服务调用持久化 →（可选）CompactionProvider；
- 默认 Provider：`TodoProvider`、`AgentModeProvider`、`FileMemoryProvider`、`AgentSkillsProvider`；可选：`FileAccessProvider`（设 `FileAccessStore` 才启用）、`BackgroundAgentsProvider`（设 `BackgroundAgents` 才启用）；
- 装饰器：`ToolApprovalAgent`、`OpenTelemetryAgent`、`LoopAgent`（设 `LoopEvaluators` 才启用）；
- 压缩：`DisableCompaction` > 自定义 `CompactionStrategy` > 按 `MaxContextWindowTokens + MaxOutputTokens` 自动构建 `ContextWindowCompactionStrategy`。

**真实示例**（`Harness_Step01_Research/Program.cs`）：

```csharp
AIAgent agent = projectClient.GetProjectOpenAIClient().GetResponsesClient()
    .AsIChatClient(deploymentName)
    .AsHarnessAgent(new HarnessAgentOptions
    {
        MaxContextWindowTokens = 1_050_000,
        MaxOutputTokens = 128_000,
        Name = "ResearchAgent",
        FileMemoryStore = new FileSystemAgentFileStore(Path.Combine(AppContext.BaseDirectory, "agent-files")),
        LoopEvaluators = [new TodoCompletionLoopEvaluator(new TodoCompletionLoopEvaluatorOptions { Modes = ["execute"] })],
        LoopAgentOptions = new LoopAgentOptions { MaxIterations = 10 },
        ChatOptions = new ChatOptions { Instructions = instructions, Tools = [new WebBrowsingTool(...)] },
    });
```

**效果**：一个能自己列待办、切模式、记文件、循环干活直到任务完成的「研究型 Agent」。

### 19.2 TodoProvider（待办管理）

**注入 5 个工具**（源码验证）：`todos_add`（批量加）、`todos_complete`（按 ID+原因批量完成）、`todos_remove`（批量删）、`todos_get_remaining`、`todos_get_all`。每次调用注入指令+工具+当前清单汇总消息；状态存 session.StateBag。

**真实示例**（`Agent_Step23_TodoList/Program.cs`）：

```csharp
using var todoProvider = new TodoProvider();
// 注册：AIContextProviders = [todoProvider]
IReadOnlyList<TodoItem> todos = await todoProvider.GetAllTodosAsync(session);   // 外部读取
```

### 19.3 AgentModeProvider（模式管理）

**是什么**：给 Agent 分「模式」，不同模式不同行为指令。默认 `plan`（交互式规划：澄清→写计划→请求批准）和 `execute`（自主执行不提问）；工具 `mode_get` / `mode_set` 让模型自己切换。

**真实示例：自定义模式**（`Agent_Step22_AgentMode/Program.cs`）：

```csharp
modeProvider = new AgentModeProvider(new AgentModeProviderOptions
{
    DefaultMode = "concise",
    Modes =
    [
        new AgentModeProviderOptions.AgentMode("concise", "Answer in a single short sentence..."),
        new AgentModeProviderOptions.AgentMode("detailed", "Answer thoroughly. Explain your reasoning..."),
    ],
});
// 注册：AIContextProviders = [modeProvider]；外部切换：await modeProvider.SetModeAsync(session, "detailed");
```

**触发条件**：当前模式每次调用折入 Instructions；`mode_set` 校验模式名后写 session 状态。

### 19.4 FileAccessProvider 与 AgentFileStore

- `AgentFileStore`：文件存储抽象（实验性），实现有 `FileSystemAgentFileStore(rootDirectory)` 和 `InMemoryAgentFileStore`。路径相对根目录、禁止 `..` 逃逸。
- `FileAccessProvider(fileStore, options?)`：注入 8 个工具——只读四件套 `file_access_read / read_lines / ls / grep` + 写四件套 `file_access_write / delete / replace / replace_lines`（可 `DisableWriteTools` 关闭）；支持按读/写分别要求审批。示例 `Harness_Step03_DataProcessing`（CSV 数据处理）。

### 19.5 BackgroundAgentsProvider（后台子 Agent，实验性）

**是什么**：把一组命名 Agent 交给主 Agent 当「后台员工」，主 Agent 可派任务、等结果、续聊。

**注入 6 个工具**（源码验证）：`background_agents_start_task / wait_for_first_completion / get_task_results / get_all_tasks / continue_task / clear_completed_task`。每个任务独立 session、并发执行；Agent 必须 Name 非空且唯一。

**真实示例**（`Harness_Step02_Research_WithBackgroundAgents/Program.cs`）：`HarnessAgentOptions { BackgroundAgents = [webSearchAgent], ... }`——主 Agent 把搜索子任务派给 webSearchAgent 后台跑。

### 19.6 LoopAgent / LoopEvaluator（循环执行，实验性）

**是什么**：包一层「反复运行内层 Agent 直到满足停止条件」的装饰器。

**停止条件（源码三个出口）**：
1. 响应含待审批工具请求 → 立即停，把审批请求交给调用者；
2. 达到 `LoopAgentOptions.MaxIterations`（默认 10）→ 强制停；
3. 所有 evaluator 都不要求继续 → 停。多 evaluator 按序求值，**第一个要求继续的获胜**，其 feedback 作为下一轮输入。

**内置 evaluator**：`CompletionMarkerLoopEvaluator`（响应出现标记即停）、`TodoCompletionLoopEvaluator`（待办清零才停，可限定模式）、`AIJudgeLoopEvaluator`（另一个模型当裁判）、`DelegateLoopEvaluator`（自定义委托）、`BackgroundTaskCompletionLoopEvaluator`。

**真实示例**（`Harness_Step05_Loop/Program.cs`）：

```csharp
AIAgent loopAgent = new LoopAgent(harnessAgent,
    new CompletionMarkerLoopEvaluator("<promise>COMPLETE</promise>", options: new()
    {
        FeedbackMessageTemplate = "Your previous suggestion was:\n" +
            CompletionMarkerLoopEvaluator.LastResponsePlaceholder + "\n\nContinue to refine..."
    }),
    new LoopAgentOptions { MaxIterations = 5, FreshContextPerIteration = true });
```

`FreshContextPerIteration = true` 时每轮从原始输入+反馈日志重建上下文（Ralph 式循环）。

### 19.7 ToolApprovalAgent / UseToolApproval

**是什么**：Harness 的工具审批装饰器（`Microsoft.Agents.AI/Harness/ToolApproval/`），把审批交互包进 Agent 管道，支持自动批准规则。第 14 章 Skills 示例已展示真实用法：

```csharp
.AsBuilder()
.UseToolApproval(new ToolApprovalAgentOptions
{
    AutoApprovalRules = [AgentSkillsProvider.AllToolsAutoApprovalRule],  // 技能工具自动批准（演示用）
})
.Build();
```

生产环境应让用户确认（完整审批流见 `AgentSkills/Agent_Step07_SkillsAutoApproval`）。

---

## 20. 工作流编排

**是什么**：把多个执行器（普通代码步骤或 Agent）连成图，按消息驱动执行。适合**确定性流程**（审批链、数据处理管道、多 Agent 协作），与「单 Agent 自由发挥」互补。源码 `dotnet/src/Microsoft.Agents.AI.Workflows/`。

### 20.1 核心概念：执行器 + 边 + 超级步

- **Executor（执行器）**：图节点。继承 `Executor<TInput, TOutput>` 重写 `HandleAsync(message, context, ct)`，返回值默认自动沿边发给下游并作为工作流输出。
- **Edge（边）**：消息通道。`context.SendMessageAsync(...)` 发的消息在**下一个超级步**投递。
- **SuperStep（超级步）**：Pregel 式执行模型——每个超步运行一批执行器，全部完成才进入下一步；**checkpoint 在每个超步结束自动保存**。
- 事件流：`WorkflowStartedEvent / ExecutorInvokedEvent / ExecutorCompletedEvent / ExecutorFailedEvent / SuperStepCompletedEvent / WorkflowOutputEvent / RequestInfoEvent / AgentResponseEvent...`

**真实示例：顺序工作流**（`03-workflows/_StartHere/01_Streaming/Program.cs`）：

```csharp
UppercaseExecutor uppercase = new();
ReverseTextExecutor reverse = new();

WorkflowBuilder builder = new(uppercase);          // 构造函数必须传起始执行器
builder.AddEdge(uppercase, reverse).WithOutputFrom(reverse);
var workflow = builder.Build();

await using StreamingRun run = await InProcessExecution.RunStreamingAsync(workflow, input: "Hello, World!");
await foreach (WorkflowEvent evt in run.WatchStreamAsync())
{
    if (evt is ExecutorCompletedEvent executorCompleted)
        Console.WriteLine($"{executorCompleted.ExecutorId}: {executorCompleted.Data}");
}

internal sealed class UppercaseExecutor() : Executor<string, string>("UppercaseExecutor")
{
    public override ValueTask<string> HandleAsync(string message, IWorkflowContext context, CancellationToken ct = default)
        => ValueTask.FromResult(message.ToUpperInvariant());   // 返回值沿边发送
}
```

**旧文档纠错**：没有无参 `new WorkflowBuilder()`，没有 `AddExecutor("id", ...)`——执行器随构造函数/`AddEdge` 自动注册；字符串 id 会隐式转成占位符，Build 前必须 `BindExecutor` 绑定真实实例。

### 20.2 条件分支 / Switch / 多选路由

```csharp
// 条件边：condition 作用于【源执行器发出的消息】，不是 ctx（ConditionalEdges/01_EdgeCondition）
var workflow = new WorkflowBuilder(spamDetectionExecutor)
    .AddEdge(spamDetectionExecutor, emailAssistantExecutor, condition: GetCondition(expectedResult: false))
    .AddEdge(spamDetectionExecutor, handleSpamExecutor, condition: GetCondition(expectedResult: true))
    .WithOutputFrom(handleSpamExecutor, sendEmailExecutor)
    .Build();
static Func<object?, bool> GetCondition(bool expectedResult) =>
    detectionResult => detectionResult is DetectionResult result && result.IsSpam == expectedResult;

// Switch-Case：按顺序首个匹配生效（02_SwitchCase）
builder.AddSwitch(spamDetectionExecutor, sb => sb
    .AddCase(GetCondition(SpamDecision.NotSpam), emailAssistantExecutor)
    .AddCase(GetCondition(SpamDecision.Spam), handleSpamExecutor)
    .WithDefault(handleUncertainExecutor));

// 多选路由：fan-out + 目标选择器（03_MultiSelection）
builder.AddFanOutEdge(emailAnalysisExecutor,
    [handleSpamExecutor, emailAssistantExecutor, emailSummaryExecutor, handleUncertainExecutor],
    (analysisResult, targetCount) => analysisResult.spamDecision == SpamDecision.Spam ? [0] : [1, 2]);
```

**纠错**：不存在 `AddConditionalEdge` / `AddParallelEdge`——正确是 `AddEdge<T>(source, target, condition)`、`AddSwitch`、`AddFanOutEdge`。

### 20.3 并行（Fan-Out / Fan-In）与聚合

**真实示例**（`Concurrent/Concurrent/Program.cs`）：

```csharp
var physicist = new ChatClientAgent(chatClient, name: "Physicist", instructions: "...")
    .BindAsExecutor(new AIAgentHostOptions { ForwardIncomingMessages = false });
var chemist = ...BindAsExecutor(...);

var workflow = new WorkflowBuilder(startExecutor)
    .AddFanOutEdge(startExecutor, [physicist, chemist])          // 广播给两个 Agent
    .AddFanInBarrierEdge([physicist, chemist], aggregationExecutor)  // 屏障：都到齐才放行
    .WithOutputFrom(aggregationExecutor)
    .Build();
```

**Fan-In 是屏障语义**：每个源至少产出一条消息后，缓冲的消息才在下一超步投给目标；**合并逻辑写在目标执行器里**（累积消息，在 `OnMessageDeliveryFinishedAsync` 钩子汇总输出）。MapReduce 多级扇出/扇入见 `Concurrent/MapReduce`。

**ChatProtocolExecutor 协议**：Agent 执行器累积 `ChatMessage`，收到 `TurnToken` 才开跑。启动示例里常见 `await context.SendMessageAsync(new TurnToken(emitEvents: false))` 发令。

### 20.4 循环与子工作流

```csharp
// 循环 = 普通双向边，没有专门 Loop API（Loop/Program.cs 猜数字游戏）
var workflow = new WorkflowBuilder(guessNumberExecutor)
    .AddEdge(guessNumberExecutor, judgeExecutor)
    .AddEdge(judgeExecutor, guessNumberExecutor)   // 评判后回到猜测
    .WithOutputFrom(judgeExecutor).Build();

// 子工作流 = BindAsExecutor（_StartHere/05_SubWorkflows）
ExecutorBinding subWorkflowExecutor = subWorkflow.BindAsExecutor("TextProcessingSubWorkflow");
var mainWorkflow = new WorkflowBuilder(prefix)
    .AddEdge(prefix, subWorkflowExecutor)
    .AddEdge(subWorkflowExecutor, postProcess)
    .WithOutputFrom(postProcess).Build();
```

**纠错**：不存在 `AddSubWorkflow`。

### 20.5 共享状态

`IWorkflowContext` 真实 API：`ReadStateAsync<T>(key, scopeName?)` / `ReadOrInitStateAsync<T>` / `QueueStateUpdateAsync<T>(key, value, scopeName?)` / `ReadStateKeysAsync` / `QueueClearScopeAsync`。

**规则**：写入是「排队更新」——本执行器后续读取立即可见，**其他执行器下一个超步才看到**；跨执行器共享必须显式命名 scope。示例 `SharedStates/Program.cs`：FileReadExecutor 把文件内容写进命名 scope，WordCountingExecutor 凭 fileID 读取。

### 20.6 检查点（Checkpoint）

**真实 API**：

```csharp
// 管理器：内存 / JSON 存储（内置文件系统实现；自定义实现 ICheckpointStore<JsonElement>）
var checkpointManager = CheckpointManager.Default;                       // = CreateInMemory()
var mgr = CheckpointManager.CreateJson(new FileSystemJsonCheckpointStore(directory));

// 运行时传入管理器 → 每个超步结束【自动】保存
await using StreamingRun run = await InProcessExecution.RunStreamingAsync(workflow, input, checkpointManager);
// 从事件里拿检查点信息
case SuperStepCompletedEvent e: CheckpointInfo? cp = e.CompletionInfo!.Checkpoint;

// 恢复：同一 run 内回滚
await run.RestoreCheckpointAsync(savedCheckpoint, CancellationToken.None);
// 或全新实例重建（要求拓扑与执行器 id 完全一致）
await using var newRun = await InProcessExecution.ResumeStreamingAsync(newWorkflow, savedCheckpoint, checkpointManager);
```

**执行器自定义状态**：重写 `OnCheckpointingAsync`（`QueueStateUpdateAsync` 写）与 `OnCheckpointRestoredAsync`（`ReadStateAsync` 读）。示例：`Checkpoint/CheckpointAndResume`、`CheckpointAndRehydrate`、`CheckpointFromStore`、`CheckpointWithHumanInTheLoop`。
**纠错**：不存在 `WithCheckpointing(new RedisCheckpointStore(...))`（builder 上）、`SaveCheckpointAsync()`、`RestoreFromCheckpointAsync()`；`CheckpointWithRedis` 示例目录目前只剩构建残留、无源码。保存是自动的，恢复走 `RestoreCheckpointAsync` / `ResumeStreamingAsync`。

### 20.7 人工介入（Human-in-the-Loop）

**真实机制 = RequestPort + RequestInfoEvent + ExternalRequest/ExternalResponse**：

```csharp
// 图里放一个「请求端口」当节点（HumanInTheLoop/HumanInTheLoopBasic/WorkflowFactory.cs）
RequestPort numberRequestPort = RequestPort.Create<NumberSignal, int>("GuessNumber");
var workflow = new WorkflowBuilder(numberRequestPort)
    .AddEdge(numberRequestPort, judgeExecutor)
    .AddEdge(judgeExecutor, numberRequestPort)
    .WithOutputFrom(judgeExecutor).Build();

// 事件循环里应答（Program.cs）
case RequestInfoEvent requestInputEvt:
    ExternalResponse response = HandleExternalRequest(requestInputEvt.Request);  // 问控制台
    await run.SendResponseAsync(response);
    break;
// request.TryGetDataAs<NumberSignal>(out var signal) → request.CreateResponse(用户输入)
```

**工具审批在工作流里**：`ApprovalRequiredAIFunction` 包装的工具，其审批请求以 `RequestInfoEvent` 携带 `ToolApprovalRequestContent` 出现（`Agents/GroupChatToolApproval/Program.cs`）：

```csharp
case RequestInfoEvent e when e.Request.TryGetDataAs(out ToolApprovalRequestContent? approval):
    await run.SendResponseAsync(e.Request.CreateResponse(approval.CreateResponse(approved: true)));
    break;
```

**Magentic 计划签核**：`MagenticWorkflowBuilder.RequirePlanSignoff()`（默认 true），请求类型 `MagenticPlanReviewRequest` 提供 `Approve()` / `Revise(...)`。
**纠错**：不存在 `AddApproval(...)`；`ConfirmInput` 只是示例目录名（演示声明式 `Question` action），不是 API；`RequestHaltEvent` 是 internal，公开暂停 API 是 `IWorkflowContext.RequestHaltAsync()`。

### 20.8 多 Agent 编排模式（重点）

统一入口 `AgentWorkflowBuilder`（静态类，签名全部源码验证）：

```csharp
// ① 顺序：Agent 链，前一个输出给后一个（_StartHere/03_AgentWorkflowPatterns）
Workflow sequential = AgentWorkflowBuilder.BuildSequential(frenchAgent, spanishAgent, englishAgent);

// ② 并发：所有 Agent 同时处理同一输入，结果聚合（默认取每个 Agent 最后一条消息，可 WithAggregator 自定义）
Workflow concurrent = AgentWorkflowBuilder.BuildConcurrent(agents);

// ③ 交接 Handoff：分诊 Agent 把对话转给专家，专家可转回
var handoff = AgentWorkflowBuilder.CreateHandoffBuilderWith(triageAgent)
    .WithHandoffs(triageAgent, [mathTutor, historyTutor])
    .WithHandoffs([mathTutor, historyTutor], triageAgent)
    .EnableReturnToPrevious()      // 允许专家反问后回到提问 Agent
    .Build();
// 机制：给 Agent 注入 handoff 工具，模型调工具即交接

// ④ 群聊 GroupChat：管理器决定下一个发言者
var groupChat = AgentWorkflowBuilder
    .CreateGroupChatBuilderWith(agents => new RoundRobinGroupChatManager(agents) { MaximumIterationCount = 5 })
    .AddParticipants(frenchAgent, spanishAgent, englishAgent)
    .Build();
// GroupChatManager 基类可自定义选人/终止逻辑；MaximumIterationCount 默认 40

// ⑤ Magentic：经理 Agent 做计划、派活、跟踪进度、必要时重计划（Orchestration/Magentic）
Workflow magentic = new MagenticWorkflowBuilder(managerAgent)
    .AddParticipants([researcherAgent, coderAgent])
    .RequirePlanSignoff(false)     // 计划是否需人工签核
    .WithMaxRounds(10).WithMaxStalls(3).WithMaxResets(2)
    .Build();
// 事件：MagenticPlanCreatedEvent / MagenticReplannedEvent / MagenticProgressLedgerUpdatedEvent
```

**注意**：Agent 类工作流启动后通常要 `await run.TrySendMessageAsync(new TurnToken(emitEvents: true))` 才触发 Agent 回合。

**工作流作为 Agent**：`workflow.AsAIAgent(id, name)` 把整个工作流包成一个 `AIAgent`，可再被别的 Agent 当工具、可托管（`Agents/WorkflowAsAnAgent` 示例）。

### 20.9 声明式工作流（YAML + Power Fx）

**真实 API**（`Microsoft.Agents.AI.Workflows.Declarative`）：

```csharp
DeclarativeWorkflowOptions options = new(agentProvider);   // 可配 McpToolHandler/HttpRequestHandler 等
Workflow workflow = DeclarativeWorkflowBuilder.Build<string>(workflowYamlPath, options);
```

**真实 YAML 结构**（`Declarative/ConfirmInput/ConfirmInput.yaml`，节选）：

```yaml
kind: Workflow
trigger:
  kind: OnConversationStart
  id: workflow_demo
  actions:
    - kind: SetVariable
      id: set_project
      variable: Local.OriginalInput
      value: =System.LastMessage.Text        # = 前缀即 Power Fx 表达式
    - kind: Question                          # 向用户提问（人工介入）
      id: question_confirm
      property: Local.ConfirmedInput
      prompt: { kind: Message, text: ["CONFIRM:"] }
    - kind: ConditionGroup
      conditions:
        - condition: =Local.OriginalInput <> Local.ConfirmedInput
          actions:
            - kind: SendActivity
              activity: '"{Local.ConfirmedInput}" does not match...'
            - kind: GotoAction
              actionId: question_confirm      # 跳回重新提问
```

**支持的 action 类型**（源码 `WorkflowActionVisitor.cs` 验证）：
- 控制流：`ConditionGroup / GotoAction / Foreach / BreakLoop / ContinueLoop / EndDialog / EndConversation / CancelDialog`
- 人工输入：`Question / RequestExternalInput`
- Agent/工具：`InvokeAzureAgent / InvokeFunctionTool（可 requireApproval: true）/ InvokeMcpTool / HttpRequestAction`
- 变量/消息：`SetVariable / SetTextVariable / SetMultipleVariables / ParseValue / EditTable / SendActivity / CreateConversation / AddConversationMessage...`

**场景示例**：CustomerSupport、DeepResearch（Magentic）、Marketing（分析师→作家→编辑）、StudentTeacher、ExecuteCode/GenerateCode、InvokeHttpRequest、InvokeMcpTool、ToolApproval、ConfirmInput、FileInput、AotCheckpointing、HostedWorkflow 等（`03-workflows/Declarative/`）。

---

## 21. 托管与部署

**是什么**：把 Agent 变成服务（HTTP 端点），供前端/其他系统调用。MAF 提供多种协议托管。

### 21.1 Foundry 托管（部署到 Azure AI Foundry）

**真实示例**（`04-hosting/FoundryHostedAgents/responses/Hosted-ChatClientAgent/Program.cs`）：

```csharp
AIAgent agent = new AIProjectClient(projectEndpoint, new DefaultAzureCredential())
    .AsAIAgent(model: model, instructions: "...", name: agentName, description: "...");

var builder = WebApplication.CreateBuilder(args);
builder.AddFoundryResponses(agent);     // 注册（也有 IServiceCollection 重载和工厂重载）
var app = builder.Build();
app.MapFoundryResponses();              // 映射端点（内部走 Azure AI Responses Server SDK）
app.Run();
```

**要点（源码验证）**：
- **一个容器只服务一个 Agent**：请求里的 model/agent.name 不用于选 Agent；`AddFoundryResponses` 只能调一次。
- 自动补映射 `GET /readiness` 健康探针（缺失会导致 HTTP 424 `session_not_ready`）。
- 工厂重载 `AddFoundryResponses(sp => ..., ServiceLifetime.Scoped)`：每个 response run 独立 DI scope；Singleton/Scoped/Transient 语义可选。
- 会话存储：`AddFoundryAgentSessionStore(store)`；配置节 `ResponsesServer`（DefaultModel、ResilientBackground、SteerableConversations 等）。
- 托管自动给 singleton agent 包 `OpenTelemetryAgent`。
- `responses/` 下 20+ 场景示例：Hosted-MemoryAgent、Hosted-McpTools、Hosted-LocalCodeAct、Hosted-Workflow-Handoff、Hosted-Observability、Hosted-Steering 等。
- 另有 Invocations 协议托管：`AddInvocationsServer()` + `MapInvocationsServer()`（`invocations/` 示例）。

### 21.2 OpenAI 兼容托管（自建 Web API）

**是什么**：把你的 Agent 暴露成 **OpenAI 兼容端点**（Responses / Conversations / ChatCompletions），任何 OpenAI SDK 客户端都能直接调。包 `Microsoft.Agents.AI.Hosting.OpenAI`。

**真实 API**：

```csharp
builder.Services.AddOpenAIResponses();       // 注册协议服务
builder.Services.AddOpenAIConversations();
builder.Services.AddOpenAIChatCompletions();
// DI 注册 Agent（Microsoft.Agents.AI.Hosting）：
builder.AddAIAgent("pirate", instructions: "...", chatClientServiceKey: "chat-model");  // 返回 IHostedAgentBuilder

var app = builder.Build();
app.MapOpenAIResponses(agent);   // 固定 Agent → 默认路由 /{agent.Name}/v1/responses
app.MapOpenAIResponses();        // 无参 → /v1/responses，按请求体 model 字段动态路由到 DI 里的 Agent
app.MapOpenAIConversations();
app.MapOpenAIChatCompletions(...);
```

子路由：`POST /`、`GET {responseId}`、`POST {responseId}/cancel`、`DELETE {responseId}`、`GET {responseId}/input_items`。
多用户隔离：`services.UseClaimsBasedAgentIsolation(...)`（`Microsoft.Agents.AI.Hosting.AspNetCore`）。
**示例**：`DevUI_Step01_BasicUsage`、`05-end-to-end/AgentWebChat`（Aspire + 多协议）、`AspNetAgentAuthorization`（Keycloak 认证授权）。

### 21.3 自持路由（af-hosting）

不想用现成 Map 扩展？`04-hosting/af-hosting/local_responses/Server/Program.cs` 演示手写 `MapPost("/responses")`，用协议转换助手 `OpenAIResponses.ToAgentRunRequest(body)` / `WriteResponseStreamAsync(...)` / `WriteResponse(...)` 自己处理 SSE 流式与 JSON 响应。适合需要完全控制路由/认证的场景。

### 21.4 A2A / AG-UI 托管

分别见 [15.5](#155-把自己暴露为-a2a-服务器) 和 [22.2](#222-ag-ui前端实时交互协议)。

### 21.5 Durable Agents / Durable Workflows（已迁出本仓库）

**重要事实**：`src/Microsoft.Agents.AI.DurableTask`、`src/Microsoft.Agents.AI.Hosting.AzureFunctions` 目前只剩构建残留；`samples/04-hosting/DurableAgents`、`DurableWorkflows` 只剩 README，指向外部仓库 **github.com/microsoft/agent-framework-durable-extension**（Azure Functions / ConsoleApps 持久化示例都在那边）。本仓库内无法核实其具体 API，学习请直接去外部仓库。

### 21.6 Purview 数据治理（合规拦截）

**是什么**：接 Microsoft Purview，对消息做合规评估/拦截。包 `Microsoft.Agents.AI.Purview`。

**真实 API 与关键区别**（源码 `PurviewExtensions.cs`）：

```csharp
// Agent 级：只评估运行边界（输入 + 最终响应）——工具已执行完才看到内容
agent.AsBuilder().WithPurview(credential, new PurviewSettings("My App")).Build();

// ChatClient 级：评估每次模型往返，能在工具执行【前】拦截模型发起的函数调用
// 注意位置：必须在 FunctionInvokingChatClient 之下（先 UseFunctionInvocation 再 WithPurview）
chatClient.AsBuilder().UseFunctionInvocation().WithPurview(credential, new PurviewSettings("My App")).Build();
```

**真实示例**（`05-end-to-end/AgentWithPurview/Program.cs`）：Responses 客户端 `.AsBuilder().WithPurview(browserCredential, new PurviewSettings("Agent Framework Test App")).Build()`。
**纠错**：不存在 `WithPurviewGovernance(purviewClient)`。

---

## 22. DevUI 与 AG-UI

### 22.1 DevUI（本地调试界面）

**是什么**：一个内嵌 Web 界面，浏览器里直接和你的 Agent/Workflow 对话调试，看消息、工具调用、错误。包 `Microsoft.Agents.AI.DevUI`。

**真实示例**（`DevUI_Step01_BasicUsage/Program.cs`）：

```csharp
builder.Services.AddOpenAIResponses();      // 前置条件：DevUI 通过 OpenAI 兼容端点与 Agent 通信
builder.Services.AddOpenAIConversations();
if (builder.Environment.IsDevelopment())
{
    builder.AddDevUI();                     // 注册（不是 app.UseDevUI()！）
}
var app = builder.Build();
app.MapOpenAIResponses();
app.MapOpenAIConversations();
if (builder.Environment.IsDevelopment())
{
    app.MapDevUI();                         // 映射 /devui 界面
}
```

**端点**：`/devui/{*path}`（前端）、`/v1/entities`（实体列表）、`/v1/entities/{id}/info`、`/meta`（发现是否需令牌）。
**安全（源码验证）**：默认仅允许 loopback 访问；`DevUIOptions.AllowRemoteAccess` 放开远程；`DevUIOptions.AuthToken` 或环境变量 `DEVUI_AUTH_TOKEN` 启用 bearer 令牌。
**Aspire 集成**：AppHost 侧 `builder.AddDevUI("devui").WithAgentService(writerAgent, agents: [new("writer")])...` 聚合多服务（`05-end-to-end/DevUIAspireIntegration`）。
**纠错**：不存在 `app.UseDevUI()`。

### 22.2 AG-UI（前端实时交互协议）

**是什么**：AG-UI 是 Agent 与前端 UI 之间的标准事件流协议（文本流、工具调用状态、人工介入、状态同步）。**注意：协议抽象已移到官方 AG-UI C# SDK**（NuGet `AGUI.Client`/`AGUI.Server`/`AGUI.Abstractions`），本仓库只保留 ASP.NET 托管胶水 `Microsoft.Agents.AI.Hosting.AGUI.AspNetCore`。

**真实示例**（`AGUI/Step01_GettingStarted`）：

```csharp
// 服务端
builder.Services.AddAGUIServer();
AIAgent agent = chatClient.AsAIAgent(name: "AGUIAssistant", instructions: "You are a helpful assistant.");
app.MapAGUIServer("/", agent);      // POST 端点，SSE 输出 AG-UI 事件流

// 客户端（外部 AGUI.Client 包）
AGUIChatClient chatClient = new(new(httpClient, serverUrl));
AIAgent agent = chatClient.AsAIAgent(name: "agui-client");
```

**机制（源码验证）**：请求体为 AG-UI SDK 的 `RunAgentInput`；按 `threadId` 取/建会话；`agent.RunStreamingAsync(...)` 的更新经 SDK 扩展转成 AG-UI 事件（RUN_STARTED/RUN_FINISHED 等），`TypedResults.ServerSentEvents` 输出；流结束保存会话。
**前端工具**：声明式工具（只有声明没有实现）由前端执行；配合 `EnableInvocableFunctionBypassing = true` 处理前后端工具混合（见 4.4 表）。
**示例系列**：Step01_GettingStarted / Step02_BackendTools / Step03_FrontendTools / Step04_HumanInLoop / Step05_StateManagement；端到端 `AGUIClientServer`、`AGUIWebChat`。
**纠错**：不存在 `app.MapAgentUIProtocol(agent)`；旧名 `AddAGUI/MapAGUI` 也已改为 `AddAGUIServer/MapAGUIServer`。

---

## 23. 评估与测试

**是什么**：批量跑问题、按规则/模型给回答打分。核心方向是 **`agent.EvaluateAsync(...)`**（不是旧文档的 `eval.RunAsync(agent)`）。

**真实 API**（`dotnet/src/Microsoft.Agents.AI/Evaluation/AgentEvaluationExtensions.cs`）：

```csharp
Task<AgentEvaluationResults> EvaluateAsync(this AIAgent agent,
    IEnumerable<string> queries, IAgentEvaluator evaluator, string evalName = "AgentFrameworkEval",
    IEnumerable<string>? expectedOutput = null,
    IEnumerable<IEnumerable<ExpectedToolCall>>? expectedToolCalls = null,
    IConversationSplitter? splitter = null, int numRepetitions = 1, ...)
// 还有：评估既有 responses（不重跑 agent）的重载、多评估器重载、MEAI IEvaluator 桥接重载
```

**① 本地规则评估**（`Evaluation_ExpectedOutputs/Program.cs`）：

```csharp
LocalEvaluator localEvaluator = new(
    EvalChecks.ContainsExpected(),   // 回答必须包含期望答案
    EvalChecks.NonEmpty());
AgentEvaluationResults results = await agent.EvaluateAsync(
    queries: ["What is 2 + 2?", "What is the square root of 144?"],
    localEvaluator, expectedOutput: ["4", "12"]);
// results.Passed / Total / AllPassed / Items[i].Metrics
```

内置检查 `EvalChecks`：`KeywordCheck` / `ToolCalledCheck` / `ToolCallsPresent` / `ToolCallArgsMatch` / `NonEmpty` / `ContainsExpected` / `HasImageContent`（多模态）。

**② 自定义检查**（`Evaluation_CustomEvals/Program.cs`）：

```csharp
EvalCheck noRefusal = FunctionEvaluator.Create("no_refusal",
    (string response) => !response.Contains("I can't help", StringComparison.OrdinalIgnoreCase));
```

**③ Foundry 云端质量评估**（`Evaluation_SimpleEval/Program.cs`）：

```csharp
FoundryEvals evaluator = new(projectClient, deploymentName, FoundryEvals.Relevance, FoundryEvals.Coherence);
AgentEvaluationResults results = await agent.EvaluateAsync(queries, evaluator);
// 常量还有 Fluency / Groundedness / Similarity / IntentResolution / TaskAdherence / ToolCallAccuracy / Violence 等
// 门户自定义 rubric：new GeneratedEvaluatorRef(name, version) 或 GeneratedEvaluatorRef.Latest(name) 混入
```

**示例**：`02-agents/Evaluation/`（SimpleEval、ExpectedOutputs、CustomEvals、Multimodal）、`03-workflows/Evaluation/`（工作流评估）、`05-end-to-end/Evaluation/`（ConversationSplits、FoundryQuality、FoundryRubric、MixedProviders）。
**纠错**：不存在 `ExpectedOutputEval` 类（期望输出是 `EvaluateAsync` 的参数）；`HarnessAgent` 与评估无关（见第 19 章）。

---

## 24. 模型提供商清单

**通用规则**：任何 `IChatClient` 都能 `.AsAIAgent(...)` 变成 Agent；部分 SDK 有直接 `AsAIAgent` 扩展。

> ⚠️ 目录事实：`AgentProviders/` 顶层的 `Agent_With_*` 大写目录大多只剩 bin/obj 残留，**真实示例在小写子目录**（`azure/`、`openai/`、`anthropic/`、`google-gemini/`、`ollama/`、`onnx/`、`microsoft-copilot/`、`a2a/`、`custom/`、`dapr/`、`foundry/`）。

| 提供商 | 示例目录 | 真实创建代码（摘自示例） |
|---|---|---|
| **Foundry 项目端点** | `foundry/Agent_Step01_Basics` | `new AIProjectClient(new Uri(endpoint), new DefaultAzureCredential()).AsAIAgent(model, instructions, name)` |
| **Foundry 服务端代理** | `azure/Agent_With_AzureAIProject` | `aiProjectClient.AsAIAgent(agentVersion)` → `FoundryAgent`（另有 record/引用/Uri 重载） |
| **Foundry 任意模型**（Phi/DeepSeek 等） | `azure/Agent_With_AzureFoundryModel` | `new OpenAIClient(new ApiKeyCredential(apiKey), new OpenAIClientOptions { Endpoint = ... }).GetChatClient(model).AsAIAgent(...)` |
| **Azure OpenAI ChatCompletion** | `azure/Agent_With_AzureOpenAIChatCompletion` | `new OpenAIClient(new BearerTokenPolicy(new DefaultAzureCredential(), "https://ai.azure.com/.default"), new OpenAIClientOptions { Endpoint = endpoint }).GetChatClient(deployment).AsAIAgent(...)`（示例已不用 `AzureOpenAIClient` 类） |
| **Azure OpenAI Responses** | `azure/Agent_With_AzureOpenAIResponses` | `...GetResponsesClient().AsAIAgent(model, ...)`；本地存历史用 `.AsIChatClientWithStoredOutputDisabled(model)` |
| **OpenAI ChatCompletion** | `openai/Agent_With_OpenAIChatCompletion` | `new OpenAIClient(apiKey).GetChatClient(model).AsAIAgent(...)` |
| **OpenAI Responses** | `openai/Agent_With_OpenAIResponses` | `new OpenAIClient(apiKey).GetResponsesClient().AsAIAgent(model, ...)` |
| **Anthropic** | `anthropic/Agent_With_Anthropic` | `new AnthropicClient { ApiKey = apiKey }.AsAIAgent(model, ...)`；Foundry 托管用 `AnthropicFoundryClient` |
| **Google Gemini** | `google-gemini/Agent_With_GoogleGemini` | `new ChatClientAgent(new Google.GenAI.Client(vertexAI: false, apiKey).AsIChatClient(model), ...)`（无专用 MAF 包；或社区 `GeminiChatClient`） |
| **Ollama（本地）** | `ollama/Agent_With_Ollama` | `new OllamaApiClient(new Uri(endpoint), modelName).AsAIAgent(...)` |
| **ONNX（离线）** | `onnx/Agent_With_ONNX` | `new OnnxRuntimeGenAIChatClient(modelPath).AsAIAgent(...)`（**不支持函数调用**） |
| **Microsoft Copilot**（原 GitHub Copilot，上游 PR #10484 改名） | `microsoft-copilot/Agent_With_MicrosoftCopilot` | `await using CopilotClient copilotClient = new(new CopilotClientOptions { Mode = CopilotClientMode.CodingAgent, ... }); await copilotClient.StartAsync(); copilotClient.AsAIAgent(sessionOptions, ownsClient: true)`（包 `Microsoft.Agents.AI.Copilot` + `Microsoft.Copilot.SDK` 2.0.4；另有 BYOK 示例） |
| **A2A 远端** | `a2a/Agent_With_A2A` | `await new A2ACardResolver(new Uri(host)).GetAIAgentAsync([new Uri(host).Host], agentOptions)`（第 15 章） |
| **Dapr Conversation** | `dapr/Agent_With_Dapr` | `services.AddDaprChatClient(opt => opt.ConversationComponentName = "ollama")` 后 `.AsAIAgent(...)` |
| **自定义实现** | `custom/Agent_With_CustomImplementation` | 继承 `AIAgent` 重写 `RunCoreAsync`/`CreateSessionCoreAsync` 等（示例：UpperCaseParrotAgent） |
| **经典 Persistent Agents** | 源码 `Microsoft.Agents.AI.AzureAI.Persistent` | `PersistentAgentsClient.AsAIAgent(...)`（顶层示例已删，现仅见于 Step15_DeepResearch） |

**旧文档纠错**：`AzureOpenAIClient` 入口已过时（示例统一改 `OpenAIClient` + Endpoint）；Gemini 没有 `geminiClient.GetChatClient(...).AsAIAgent` 这种专用链；ONNX 不是 `onnxClient.GetChatClient(modelPath)`。

---

## 25. 关键概念对比速查

> 整合自《关键概念对比.md》，按源码修正。详细展开见第 4 章。

### 25.1 四层拦截机制对比（修正版）

| 维度 | Agent 中间件 | 函数中间件 | ChatClient 中间件 | AIContextProvider |
|---|---|---|---|---|
| 介入点 | RunAsync 入口/出口 | 工具执行前/后 | 每轮 LLM 调用前/后 | Run 准备期注入 + 结束后消化 |
| 触发频率 | 每次 Run 一次 | 每次工具调用一次 | 每轮 LLM 调用一次 | Invoking/Invoked 各一次/Run |
| 注册 | `agent.AsBuilder().Use(runFunc, streamingFunc)` | `agent.AsBuilder().Use((a, ctx, next, ct) => ...)` | `chatClient.AsBuilder().Use(...)` / `clientFactory` / 每请求 `ChatClientFactory` | `ChatClientAgentOptions.AIContextProviders` / 两级 `UseAIContextProviders` |
| 数据流向 | 改输入消息/最终响应 | 改参数/结果/跳过（**返回值即结果**） | 改发给 LLM 的消息/选项/响应 | **返回 AIContext 合并**（指令拼接、消息/工具追加） |
| 典型用途 | 日志、脱敏、护栏、审批循环 | 工具审计、权限、结果改写 | 认证、缓存、请求日志 | 记忆、RAG、待办、模式 |

### 25.2 其他易混概念

| 概念对 | 区别 |
|---|---|
| `AIContextProvider` vs `ChatHistoryProvider` | 前者注入「额外上下文」（记忆/RAG/工具），后者管「完整聊天历史」存取。两条独立管道，注册位置不同（16.0） |
| Compaction vs ChatReducer | 前者压缩**本次发给模型的消息视图**（历史不动，18.1）；后者在历史存取时**真正削减历史**（18.2） |
| AgentSession vs ConversationId | 前者是本地档案袋（历史+StateBag）；后者是服务端对话标识。服务端管历史时本地 Provider 冲突（3.4） |
| Agent vs Workflow | Agent：模型自主决策、工具循环；Workflow：确定性图编排、消息驱动、超级步+检查点。可互相嵌套（`workflow.AsAIAgent()` / `agent.BindAsExecutor()`） |
| 工具审批 vs 函数中间件 | 审批：框架级「暂停-等人-恢复」协议（ToolApprovalRequestContent）；函数中间件：代码级即时拦截（可直接拒绝/改结果），不暂停会话 |
| `AsAIFunction()` vs `AsIChatClient()` | Agent→工具（给别的 Agent 调）；Agent→IChatClient（实验性，给 MEAI 管道用） |
| MCP vs A2A | MCP：Agent↔工具服务器；A2A：Agent↔Agent（对等协作） |

### 25.3 选型决策树（修正版）

```
改用户输入/最终输出 .................. Agent 中间件
拦截整次运行（日志/重试/审批循环）.... Agent 中间件
改工具参数/结果/跳过执行 ............. 函数中间件
改发给 LLM 的最终请求/认证/缓存 ...... ChatClient 中间件
每次对话注入记忆/RAG/日历/待办 ....... AIContextProvider
动态补充工具 ......................... AIContextProvider 或运行中改 ChatOptions.Tools
对话结束后提取/存储信息 .............. AIContextProvider.StoreAIContextAsync
管理历史本身（存哪/存什么/怎么取）.... ChatHistoryProvider
历史太长省 token ..................... Compaction（视图压缩）/ ChatReducer（历史削减）
确定性多步流程/多 Agent 协作 ......... Workflow（第 20 章）
```

---

## 26. 纠错清单：旧文档错误对照

> 旧版《MAF学习报告》《MAF功能详解》《关键概念对比》中以下 API **经源码反向 grep 确认不存在或写错**。两份旧文档按项目规则保留原样未删，本报告为修正后的权威版本。

### 26.1 核心与中间件

| 旧文档写法 | 真实写法 |
|---|---|
| `agent.Use(new LoggingAgent(logger))` / `agent.Use(new RetryAgent(...))` | `agent.AsBuilder().UseLogging(loggerFactory).Build()`；**无 RetryAgent 类**，重试自己写 DelegatingAIAgent |
| `agent.Use(new OpenTelemetryAgent(serviceName: ...))` | `.AsBuilder().UseOpenTelemetry(sourceName: ...)`；参数叫 sourceName |
| `agent.UseFunctionInvocationMiddleware(ctx => ...)`、`context.Result = ...` | `.AsBuilder().Use(async (agent, ctx, next, ct) => { var r = await next(ctx, ct); return r; })`；结果走返回值 |
| `agent.WithAIContext(provider)` | `ChatClientAgentOptions.AIContextProviders = [...]` 或两级 `UseAIContextProviders` |
| Provider 里 `context.Messages.Insert(...)`/`context.Tools.Add(...)`/`context.Response` | 重写 `ProvideAIContextAsync` **返回 new AIContext**；运行后数据在 `InvokedContext.RequestMessages/ResponseMessages` |
| `class MyMiddleware : AIAgent` + `base.RunAsync` | 继承 `DelegatingAIAgent` 重写 `RunCoreAsync`，或用匿名委托 `Use(runFunc, runStreamingFunc)` |
| `ChatClientAgentOptions.Instructions/Tools/ResponseFormat` 直接属性 | 在 `ChatClientAgentOptions.ChatOptions` 里（MEAI ChatOptions） |

### 26.2 会话/结构化输出/路由

| 旧文档写法 | 真实写法 |
|---|---|
| `session.Serialize()` / `AgentSession.Deserialize(json)` | `await agent.SerializeSessionAsync(session)` → JsonElement；`await agent.DeserializeSessionAsync(element)` |
| `ResponseFormat.CreateJsonSchema<T>()` / `response.Deserialize<T>()` | `ChatResponseFormat.ForJsonSchema<T>()`；`JsonSerializer.Deserialize<T>(response.Text)` 或 `RunAsync<T>().Result` |
| `new MultiModelRouter(new[]{ new ModelRoute(...) })` | `new RoutePersistingRoutingChatClient(routes字典, options{DefaultRoute})` + `Get/SetActiveRoute(session,...)` |
| `DeclarativeAgentLoader.LoadFromYaml(yaml, client)` | `new ChatClientPromptAgentFactory(chatClient).CreateFromYamlAsync(yaml)` |

### 26.3 工具/审批

| 旧文档写法 | 真实写法 |
|---|---|
| `new ApprovalRequiredAIFunction(fn, onApprovalRequired: ...)` | 构造只包函数；审批交互由调用者收集 `ToolApprovalRequestContent` → `CreateResponse(approved)` → 回传 RunAsync |
| `remoteAgent.AsFunctionTool("名字")` | `agent.AsAIFunction(options?, session?)` |
| `LocalShellExecutorOptions.AllowedCommands` | `ShellPolicy`；`AsAIFunction(requireApproval: true 默认)` |
| `new LocalCodeActAgent(chatClient)` | `LocalCodeActProvider` / `HyperlightCodeActProvider`（AIContextProvider，注入 execute_code） |

### 26.4 MCP / Skills / A2A

| 旧文档写法 | 真实写法 |
|---|---|
| `McpClient.ConnectAsync(uri)` | `McpClient.CreateAsync(new StdioClientTransport(...)/new HttpClientTransport(...))` |
| `client.AsAIFunctions()` | `client.ListToolsAsync()`（McpClientTool 即 AIFunction） |
| `McpClientOptions.Authentication = new ApiKeyAuthentication/OAuthAuthentication` | OAuth 配 `HttpClientTransportOptions.OAuth`；per-run 令牌走自定义 HttpClient+DelegatingHandler |
| `CallToolWithTaskSupportAsync` | `ListAgentToolsWithTasksAsync(McpTaskOptions?)` |
| `app.MapMcpServer(agent)` | `McpServerTool.Create(agent.AsAIFunction())` + `AddMcpServer().WithTools([tool])` |
| `WithMcpSkills(client)` / `AsAIAgent(skills: provider)` | `UseMcpSkills(client)`；`AIContextProviders = [skillsProvider]` |
| `skill.GetInstructionsAsync()` / 公开 `NeedsRefresh` | `GetContentAsync()`；NeedsRefresh 是 internal |
| `AgentMcpSkillsSourceOptions.DefaultTimeToLive` | 无此属性；TTL 覆盖用 `TtlResolver` |
| `new A2AAgent(new Uri(...))` / agent 上 `GetAgentCardAsync()` | `new A2ACardResolver(uri).GetAIAgentAsync([host白名单], agentOptions)`；Card 在 resolver 上拉 |
| `A2AClientOptions.Protocol = A2AProtocol.X` | `PreferredBindings = [ProtocolBindingNames.HttpJson/JsonRpc/Grpc]` |
| `SubmitTaskAsync`/`GetTaskStatusAsync`/`ResumeStreamingAsync` | `AllowBackgroundResponses=true` + ContinuationToken 轮询/重连（15.2/15.3） |
| `app.MapA2AServer(agent)` | `builder.AddA2AServer(agent,...)` + `app.MapA2AHttpJson/MapA2AJsonRpc` + `MapWellKnownAgentCard` |

### 26.5 记忆 / RAG / 压缩

| 旧文档写法 | 真实写法 |
|---|---|
| `ChatHistoryContextProvider(session)` | `ChatHistoryMemoryProvider(vectorStore, collectionName, dims, stateInitializer)` |
| `BoundedChatHistoryContextProvider(session, maxMessages)` | 示例本地类 `BoundedChatHistoryProvider`（非框架 API） |
| `CompositeContextProvider(...)` | 无组合器；`AIContextProviders = [p1, p2, ...]` |
| `Mem0MemoryProvider` | `Mem0Provider(HttpClient, stateInitializer)` |
| `ValkeyMemoryProvider("localhost:6379")` | `ValkeyChatHistoryProvider(IConnectionMultiplexer, stateInitializer)`，注册到 **ChatHistoryProvider** |
| `CosmosNoSqlMemoryProvider` | `CosmosChatHistoryProvider`（历史）；Step08 实为 ChatHistoryMemoryProvider+CosmosVectorStore（语义记忆） |
| `BasicTextRAGContextProvider`/`VectorStoreRAGProvider`/`FoundryServiceRAGProvider`/`Neo4jGraphRAGProvider` | 统一 `TextSearchProvider(search委托)`；Foundry 服务端 RAG 用 `FileSearchTool`+FoundryAgent；Neo4j 是外部包 `Neo4jContextProvider` |
| `CompactionContextProvider` / `SlidingWindowCompactionStrategy(keepLastN: 10)` | `CompactionProvider(strategy)`；`(trigger, minimumPreservedTurns, target?)` |
| Step13 用 `TruncatingChatReducer` | Step13 实为 MEAI `MessageCountingChatReducer(2)`；TruncatingChatReducer 是 Step05 示例本地类 |

### 26.6 工作流

| 旧文档写法 | 真实写法 |
|---|---|
| `new WorkflowBuilder().AddExecutor("id", e)` | `new WorkflowBuilder(startExecutor)`；执行器随边自动注册 |
| `AddConditionalEdge(src, ctx => ...)` | `AddEdge<T>(src, dst, condition: msg => ...)`（条件作用于消息）/ `AddSwitch` |
| `AddParallelEdge` | `AddFanOutEdge` + `AddFanInBarrierEdge` |
| `AddSubWorkflow` | `subWorkflow.BindAsExecutor("id")` |
| builder.`WithCheckpointing(new RedisCheckpointStore(...))` | 运行时传 `CheckpointManager`（`CreateInMemory()`/`CreateJson(FileSystemJsonCheckpointStore)`）；每超步自动保存 |
| `SaveCheckpointAsync`/`RestoreFromCheckpointAsync` | 事件里拿 `CheckpointInfo`；`run.RestoreCheckpointAsync` / `InProcessExecution.ResumeStreamingAsync` |
| `AddApproval("confirm", ...)` | `RequestPort.Create<TReq,TResp>` + `RequestInfoEvent` + `SendResponseAsync`；工具审批走 ApprovalRequiredAIFunction |

### 26.7 托管 / DevUI / AG-UI / 评估 / 其他

| 旧文档写法 | 真实写法 |
|---|---|
| `app.UseDevUI()` | `builder.AddDevUI()` + `app.MapDevUI()`（需先 Add/Map OpenAIResponses+Conversations） |
| `app.MapAgentUIProtocol(agent)` | `AddAGUIServer()` + `MapAGUIServer(pattern, agent)` |
| `WithPurviewGovernance(purviewClient)` | `WithPurview(TokenCredential, new PurviewSettings(appName))`（Agent 级/ChatClient 级行为不同，21.6） |
| `new ExpectedOutputEval(...)` / `eval.RunAsync(agent)` | `agent.EvaluateAsync(queries, evaluator, expectedOutput: ...)` |
| HarnessAgent 当评估器 | HarnessAgent 是任务型 Agent 套件（第 19 章），与评估无关 |
| Durable Agents/Workflows 在本仓库 | 已迁出至 microsoft/agent-framework-durable-extension |
| `Microsoft.Agents.AI.AGUI` 包 | 已移除；协议在外部 AGUI SDK，仓库只剩 Hosting.AGUI.AspNetCore |

### 26.8 旧文档写对的部分（予以保留确认）

`AIProjectClient.AsAIAgent`、`OpenAIClient.GetChatClient().AsAIAgent`、`AnthropicClient`、Ollama/ONNX/Microsoft Copilot（原 GitHub Copilot）入口方向、`AddFoundryResponses`/`MapFoundryResponses`、`MapOpenAIResponses`、`FoundryAITool.CreateComputerTool()`、Compaction 六策略与触发器名、Harness 的 HarnessAgent/TodoProvider（5 工具名）/AgentModeProvider（mode_get/mode_set）/LoopAgent/BackgroundAgentsProvider/FileAccessProvider、执行器类型名（Executor/StatefulExecutor/FunctionExecutor/ChatProtocolExecutor/AggregatingExecutor/ChatForwardingExecutor/IResettableExecutor）、编排构建器名（Handoff/Magentic/GroupChat/Concurrent/RoundRobinGroupChatManager）、DeclarativeWorkflowBuilder+PowerFx、ExternalRequest/ExternalResponse——均经源码确认存在。

---

## 27. 示例索引与学习路线

### 27.1 推荐学习路线

```
第 1 天  01-get-started/01_hello_agent → 02_add_tools → 03_multi_turn
         （跑通：创建 Agent、工具循环、会话）
第 2 天  Agents/Agent_Step01(审批) → Step02(结构化输出) → Step03(持久化)
         → Step11(四层中间件，重点！) → Step17(自定义 Provider)
第 3 天  Step05(OTel) → Step09(Agent 套 Agent) → Step12(插件/DI)
         → Step20(动态工具) → Step24(多模型路由)
第 4 天  AgentWithMemory_Step01 → AgentWithRAG_Step01 → Step13/Step18(缩减/压缩)
第 5 天  03-workflows/_StartHere/01→07 → ConditionalEdges → Concurrent
         → Checkpoint → HumanInTheLoop → Orchestration(Handoff/Magentic)
第 6 天  Harness_Step01(Research) → Step05(Loop) → AgentSkills → MCP → A2A
第 7 天  04-hosting/FoundryHostedAgents → DevUI → AGUI → 05-end-to-end/AgentWebChat
```

### 27.2 示例目录索引（已核实）

```
dotnet/samples/
├── 01-get-started/            01_hello_agent 02_add_tools 03_multi_turn 04_memory
│                              05_first_workflow 06_host_your_agent 07_agent_with_di
│                              08_agent_web_api / 08_web_api_agent
├── 02-agents/
│   ├── Agents/                Step01~24（审批/结构化/持久化/历史存储/OTel/DI/MCP工具/
│   │                          图片/Agent工具/后台响应/中间件/插件/缩减/后台/深研/声明式/
│   │                          Provider/压缩管道/循环内持久化/动态工具/Shell/模式/待办/路由）
│   ├── AgentProviders/        真实示例在小写子目录：azure openai anthropic google-gemini
│   │                          ollama onnx microsoft-copilot a2a custom dapr foundry
│   │                          （顶层大写 Agent_With_* 多为 bin/obj 残留）
│   ├── AgentSkills/           Step01 文件技能 ~ Step07 技能审批（Step06 MCP 技能）
│   ├── AgentWithMemory/       Step01~09（Step09 Mem0Sharp 仅 README 外链）
│   ├── AgentWithRAG/          Step01~05
│   ├── AgentWithCodeAct/      Step01 解释器 Step02 工具启用 Step03 手动接线
│   ├── A2A/                   BasicUsage/ProtocolSelection/Polling/StreamReconnection/
│   │                          AsFunctionTool/Skills/Logging（AsFunctionTools 目录已无源码）
│   ├── AGUI/                  Step01~05
│   ├── ModelContextProtocol/  Agent_MCP_Server(实为客户端)/Server_Auth/PerRun_AuthHeaders/
│   │                          LongRunningTask_Client/FoundryAgent_Hosted_MCP/ResponseAgent_Hosted_MCP
│   ├── Harness/               Step01 Research ~ Step05 Loop + BuildYourOwnClaw 等
│   ├── DevUI/ Evaluation/ AgentOpenTelemetry/ CompactionDemo/ DeclarativeAgents/
├── 03-workflows/
│   ├── _StartHere/            01_Streaming ~ 07_WriterCriticWorkflow
│   ├── Agents/ ConditionalEdges/ Concurrent/ Loop/ SharedStates/
│   ├── Checkpoint/            AndResume/AndRehydrate/FromStore/WithHumanInTheLoop
│   │                          （WithRedis 目录已无源码）
│   ├── HumanInTheLoop/ Orchestration/(Handoff Magentic) Observability/ Visualization/
│   ├── Declarative/           20 个 YAML 场景（CustomerSupport/DeepResearch/Marketing/
│   │                          ToolApproval/ConfirmInput/InvokeMcpTool/AotCheckpointing...）
│   └── Evaluation/
├── 04-hosting/
│   ├── FoundryHostedAgents/   responses/(20+ Hosted-* 场景) invocations/ scripts/
│   ├── af-hosting/            local_responses local_responses_workflow（自持路由）
│   └── DurableAgents/ DurableWorkflows/   仅 README → 外部 durable-extension 仓库
└── 05-end-to-end/
    ├── A2AClientServer/ AGUIClientServer/ AGUIWebChat/
    ├── AgentWebChat/          Aspire 全栈（AppHost/AgentHost/Web）
    ├── AgentWithPurview/ AspNetAgentAuthorization/(Keycloak)
    ├── DevUIAspireIntegration/ Evaluation/(4 子示例) M365Agent/
```

### 27.3 本报告的验证方法

1. **核心管道逐行精读**：`AIAgent.cs`、`AIAgentBuilder.cs`、`AIContextProvider.cs`、`ChatClientAgent.cs`、`ChatClientExtensions.cs`（默认装饰器栈）、`FunctionInvocationDelegatingAgent*.cs`、`ChatClientAgentOptions.cs` 等。
2. **示例代码原样摘录**：所有代码块来自 `dotnet/samples/` 真实 Program.cs（可截短，未编造）。
3. **分区源码核验**：工作流、MCP/A2A/Skills、记忆/RAG/压缩/Harness、托管/提供商/评估四个分区分别对照源码类声明与方法签名核验，关键结论再抽查原文。
4. **反向 grep 证伪**：旧文档声称的 API（`WithAIContext`、`RetryAgent`、`UseFunctionInvocationMiddleware`、`MapMcpServer`、`MultiModelRouter`、`MapA2AServer`、`UseDevUI`、`ExpectedOutputEval` 等）在 `dotnet/src`、`samples`、`tests` 中确认零命中。
5. **残留目录甄别**：`A2AAgent_AsFunctionTools`、`CheckpointWithRedis`、顶层 `Agent_With_*`、Durable 系列等只剩 bin/obj 或 README 的目录已标注，不作为 API 依据。

> 两份旧文档（`MAF功能详解.md`、`关键概念对比.md`）按项目规则**保留原样**，内容已整合进本报告并修正。

---

*报告完成时间：2026-12-02*
*基于 dotnet/ 源码精读与示例验证；API 核对至 main 分支提交 `9fb8620f7`（已同步上游破坏性变更：Shell 工作目录选项、Copilot 包改名、A2A Card 地址校验、Azure.AI.Projects 3.0.0 GA 的 GetResponsesClient 改名）*
