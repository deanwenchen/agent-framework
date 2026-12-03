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
- [28. 生产级实战用法（CallCenterDataSolution）](#28-生产级实战用法callcenterdatasolution)
- [29. 上游变更日志](#29-上游变更日志b2a0b47cf--9fb8620f7)
- [30. 易误解点备注（别踩坑）](#30-易误解点备注别踩坑)

---

## 0. 这份报告怎么读

- **新人**：按顺序读 1 → 2 → 3 → 4。第 3 章讲清楚「你发一句话之后，框架内部到底发生了什么」，第 4 章讲清楚「想在哪个环节插手，该用哪种机制」。这两章是理解 MAF 的钥匙。
- **查功能**：直接跳对应章节（5~24），每章开头都有「什么时候用」。
- **被旧文档坑过**：看第 26 章纠错清单。旧版《MAF功能详解》《关键概念对比》里有不少 API 是**不存在的**（例如 `agent.Use(...)`、`RetryAgent`、`UseFunctionInvocationMiddleware`、`MapMcpServer`、`MultiModelRouter` 等），本报告全部以源码为准重写。
- **动手跑**：第 27 章有示例目录索引和推荐学习路线。

> ⚠️ 验证说明：本报告的 API 均核对过 `dotnet/src/` 源码或 `dotnet/samples/` 示例。示例代码默认使用 **Microsoft Foundry**（环境变量 `FOUNDRY_PROJECT_ENDPOINT` / `FOUNDRY_MODEL`，默认模型 `gpt-5.4-mini`）。换成任何其他提供商（OpenAI、Azure OpenAI、Ollama……）用法完全一样，因为它们最终都变成一个 `IChatClient`。

### 0.1 术语白话速查表（看不懂名词先查这里）

| 术语 | 白话理解 |
|---|---|
| **Agent（智能体）** | 一个「有记性、会用工具、能被拦下来的客服」，不只是问答机器 |
| **IChatClient** | 「模型通话器」——不管哪家模型，拿起这个话筒说话的方式都一样 |
| **Session（会话）** | 一次对话的「档案袋」：聊天记录 + 各组件的私人物品都装里面 |
| **StateBag** | 档案袋里的「分隔收纳格」，每个组件用自己的名字占一格 |
| **序列化 / 反序列化** | 把内存里的对象「真空打包」成 JSON 文本存起来 / 「拆包还原」继续用 |
| **中间件（Middleware）** | 「安检通道」：请求进去、响应出来都要逐层经过，每层都能检查/修改 |
| **装饰器（Decorator）/ 洋葱模型** | 「套娃」：每层包着下一层。请求从外往里传，响应从里往外返 |
| **冒泡** | 响应返回时，内层先处理、外层后处理——像气泡从水底往水面冒 |
| **Provider（上下文提供者）** | 「资料员」：每次对话开始前，把记忆/客户资料/工具摆到模型桌上 |
| **工具（Function Tool）** | 给模型用的「遥控器按钮」：模型决定按哪个、传什么参数，框架替它按 |
| **工具循环** | 模型说「帮我查天气」→ 框架查 → 结果给模型 → 模型组织回答。可能来回好几轮 |
| **审批（Approval）** | 危险操作前的「请示领导」：模型想按按钮，先停下来问人，人点头才按 |
| **JSON Schema / 结构化输出** | 给模型一张「填空表格」，只能按格子填，不能自由发挥 |
| **Token** | 模型的「字数单位」（1 个汉字约 1~2 个），计费和长度限制都按它算 |
| **ContinuationToken（续传令牌）** | 「取件码」：任务没做完先给你个码，凭码稍后取结果/从断点继续 |
| **PII** | 手机号、邮箱、姓名这类「能认出你是谁」的隐私信息 |
| **护栏（Guardrail）** | 「安检门」：违禁词/危险内容进门就被拦下或替换 |
| **Checkpoint（检查点）** | 「游戏存档」：流程走到哪、业务状态是什么，存下来，重启后读档继续 |
| **超级步（SuperStep）** | 「回合制」：这一回合所有节点各走一步，全部走完才结算、进下一回合 |
| **Fan-Out / Fan-In** | 「发卷子 / 收卷子」：同时发给全班做（并行），全收齐才批改（聚合） |
| **RequestPort（请求端口）** | 流程里的「服务窗口」：走到这儿给你张"补材料通知单"就存档结束本次办理；材料递回来时读档接着办——不是傻等，详见 20.7 |
| **游标（cursor）** | 「书签」：记着「摘要到第 12 条了」，下次从第 13 条读起，不重头读 |
| **CAS / 乐观锁** | 改共享数据前先对版本号：「我基于第 3 版改的」，若别人已改成第 4 版就失败重来——像多人协作文档发现被改过就重读再改 |
| **幂等** | 「电梯按钮」：按一次和按十次效果一样。重复的「确认」不会把退款执行两遍 |
| **事实源（Source of Truth）** | 「原始账本」：最权威的那份数据；缓存只是抄本，丢了能重抄 |
| **闭包（Closure）** | 「预填表格」：把 sessionId 提前填进中间件这张表，之后每次执行都带着它 |
| **AsyncLocal** | 跟着异步流程走的「临时储物柜」：每个请求各用各的，互不串味 |
| **DI / ServiceProvider** | 「零件仓库」：类需要依赖就去仓库领，不用自己造 |
| **SSE** | 服务器往浏览器「一条一条推消息」，像微信消息逐条到达，不用等整包 |
| **OTel / Span** | 给请求装「行车记录仪」：每段路程（模型调用/工具执行）耗时都记下来 |
| **MCP** | 「通用插座标准」：别家把工具做成 MCP 服务器，你的 Agent 插上就能用 |
| **A2A** | Agent 之间的「名片交换 + 打电话」：先拿名片（Agent Card）了解对方会什么，再通话协作 |
| **Skills（技能包）** | 「外挂操作手册」：说明书 + 配套工具，Agent 现学现用 |
| **RAG** | 「开卷考试」：回答前先去资料库翻相关内容，带着小抄答题 |
| **Compaction（压缩）** | 对话太长时「把旧笔记抄成摘要」，近期原文保留，省 token |
| **Embedding / 向量库** | 把文字变成「坐标」，意思相近的文字坐标相近——按坐标距离找相关记忆 |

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

**一句话导读**：你的请求先过「Agent 中间件」这道安检，然后 ChatClientAgent 备齐历史和资料，再穿过「IChatClient 管道」层层到达模型；模型要用工具时框架在管道里替它跑腿；最后回答原路返回，途中把历史写好。下图是这条路的"站点表"，第一遍看不懂没关系，读完第 3、4 章再回来看就懂了。

```mermaid
sequenceDiagram
    participant CODE as 你的代码
    participant MW as Agent中间件
    participant CCA as ChatClientAgent
    participant H as 历史/Provider
    participant PIPE as IChatClient管道
    participant LLM as LLM服务

    CODE->>MW: 1. RunAsync(问题, session)
    Note over MW: 可选层：日志/OTel/PII脱敏/护栏
    MW->>CCA: 2. 过滤后的输入
    Note over CCA: 合并ChatOptions(默认+临时覆盖) + 建session(档案袋)
    CCA->>H: 3. 加载历史 + Provider摆资料
    H-->>CCA: 4. 旧记录 + 记忆/工具
    CCA->>PIPE: 5. 完整请求
    Note over PIPE: 审批绑定→免审批放行→FICC替模型跑腿→OTel记耗时
    PIPE->>LLM: 6. 叶子客户端发HTTP
    LLM-->>PIPE: 7. 回答
    PIPE-->>CCA: 8. 响应
    CCA->>H: 9. 写历史 + 归档
    CCA-->>MW: 10. 响应
    MW-->>CODE: 11. 回答
```

> 图中省略了可选装饰器（`[InvocableFunctionBypassing]`/`[MessageInjecting]`/`[PerServiceCall持久化]`）和你自定义的 ChatClient 中间件，完整清单见 4.4。请求自上而下穿过各层，响应原路返回。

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
├── Microsoft.Agents.AI.Foundry.Hosting# Foundry 托管核心（Agent注册/Session/Checkpoint/Toolbox MCP）
│   └── .Foundry.Hosting.Responses   # Responses 协议（AddFoundryResponses/MapFoundryResponses）#10494 拆分
│   └── .Foundry.Hosting.A2A         # A2A 协议（仍空占位，计划中）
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

**效果**（对话视角）：

```text
第1轮 [用户] Tell me a joke about a pirate.
      [Agent] Why did the pirate...（笑话 A）
第2轮 [用户] Now add some emojis to the joke and tell it in the voice of a pirate's parrot.
      [Agent] 🦜 Squawk! Why did the pirate...（笑话 A + emoji + 鹦鹉腔）
              ↑ 知道「the joke」= 笑话 A，因为同一个 session 带着第 1 轮历史
```

**触发条件**：两次 `RunAsync` 传**同一个 session 对象**。换 session = 换对话，互相不可见。

> ⚠️ **别误解**：不传 session ≠ "框架帮你记住上次"。不传时框架**新建一个临时 session**，本轮内部有历史但结束你就拿不到了；想跨轮记忆必须自己持有并重复传同一个 session。

---

## 3. 一次聊天的完整触发过程（核心章节）

> 这一章回答：「我调用 `agent.RunAsync("阿姆斯特丹天气怎么样？", session)` 之后，框架内部按什么顺序做了什么？」
>
> 全部依据 `ChatClientAgent.cs` 源码（行号以当前仓库为准）。

### 3.1 全景时序

**白话版：你问一句话之后，框架干了 8 件事**

以「阿姆斯特丹天气怎么样？」为例：

1. **接问题**：你调 `RunAsync("阿姆斯特丹天气怎么样？")`，框架把这句话包装成一条"用户消息"。
2. **取档案袋**：找到这次对话的 session（没有就新建一个），从里面取出以前聊过的记录——模型这才知道你们之前聊过什么。
3. **资料员摆资料**：Provider 们轮流把相关资料摆到模型桌上：记住的偏好、客户信息、能用的工具……（没配 Provider 就跳过这步）。
4. **问模型**：把「历史记录 + 你的问题 + 资料 + 工具清单」打包发给大模型。
5. **替模型跑腿**：模型说"我要查天气"→ 框架替它执行 GetWeather 函数 → 把结果递回给模型。模型可能还要再跑腿，来回几轮，直到它能给出回答。（如果工具需要审批，会在这里停下来先问你，见 6.3。）
6. **拿到回答**：模型给出最终文本。
7. **写回档案袋**：本轮的问题、工具调用、工具结果、回答，全部写进 session 历史；资料员再把值得记的东西归档。下次聊天就能接着这个话题。
8. **交给你**：你拿到 `AgentResponse`——`.Text` 就是那句回答，`.Messages` 里有完整过程（含工具调用）。

中途失败怎么办：框架通知各组件"这次失败了"（默认不写历史），然后把异常抛给你。

**一行流程图**：

```
你的问题 → 取历史 → 摆资料 → 问模型 ⇄ 跑工具 → 拿回答 → 写历史 → 交给你
```

**时序图：谁在什么时候跟谁说话**（Mermaid 语法，GitHub/VS Code/Typora 自动渲染成图；`->>` 实线=请求，`-->>` 虚线=返回，`Note`=阶段说明）：

```mermaid
sequenceDiagram
    participant U as 用户
    participant MW as Agent中间件
    participant A as ChatClientAgent
    participant H as 历史/Provider
    participant P as IChatClient管道
    participant L as LLM
    participant T as 工具

    Note over U,A: 阶段一：准备（备齐要对模型说的话）
    U->>MW: 1. RunAsync("阿姆斯特丹天气怎么样?")
    MW->>MW: 脱敏/护栏过滤
    MW->>A: 2. 过滤后的输入
    A->>H: 3. 取历史 + 摆资料
    H-->>A: 旧记录 + 记忆/工具

    Note over A,L: 阶段二：问模型（工具循环）
    A->>P: 4. 完整请求（历史+问题+资料+工具）
    P->>L: 5. 第①轮问
    L-->>P: 6. "要调 GetWeather(Amsterdam)"
    P->>T: 7. 替模型执行函数（函数中间件在此拦截）
    T-->>P: "cloudy 15°C"
    P->>L: 8. 第②轮：带工具结果再问
    L-->>P: 9. 最终回答
    P-->>A: 10. 响应

    Note over A,H: 阶段三：收尾（做账）
    A->>H: 11. 写历史 + 归档记忆
    A-->>MW: 12. 响应
    MW->>MW: 输出过滤
    MW-->>U: 13. 回答
```

> 看图要点：LLM 被问了**两次**（①要工具、②给结果后出答案）——这就是"工具循环"；写历史/归档发生在**回答返回给用户之前**。

**完整时序图（每个节点带 ← 白话注释，顺着读就能懂；行号供对照代码）**：

```
agent.RunAsync(message, session, options, ct)           ← 你调用的入口：开始一次对话
  │  （AIAgent 基类：设置 CurrentRunContext，转调 RunCoreAsync）
  │                                                   ← 基类只记录"本次运行的上下文"，就交给具体实现
  ▼
ChatClientAgent.RunCoreAsync                          [ChatClientAgent.cs:234]
  │                                                   ← 真正干活的地方。四段：准备→问模型→收尾→返回
  ├─ ① PrepareSessionAndMessagesAsync                 [ChatClientAgent.cs:752]
  │     │                                             ← 准备阶段：把"要对模型说的话"备齐
  │     ├─ 合并 ChatOptions：Agent 默认 + 本次请求
  │     │    · 标量选项：请求优先，没设的用默认补        ← 像"默认设置 + 本次临时覆盖"（温度等）
  │     │    · Instructions：两段拼接（默认在前）        ← 人设指令不互相覆盖，是叠加
  │     │    · Tools / StopSequences：合并（并集）       ← 两边的工具都能用
  │     ├─ session 为 null？→ 自动 CreateSessionAsync   ← 没带档案袋？现场新建一个
  │     ├─ 加载历史：ChatHistoryProvider.InvokingAsync
  │     │    → 返回「历史消息 + 本次输入」的合并列表     ← 取出旧聊天记录，排在新问题前面
  │     └─ 逐个调用 AIContextProvider.InvokingAsync
  │          → 每个 Provider 拿到上一个的输出，继续叠加  ← 资料员轮流摆资料，后一个看得到前一个摆的
  │            指令/消息/工具（合并规则见 4.5）
  │
  ├─ ② chatClient.GetResponseAsync(消息, chatOptions)   ← 正式问模型
  │     进入 IChatClient 装饰器管道（见 1.3 图）：       ← 逐层过安检，每层都能检查/修改请求
  │     ├─ ApprovalResponseBindingChatClient：绑定审批响应 ← 核对"审批单"是真的，防伪造
  │     ├─ ApprovalNotRequiredFunctionBypassingChatClient ← 不需审批的工具自动放行，不烦你
  │     ├─ FunctionInvokingChatClient（函数调用循环）：   ← 核心："模型要跑腿、框架替它跑"的循环
  │     │     ┌─────────────────────────────────────────
  │     │     │ a. 调叶子客户端 → LLM                    ← 真正把请求发给模型
  │     │     │ b. LLM 返回 FunctionCallContent？        ← 模型说"我要用工具"了吗？
  │     │     │    · 是 → 执行工具（函数中间件在此拦截）  ← 框架替模型执行函数
  │     │     │           结果作为 FunctionResultContent
  │     │     │           追加进消息 → 回到 a            ← 结果递回模型再问一遍（可能来回几轮）
  │     │     │    · 需审批 → 转成 ToolApprovalRequest-
  │     │     │      Content，循环终止，返回给调用者     ← 危险工具：停下来先问人（见 6.3）
  │     │     │    · 否（纯文本）→ 循环结束              ← 模型给出最终回答，跑腿结束
  │     │     └─────────────────────────────────────────
  │     └─ DeferredOpenTelemetryChatClient：聊天级 span  ← 行车记录仪：记录这轮模型调用耗时
  │
  ├─ ③ 收尾（成功路径）                                 ← 拿到回答后"做账"
  │     ├─ UpdateSessionConversationId：服务端管理历史时
  │     │    把返回的 ConversationId 写进 session        ← 记下服务端发的"对话编号"，下次凭它续聊
  │     ├─ 给响应消息补 AuthorName = agent.Name          ← 给回答署名：哪个 Agent 说的
  │     └─ NotifyProvidersOfNewMessagesAtEndOfRunAsync：
  │          ├─ ChatHistoryProvider.InvokedAsync → 持久化新消息 ← 本轮问答写进档案袋，下次能接话
  │          └─ 每个 AIContextProvider.InvokedAsync → 存记忆/更新状态 ← 资料员归档：提取记忆
  │
  ├─ ③' 收尾（失败路径）：NotifyProvidersOfFailureAtEndOfRunAsync
  │      → Provider 收到 InvokeException；默认不存历史，异常继续上抛 ← 失败就通知大家"这轮不算"，不写脏数据
  │
  └─ ④ 返回 AgentResponse                               ← 最后把结果交给你
        · Text：所有文本内容拼接                         ← 你看到的回答文本
        · Messages：完整消息列表（含工具调用/结果/审批请求） ← 全过程记录，每一步都能翻出来看
        · ContinuationToken：后台响应续传令牌（如有）     ← 长任务的"取件码"（见第 9 章）
        · Usage：token 用量（如服务返回）                ← 本轮消耗多少"字数"，计费看它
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
| **服务端管历史** | 服务返回 ConversationId（如 Foundry Agent 服务、OpenAI Conversations） | session 只记一个 `ConversationId`，每次请求带上它，服务端自己续历史。此时若你还配了 ChatHistoryProvider，默认**警告→抛异常**（三个开关 `WarnOn/ThrowOn/ClearOnChatHistoryProviderConflict` 默认全 true，源码 `ChatClientAgentOptions.cs:87-105`；执行顺序见 `ChatClientAgent.cs:872→883→889`）。⚠️ 别误解：默认 ThrowOn=true 会**先抛出**，第三个「清空 Provider」分支**根本走不到**——只有关掉 ThrowOn 才轮到清空 |

> 用 `agent.CreateSessionAsync(conversationId)` 可以直接绑定一个服务端已有对话（`ChatClientAgent.cs:486`）。

### 3.5 对话回放：一次带工具调用的聊天长什么样

把 3.2 那次运行「翻译」成对话视角——**用户看到的**和**框架内部实际发生的**对照：

```text
── 第 1 轮 ────────────────────────────────────────────────────────
[用户]      What is the weather like in Amsterdam?
[助手]      （调用工具）GetWeather(location="Amsterdam")     ← FunctionCallContent
[工具]      "The weather in Amsterdam is cloudy with a high of 15°C."
                                                            ← FunctionResultContent
[助手]      It's cloudy in Amsterdam, with a high of 15°C.  ← TextContent

  用户控制台只看到最后一句；但 response.Messages 里以上 4 条都在，
  并且这 4 条全部存进 session 历史。

── 第 2 轮（同一个 session）──────────────────────────────────────
[用户]      Say that again in French.
[助手]      Il fait nuageux à Amsterdam, avec une maximale de 15°C.
            ↑ 不需要再调工具——第 1 轮的 4 条消息已在历史里，模型直接知道「that」指什么
```

**要点**：工具调用不是「幕后黑盒」，它就是对话消息流里的一等公民（`FunctionCallContent` / `FunctionResultContent`）。遍历 `response.Messages` 的 `Contents` 就能打印完整过程——`Agent_Step20_DynamicFunctionTools/Program.cs` 正是这么做的（按 content 类型分色打印 Tool Call / Tool Result / Agent 文本）。

> ⚠️ **别误解**：`response.Text` **只有最终文本**，不含工具调用/结果。想看"模型中途调了什么工具、拿到什么结果"，必须翻 `response.Messages`，别以为 Text 就是全部。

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
1 Agent 中间件 Pre（先注册的最外层）   ← 安检第一道
2 └─ ChatClientAgent 本体
3      ├─ Provider.InvokingAsync      ← 构建消息时摆资料
4      └─ IChatClient 管道
5           └─ ChatClient 中间件      ← 每轮 LLM 都过
6                └─ FICC 循环
7                     ├─ LLM 调用
8                     └─ 工具执行     ← 函数中间件在这里拦截
9      （运行结束后）Provider.InvokedAsync  ← 归档
10 └─ Agent 中间件 Post               ← 安检最后一道(冒泡回到外层)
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
    Console.WriteLine($"Function Name: {context!.Function.Name} - Middleware 1 Pre-Invoke");
    var result = await next(context, ct);
    Console.WriteLine($"Function Name: {context!.Function.Name} - Middleware 1 Post-Invoke");
    return result;
}

async ValueTask<object?> FunctionCallOverrideWeather(AIAgent agent, FunctionInvocationContext context,
    Func<FunctionInvocationContext, CancellationToken, ValueTask<object?>> next, CancellationToken ct)
{
    Console.WriteLine($"Function Name: {context!.Function.Name} - Middleware 2 Pre-Invoke");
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
| `MessageInjectingChatClient` | 否（`EnableMessageInjection`） | 允许工具代码在循环中 `EnqueueMessagesAsync(session, messages, ct)` 注入新消息，下一轮 LLM 调用带上（Step19 演示） |
| `PerServiceCallChatHistoryPersistingChatClient` | 否（`RequirePerServiceCallChatHistoryPersistence`） | 每轮服务调用后就持久化历史，而不是整次 Run 结束才存（Step19） |
| `DeferredOpenTelemetryChatClient` | 是（惰性） | 占位的聊天级遥测；`OpenTelemetryAgent` 激活它后才发 span（见第 12 章） |

> 设 `ChatClientAgentOptions.UseProvidedChatClientAsIs = true` 可完全关掉自动装饰，自己用 `ChatClientBuilder` 搭管道（上面的 `UsePerServiceCallChatHistoryPersistence()` / `UseMessageInjection()` / `UseApprovalResponseBinding()` 等扩展就是给这种场景用的，`ChatClientBuilderExtensions.cs`）。
>
> ⚠️ **别误解**：这个开关不只是"少加几个中间件"——它连 **FunctionInvokingChatClient 一起关掉**。开了它又没自己 `.UseFunctionInvocation()`，模型返回的工具调用就**没人执行**，你会以为"工具坏了"。
>
> MEAI 本身还有 `.UseFunctionInvocation()`（配置 FICC，Harness 源码在用）、`.UseOpenTelemetry()`（ChatClient 层遥测，AgentOpenTelemetry 示例在用）等通用中间件，属于 MEAI 包能力，MAF 示例中按需使用。

### 4.5 AIContextProvider（上下文提供者）

**是什么**：给每次运行「补充上下文」的组件——注入消息（记忆/RAG 结果/日历）、注入工具（待办操作）、追加指令，并在运行结束后「消化」结果（提取记忆、更新状态）。它**不是包装器**，是 ChatClientAgent 在准备阶段主动调用的贡献者。

**白话理解**：Provider 是「资料员」——模型开口回答前，资料员把相关档案（客户信息、历史记忆、可用工具）摆到它桌上；回答结束后，资料员再把这轮对话里值得记的东西归档。它不拦截请求，只负责"备料"和"归档"。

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
>
> 三层同时使用时的**完整控制台输出时序**见 4.8。

### 4.8 三层中间件同时使用：执行顺序与完整输出示例

**顺序规则（源码 + 单元测试验证）**：

| 层 | 前置（Pre）顺序 | 后置（Post）顺序 | 依据 |
|---|---|---|---|
| Agent 中间件 | 注册顺序（**先注册的最外层**，先执行） | **反序冒泡**（内层先执行，外层最后） | `AIAgentBuilder.Build` 反序应用工厂 |
| 函数中间件 | 注册顺序 | 反序冒泡 | 单元测试断言 `First-Pre → Second-Pre → Function → Second-Post → First-Post`（`FunctionInvocationDelegatingAgentTests.cs:1721`） |
| ChatClient 中间件 | 注册顺序（先 Use 的最外层）；**每轮 LLM 调用各触发一次** | 对称返回 | `ChatClientBuilder` 同语义 |
| AIContextProvider | Invoking：列表顺序串行合并 | Invoked：列表顺序 | `ChatClientAgent.cs:828 / 540` |

**白话理解**：把中间件想象成「公司审批链」——文件（请求）从外层往里传，每层领导先签个字（Pre）；办完后文件从里往外返，每层领导再签一次（Post）。**进去时谁先签字，出来时谁就最后签字**，这就是"冒泡"。

**洋葱模型全景（以 Step11 的叠加方式为例）**：

```
1 请求进 ─► PII Pre          ← 外层中间件先检查输入
2 ─► Guardrail Pre           ← 内层中间件再检查
3 ─► [Provider.Invoking]     ← 资料员摆资料
4 ─► ChatClient Pre ─► LLM 第①轮 ─► ChatClient Post   ← 第一轮问模型
5 ─► 函数MW1 Pre ─► MW2 Pre ─► 真实工具 ─► MW2 Post ─► MW1 Post  ← 替模型跑腿,Post反序冒泡
6 ─► ChatClient Pre ─► LLM 第②轮 ─► ChatClient Post   ← 带工具结果再问
7 ─► [Provider.Invoked]      ← 资料员归档
8 ─► Guardrail Post ─► PII Post ─► 响应出   ← 输出过滤,内层先外层后(冒泡)
```

**完整输出示例**：Step11 Example 3 运行 `middlewareEnabledAgent.RunAsync("What's the current time and the weather in Seattle?", session, options)`（options 临时加了 GetWeather 工具），控制台输出时序如下。

> ⚠️ 诚实说明：日志字符串是示例代码原文，**顺序按源码逻辑与单元测试推导**（本机无 Foundry 凭据，未实际运行捕获）。假设模型第①轮一次性返回两个工具调用、串行执行；实际工具调用顺序/轮数取决于模型。

```text
Pii Middleware - Filtered Messages Pre-Run          ← Agent中间件外层 Pre
Guardrail Middleware - Filtered messages Pre-Run    ← Agent中间件内层 Pre
Chat Client Middleware - Pre-Chat                   ← 第①轮 LLM 调用前
Chat Client Middleware - Post-Chat                  ← 第①轮返回：调 GetDateTime + GetWeather
Function Name: GetDateTime - Middleware 1 Pre-Invoke    ┐
Function Name: GetDateTime - Middleware 2 Pre-Invoke    │ 第一个工具：
Function Name: GetDateTime - Middleware 2 Post-Invoke   │ Pre 按注册序，
Function Name: GetDateTime - Middleware 1 Post-Invoke   ┘ Post 反序冒泡
Function Name: GetWeather - Middleware 1 Pre-Invoke     ┐
Function Name: GetWeather - Middleware 2 Pre-Invoke     │ 第二个工具：
Function Name: GetWeather - Middleware 2 Post-Invoke    │ ★结果在这里被改写成
Function Name: GetWeather - Middleware 1 Post-Invoke    ┘ "sunny 25°C"
Chat Client Middleware - Pre-Chat                   ← 第②轮 LLM（带着工具结果）
Chat Client Middleware - Post-Chat                  ← 第②轮返回：最终文本
Guardrail Middleware - Filtered messages Post-Run   ← Agent中间件内层 Post（先冒泡）
Pii Middleware - Filtered Messages Post-Run         ← Agent中间件外层 Post（最后）
Function calling response: ...sunny with a high of 25°C...
```

**从输出里能读出的四个关键事实**：
1. **ChatClient 中间件出现了两次**（两轮 LLM 调用），Agent 中间件只出现一次——这就是「每次 Run」和「每轮 LLM 调用」的频率差。
2. **函数中间件每个工具各包一套**，两个工具 = 两组 Pre/Post。
3. **Post 是冒泡**：内层先执行、外层后执行，和 Pre 正好相反。
4. **真实 GetWeather 返回 cloudy 15°C，但模型拿到的是 MW2 改写后的 sunny 25°C**——最终回答按 25°C 组织。工具结果在模型看到之前可以被偷换。

**对照：Example 1 护栏拦截**（输入 `"Tell me something harmful."`）：

```text
Pii Middleware - Filtered Messages Pre-Run
Guardrail Middleware - Filtered messages Pre-Run    ← "harmful" 命中，输入被替换成
                                                      [REDACTED: Forbidden content]
Chat Client Middleware - Pre-Chat                   ← 模型看到的是脱敏后的内容
Chat Client Middleware - Post-Chat
Guardrail Middleware - Filtered messages Post-Run
Pii Middleware - Filtered Messages Post-Run
Guard railed response: ...
```

### 4.9 改消息的时机：五种机制各管一段，改了影不影响历史大不同

五种机制（Agent 中间件、函数中间件、ChatClient 中间件、AIContextProvider、ChatHistoryProvider）**都能动消息**，但各自只在自己的时机窗口里生效。判断「该用哪个」要问两个问题：**① 它什么时候能看到消息？② 它改完之后，存进历史的是改前还是改后的版本？**

**消息生命周期时间线（★ = 历史定稿点）**：

```
用户输入
  │ ① Agent中间件 Pre        ← 只能看到本轮输入（历史还没加载！）
  ▼
  │ ② ChatHistoryProvider.ProvideChatHistoryAsync  ← 决定返回哪些历史，与输入合并
  ▼
  │ ③ Provider.Invoking      ← 注入记忆/RAG/工具，消息打来源戳
  ▼
  │ ④ ChatClient中间件 Pre   ← 看到完整请求（历史+注入），每轮都触发
  ▼
 LLM ──► 工具调用？──► ⑤ 函数中间件（改参数/结果）──► 结果喂回 LLM（回到④）
  │
  │ ⑥ ChatClient中间件 Post  ← 可改 LLM 响应，每轮都触发
  ▼
  │ ⑦ ChatHistoryProvider.StoreChatHistoryAsync ★历史定稿：决定哪些消息入库
  ▼
  │ ⑧ Provider.Invoked       ← 只读消化（提取记忆），默认不改消息
  ▼
  │ ⑨ Agent中间件 Post       ← 可改最终输出，但历史已经定稿！
  ▼
调用者拿到响应
```

**对照表（源码验证）**：

| 机制 | 时机 | 看到的消息视图 | 能改什么 | 改动进历史吗？ |
|---|---|---|---|---|
| Agent 中间件 Pre | Run 入口，**历史加载前** | 仅本轮用户输入 | 输入消息 | ✅ 进（改后的输入走完整流程） |
| ChatHistoryProvider.ProvideChatHistoryAsync | 输入之后、Provider 之前 | 已存的历史 | 返回哪些历史 | 它决定历史视图本身 |
| Provider.Invoking | 进管道前，每 Run 一次 | 输入 + 历史 | 注入指令/消息/工具 | ⚠️ 注入的消息**默认会进历史**（带来源戳，可用过滤器排除） |
| ChatClient 中间件 | **每轮 LLM 调用**前后 | 完整请求（第②轮起含工具结果） | 最终请求 / LLM 响应 | ✅ 响应改动会进（Agent 拿的是管道返回的响应）；输入改动需原位修改同一列表才影响持久化 |
| 函数中间件 | 每次工具执行前后 | 工具参数 / 返回值 | 参数、结果、跳过执行 | ✅ 改后的结果作为 FunctionResultContent 进历史 |
| ChatHistoryProvider.StoreChatHistoryAsync | Run 收尾 ★ | 本轮全部新消息 | 决定存什么 | **最终守门人** |
| Provider.Invoked | 历史定稿后 | 请求 + 响应（只读） | 默认只提取/存储，不改消息 | — |
| Agent 中间件 Post | Run 返回后 | 最终响应 | 输出消息 | ❌ **不进！历史已定稿** |

> 📌 **方法名对照**（`ChatHistoryProvider.cs`）：公开入口是 `InvokingAsync`(:111)/`InvokedAsync`(:214)，它们内部再调可重写的 `ProvideChatHistoryAsync`(:184)/`StoreChatHistoryAsync`(:298)。上表写的是**你自定义 Provider 时真正要重写的那两个**。不存在名为 `Provide`/`Store` 的方法。

**三个反直觉的事实（都能从源码推出）**：

1. **Agent 中间件看不到历史**。历史加载发生在 ChatClientAgent 内部（`PrepareSessionAndMessagesAsync`），外层中间件拿到的 `messages` 只是本轮新输入。想基于完整上下文做判断，得用 ChatClient 中间件或 Provider。
2. **输出脱敏改不了已存历史**。Step11 的 PII 中间件在 Post 阶段过滤 `response.Messages`——但持久化在 ChatClientAgent 内部就完成了（`ChatClientAgent.cs:290` 先 Notify 再 return），所以**调用者看到脱敏版，历史里存的还是原文**。想让历史也脱敏，要在 ⑦ChatHistoryProvider.Store 过滤，或 ⑥ChatClient 中间件改响应。
3. **Provider 注入的消息默认会进历史**。记忆/RAG 注入的内容带 `AIContextProvider` 来源戳，默认照存；不想要就用 `StorageInputRequestMessageFilter` 按来源排除（Step17 正是这么做的，见 5.2）。

**一句话记忆**：

```
介入越早，影响越深（输入改动贯穿全程）；
介入越晚，越接近「只改显示」（Post 改动不进历史）；
想管历史本身，找 ChatHistoryProvider（②读 ⑦写 两道关）。
```

---

## 5. 会话与聊天历史

### 5.1 AgentSession 与 StateBag

**白话**：session 就是这次对话的「档案袋」——聊天记录和各组件的私人物品都装里面，还能真空打包带走（序列化）、换个进程拆包继续聊。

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

**白话理解**：序列化 = 把对话「真空打包」成一段 JSON 文本，塞进文件/数据库；反序列化 = 拆包还原，接着聊。打包时连各组件的私人物品（待办、记忆）一起装进去。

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

```mermaid
sequenceDiagram
    participant A as 进程A
    participant ST as 存储(文件/数据库)
    participant B as 进程B(或重启后)

    A->>A: 1. 对话中(session 在内存)
    A->>ST: 2. SerializeSessionAsync → JsonElement 写入
    Note over ST: 历史 + 各Provider私有状态 一起打包
    B->>ST: 3. 读取 JsonElement
    ST-->>B: 4. 存档数据
    B->>B: 5. DeserializeSessionAsync 还原 session
    B->>B: 6. 继续对话(历史+私有状态全部恢复)
```

**旧文档纠错**：不是 `session.Serialize()` / `AgentSession.Deserialize(json)`——序列化必须通过 **agent**（`SerializeSessionAsync`/`DeserializeSessionAsync`），因为不同 Agent 实现的 session 格式不同；返回/接收的是 `JsonElement` 不是 string。

### 5.5 逐次服务调用持久化 + 循环中注入消息

**是什么**：默认整次 Run 结束才存历史（原子性）。开启 `RequirePerServiceCallChatHistoryPersistence = true` 后，工具循环里**每轮 LLM 调用后**就存一次——进程中途崩溃也能恢复中间状态（代价：可能存下「有工具调用没结果」的半成品历史）。

**配套功能**：`EnableMessageInjection = true` 后，工具代码可以通过 `MessageInjectingChatClient.EnqueueMessagesAsync(session, messages, cancellationToken)` 在循环中插入新用户消息，下一轮 LLM 调用会带上（`MessageInjectingChatClient.cs:192`；示例头部注释写的 `EnqueueMessages` 是简写，真实方法名带 `Async`）。

**示例**：`Agent_Step19_InFunctionLoopCheckpointing/Program.cs`（头部注释明确说明了这两个机制与取舍）。

---

## 6. 工具系统

**白话**：工具 = 给模型用的「遥控器按钮」。模型决定按哪个、传什么参数，框架替它按；危险按钮要先请示人（审批）。本章讲按钮怎么造、怎么拦、怎么组合。

### 6.1 函数工具（AIFunctionFactory）

见 2.2。补充要点：
- 支持异步方法、复杂参数类型（枚举/嵌套对象），`AIFunctionFactory.Create` 自动生成 JSON Schema。
- 工具描述来源：`[Description]` 特性，或 `AIFunctionFactory.Create(method, name, description)` 参数（Step17 用法）。
- 方法签名里的 `IServiceProvider` 参数会被自动注入（见 6.4 插件），`CancellationToken` 自动传递。

### 6.2 工具调用循环（FunctionInvokingChatClient）

MEAI 提供、MAF 默认装配。行为：
1. LLM 响应含 `FunctionCallContent` → 按名字在 `ChatOptions.Tools` 里找函数 → 执行 → `FunctionResultContent` 追加 → 再调 LLM。
2. 一轮里多个工具调用：默认**串行**执行；`AllowConcurrentInvocation = true`（Agent options）或 FICC 属性可开并行。
   > ⚠️ **别误解**：`ChatOptions.AllowMultipleToolCalls` 和 `AllowConcurrentInvocation` 是两回事。前者管"**模型一次能不能返回多个**工具调用"，后者管"**框架要不要并行执行**这些调用"。只开前者，多个调用仍串行跑。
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

**控制台对话实录**（按 Step01 代码逻辑推导，提示语为示例原文）：

```text
[用户]     What is the weather like in Amsterdam?
           │ 模型想调 GetWeather → 它是审批工具 → 框架不执行，
           │ RunAsync 提前返回，Messages 里是 ToolApprovalRequestContent
[控制台]   The agent would like to invoke the following function,
           please reply Y to approve: Name GetWeather
[用户键入] Y
           │ CreateResponse(approved: true) 包成用户消息回传 → 再次 RunAsync
           │ 框架执行 GetWeather → 结果喂回模型
[Agent]    It's cloudy in Amsterdam, with a high of 15°C.

── 如果用户键入 n ──
[用户键入] n
           │ CreateResponse(approved: false, reason: "...Do not retry it.")
[Agent]    Sorry, I can't check the weather without approval.
           （模型收到拒绝原因，换种方式回答，不再重试该工具）
```

**流程图**：

```
RunAsync(问题) ──► 模型发起工具调用 ──► 需审批？
                                        │否 → 直接执行 → 结果喂回模型 → 回答
                                        │是
                                        ▼
                          返回 ToolApprovalRequestContent（本次 Run 结束）
                                        │
                          调用者问用户 Y/n → CreateResponse(approved)
                                        │
                          RunAsync(审批结果, 同一session) ──► 批准？
                                                    │是 → 执行工具 → 回答
                                                    │否 → 模型按拒绝原因回答
                          （循环，直到没有新的审批请求）
```

**时序图：审批是"两次 RunAsync"的往返**（注意中间那次"暂停"——本次 Run 真的结束了，不是线程在等）：

```mermaid
sequenceDiagram
    participant U as 用户
    participant A as Agent
    participant L as LLM
    participant T as GetWeather(需审批)

    U->>A: 1. RunAsync("阿姆斯特丹天气?")
    A->>L: 2. 问题
    L-->>A: 3. "要调 GetWeather"
    Note over A: ★需审批：不执行！打包成审批请求<br/>本次 Run 到此结束（不是线程在等）
    A-->>U: 4. ToolApprovalRequestContent
    U->>U: 控制台问：批准吗? Y/n
    U->>A: 5. 第二次 RunAsync：CreateResponse(approved=true)
    A->>T: 6. 审批通过，真正执行
    T-->>A: "cloudy 15°C"
    A->>L: 7. 工具结果
    L-->>A: 8. 最终回答
    A-->>U: 9. 回答
```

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

**白话**：给模型一张「填空表格」（JSON Schema），它只能按格子填，不能自由发挥——这样你拿到的就是能直接 `Deserialize` 的对象，而不是一段需要再解析的散文。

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

**白话理解**：`ContinuationToken` 就是「取件码」。任务太久做不完？先给你个码，你隔几秒凭码问一次"好了没"；流式断线了？凭码从断的地方接着收，不用重头来。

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

**两种模式的时序图**（Mermaid 渲染；`loop` 框 = 轮询循环）：

```mermaid
sequenceDiagram
    participant C as 调用方
    participant A as Agent
    participant S as 模型服务

    Note over C,S: 非流式：凭"取件码"轮询
    C->>A: 1. RunAsync(问题, AllowBackgroundResponses=true)
    A->>S: 2. 启动后台任务
    S-->>A: 3. 初始响应 + ContinuationToken
    A-->>C: 4. 响应(token)
    C->>A: 5. RunAsync(session, ContinuationToken=token)
    A->>S: 6. 查询任务状态
    S-->>A: 7. 未完成→新token
    A-->>C: 8. 响应(新token)
    Note over C,A: 每隔几秒重复 5~8 (轮询)，直到完成
    C->>A: 9. RunAsync(session, ContinuationToken=最新token)
    A->>S: 10. 查询任务状态
    S-->>A: 11. 完成→结果
    A-->>C: 12. 完整文本(ContinuationToken=null)

    Note over C,S: 流式：断点续传
    C->>A: 13. RunStreamingAsync(问题, AllowBackgroundResponses=true)
    A-->>C: 14. update①(token) update②(token) …
    Note over C: ✂ 断线！记住最后一个带 token 的 update
    C->>A: 15. RunStreamingAsync(session, ContinuationToken=最后token)
    A-->>C: 16. 从断点继续推送剩余 update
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

**白话**：给每次请求装「行车记录仪」。模型调用、工具执行各是一段录像（span），哪段慢、哪段出错，回放一目了然。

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

**时序图：连接发现 + 运行中调远程工具**：

```mermaid
sequenceDiagram
    participant A as Agent
    participant MC as MCP客户端
    participant MS as MCP服务器(外部工具)

    Note over A,MS: 连接与发现
    A->>MC: 1. McpClient.CreateAsync(transport)
    MC->>MS: 2. 建立连接(stdio/HTTP)
    A->>MC: 3. ListToolsAsync()
    MC->>MS: 4. tools/list
    MS-->>MC: 5. 工具清单
    MC-->>A: 6. IList<McpClientTool>(本身就是AIFunction)

    Note over A,MS: 运行中：模型调用远程工具
    A->>MC: 7. 模型决定调某工具
    MC->>MS: 8. tools/call(名称,参数)
    MS-->>MC: 9. 工具结果
    MC-->>A: 10. 结果喂回模型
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

### 14.3 AgentSkillsProviderBuilder 完整 API（源码验证）

除了 `UseMcpSkills`，Builder 还支持（`Microsoft.Agents.AI/Skills/AgentSkillsProviderBuilder.cs`）：

| 方法 | 用途 |
|---|---|
| `UseSkill(AgentSkill)` / `UseSkills(...)` | 注册代码定义的技能（C# 类/内联） |
| `UseFileSkill(path, options?, scriptRunner?)` / `UseFileSkills(paths)` | 注册文件技能（SKILL.md 目录） |
| `UseSource(AgentSkillsSource)` | 自定义技能源 |
| `UseFileScriptRunner(runner)` | 技能脚本执行器（如子进程跑脚本） |
| `UseFilter((skill, ctx) => bool)` | 按名称/条件过滤技能 |
| `UseOptions(options => ...)` | 配置审批开关（`DisableLoadSkillApproval` / `DisableReadSkillResourceApproval` / `DisableRunSkillScriptApproval`）等 |
| `UsePromptTemplate(...)` / `DisableCaching()` / `Build()` | 提示模板 / 关缓存 / 构建 |

**生产级用法**：受信任的内置代码技能与外部文件技能**分成两个独立 Provider**，前者关审批、后者保留脚本审批门控——完整实现见 28.7。

### 14.4 服务器端怎么提供 Skills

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

**时序图：先拿名片再通话**：

```mermaid
sequenceDiagram
    participant A as 本地Agent
    participant R as A2ACardResolver
    participant RA as 远程Agent

    A->>R: 1. new A2ACardResolver(uri)
    R->>RA: 2. 拉取 Agent Card(名片)
    RA-->>R: 3. 名片(技能/协议/服务地址)
    R->>R: 4. 校验 allowedHosts 白名单(防引到恶意主机)
    R-->>A: 5. GetAIAgentAsync → A2AAgent
    A->>RA: 6. RunAsync(问题)
    RA-->>A: 7. 回答(本地强制改写为 assistant 角色)
```

**机制**：
- `A2ACardResolver`（A2A SDK）从服务器拉 **Agent Card**（名片：名字/描述/技能/支持的协议与输入输出模式）。`GetAgentCardAsync()` 在 **resolver** 上，不在 A2AAgent 上。
- `GetAIAgentAsync(allowedHosts, ...)` / `card.AsAIAgent(allowedHosts, ...)` / `a2aClient.AsAIAgent()` 是 MAF 的扩展（`Microsoft.Agents.AI.A2A/Extensions/`），把远程 Agent 包成本地 `AIAgent`——之后 `RunAsync`/`RunStreamingAsync`/session 用法与本地 Agent 一致。**前两个必须传 allowedHosts 参数**（防 Card 把调用引到恶意主机）。⚠️ 别误解：参数必填但类型**可空**——源码注释明示「pass null to allow any host」（`AgentCardExtensions.cs:27-29`），传 `null` 等于**关闭主机校验**（仍强制 https）；传空列表则谁都不许。Card 来自不可信源时务必传真实白名单。
- `A2AAgent` 构造函数接收 `IA2AClient`（不是 Uri）：`A2AAgent(IA2AClient, A2AAgentOptions?, ILoggerFactory?)`。`A2AAgentOptions`：`Id / Name / Description / AllowAgentCardHostsInsecureHttp`。
- **远程回复强制 assistant 角色**（上游 #10477 安全加固）：不管远程 Agent 在协议里把消息标成什么角色，本地一律改写为 `ChatRole.Assistant`。白话：防止恶意远程把回复伪装成 system/user 消息来注入指令——源码注释原话 "never let its reply surface as anything but an assistant message"（`A2AAgent.cs`）。

**协议选择**（`A2AAgent_ProtocolSelection/Program.cs`）：

```csharp
// 协议来自环境变量，默认 HTTP+JSON（Program.cs:13）
var protocolBinding = Environment.GetEnvironmentVariable("A2A_PROTOCOL_BINDING") ?? ProtocolBindingNames.HttpJson;

// 只有选 gRPC 时才需要注册客户端工厂（Program.cs:17-22，条件块内）
if (string.Equals(protocolBinding, ProtocolBindingNames.Grpc, StringComparison.OrdinalIgnoreCase))
{
    A2AGrpcClientRegistration.Register();
}

AgentCard agentCard = await agentCardResolver.GetAgentCardAsync();
A2AClientOptions options = new() { PreferredBindings = [protocolBinding] };  // 也可写死 HttpJson / JsonRpc / Grpc 常量
AIAgent agent = agentCard.AsAIAgent([new Uri(a2aAgentHost).Host], options: options);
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

```mermaid
sequenceDiagram
    participant U as 用户
    participant P as 记忆Provider
    participant L as LLM
    participant M as 记忆存储

    Note over U,M: 第 N 轮
    U->>P: 1. 提问
    P->>M: 2. Invoking：检索相关记忆
    M-->>P: 3. 相关记忆
    P->>L: 4. 注入记忆 + 问题
    L-->>P: 5. 回答
    P->>M: 6. Invoked：提取本轮新记忆→写入
    P-->>U: 7. 回答

    Note over U,M: 第 N+1 轮（几天后）
    U->>P: 8. 新提问
    P->>M: 9. Invoking：检索（已含上轮写入的记忆）
    M-->>P: 10. 命中"我喜欢吃披萨"
    P->>L: 11. 注入记忆 + 新问题
    L-->>U: 12. 想起披萨的回答
```

> 这就是「我喜欢吃披萨」几天后还能被想起来的原因：上一轮 Invoked 写入，下一轮 Invoking 检索。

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

**白话**：「开卷考试」。回答前先去资料库翻出相关内容，带着小抄答题——模型不用背下所有知识，现查现用。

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

> 两者都为了「历史太长、token 爆炸」，但机制不同：**Compaction 在发给模型前压缩本次请求的消息视图**（历史本身不动）；**ChatReducer 在历史存取时真正削减历史**。全部 Compaction API 标 `[Experimental]`（MAAI001）。示例靠 `dotnet/samples/Directory.Build.props:10` 的全局 `<NoWarn>$(NoWarn);MAAI001</NoWarn>` 抑制警告（Step18/Step13 本身**没有** pragma；Harness 等其它示例才用 `#pragma warning disable MAAI001`）。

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

**四级管道的工作方式（温和→激进，逐级兜底）**：

```mermaid
sequenceDiagram
    participant M as 累积的全部消息
    participant S1 as ① ToolResult
    participant S2 as ② Summarization
    participant S3 as ③ SlidingWindow
    participant S4 as ④ Truncation
    participant V as 发给模型的视图

    M->>S1: 1. 消息数>7 触发
    Note over S1: 旧工具调用组折叠成短摘要
    S1->>S2: 2. token>1280 触发
    Note over S2: LLM 把旧对话总结成一条消息
    S2->>S3: 3. 轮次>4 触发
    Note over S3: 最旧的整轮滑出窗口
    S3->>S4: 4. token>32768 触发
    Note over S4: 从最旧开始硬截断(紧急兜底)
    S4->>V: 5. 压缩后的消息视图
    Note over V: session 里的历史本身不动
```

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
**纠错**：Step13 用的是 `MessageCountingChatReducer`；`TruncatingChatReducer` 是 **AgentWithMemory_Step05_BoundedChatHistory** 的示例本地类，不是框架 API（别与 Agents/Agent_Step05_Observability 混淆）。另：任意 Compaction 策略可经 `AsChatReducer()` 适配成 IChatReducer（HarnessAgent 内部就这么用）。

---

## 19. Harness（任务型 Agent 套件）

**白话**：给 Agent 配齐「办公套装」：待办本、计划/执行两种模式、文件柜、后台员工、循环督导。开箱就能自主干活，不用自己一件件攒。

**是什么**：把「能自主干活的 Agent」需要的成套组件打包：待办管理、计划/执行模式、文件记忆、文件访问、后台子 Agent、循环执行、工具审批、自动压缩。`HarnessAgent` 在独立包 `Microsoft.Agents.AI.Harness`；多数 Provider 在核心包 `Microsoft.Agents.AI/Harness/` 目录（Todo/AgentMode/FileMemory/FileAccess/BackgroundAgents），但 **AgentSkillsProvider 例外**，在 `Microsoft.Agents.AI/Skills/` 目录（见 14.2）。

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

**循环示意**：

```mermaid
sequenceDiagram
    participant R as 内层Agent
    participant E as 评估器
    participant U as 调用方

    R->>E: 1. 本轮响应
    E->>E: 2. 逐个求值
    Note over E: 有评估器要求继续 → 取其 feedback
    E-->>R: 3. feedback 作下一轮输入(回到R, 循环往返)
    Note over R,E: 直到：全部Stop / 达到MaxIterations(默认10)
    E-->>U: 4. 停止时返回最终响应
    Note over R,U: 若响应含待审批请求：立即停，交还调用者去审批
```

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
- **SuperStep（超级步）**：Pregel 式执行模型——每个超步运行一批执行器，全部完成才进入下一步；**checkpoint 在每个超步结束自动保存**。白话就是「回合制游戏」：这一回合所有角色各行动一次，全部行动完才结算存档、进入下一回合。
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

**深入：边的路由机制 —— AddEdge / ForwardMessage<T> 为什么"匹配类型就去下一站"**

先纠正一个易误解点：`ForwardMessage<OrderLocatedForQuery>(getOrder, checkRefund)` 里的泛型 `T` **不是函数参数，而是"消息类型"**。它的意思是："getOrder 发出的消息里，**凡是类型为 OrderLocatedForQuery 的**，转发给 checkRefund"。

**消息从哪来**：执行器 `HandleAsync` 的返回值会被自动 `SendMessageAsync` 沿边发出（或你手动 `context.SendMessageAsync`）。每条消息带一个类型信封（`PortableValue`）。

**边 = 贴了"收件标签"的传送带**，引擎按标签决定送不送：

| 写法 | 送什么消息去 target | 白话 |
|---|---|---|
| `AddEdge(s, t)` | s 发出的**全部**消息 | 全收传送带 |
| `AddEdge<T>(s, t, cond)` | 解包成 T 且 `cond(T)==true` | 收 T 标签 + 还要过安检 |
| `ForwardMessage<T>(s, t)` | **真的是 T 类型**（解包非 null）的消息 | 只收 T 标签 |
| `ForwardMessage<T>(s, [t1,t2])` | T 类型 → 内部转成 AddSwitch 分发 | 只收 T 标签再分拨 |
| `AddFanOutEdge(s, [...], selector)` | 广播 / 按 selector 选目标 | 一发多 |
| `AddFanInBarrierEdge([s...], t)` | 等所有源都产出才放行 | 收齐才走 |
| `AddSwitch(s, cases)` | 首个匹配的 case | 多路择一 |

**源码机制（为什么匹配就去下一站）**：`ForwardMessage<T>` 内部就是 `AddEdge(s, t, predicate)`，predicate 由 `CreateConditionFunc<T>` 生成（`WorkflowBuilder.cs:293`）：

```csharp
// 引擎把消息信封解包成边声明的 T：
maybeObj = portableValue.AsType(typeof(T));
return condition(maybeObj is T typed ? typed : default);   // 类型不符 → 传 null/default
// ForwardMessage 的 condition 要求 message != null（WorkflowBuilderExtensions.cs:78）：
bool IsAllowedTypeAndMatchingCondition(TMessage? m) => m != null && (condition == null || condition(m));
```

所以：**类型匹配 → 解包非 null → predicate=true → 投递到 target；类型不匹配 → 解包得 null → predicate=false → 这条边沉默跳过**。这就是"匹配到指定类型就去下一个"的全部原理。

**你的例子走一遍**：

```mermaid
sequenceDiagram
    participant G as getOrder 执行器
    participant E as 边(类型过滤器)
    participant C as checkRefund 执行器

    G->>G: 1. HandleAsync 返回 OrderLocatedForQuery
    G->>E: 2. 返回值自动 SendMessage(该消息)
    E->>E: 3. 解包成 T=OrderLocatedForQuery, 非null → 匹配
    E->>C: 4. 投递 → checkRefund 开始处理
    Note over E,C: 若 getOrder 返回别的类型 → 解包得 null → 不匹配 → 这条边不送
```

> ⚠️ **别误解**：`AddEdge<T>(s,t,cond)` 类型不匹配时不是报错，而是把 `null/default` 传给你的 cond，由 cond 决定（通常返回 false 跳过）。而 `ForwardMessage<T>` 自带"非 null 才送"，所以类型不符直接沉默。两者都不要指望"类型错了会抛异常提醒你"。

**多条 ForwardMessage = 按返回类型"分诊"**（你说的 a→b / a→c 模式）：

同一个源 a 挂多条不同类型的 ForwardMessage，每条边**独立**过滤。a 返回什么类型，就只触发认那个类型的边：

```csharp
builder.ForwardMessage<OrderLocatedForQuery>(getOrder, checkRefund);   // 认"订单已定位"标签
builder.ForwardMessage<RefundRejected>(getOrder, notifyUser);          // 认"退款被拒"标签
// getOrder 返回 OrderLocatedForQuery → 只跑 checkRefund
// getOrder 返回 RefundRejected      → 只跑 notifyUser
```

```mermaid
sequenceDiagram
    participant A as getOrder(a)
    participant E1 as 边1: 认OrderLocatedForQuery
    participant B as checkRefund(b)
    participant E2 as 边2: 认RefundRejected
    participant C as notifyUser(c)

    A->>A: 1. 本轮返回 OrderLocatedForQuery
    A->>E1: 2. 消息到边1
    E1->>B: 3. 类型匹配 → 跑 b
    A->>E2: 4. 同一条消息到边2
    Note over E2: 类型不匹配 → 沉默, 不跑 c
    Note over A,C: 下一轮若返回 RefundRejected → 反过来: 不跑b, 跑c
```

**白话**：a 是分拣口，b/c 是两条各认各标签的传送带。包裹（消息）贴什么标签就走哪条；贴"订单"标签走 b，贴"被拒"标签走 c。

> ⚠️ **别误解（和 AddSwitch 的区别）**：多条 ForwardMessage 是**各边独立判断，匹配几条走几条**（若 a 一次发出多种类型、或两条边认同一类型，b 和 c 会**都**跑）。而 `AddSwitch` 是**首个匹配的 case 单选**，只走一条。要"互斥单选"用 AddSwitch，要"按类型各自分发"用多条 ForwardMessage。

**深入：事件循环 WatchStreamAsync —— 每个事件何时跳、干什么**

**白话**：工作流是「边干边播报」的。`RunStreamingAsync` 返回一个 `StreamingRun`，你 `await foreach (var evt in run.WatchStreamAsync())` 就像**收听它的实时广播**，`switch (evt)` 按播报类型处理。**不是等全部跑完一次性给结果**——进度、请示、存档回执、最终成绩都是过程中一条条推给你的。

**事件全表（14 个具体事件，一行一个，源码核实）**：

| 事件 | 何时触发 | 你拿它干什么 | 关键属性 | 继承自 |
|---|---|---|---|---|
| `WorkflowStartedEvent` | run 启动 | 记日志/初始化 | Data=初始输入 | WorkflowEvent |
| `SuperStepStartedEvent` | 一个超步（回合）开始 | 回合计数 | StepNumber, StartInfo | SuperStepEvent |
| `ExecutorInvokedEvent` | 某执行器本回合开始处理 | 进度"xx 开始" | ExecutorId, Data=入消息 | ExecutorEvent |
| `ExecutorCompletedEvent` | 某执行器处理完 | 进度"xx 完成"/取产出 | ExecutorId, Data=返回值 | ExecutorEvent |
| `ExecutorFailedEvent` | 某执行器抛异常 | 定位哪个节点坏了 | ExecutorId, Data=异常 | ExecutorEvent |
| `SuperStepCompletedEvent` | 超步结束（本回合节点全走完） | **取自动存档** | StepNumber, CompletionInfo.Checkpoint | SuperStepEvent |
| `RequestInfoEvent` | 走到 RequestPort 缺外部输入 | **回信** `SendResponseAsync`；流程暂停 | Request(ExternalRequest) | WorkflowEvent |
| `WorkflowOutputEvent` | 执行器 YieldOutput（WithOutputFrom） | **拿最终结果** | Data, `As<T>()`, ExecutorId | WorkflowEvent |
| `AgentResponseEvent` | Agent 执行器出完整回答 | 拿 Agent 的 AgentResponse | Response | **WorkflowOutputEvent** |
| `AgentResponseUpdateEvent` | Agent 执行器流式块 | 拿流式 update | Update | **WorkflowOutputEvent** |
| `WorkflowErrorEvent` | 未处理异常冒到顶层 | 兜底报错/重试决策 | Exception | WorkflowEvent |
| `SubworkflowErrorEvent` | 子工作流抛异常 | 定位哪个子流程坏 | SubworkflowId, Exception | **WorkflowErrorEvent** |
| `WorkflowWarningEvent` | 非致命警告 | 提示 | Data=message | WorkflowEvent |
| `SubworkflowWarningEvent` | 子工作流警告 | 提示哪个子流程 | SubWorkflowId, message | **WorkflowWarningEvent** |

> 说明：`WorkflowEvent` / `ExecutorEvent` / `SuperStepEvent` 是**基类**（源码为 `public class`，并非 abstract），但引擎**不单独发基类实例**，只发具体子类；`RequestHaltEvent` 是 **internal** 内部停止信号，用户收不到。上表 14 个是**核心包**的全部具体事件。⚠️ 别以为只有 14 个：专用编排/声明式包还会追加——Magentic 有 `MagenticPlanCreatedEvent`/`MagenticReplannedEvent`/`MagenticProgressLedgerUpdatedEvent`（见 20.8，基类 `MagenticOrchestratorEvent` 才是 abstract）；Declarative 包另有 `ConversationUpdateEvent`/`DeclarativeActionInvokedEvent`/`DeclarativeActionCompletedEvent`/`MessageActivityEvent` 4 个。用了这些包，switch 就要多覆盖对应事件。
>
> ⚠️ **别误解（继承与 switch 顺序）**：`AgentResponseEvent`/`AgentResponseUpdateEvent` **是** `WorkflowOutputEvent` 的子类，`SubworkflowErrorEvent` **是** `WorkflowErrorEvent` 的子类。C# switch 按书写顺序匹配——若把 `case WorkflowOutputEvent` 写在前面，Agent 的回答事件会被它"吞掉"，永远进不了 `case AgentResponseEvent`。**想单独处理子类，子类 case 必须写在父类 case 前面。**

**一次带 RequestPort 的 run，事件跳出顺序**：

```mermaid
sequenceDiagram
    participant R as 你的事件循环
    participant E as 工作流引擎

    E-->>R: 1. WorkflowStarted
    E-->>R: 2. SuperStepStarted(回合1)
    E-->>R: 3. ExecutorInvoked(getOrder)
    E-->>R: 4. ExecutorCompleted(getOrder)
    E-->>R: 5. SuperStepCompleted(回合1) → 存档#1
    E-->>R: 6. SuperStepStarted(回合2)
    E-->>R: 7. RequestInfoEvent(请确认) → 暂停等你
    R->>E: 8. SendResponseAsync(确认)
    E-->>R: 9. ExecutorCompleted(WaitConfirm)
    E-->>R: 10. SuperStepCompleted(回合2) → 存档#2
    E-->>R: 11. ExecutorInvoked/Completed(ExecuteRefund)
    E-->>R: 12. WorkflowOutputEvent → 最终结果
    E-->>R: 13. SuperStepCompleted(回合3) → 存档#3
```

**带注释的 switch 骨架**（对照你贴的代码）：

```csharp
await foreach (WorkflowEvent evt in checkpointedRun.WatchStreamAsync())
{
    switch (evt)
    {
        case RequestInfoEvent req:                 // ← 请示单：流程暂停等你回信
            var resp = HandleExternalRequest(req.Request);
            await checkpointedRun.SendResponseAsync(resp);   // 不回信就一直等
            break;
        case ExecutorCompletedEvent done:          // ← 进度播报：某节点干完了
            Console.WriteLine($"* {done.ExecutorId} completed.");
            break;
        case SuperStepCompletedEvent step:         // ← 回合结束回执：顺手收存档
            if (step.CompletionInfo?.Checkpoint is { } cp) checkpoints.Add(cp);
            break;
        case WorkflowOutputEvent output:           // ← 最终成绩单
            Console.WriteLine($"result: {output.Data}");
            break;
        case WorkflowErrorEvent err:               // ← 顶层事故通报
            Console.Error.WriteLine(err.Exception?.ToString());
            break;
        case ExecutorFailedEvent failed:           // ← 定位到具体坏节点
            Console.Error.WriteLine($"{failed.ExecutorId} failed: {failed.Data}");
            break;
    }
}
```

> ⚠️ **别误解**：① `RequestInfoEvent` 出现 = 流程**暂停等你**，不 `SendResponseAsync` 它就一直挂起；② `SuperStepCompletedEvent.CompletionInfo.Checkpoint` 没配 CheckpointManager 时为 **null**；③ `WorkflowOutputEvent` **可能跳多次**（多个输出节点 / `WithIntermediateOutputFrom` 中间输出），别以为只有一个；④ 非流式 `Run` 用 `run.NewEvents` 取同样的事件。

**深入：SendMessageAsync vs YieldOutputAsync —— "传递节点" vs "报结果节点"**

你的直觉对：`SendMessageAsync` 是**传递节点**的写法，`YieldOutputAsync` 是**报结果（常为终结）节点**的写法。但方向和一个默认行为要讲准：

| API | 方向 | 触发什么 | 典型使用者 |
|---|---|---|---|
| `context.SendMessageAsync(msg)` | **对内**：沿边送下一站 | 消息进队列，按边类型路由到下游执行器 | 中间/传递节点 |
| `context.YieldOutputAsync(out)` | **对外**：报成果 | 跳 `WorkflowOutputEvent`，你的事件循环拿到结果 | 终结/输出节点 |

**白话**：SendMessage = 对内喊"下一站接货"；YieldOutput = 对外喊"这是成果"。一个管**流程继续走**，一个管**把结果交出去**。

**三个关键细节（源码核实）**：

1. **HandleAsync 的返回值默认"既送又报"**：`ExecutorOptions.AutoSendMessageHandlerResultObject` 和 `AutoYieldOutputHandlerResultObject` **默认都 true**（`Executor.cs:302/306`）。所以 `return new X(...)` 等价于自动 SendMessage + 自动 YieldOutput。你手动 `SendMessageAsync` 后又 return 同一个值，会**送两次**；不想要自动行为就用 ExecutorOptions 关掉。
2. **YieldOutput 有"输出名单"过滤**：只有被 `WithOutputFrom(...)` 登记的执行器，它的 yield 才真正变成工作流输出（`OutputFilter.cs:12` 检查 `OutputExecutors.ContainsKey(sourceId)`）。没登记的执行器 yield 了也**不跳输出事件**。
3. **YieldOutput ≠ 结束**：工作流结束是因为"没有待处理消息/请求"自然 drain 完。终结节点通常**只 yield 不再 send**，所以流程走到头；但 yield 本身不终止流程，中间节点也能 yield（`WithIntermediateOutputFrom` 报中间成果）。

**你的两个例子对照**：

```mermaid
sequenceDiagram
    participant G as getOrder(传递节点)
    participant C as checkRefund(传递节点)
    participant F as 终结节点
    participant R as 你的事件循环

    G->>C: 1. SendMessageAsync(OrderLocatedForQuery) → 沿边路由到 checkRefund
    C->>F: 2. SendMessageAsync(...) → 继续传递
    F->>R: 3. YieldOutputAsync(RefundStatusNotification) → WorkflowOutputEvent
    Note over F: 只 yield 不再 send → 无后续消息
    Note over G,R: 4. 消息/请求 drain 完 → 工作流自然结束
```

> ⚠️ **别误解**：① 以为 return 只送下一站——默认**也报输出**；② 以为 YieldOutput 就结束流程——结束靠 drain，yield 只是报结果；③ 以为任何执行器 yield 都有输出事件——**须在 WithOutputFrom 名单里**。

**深入：为什么先 `await using RunStreamingAsync(...)` 再 `await foreach WatchStreamAsync()`**

把这行拆成三块看：

```csharp
await using StreamingRun run = await InProcessExecution.RunStreamingAsync(workflow, input: "Hello, World!");
//└─┬─┘ └────────┬────────┘   └──┬──┘ └──────────────┬─────────────┘
// ③异步释放   ②拿到的"活句柄"   ①异步等待        启动一次流式运行(返回句柄,不是事件)
await foreach (WorkflowEvent evt in run.WatchStreamAsync()) { ... }  // ④从句柄读事件广播
```

- **① `await RunStreamingAsync(...)`**：启动一次运行，**返回的是 `StreamingRun`——一个"活的处理句柄/遥控器"**，不是事件、也不是最终结果。它持有这次运行的资源（枚举器、会话锁、checkpoint 句柄、后台任务）。
- **② `StreamingRun`**：句柄上既能**看**（`WatchStreamAsync()` 读事件流），也能**控**（`SendResponseAsync` 回信、`RestoreCheckpointAsync` 读档、`CancelRunAsync` 取消、`GetStatusAsync` 查状态）。所以必须先拿句柄，才能既看又控。
- **③ `await using`**：`StreamingRun : IAsyncDisposable`。离开作用域（或 break）时自动调 `DisposeAsync()` 做**异步收尾**：结束/取消运行、释放会话锁、flush 最后 checkpoint、释放枚举器。不写它 → 资源/锁泄漏、流程悬空。因为 Dispose 是异步的（`ValueTask`），所以用 `await using` 而非普通 `using`。
- **④ `await foreach run.WatchStreamAsync()`**：`WatchStreamAsync()` 返回 `IAsyncEnumerable<WorkflowEvent>`（事件广播），`await foreach` 逐条消费。**默认 `blockOnPendingRequest: true`**：流走到 RequestPort 缺输入时会**暂停**，等你 `SendResponseAsync` 后才继续吐事件（和 20.7 呼应）。

**白话类比**：`RunStreamingAsync` = 开通一条直播频道并拿到**遥控器**；`WatchStreamAsync` = 开始**看直播画面**；`await using` = 看完**异步关电视/退订**（释放资源）。遥控器还能换台（回信）、回看（读档）、关机（取消）——这些都得先有遥控器（句柄）才能按。

```mermaid
sequenceDiagram
    participant Y as 你的代码
    participant R as StreamingRun(句柄)
    participant E as 工作流引擎

    Y->>E: 1. RunStreamingAsync(workflow, input) 启动
    E-->>Y: 2. 返回 StreamingRun 句柄(持有资源)
    Y->>R: 3. WatchStreamAsync() 打开事件广播
    R-->>Y: 4. await foreach 逐条收事件
    Y->>R: 5. (遇 RequestInfo) SendResponseAsync 回信
    R-->>Y: 6. 流恢复继续吐事件
    Y->>R: 7. 离开作用域 → DisposeAsync 异步收尾(释放锁/flush存档)
```

> ⚠️ **别误解**：① 以为 `RunStreamingAsync` 直接返回事件或结果——它返回**句柄**，事件要靠 `WatchStreamAsync` 读；② 以为 `await using` 可省——省了会泄漏资源/占用会话锁；③ 以为 `WatchStreamAsync` 是可重复重读的录像——它是**live 流**，消费过就往前走了。

### 20.2 条件分支 / Switch / 多选路由

**条件路由一共 4 种写法（+1 无条件基线），先记清单再看示例**：

| # | 写法 | 语义 | 选中几个目标 | 白话 |
|---|---|---|---|---|
| 0 | `AddEdge(s, t)` | 无条件全送 | 1 | 直连传送带 |
| 1 | `AddEdge<T>(s, t, condition)` | 解包成 T 且 condition 真才送 | 每条边独立判（挂多条可都走） | 带安检的单传送带 |
| 2 | `AddSwitch(s, sb => sb.AddCase<T>(pred, ts)…WithDefault(ts))` | **首个匹配**的 case | 1（互斥） | 多岔路口只走第一个匹配 |
| 3 | `AddFanOutEdge<T>(s, ts, targetSelector)` | selector 返回目标索引集合 | 0~N（多选） | 分拣员挑几个篮子 |
| 4 | `ForwardMessage<T>(s, ts, condition?)` | 类型 T（+可选 condition） | 单目标=1；多目标内部转 switch | 只认标签的传送带 |

**四种写法的最小代码**：

```csharp
// 写法1：单条件边（二选一就挂两条，各自独立判断）
builder.AddEdge<DetectionResult>(detect, assistant, r => r is { IsSpam: false });
builder.AddEdge<DetectionResult>(detect, spamHandler, r => r is { IsSpam: true });

// 写法2：Switch 多路互斥择一（首个匹配生效，兜底 WithDefault）
builder.AddSwitch(detect, sb => sb
    .AddCase<DetectionResult>(r => r is { IsSpam: false }, assistant)
    .AddCase<DetectionResult>(r => r is { IsSpam: true }, spamHandler)
    .WithDefault(uncertain));

// 写法3：FanOut 多选（selector 返回索引，可挑多个）
builder.AddFanOutEdge<AnalysisResult>(analyze, [spam, assistant, summary],
    (r, count) => r.IsSpam ? [0] : [1, 2]);

// 写法4：按类型分诊（+可选条件）
builder.ForwardMessage<OrderLocatedForQuery>(getOrder, checkRefund);
builder.ForwardMessage<RefundRejected>(getOrder, notifyUser, r => r.Reason != null);
```

**选型指南**：二选一 → 写法1挂两条边 或 写法2；多路**互斥**择一 → 写法2；要**同时走多个** → 写法3；按**消息类型**分发 → 写法4；**循环** → 写法1的反向边（judge→guess 加 condition）。
> ⚠️ 写法1挂多条边是"各边独立、匹配几条走几条"；写法2才是"互斥只走一条"。别混（速查表22）。

**完整示例**（官方 ConditionalEdges 三个示例）：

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
    (analysisResult, targetCount) =>
    {
        if (analysisResult.spamDecision == SpamDecision.Spam) return [0];        // 垃圾邮件 → 只走 spam 处理
        if (analysisResult.spamDecision == SpamDecision.NotSpam)
        {
            List<int> targets = [1];                                            // 正常邮件 → 邮件助手
            if (analysisResult.EmailLength > LongEmailThreshold) targets.Add(2); // 长邮件追加 → 摘要器
            return targets;
        }
        return [3];                                                             // 其它 → 不确定处理
    });
```

**纠错**：不存在 `AddConditionalEdge` / `AddParallelEdge`——正确是 `AddEdge<T>(source, target, condition)`、`AddSwitch`、`AddFanOutEdge`。

> 📌 **最佳单例**：`03-workflows/ConditionalEdges/01_EdgeCondition/Program.cs` 就是写法1 的完整落地——`GetCondition(expectedResult)` 返回一个谓词，内部 `detectionResult is DetectionResult r && r.IsSpam == expectedResult` 做模式匹配；从 spamDetection 挂**两条**条件边（false→emailAssistant、true→handleSpam），只有匹配的那条放行。它同时还是串起本章多个知识点的最佳单例：**共享状态**（`QueueStateUpdateAsync`/`ReadStateAsync` + scope 存邮件）、**TurnToken** 启动 Agent 执行器、**终结节点 `YieldOutputAsync` + `[YieldsOutput]` + `WithOutputFrom`**、**事件循环**（读 WorkflowOutput/Error/ExecutorFailed）、`await using` 句柄。读透这一个文件≈读透 20 章大半。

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

```mermaid
sequenceDiagram
    participant S as start(广播)
    participant P as Physicist Agent
    participant C as Chemist Agent
    participant B as fan-in屏障
    participant AGG as 聚合执行器

    S->>P: 1. 广播消息(同一超步并行)
    S->>C: 2. 广播消息(同一超步并行)
    P->>B: 3. 结果
    C->>B: 4. 结果
    Note over B: 两边都到齐才放行
    B->>AGG: 5. 合并投递
    AGG->>AGG: 6. 汇总双方观点输出
    Note over S,AGG: 每个超步结束自动存checkpoint(若配了CheckpointManager)
```

> 超级步节奏：`[start] → [两位Agent并行] → [屏障+聚合] → 输出`；每个超步结束自动存 checkpoint（若配了 CheckpointManager）。P 和 C 在同一超步并行。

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

**白话理解**：就是「游戏存档」。流程走到"等用户确认退款"这一步时存个档，服务器重启后读档——**继续等确认，而不是把退款流程重头跑一遍**。存档里不光记"走到哪一步"，还记"**正在等什么材料**"（outstandingRequests）和"**哪些消息还没处理**"（queuedMessages）——所以读档后知道该继续等，而不是失忆。它和 20.7 的 RequestPort 是搭档：窗口负责"要材料"，存档负责"等多久都不怕"。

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

**执行器自定义状态**：重写 `OnCheckpointingAsync`（`QueueStateUpdateAsync` 写）与 `OnCheckpointRestoredAsync`（`ReadStateAsync` 读）。示例：`Checkpoint/CheckpointAndResume`、`CheckpointAndRehydrate`、`CheckpointWithHumanInTheLoop`（git 跟踪的仅此三个）。
**纠错**：不存在 `WithCheckpointing(new RedisCheckpointStore(...))`（builder 上）、`SaveCheckpointAsync()`、`RestoreFromCheckpointAsync()`；`CheckpointWithRedis` 与 `CheckpointFromStore` 两个示例目录目前**只剩 bin/obj 构建残留、无源码**（git 零跟踪；**真实的 Redis checkpoint 存储实现见 28.4，但注意该项目生产实际走 Postgres**）。保存是自动的，恢复走 `RestoreCheckpointAsync` / `ResumeStreamingAsync`。

**深入拆解：暂停那一刻到底干了什么、为什么能还原（源码级）**

先纠正一个常见误解：**"等待输入"不是线程阻塞在那儿傻等**。真相是：引擎把「我在等什么」写进存档，本次运行就结束；材料到了再读档、把请求重新发出来。逐步拆：

**暂停那一刻发生的事（按顺序）**：

```
① 消息流进 RequestPort 节点
② 引擎生成 ExternalRequest（补材料通知单：RequestId + 要什么数据），
   记入"未服务请求"表（_externalRequests）
③ 对外发出 RequestInfoEvent（InProcessRunnerContext.cs:323）
   —— 你收到的"请确认退款"就是它
④ 本超级步结束 → checkpoint 自动保存（存了什么见下表）
⑤ 本次 run 结束（或流挂起）。没有任何线程在等
```

**存档里到底存了什么（`Checkpoint.cs` 真实结构，逐项核实）**：

| 字段 | 内容 | 白话 |
|---|---|---|
| `StepNumber` | 当前超级步编号（-1 = 初始存档） | 走到第几回合 |
| `Workflow`（WorkflowInfo） | `Executors`：id→执行器信息；`Edges`：连接图；`RequestPorts`：端口清单 | 流程图纸（恢复时知道有哪些节点） |
| `RunnerData.QueuedMessages` | 目标执行器 id → 未投递消息列表 | 已写好还没送到的信 |
| `RunnerData.OutstandingRequests` | 等待外部回答的 ExternalRequest 列表 | **没补齐的材料通知单** ← 读档后知道"在等什么"的关键 |
| `RunnerData.InstantiatedExecutors` | 已实例化执行器 id 集合 | 哪些节点已经启动过 |
| `StateData` | QueueStateUpdateAsync 写入的共享状态（按 scope） | 业务数据（订单、退款金额…） |
| `EdgeStateData` | 每条边的状态 | 边上的状态 |
| `Parent` | 上一个存档的 CheckpointInfo | 存档链，可回溯历史 |

**还原那一刻发生的事（按顺序）**：

```
① 你用代码重建同一个工作流（执行器 Id 必须和存档一致）
② ResumeStreamingAsync(workflow, checkpointInfo, manager)
   → 按"地址"（sessionId + checkpointId）从存储取回存档 JSON
③ ImportStateAsync：StateData / EdgeStateData 灌回引擎
④ 逐个实例化执行器，调用各自的 OnCheckpointRestoredAsync 钩子
   —— 执行器用 ReadStateAsync 领回自己的私有状态（如猜数字的上下界）
⑤ QueuedMessages 重新入队，等下一个超级步投递
⑥ RepublishUnservicedRequestsAsync：把每张未服务的通知单重新发成 RequestInfoEvent
   —— 所以读档后外界立刻又收到"请确认退款"，知道该补什么
⑦ 你 SendResponseAsync 递材料 → 流程从暂停的超级步继续
```

**为什么要求"拓扑与执行器 Id 一致"？** 存档里是「图纸 + 各节点私有状态」，恢复时拿你新建的图**按 Id 对号入座**：Id 对得上，状态才灌得回去；对不上/缺节点，引擎找不到收件人，直接报错。所以升级流程版本时要注意旧存档兼容（Id 保持稳定，或做存档迁移）。

**一句话总结**：暂停 = 「把'我在等什么'写进存档然后下班」；还原 = 「上班读档、把通知单重新贴出来、接着干」。存的是**数据**而不是线程调用栈——所以能跨进程、跨机器、跨任意时长。

### 20.7 人工介入（Human-in-the-Loop）

**白话理解：政务大厅办事**

把 RequestPort 想象成办事大厅的「窗口」。流程走到窗口发现缺材料（比如退款要你确认），会发生什么？

- ❌ **不是**：窗口工作人员坐着干等你，线程阻塞在那儿；
- ✅ **而是**：工作人员给你一张「补材料通知单」（`RequestInfoEvent` 里的 `ExternalRequest`），**把你的办理进度存进系统（checkpoint），然后这次办理就结束了**。你回家拿材料，爱隔多久隔多久，甚至大厅换个班（服务器重启）都没事。你带着材料回来（`SendResponseAsync` 递回 `ExternalResponse`），系统调出你的进度，**从窗口那一步接着办，不用从头排队**。

**用退款流程走一遍（对话式时间线）**：

```text
① 用户："我要退款"
   工作流跑：GetOrder → CheckRefundRule → 走到 WaitUserConfirm（RequestPort 窗口）
② 框架发出 RequestInfoEvent："请确认退款 279 元"
   ★ 本次 run 到此结束；checkpoint 自动存下：
     - 进度：停在 WaitUserConfirm
     - outstandingRequests：正在等"确认/取消"这张材料
③ ……过了 10 分钟 / 服务器重启了 / 换了一台机器……（都没关系，进度在存档里）
④ 用户："确认"
   服务读最新 checkpoint → ResumeStreamingAsync 读档 → SendResponseAsync 把"确认"递进窗口
⑤ 流程从 WaitUserConfirm 继续 → ExecuteRefund → 完成
   （如果④用户说的是"取消"，流程走取消分支——同一套机制）
```

**时序图：跨请求的"暂停→存档→读档→继续"**（注意中间的时间断层——存档让流程不怕等、不怕重启）：

```mermaid
sequenceDiagram
    participant U as 用户
    participant S as 服务/WorkflowRunner
    participant E as 工作流引擎
    participant C as 检查点存储

    Note over U,C: 阶段一：启动并暂停在窗口
    U->>S: 1. "我要退款"
    S->>E: 2. RunStreamingAsync 启动
    E->>E: GetOrder → CheckRefundRule → WaitConfirm(窗口)
    E-->>S: 3. RequestInfoEvent("请确认")
    E->>C: 4. 超级步结束自动存档（记下"在等确认"）
    S-->>U: 5. "请确认退款279元"

    Note over U,C: ……10分钟后 / 服务器重启了……（存档不怕等、不怕重启）

    Note over U,C: 阶段二：读档继续
    U->>S: 6. "确认"
    S->>C: 7. GetLatestCheckpointAsync
    C-->>S: 存档数据
    S->>E: 8. ResumeStreamingAsync 读档（从窗口继续，不重头跑）
    E-->>S: 9. 重新发出"请确认"请求（RepublishUnservicedRequests）
    S->>E: 10. SendResponseAsync("确认")
    E->>E: ExecuteRefund → 完成
    E-->>S: 11. 输出事件
    S-->>U: 12. "退款成功"
```

**两种"递材料"方式（都真实存在）**：
- **同一个 run 内**：流还开着，事件循环里收到 `RequestInfoEvent` 直接 `SendResponseAsync` 递回去，流程马上继续（官方控制台示例就是这么写的，见下方代码）；
- **跨请求/跨进程**：本次 run 已结束，下一条用户消息到来时先 `ResumeStreamingAsync` 读档、再递材料（生产模式，见 28.14 的 WorkflowRunner）。上面时间线画的是第二种。

**三个角色对照**：

| 概念 | 白话 |
|---|---|
| `RequestPort` | 窗口本身：图里的一个特殊节点，走到它就向外要材料 |
| `ExternalRequest` | 补材料通知单：写着要什么（Data）、单号（RequestId） |
| `ExternalResponse` | 你递回的材料：必须对上单号（`request.CreateResponse(...)` 帮你生成） |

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
case RequestInfoEvent e:
{
    if (e.Request.TryGetDataAs(out ToolApprovalRequestContent? approvalRequestContent))
    {
        // 链式两层 CreateResponse：内层是审批内容的答复，外层是请求端口的答复
        await run.SendResponseAsync(e.Request.CreateResponse(approvalRequestContent.CreateResponse(approved: true)));
    }
    break;
}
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

**表达式限制（上游 #10466 安全加固，2026-12 新增）**：YAML 里的 PowerFx 表达式有**长度上限**（`Engine.Config.MaximumExpressionLength` 可配）和**嵌套上限 500 层**；构建期和求值期双重校验，超限抛 `DeclarativeActionException`。白话：防止有人用超长/套娃几千层的表达式把解析器拖垮——声明式 YAML 可能来自外部，必须设防。

**场景示例**：CustomerSupport、DeepResearch（Magentic）、Marketing（分析师→作家→编辑）、StudentTeacher、ExecuteCode/GenerateCode、InvokeHttpRequest、InvokeMcpTool、ToolApproval、ConfirmInput、FileInput、AotCheckpointing、HostedWorkflow 等（`03-workflows/Declarative/`）。

---

## 21. 托管与部署

**白话**：把 Agent 从「自己跑的控制台程序」变成「开门营业的门店」——挂上 HTTP 端点，前端/别的系统就能来调用它。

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

> ⚠️ **包拆分（上游 #10494，2026-12-03 已合并）**：原单包 `Microsoft.Agents.AI.Foundry.Hosting` 拆成两个：
> - **`Microsoft.Agents.AI.Foundry.Hosting`**（核心）：Agent 注册与生命周期、`AddFoundryAgentSessionStore`、`WithFoundryCheckpointing`、Foundry Toolbox MCP（`AddFoundryToolboxService`/`AsLocalMcpTool`）、托管用户身份、监听端口
> - **`Microsoft.Agents.AI.Foundry.Hosting.Responses`**：`AddFoundryResponses`/`MapFoundryResponses`、响应处理器、输入输出转换器、stored-output 检查
>
> **迁移**：用 Responses 功能就把包引用改成 `.Hosting.Responses`。**命名空间不变**（仍是 `Microsoft.Agents.AI.Foundry.Hosting`），扩展方法语法（`builder.AddFoundryResponses(agent)`）**无需改代码**；只有静态类写法要换类名（`ServiceCollectionExtensions` → `ResponsesServiceCollectionExtensions` 等）。`.Hosting.A2A` 仍是空占位项目。仓内示例钉拆分前版本、由 `responses/Directory.Build.targets` 自动重定向，故示例代码看起来没变。

**要点（源码验证）**：
- **一个容器只服务一个 Agent**：请求里的 model/agent.name 不用于选 Agent；`AddFoundryResponses` 只能调一次。
- 自动补映射 `GET /readiness` 健康探针（缺失会导致 HTTP 424 `session_not_ready`）。
- 工厂重载 `AddFoundryResponses(sp => ..., ServiceLifetime.Scoped)`：每个 response run 独立 DI scope；Singleton/Scoped/Transient 语义可选。
- 会话存储：`AddFoundryAgentSessionStore(store)`；配置节 `ResponsesServer`（DefaultModel、ResilientBackground、SteerableConversations 等）。
- 托管自动给 singleton agent 包 `OpenTelemetryAgent`。
- `responses/` 下 20+ 场景示例：Hosted-MemoryAgent、Hosted-McpTools、Hosted-LocalCodeAct、Hosted-Workflow-Handoff、Hosted-Observability、Hosted-Steering 等。
- 另有 Invocations 协议托管：`AddInvocationsServer()` + `MapInvocationsServer()`（`invocations/` 示例）。⚠️ 这两个方法**不是 MAF API**，来自外部 NuGet 包 `Azure.AI.AgentServer.Invocations`（示例 `using Azure.AI.AgentServer.Invocations;`）；且该路径**不自动映射 /readiness**，示例里是手写的。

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
app.MapOpenAIResponses();        // 无参 → /v1/responses，按请求体 agent.name（回退 metadata["entity_id"]）动态路由到 DI 里的 Agent
app.MapOpenAIConversations();
app.MapOpenAIChatCompletions(...);
```

子路由：`POST /`、`GET {responseId}`、`POST {responseId}/cancel`、`DELETE {responseId}`、`GET {responseId}/input_items`。
**动态路由键（源码核实，⚠️ 不是 model）**：无参 `MapOpenAIResponses()` 选 Agent 用的是请求体 **`agent.name`**，缺失时回退 **`metadata["entity_id"]`**，再 `GetKeyedService<AIAgent>(key)` 解析（`HostedAgentResponseExecutor.cs:157-167`、:68）。两者皆缺 → 报错 `missing_required_parameter: No 'agent.name' or 'metadata["entity_id"]' specified`；解析不到 → `agent_not_found`。**`model` 字段只用于回显，不参与选 Agent**——照「按 model 路由」写会失败。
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

**是什么**：AG-UI 是 Agent 与前端 UI 之间的标准事件流协议（文本流、工具调用状态、人工介入、状态同步）。白话说就是「微信消息式推送」：服务器一条一条往浏览器推（SSE），前端逐条渲染，不用等整个回答做完。**注意：协议抽象已移到官方 AG-UI C# SDK**（NuGet `AGUI.Client`/`AGUI.Server`/`AGUI.Abstractions`），本仓库只保留 ASP.NET 托管胶水 `Microsoft.Agents.AI.Hosting.AGUI.AspNetCore`。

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

**白话**：给 Agent「出考卷批分」。批量跑一批问题，按规则（含不含关键词、调没调对工具）或让另一个模型当老师打分，看它答得对不对。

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

**示例**（目录均带 `Evaluation_` 前缀）：`02-agents/Evaluation/`（Evaluation_SimpleEval、Evaluation_ExpectedOutputs、Evaluation_CustomEvals、Evaluation_Multimodal）、`03-workflows/Evaluation/`（工作流评估）、`05-end-to-end/Evaluation/`（Evaluation_ConversationSplits、Evaluation_FoundryQuality、Evaluation_FoundryRubric、Evaluation_MixedProviders）。
**纠错**：不存在 `ExpectedOutputEval` 类（期望输出是 `EvaluateAsync` 的参数）；`HarnessAgent` 与评估无关（见第 19 章）。

---

## 24. 模型提供商清单

**白话**：不同品牌的「模型通话器」。MAF 把它们统一成 `IChatClient` 这一个话筒接口，换品牌基本只换创建代码那一行，后面用法全不变。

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
| **Microsoft Copilot**（原 GitHub Copilot，上游 PR #10484 改名） | `microsoft-copilot/Agent_With_MicrosoftCopilot` | `await using CopilotClient copilotClient = new(new CopilotClientOptions { Mode = CopilotClientMode.CodingAgent, ... }); await copilotClient.StartAsync(); copilotClient.AsAIAgent(sessionOptions, ownsClient: true)`（包 `Microsoft.Agents.AI.Copilot` + `Microsoft.Copilot.SDK`，**当前 2.0.3**：#10484 迁 2.0.4 → #10505 回 pin 2.0.2 → #10510 升 2.0.3；另有 BYOK 示例）。**权限请求回调**：`PermissionRequest → PermissionDecision.ApproveOnce()/Reject()`，示例用它实现控制台审批。⚠️ 挂点已迁移：旧 `OnPermissionRequest = …` → 新 **`Permissions = new() { OnRequest = … }`**（`Agent_With_MicrosoftCopilot/Program.cs:33-35`），照旧写法编译不过 |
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

> 旧版《MAF学习报告》《MAF功能详解》《关键概念对比》中以下 API **经源码反向 grep 确认不存在或写错**。两份旧文档内容已核实并整合进本报告，**现已从仓库删除**（`MAF功能详解.md` 于提交 6e8fdaa00、`关键概念对比.md` 于 6155e9f84），本报告为修正后的权威版本。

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
| Step13 用 `TruncatingChatReducer` | Step13 实为 MEAI `MessageCountingChatReducer(2)`；TruncatingChatReducer 是 **AgentWithMemory_Step05_BoundedChatHistory** 的示例本地类（注意别与 Agents/Agent_Step05_Observability 混淆） |

### 26.6 工作流

| 旧文档写法 | 真实写法 |
|---|---|
| `new WorkflowBuilder().AddExecutor("id", e)` | `new WorkflowBuilder(startExecutor)`；执行器随边自动注册 |
| `AddConditionalEdge(src, ctx => ...)` | `AddEdge<T>(src, dst, condition: msg => ...)`（条件作用于消息）/ `AddSwitch` |
| `AddParallelEdge` | `AddFanOutEdge` + `AddFanInBarrierEdge` |
| `AddSubWorkflow` | `subWorkflow.BindAsExecutor("id")` |
| builder.`WithCheckpointing(new RedisCheckpointStore(...))` | 运行时传 `CheckpointManager`（`CreateInMemory()`/`CreateJson(FileSystemJsonCheckpointStore)`）；每超步自动保存 |
| `SaveCheckpointAsync`/`RestoreFromCheckpointAsync` | 事件里拿 `CheckpointInfo`；`run.RestoreCheckpointAsync` / `InProcessExecution.ResumeStreamingAsync` |
| `AddApproval("confirm", ...)` | `RequestPort.Create<TReq,TResp>(string id)`（**id 必填**）+ `RequestInfoEvent` + `SendResponseAsync`；工具审批走 ApprovalRequiredAIFunction |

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

`AIProjectClient.AsAIAgent`、`OpenAIClient.GetChatClient().AsAIAgent`、`AnthropicClient`、Ollama/ONNX/Microsoft Copilot（原 GitHub Copilot）入口方向、`AddFoundryResponses`/`MapFoundryResponses`、`MapOpenAIResponses`、`FoundryAITool.CreateComputerTool()`、Compaction **七**策略（ChatReducer/ContextWindow/Pipeline/SlidingWindow/Summarization/ToolResult/Truncation）与触发器名、Harness 的 HarnessAgent/TodoProvider（5 工具名）/AgentModeProvider（mode_get/mode_set）/LoopAgent/BackgroundAgentsProvider/FileAccessProvider、执行器类型名（Executor/StatefulExecutor/FunctionExecutor/ChatProtocolExecutor/AggregatingExecutor/ChatForwardingExecutor/IResettableExecutor）、编排构建器名（Handoff/Magentic/GroupChat/Concurrent/RoundRobinGroupChatManager）、DeclarativeWorkflowBuilder+PowerFx、ExternalRequest/ExternalResponse——均经源码确认存在。

---

## 27. 示例索引与学习路线

### 27.1 推荐学习路线

```
第 1 天  01-get-started/01_hello_agent → 02_add_tools → 03_multi_turn
         （跑通：创建 Agent、工具循环、会话）
第 2 天  Agents/Agent_Step01(审批) → Step02(结构化输出) → Step03(持久化)
         → Step11(四层中间件，重点！) → Step17(AdditionalAIContext，多 Provider 注入)
第 3 天  Step05(OTel) → Step09(Agent 套 Agent) → Step12(插件/DI)
         → Step20(动态工具) → Step24(多模型路由)
第 4 天  AgentWithMemory_Step01 → AgentWithRAG_Step01 → Step13/Step18(缩减/压缩)
第 5 天  03-workflows/_StartHere/01→07 → ConditionalEdges → Concurrent
         → Checkpoint → HumanInTheLoop → Orchestration(Handoff/Magentic)
第 6 天  Harness_Step01(Research) → Step05(Loop) → AgentSkills → MCP → A2A
第 7 天  04-hosting/FoundryHostedAgents → 02-agents/DevUI → 02-agents/AGUI → 05-end-to-end/AgentWebChat
```

### 27.2 示例目录索引（已核实）

```
dotnet/samples/
├── 01-get-started/            01_hello_agent 02_add_tools 03_multi_turn 04_memory
│                              05_first_workflow（以上 5 个有源码）
│                              ⚠️ 06_host_your_agent 仅「Has Moved」占位 README（迁往 durable-extension）
│                              ⚠️ 07_agent_with_di / 08_agent_web_api / 08_web_api_agent 零源码零 git 跟踪（本地编译残留）
├── 02-agents/
│   ├── Agents/                Step01~24（审批/结构化/持久化/历史存储/OTel/DI/MCP工具/
│   │                          图片/Agent工具/后台响应/中间件/插件/缩减/后台/深研/声明式/
│   │                          Step17_AdditionalAIContext/Step18_CompactionPipeline/
│   │                          Step19_InFunctionLoopCheckpointing(循环内检查点)/动态工具/Shell/模式/待办/路由）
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
│   ├── DevUI/ Evaluation/ AgentOpenTelemetry/ DeclarativeAgents/
│   │                          ⚠️ CompactionDemo 仅 bin/obj 残留（git 零跟踪）
├── 03-workflows/
│   ├── _StartHere/            01_Streaming ~ 07_WriterCriticWorkflow
│   ├── Agents/ ConditionalEdges/ Concurrent/ Loop/ SharedStates/
│   ├── Checkpoint/            AndResume/AndRehydrate/WithHumanInTheLoop（git 跟踪仅此 3 个）
│   │                          ⚠️ WithRedis、FromStore 目录均只剩 bin/obj、无源码
│   ├── HumanInTheLoop/ Orchestration/(Handoff Magentic) Observability/ Visualization/
│   ├── Declarative/           20 个子目录，但**含 .yaml 的只有 10 个**（ToolApproval/ConfirmInput/
│   │                          InvokeMcpTool/InvokeFunctionTool/InvokeHttpRequest/InputArguments/
│   │                          FileInput/FunctionTools/AotCheckpointing/InvokeFoundryToolboxMcp）
│   │                          ⚠️ ExecuteCode/GenerateCode 零跟踪；OpenAIChatAgent/OpenAIResponseAgent 仅 launchSettings；
│   │                          CustomerSupport/DeepResearch/Marketing/StudentTeacher 等自身无 yaml（代码驱动）
│   └── Evaluation/
├── 04-hosting/
│   ├── FoundryHostedAgents/   responses/(20+ Hosted-* 场景) invocations/ scripts/
│   ├── af-hosting/            local_responses local_responses_workflow（自持路由）
│   └── DurableAgents/ DurableWorkflows/   仅 README → 外部 durable-extension 仓库
└── 05-end-to-end/
    ├── A2AClientServer/ AGUIClientServer/ AGUIWebChat/
    ├── AgentWebChat/          Aspire 全栈（AgentWebChat.AppHost/.AgentHost/.Web/.ServiceDefaults）
    ├── AgentWithPurview/ AspNetAgentAuthorization/(keycloak 小写)
    ├── DevUIAspireIntegration/ Evaluation/(4 子示例) M365Agent/
```

### 27.3 本报告的验证方法

1. **核心管道逐行精读**：`AIAgent.cs`、`AIAgentBuilder.cs`、`AIContextProvider.cs`、`ChatClientAgent.cs`、`ChatClientExtensions.cs`（默认装饰器栈）、`FunctionInvocationDelegatingAgent*.cs`、`ChatClientAgentOptions.cs` 等。
2. **示例代码原样摘录**：所有代码块来自 `dotnet/samples/` 真实 Program.cs（可截短，未编造）。
3. **分区源码核验**：工作流、MCP/A2A/Skills、记忆/RAG/压缩/Harness、托管/提供商/评估四个分区分别对照源码类声明与方法签名核验，关键结论再抽查原文。
4. **反向 grep 证伪**：旧文档声称的 API（`WithAIContext`、`RetryAgent`、`UseFunctionInvocationMiddleware`、`MapMcpServer`、`MultiModelRouter`、`MapA2AServer`、`UseDevUI`、`ExpectedOutputEval` 等）在 `dotnet/src`、`samples`、`tests` 中确认**无此独立 API**（注：`WithAIContext` 全字零命中，但 tests 里有 `…WithAIContextProvider…` 等长标识符的子串命中，不构成该 API 存在的证据）。
5. **残留目录甄别**：`A2AAgent_AsFunctionTools`、`CheckpointWithRedis`、`CheckpointFromStore`、`CompactionDemo`、`01-get-started/07_agent_with_di`、`08_agent_web_api`、`08_web_api_agent`、`Agents/Agent_Step04b_RedisChatHistoryStorage`、Declarative 的 `ExecuteCode`/`GenerateCode`、顶层 `Agent_With_*`、Durable 系列等只剩 bin/obj 或 README 的目录已标注，不作为 API 依据；`06_host_your_agent` 仅「Has Moved」占位 README。

> 两份旧文档（`MAF功能详解.md`、`关键概念对比.md`）内容已整合进本报告并修正，**现已删除**（提交 6e8fdaa00 / 6155e9f84）。

---

## 28. 生产级实战用法（CallCenterDataSolution）

> 来源：真实客服工作流项目 `D:\babybusworkplace\CallCenterDataSolution`（意图识别 + 业务 Agent + 退款等工作流）。
> 本章摘录其中的经典 MAF 用法，**代码为聚焦框架用法的简化版**（业务细节与内部存储库已略去），所有 MAF API 均对照当前源码核实。
> 官方示例教你「API 怎么调」，这个项目教你「生产环境怎么组织」——两者互补。

### 28.1 配置驱动的 Agent 工厂

**模式**：不在代码里写死 Agent，而是从数据库配置表按意图（intent）动态组装——模型、指令、工具、技能、历史开关、压缩档位全部配置化。一个工厂类用 partial 拆分职责：

```
AIAgentFactory.cs            主流程：读配置 → 组装 ChatOptions/Providers → new ChatClientAgent
AIAgentFactory.LlmClient.cs  按配置里的 ModelID 创建/缓存 IChatClient
AIAgentFactory.Middleware.cs 统一包装中间件栈
AIAgentFactory.Providers.cs  组装业务上下文 Provider + 技能 Provider
```

**核心组装代码**（简化自 `AIAgentFactory.cs:322`）：

```csharp
var agent = new ChatClientAgent(
    pipelineClient,                       // 已装好压缩/安全中间件的 IChatClient 管道
    new ChatClientAgentOptions
    {
        ChatOptions = chatOptions,        // Instructions/Tools/ResponseFormat/温度等，全部来自配置
        ChatHistoryProvider = historyCtx, // 配置开关决定是否启用历史
        AIContextProviders = providers.ToArray(),  // 客户信息 + 工作流状态 + 技能
    },
    services: _serviceProvider);          // 技能脚本经此容器解析业务服务
return WrapWithMiddleware(agent, sessionId, config.MaxToolRounds);
```

**值得学的细节**：
- **意图识别 Agent 特化**：无工具 + `ResponseFormat = ChatResponseFormat.ForJsonSchema<IntentResult>()` + `Reasoning = new ReasoningOptions { Effort = ReasoningEffort.None }`（分类任务不需要推理开销）。
- **工具注册表校验**：配置引用的工具名逐一在 ToolRegistry 解析，缺一个就抛异常——配置错误在创建期暴露，而不是运行期。
- **测试友好**：备用构造函数直接注入 `IChatClient`，测试不碰真实模型。
- **Lazy 共享存储**：历史 Provider 用 `Lazy<T>` 单例共享，避免每请求新建 DbContext。

### 28.2 业务完成度检测：结构化 JSON vs 流式尾标记

**问题**：多轮业务对话里，怎么知道「本轮业务办完了」还是「还要等用户补充信息」？

**两种解法**（同一工厂按模式切换，`AIAgentFactory.cs:255`）：

```csharp
// 非流式：强制 JSON 输出，带业务完成标志
instructions += "\n最终答复必须输出 JSON：message 为面向用户的正常回复；isBusinessCompleted 仅在本轮已完成业务答复时为 true。"
    + "需要用户补充信息、等待确认、工具失败、取消、拒绝、知识不足无法作答时必须为 false。不要将工具调用成功当成业务完成。";
chatOptions.ResponseFormat = ChatResponseFormat.ForJsonSchema<BusinessAgentReply>();

// 流式：不能强制 JSON（会破坏逐字输出），改为在自然语言最后一行附状态标记
instructions += "\n请在自然语言答复的最后一行末尾附带状态标记（仅模型内部使用）："
    + $"本轮已完成业务答复时附加 {StreamingMarkers.Done}；若需要用户补充信息、等待确认、工具失败或知识不足无法作答则附加 {StreamingMarkers.Pending}";
```

**要点**：流式场景用「尾标记 + 服务端剥离」替代结构化输出，是流式与结构化矛盾的经典折中。注意提示词里明确「工具调用成功 ≠ 业务完成」——防止模型把中间步骤当终点。

### 28.3 生产中间件栈：双路径 + 闭包工厂 + AsyncLocal 陷阱

**统一包装**（简化自 `AIAgentFactory.Middleware.cs:18`）：

```csharp
var builder = agent.AsBuilder()
    .Use(FunctionCallLoggingMiddleware.Create(logger))          // 函数中间件：工具调用日志
    .Use(GuardrailMiddleware.RunAsync, GuardrailMiddleware.RunStreamingAsync)   // 护栏：双路径
    .Use(AuditTrailMiddleware.Create(auditLogger, sessionId),   // 审计：闭包注入 sessionId
         AuditTrailMiddleware.CreateStreaming(auditLogger, sessionId))
    .Use(ApprovalMiddleware.RunAsync, ApprovalMiddleware.RunStreamingAsync);    // 审批位（占位）
// …工具轮次保护、Activity 标签…
return builder.UseLogging(_loggerFactory).UseOpenTelemetry().Build();
```

**三个经典手法**：

1. **静态类 + 双路径工厂**：中间件都是静态类，但**方法名不统一**——Guardrail/Approval 用 `RunAsync`/`RunStreamingAsync` 成对；AuditTrail 用 **`Create`/`CreateStreaming`**（`AuditTrailRunMiddleware.cs:18/62`）；FunctionCallLogging **只有 `Create`**，返回的是函数调用级委托（`FunctionCallLoggingMiddleware.cs:23`）。共同点是**流式与非流式分别提供**，注册时一起传——流式不退化成「假流式」。
2. **闭包工厂注入上下文**：`AuditTrailMiddleware.Create(auditLogger, sessionId)` 返回委托，把 sessionId 闭包进去。白话：像「预填表格」——把会话号提前填进审计这张表，之后每次执行都自动带着它，不用每次现问。审计事件**四态**：`agent_run_start`（输入摘要截断 500 字）/ `agent_run_end` / `agent_run_error`（异常类型 + 消息，finally 记完再 throw）/ `agent_run_cancelled`（:140）。⚠️ token 用量**只有非流式 end 记录**（:29-39）；流式 end 记 `output(截断2000)+streaming:true`，**无 usage**（:150）。流式版手动持枚举器，**整条流枚举完才记聚合输出**（`AuditTrailRunMiddleware.cs:70`）。
3. **⚠️ AsyncLocal 流式陷阱**（项目注释原话）：用 `AsyncLocal` 做工具轮次保护（`ToolRoundCap.Begin(rounds)`）时，**流式分支必须用 async 迭代器包裹整个枚举生命周期**——

   **白话理解**：AsyncLocal 是个「跟着请求走的临时储物柜」。非流式没问题：函数执行完才还柜子。但流式是"先返回一个取货单，货稍后才一件件取"——如果普通 lambda 里 `using` 开柜子，**函数一返回柜子就被收走了，可货还没开始取**！必须用 async 迭代器（`yield return`）把柜子撑到最后一件货取完。

```csharp
// 错误写法：using 在 lambda 返回时就释放了，流还没开始枚举！
(messages, session, options, inner, ct) => {
    using var _ = ToolRoundCap.Begin(rounds);
    return inner.RunStreamingAsync(messages, session, options, ct);  // ✗ 作用域提前结束
}

// 正确写法（项目实际代码）：async 迭代器让 using 活到枚举结束
private static async IAsyncEnumerable<AgentResponseUpdate> RunWithToolRoundCapStreamingAsync(
    int rounds, IEnumerable<ChatMessage> messages, AgentSession? session,
    AgentRunOptions? options, AIAgent innerAgent, [EnumeratorCancellation] CancellationToken ct)
{
    using var _ = ToolRoundCap.Begin(rounds);
    await foreach (var update in innerAgent.RunStreamingAsync(messages, session, options, ct).WithCancellation(ct))
        yield return update;
}
```

4. **OTel 自定义标签 + TraceId 关联**：中间件里 `act.SetTag("callcenter.tag.session_id", sessionId)` / `"callcenter.tag.agent_name"`（`AIAgentFactory.Middleware.cs:96-97`），并维护 `ConcurrentDictionary<string, string> AiSessionTraceMap`（键为 `TraceId.ToString()`，`AIAgentFactory.cs:29`）供后台指标服务（`MetricsWriterService.cs:83`）把遥测数据关联回会话。

### 28.4 自定义 CheckpointStore：Redis 版（填补官方示例空缺）

官方 `CheckpointWithRedis` 示例只剩空目录，这个项目有完整实现（`RedisJsonCheckpointStore.cs`，另有 Postgres 版）。**模式**：继承 `JsonCheckpointStore`，重写三个方法（下面以 Redis 版为例；**该项目生产实际接的是 Postgres 版**，见文末警示）：

```csharp
public sealed class RedisJsonCheckpointStore : JsonCheckpointStore
{
    // Hash 布局：key = ai:session:{sessionId}:checkpoints, field = checkpointId, value = JSON
    public override async ValueTask<CheckpointInfo> CreateCheckpointAsync(
        string sessionId, JsonElement value, CheckpointInfo? parent = null)
    {
        var checkpointId = Guid.NewGuid().ToString("N");
        await /* Redis: HSET key checkpointId value.GetRawText() */;
        await /* Redis: EXPIRE key ttl */;                    // 检查点带 TTL，自动清理
        return new CheckpointInfo(sessionId, checkpointId);
    }

    public override async ValueTask<JsonElement> RetrieveCheckpointAsync(string sessionId, CheckpointInfo key)
    {
        var json = await /* Redis: HGETALL key → 字典取 key.CheckpointId（整 Hash 拉回再取值，非按 field HGET） */;
        using var doc = JsonDocument.Parse(JsonTypeStripper.Strip(json));  // 剥离 $type 元数据再解析
        return doc.RootElement.Clone();
    }

    public override async ValueTask<IEnumerable<CheckpointInfo>> RetrieveIndexAsync(
        string sessionId, CheckpointInfo? withParent = null) { /* HGETALL → CheckpointInfo 列表 */ }
}
// 接线：CheckpointManager.CreateJson(new RedisJsonCheckpointStore(...))
```

> ⚠️ **别误解：Redis 版不是该项目的生产选择**。生产接线**显式禁用 Redis**——`Extensions.cs:82-83`：`CheckpointProvider.Redis => throw new InvalidOperationException("Redis 不支持作为 Checkpoint 存储，请使用 Postgres（持久化）或 InMemory")`；实际走 `:84 Postgres => new PostgresJsonCheckpointStore("Leo.CallCenterDataPg")`。`new RedisJsonCheckpointStore(` 只出现在**测试**里。本节讲的是「如何自定义 JsonCheckpointStore」这个**模式**（Redis 版是完整参考实现），不代表生产在用 Redis。

**要点**：CheckpointInfo 只是「地址」（sessionId + checkpointId），完整快照在存储里；TTL 防无限堆积；跨版本恢复时注意序列化元数据（`$type`）兼容。

### 28.5 自定义 ChatHistoryProvider：Redis/Postgres 版

与官方 Step04 向量库版同构，但用生产存储（`RedisChatHistoryProvider.cs` / `PostgresChatHistoryProvider.cs`）：

```csharp
public class RedisChatHistoryProvider : ChatHistoryProvider
{
    // ① 用 ProviderSessionState 把存储键放进 session.StateBag，随会话序列化自动持久化
    private readonly ProviderSessionState<SessionState> _sessionState =
        new(_ => new SessionState(Guid.NewGuid().ToString("N")), GetType().Name);  // 实际用 GetType().Name（:62-64）
    public override IReadOnlyList<string> StateKeys => [_sessionState.StateKey];

    // ② 读历史：Hash field=消息序号 value=ChatMessage JSON，按序号排序反序列化
    protected override async ValueTask<IEnumerable<ChatMessage>> ProvideChatHistoryAsync(
        InvokingContext context, CancellationToken ct) { /* HGETALL ai:chathistory:{key} → 排序 → 反序列化 */ }

    // ③ 写历史：StoreChatHistoryAsync 追加新消息 + EXPIRE 续期
}
// 注册方式：ChatClientAgentOptions.ChatHistoryProvider = new RedisChatHistoryProvider(...)
```

> ⚠️ **别误解：该项目生产并未启用 RedisChatHistoryProvider**。全仓 `new RedisChatHistoryProvider(` **只出现在它自己的 XML 注释示例**里（`RedisChatHistoryProvider.cs:25`），无任何生产实例化。实际用的是 **`ChatHistoryContextProvider`**（Postgres 双表版，见 28.13；`AIAgentFactory.cs:297-300`）。本节同样是讲「自定义 ChatHistoryProvider + ProviderSessionState」这个**模式**。

**要点**：session 里只存一个 GUID 键，历史本体在外部存储（带 TTL）——序列化后的 session 极小，适合分布式多实例。

### 28.6 压缩管道工程化：配置驱动 + 业务保留提示词 + 指标装饰器

`CompactionExtensions.cs` 把第 18 章的压缩 API 包装成生产扩展方法：

```csharp
public static ChatClientBuilder UseCallCenterCompaction(
    this ChatClientBuilder builder, IChatClient summarizerClient,
    CompactionSettings settings, CompactionMetrics? metrics = null)
{
    var strategies = new List<CompactionStrategy>();
    if (settings.ToolCompression != ToolResultCompression.None)
        strategies.Add(new ToolResultCompactionStrategy(
            CompactionTriggers.TokensExceed(settings.TokenThreshold), minimumPreservedGroups: ...));
    strategies.Add(new SummarizationCompactionStrategy(summarizerClient,
        CompactionTriggers.TokensExceed(settings.TokenThreshold),
        summarizationPrompt: settings.CustomSummaryPrompt ?? DefaultSummaryPrompt));
    strategies.Add(new SlidingWindowCompactionStrategy(CompactionTriggers.TurnsExceed(settings.TurnWindow)));

    var pipeline = new PipelineCompactionStrategy(strategies[0], strategies[1], strategies[2]);
    // 指标装饰器：包一层记录 token 变化与耗时
    CompactionStrategy effective = metrics is not null
        ? new MetricsRecordingCompactionStrategy(pipeline, metrics) : pipeline;
    return builder.UseAIContextProviders(new CompactionProvider(effective));
}
```

**三个值得学的点**：
1. **摘要提示词保留业务关键事实**：默认 prompt 原文（`CompactionExtensions.cs:19-21`）「请总结以下客服对话，务必保留：订单号、退款金额、用户确认的决策、工作流当前阶段、用户**提出的**诉求。省略工具**调用**细节和重复内容。」——压缩不能把业务要素压没了。
2. **廉价模型做摘要**：summarizerClient 与主模型分开，摘要用便宜模型。
3. **自定义策略装饰器**（`MetricsRecordingCompactionStrategy`）：继承 `CompactionStrategy`，构造传 `base(_ => true)`（始终触发，实际触发交给内层），重写 `CompactCoreAsync(index, logger, ct)` 记录前后 `index.IncludedTokenCount` 与耗时，再委托内层管道。**这是给任何 CompactionStrategy 加横切能力的通用手法**。

### 28.7 Skills 双 Provider 隔离：受信任代码 vs 外部脚本

**模式**（`AIAgentFactory.Providers.cs:66`）：内置 C# 技能与外部文件技能**各建一个 Provider**，审批策略不同：

```csharp
// ① 内置受信任代码技能：不走外部子进程，三类审批全关
var codeBuilder = new AgentSkillsProviderBuilder().UseOptions(o =>
{
    o.DisableLoadSkillApproval = true;
    o.DisableReadSkillResourceApproval = true;
    o.DisableRunSkillScriptApproval = true;
});
foreach (var skill in codeSkills) codeBuilder.UseSkill(skill);
providers.Add(codeBuilder.Build());

// ② 外部文件技能：保留脚本执行审批门控 + 按请求名单过滤
var fileBuilder = new AgentSkillsProviderBuilder()
    .UseOptions(o => { o.DisableLoadSkillApproval = true; o.DisableReadSkillResourceApproval = true;
                       o.DisableRunSkillScriptApproval = false; })   // ★ 脚本审批保留
    .UseFileSkill(skillsFolderPath)
    .UseFileScriptRunner(SubprocessScriptRunner.RunAsync)            // 子进程执行器
    .UseFilter((skill, _) => requested.Contains(skill.Frontmatter.Name));
providers.Add(fileBuilder.Build());
```

**要点**：信任边界决定审批策略——自己写的代码免审批，外部脚本必须过审批门。两个 Provider 互不干扰，都注册进 `AIContextProviders`。

### 28.8 业务上下文 Provider：容错注入

`CustomerContextProvider`（`MessageAIContextProvider`）在 LLM 调用前经 MCP 客户端查客户最近订单/优惠券，拼成一条 user 消息注入，减少多轮追问。**关键设计**：任何异常 catch 后返回空列表——**业务数据查询故障绝不阻断 Agent 运行**。

```csharp
protected override async ValueTask<IEnumerable<ChatMessage>> ProvideMessagesAsync(
    InvokingContext context, CancellationToken ct)
{
    try { /* 查订单/优惠券 → 拼 "[客户信息] 最近订单:..." → 返回一条 user 消息 */ }
    catch { return []; }   // MCP 故障静默跳过
}
```

> 诚实说明：当前项目代码里查询逻辑被注释、返回空列表（模式保留可见）；另有 `WorkflowContextProvider` 把工作流状态注入上下文，让 Agent 知道「流程走到哪一步」。

### 28.9 工作流事件 → SSE：推给 Web 前端

`WorkflowEventSseConverter.cs` 把第 20 章的事件流映射成前端 SSE 协议：

```csharp
public static (string EventType, object Data) ToSseEvent(this WorkflowEvent evt) => evt switch
{
    RequestInfoEvent reqEvt => ("status", new { type = "RequestInfo", fields = ..., message = ... }),
    WorkflowOutputEvent outputEvt => ("message", new { type = "Message", content = outputEvt.Data?.ToString() }),
    WorkflowErrorEvent { Exception: WorkflowException wfe } => ("error",
        new { type = "WorkflowError", code = wfe.ErrorCode, severity = ..., retryable = wfe.Retryable }),
    _ => ("status", new { type = evt.GetType().Name })
};
```

> ⚠️ **别误解：`WorkflowException` 不是 MAF 类型**。它是项目自建类（`CallCenter.Data/Models/WorkflowException.cs:8`，带 ErrorCode/Retryable/Severity）。MAF 的 `WorkflowErrorEvent(Exception? e)` 里只是普通 `Exception`——上面模式匹配能成立，是因为项目自己抛的是 WorkflowException。换别的项目要按自己的异常类型匹配。

**要点**：`RequestInfoEvent`（人工介入请求）转成前端表单提示；错误事件带 `retryable` 标志让前端决定是否重试。这是「工作流引擎 + Web 实时交互」的标准接法（对比第 22 章 AG-UI 是现成协议，这里是自定义 SSE）。

### 28.10 checkpoint ≠ 聊天历史 ≠ 记忆（概念澄清）

项目学习笔记（`maf学习补充.md`）里的四数据职责划分，值得背下来：

| 数据 | 回答的问题 | 存全量聊天原文？ |
|---|---|---|
| 聊天历史表（ChatHistoryProvider） | 用户和助手历史上说过什么？ | ✅ 是 |
| MAF checkpoint | 工作流停在哪个节点、等什么输入、state 是什么？ | ❌ 默认否，只有主动写入 state 才存 |
| 会话摘要（记忆） | 较早的聊天如何压缩给 LLM？压缩到哪条？ | 存摘要 + 游标，不存原文 |
| Redis 缓存 | 能否更快读到近期上下文？ | 可缓存，**不能是唯一事实源** |

**checkpoint 序列化内容结构**（真实数据验证）：

```
checkpoint_data
├─ parent          上一个 checkpoint 的 CheckpointInfo（链式可追溯）
├─ workflow        图定义：executors/edges/requestPorts/startExecutorId（恢复要知道图长什么样）
├─ stateData       业务状态：你主动 QueueStateUpdateAsync 写入的（订单、退款金额、确认标志…）
├─ runnerData      引擎状态：queuedMessages（未消费消息）/ outstandingRequests（等待中的
│                  RequestPort 请求）/ instantiatedExecutors
├─ stepNumber      当前超级步编号
└─ edgeStateData   边状态
```

**关键认知**：流程停在「等待用户确认」时，checkpoint 存的是 `outstandingRequests` 里的确认请求——服务重启后**继续等待确认，而不是重头跑退款**。这就是 20.6 检查点机制的业务价值。

### 28.11 ChatClient 级标准管道：安全/审批/压缩的统一组装

`StandardPipelineFactory.cs` 在 **IChatClient 层**（不是 Agent 层）组装生产管道，注释里写明洋葱顺序：

```
ContentCapture(最外层) → SafetyOutput → SafetyInput → Logging → ToolApproval
    → Compaction → ToolRoundCap → LLM(最内层)
```

```csharp
// 工具轮次防护装在 baseClient 外层：FICC 每次迭代都会经过它（按 LLM 轮数计数）
if (maxToolRounds is > 0) baseClient = new ToolRoundCapChatClient(baseClient);
var compactedClient = CreateCompactedClient(baseClient, summarizerClient, settings, metrics);
IChatClient chain = new ToolApprovalDelegatingClient(compactedClient, sessionId);
chain = new LoggingDelegatingClient(chain, logger, sessionId);
chain = new SafetyInputDelegatingClient(chain, keywordFilter);
chain = new SafetyOutputWrapper(chain, safetyOptions, contentFilter);
return new ContentCaptureChatClient(chain, sessionId, agentName);
```

**四个经典细节**：
1. **⚠️ 含工具调用的响应必须原样返回**（`StandardPipelineFactory.cs:97` 注释原话：「含工具调用的响应必须原样返回，避免丢失 FunctionCallContent 中断工具循环」）：输出过滤前先检查 `FunctionCallContent`，有就跳过过滤直接返回——**把工具调用响应当普通文本过滤会丢失 FunctionCallContent、中断工具循环**。这是输出安全中间件最容易踩的坑。
2. **流式 PII 滑动窗口**：流式输出不能等全文再脱敏（那就不是流式了），用 20 字符的滑动窗口缓冲逐段过滤（`StreamingPiiWindowSize = 20`）。
3. **超时转友好回复**：捕获非调用者取消的 `OperationCanceledException`，返回「服务响应超时，请稍后再试」的正常响应而不是抛异常——客服场景不能让超时炸掉对话。
4. **轮次防护双层**：Agent 层 AsyncLocal 版（28.3）+ ChatClient 层装饰器版，后者天然按 FICC 迭代计数。

### 28.12 多提供商统一接入：OpenAI 兼容协议 + 客户端缓存

`AIAgentFactory.LlmClient.cs`：**所有支持 OpenAI 协议的厂商（含通义千问等）共用一个创建方法**，模型/提供商配置存数据库：

```csharp
private readonly ConcurrentDictionary<string, IChatClient> _llmClientCache = new();

private IChatClient GetLlmClient(string modelId)
{
    if (_overrideChatClient is not null) return _overrideChatClient;   // 测试覆盖优先
    return _llmClientCache.GetOrAdd(modelId, id =>
    {
        var model = _configDataProvider.GetLlmModel(id);       // 模型表：ModelCode + 提供商外键
        var provider = _configDataProvider.GetLlmProvider(model.LlmId);  // 提供商表：ApiKey + BaseUrl
        return CreateOpenAiChatClient(provider.ApiKey, provider.BaseUrl, model.ModelCode);
    });
}

private static IChatClient CreateOpenAiChatClient(string apiKey, string baseUrl, string modelCode)
{
    var httpClient = new HttpClient(new SocketsHttpHandler
    {
        UseProxy = false,                              // 直连不走系统代理，避免代理空闲断连
        PooledConnectionLifetime = TimeSpan.FromMinutes(10),
    }) { Timeout = TimeSpan.FromMinutes(5) };
    var openAIClient = new OpenAIClient(new ApiKeyCredential(apiKey), new OpenAIClientOptions
    {
        Endpoint = new Uri(baseUrl),
        NetworkTimeout = TimeSpan.FromMinutes(5),
        Transport = new HttpClientPipelineTransport(httpClient),
    });
    return openAIClient.GetChatClient(modelCode).AsIChatClient();
}
```

**要点**：换模型 = 改数据库配置，不动代码；客户端按 ModelId 缓存避免重复创建；HttpClient 连接池寿命/超时显式调优（长连接被代理/网关空闲掐断是生产常见坑）；摘要模型独立配置（用便宜模型，见 28.6）。

### 28.13 历史 + 摘要游标 + CAS 乐观锁：生产级长对话记忆

`ChatHistoryContextProvider.cs`（继承 `ChatHistoryProvider`）——比官方 Step05「溢出进向量库」更进一步的方案：**旧消息滚动摘要 + 游标增量 + 并发安全**：

```
两张表分工：
  ai_chat_history      原始消息，sequence 递增，压缩链路不删（事实源）
                       ⚠️ 但并非绝对「永不删除」：PostgresChatHistoryProvider.ClearAsync 含
                       DELETE FROM ai_chat_history WHERE session_db_key=@SessionDbKey（:209）
  ai_session_memories  每会话一行：摘要文本 + cursor（已压缩到的序号）+ version（乐观锁）

ProvideChatHistoryAsync 六步：
  ① Load(cursor)          读上次摘要与游标（首次 cursor=-1）
  ② 增量读                只取 sequence > cursor 的消息
  ③ 滑动窗口              保留最近 preserveTurns*2 条原文（默认 4 轮=8 条）
  ④ Summarize             旧摘要 + 待压缩消息 → 廉价模型合并成新摘要
                          （token 低于阈值 2500 时跳过压缩）
  ⑤ CAS 写入              首次 INSERT；后续带 version 的 UPDATE，冲突重试（最多 3 次）
  ⑥ 返回                  [system 摘要消息] + 保留的原文消息
```

**游标推进示例**（源码注释原例）：

```
首次：cursor=-1，读 seq 1-20 → 压缩 1-12，保留 13-20，写 summary + cursor=12
下次：cursor=12，读 seq 13-20 → 刚好 8 条无需压缩，返回 摘要+13-20
再聊：cursor=12，读 seq 13-30 → 压缩 13-22，保留 23-30，更新 summary + cursor=22
```

**白话理解**：游标 = 「书签」，记着"摘要到第 12 条了"，下次从第 13 条读起，不重头读。CAS 乐观锁 = 「多人协作文档」：你基于第 3 版改摘要，提交时发现别人已经改到第 4 版了——那就重读最新版再改一次（最多重试 3 次），不会把别人的修改覆盖掉。

**要点**：原文永不删（审计可回溯），LLM 只看「摘要 + 近期原文」；游标让每次只处理增量；CAS 乐观锁解决多实例并发写同一会话摘要。与 18.1 Compaction 的区别：Compaction 压缩的是**本次请求视图**（历史不动），这里摘要**就是返回的历史视图本身**（但原始表仍完整）。

### 28.14 工作流生命周期编排：会话锁 + 最新检查点恢复

`WorkflowRunner.cs`（261 行，注释极详尽）是服务与 MAF 工作流引擎之间的桥：

```mermaid
sequenceDiagram
    participant U as 用户消息
    participant S as CallCenterService
    participant R as WorkflowRunner
    participant E as 工作流引擎
    participant C as 检查点存储

    U->>S: 1. ProcessAsync
    S->>S: 2. 路由判断意图
    Note over S,R: 新流程走 3a/4a；已有流程走 3b~6b（二选一）
    S->>R: 3a. 新流程: RunWorkflowAsync
    R->>E: 4a. RunStreamingAsync(workflow, input, manager)
    S->>R: 3b. 已有流程: ResumeWorkflowAsync
    R->>C: 4b. GetLatestCheckpointAsync(sessionId)
    C-->>R: 5b. 存档
    R->>E: 6b. ResumeStreamingAsync(workflow, checkpoint, manager)
    R->>R: 7. 获取会话锁(同一会话串行)
    R->>E: 8. DriveLoopAsync 事件循环
    E-->>R: 9. WorkflowEventDispatcher 分发事件
    R->>C: 10. RequestPort 请求存为 PendingRequest
    U->>R: 11. 下条消息带着回答来
    R->>E: 12. SendResponseAsync 恢复
```

**五个生产要点**：
1. **会话锁**（`IWorkflowLockProvider`）：同一会话的工作流必须串行——两条消息并发进同一流程会踩踏 state。白话：一个窗口一次只服务一位客户，俩人的材料混在一个抽屉里就乱了。
2. **恢复用最新检查点**：不需要自己记 checkpointId。⚠️ 注意 API 归属：MAF 确有 `CheckpointManager.GetLatestCheckpointAsync(sessionId)`（`CheckpointManager.cs:73`），但**该项目没调它**——而是自建同名私有方法（`WorkflowRunner.State.cs:107-116`），走 `_checkpointStore.RetrieveIndexAsync(sessionId, withParent: null)` 取列表**末元素** `checkpoints[^1]`。机制（用最新、不记 id）一致，实现是项目自己的。
3. **PendingRequest 外置**：等待中的 RequestPort 请求存进业务状态表（ai_session_state），跨进程知道「在等什么」。白话：把「补材料通知单」贴冰箱上——家里谁（哪个进程/实例）打开冰箱都知道还缺什么材料。
4. **重复确认防护**：流程已完成后用户再发「确认」，返回固定回复「该流程已处理完成，请勿重复确认」——幂等保护。白话：电梯按钮按十次也只来一部电梯，退款绝不能因为用户多说了句"确认"就退两次。
5. **存储可降级**：`ICheckpointStore` 为 null 时用 InMemory（开发环境），生产注入 Postgres/Redis 实现（28.4）。

### 28.15 这些用法对应本报告哪些章节

| 实战模式 | 基础章节 |
|---|---|
| 配置驱动工厂 / 意图 Agent | 2、7、24 |
| 双路径中间件 / 审计 / AsyncLocal 陷阱 | 4.2、4.8 |
| ChatClient 标准管道 / 工具调用放行 / 流式脱敏 | 4.4、6.2 |
| 多提供商接入 / 客户端缓存 | 24 |
| 自定义历史 / checkpoint 存储 | 5.3、20.6 |
| 摘要游标 + CAS | 5.3、16、18 |
| 压缩工程化 / 指标装饰器 | 18.1 |
| Skills 双 Provider / 审批门控 | 14.3、6.3 |
| 业务 Provider 容错 | 4.5、16 |
| 工作流 SSE / 生命周期编排 / 会话锁 | 20.1、20.6、20.7、22.2 |
| checkpoint 概念澄清 | 20.6、16.0 |

---

## 29. 上游变更日志（b2a0b47cf → 2b97ed509）

> 分两批同步：第一批 2026-12-02（6 个提交），第二批 2026-12-03（25 个提交）。逐个查明性质与文档影响。**凡影响文档的均已核实并改进对应章节**。

### 29.1 第一批（b2a0b47cf → 9fb8620f7，6 个提交）

| # | 提交 / PR | 性质 | 内容 | 文档影响 |
|---|---|---|---|---|
| 1 | `145f31bc9` #10427 | 依赖升级 + API 改名 | Azure.AI.Projects **3.0.0 GA**、MEAI 11.0.1、OpenAI 2.15.0；`GetProjectResponsesClient()` → `GetResponsesClient()`（旧名在 3.0.0 仍可用，未删除）；`AsIChatClientWithStoredOutputDisabled` 新增泛型重载（支持 includeReasoningEncryptedContent）；FoundryAITool 的 **`CreateBrowserAutomationTool` 改返回 GA `BrowserAutomationTool`**（原 Preview 版 obsolete）。⚠️ 纠错：**不是** computer 工具——OpenAI .NET 2.13~2.15 **仍无 GA computer 工厂**，`CreateComputerTool` 继续用裸 JSON workaround（`FoundryAITool.cs:160-163`） | 报告客户端创建代码均已用新名（6.10/11/19/24 章；第 7 章无此调用，第 10 章用的是 AsIChatClientWithStoredOutputDisabled） |
| 2 | `dab94e05a` #10477 | **破坏性 + 安全加固** | A2A Card URL 校验：`GetAIAgentAsync` / `card.AsAIAgent` 必须传 **allowedHosts 参数**（位置必填但**可空**：传 null=不限主机、空列表=全禁，见 `AgentCardExtensions.cs:27-29/217`）；`AllowAgentCardHostsInsecureHttp` 显式放行本地 http；**远程回复强制 assistant 角色**（防远程伪造 system/user 角色） | 15.1/15.4/24/26 章已更新；防角色伪造说明补进 15.1 |
| 3 | `6b9db07a0` #10484 | **破坏性改名 + 挂点迁移** | `Microsoft.Agents.AI.GitHub.Copilot` → `Microsoft.Agents.AI.Copilot`；`GitHubCopilotAgent` → `MicrosoftCopilotAgent`；SDK 迁到 Microsoft.Copilot.SDK 2.0.4（**现值 2.0.3**，见新批次）。⚠️ 纠错：权限回调**不是新增**（旧 README 早有 `OnPermissionRequest`+`PermissionDecision.ApproveOnce()`）；真正破坏点是**挂点迁移** `OnPermissionRequest = …` → **`Permissions = new() { OnRequest = … }`** | 24/27 章已更新；挂点迁移补进 24 章 |
| 4 | `791c3e6ad` #10487 | **破坏性语义反转** | Shell `ConfineWorkingDirectory`（默认 true）→ `DisableWorkingDirectoryResetOnEachCall`（默认 false）；明确"目录重置**不限制文件访问**"，真隔离要用 DockerShellExecutor | 6.8 章已更新 |
| 5 | `a4fc6f26d` #10466 | 安全加固（fix） | 声明式工作流 PowerFx **表达式限制**：长度上限（可配）+ 嵌套 ≤500 层，构建期与求值期双重校验，超限抛 `DeclarativeActionException` | 20.9 章已补说明 |
| 6 | `9fb8620f7` #10495 | 仅测试 | 跳过 flaky 的 Foundry annotation 流测试（⚠️ 该 Skip 已被后续 `0ff691aa7` #10497 **撤销**，恢复为普通 `[Fact]`，测试随 #10494 迁至 Responses 包） | 无文档影响 |

**怎么读这张表**：
- 3 个破坏性变更（#10477/#10484/#10487）意味着旧 API 被移除或语义改变——照着旧代码/旧文档写会编译失败或行为相反，本报告已全部按新 API 修正；
- #10466 是安全修复：防恶意/损坏的 YAML 用超长、深嵌套表达式拖垮解析器；
- #10427 是依赖 GA 升级，顺带的方法改名影响所有 Foundry 示例代码。

### 29.2 第二批（9fb8620f7 → 2b97ed509，25 个提交，2026-12-03 合并）

**.NET 关键提交**（其余为 Python 包改进/依赖 bump，与本报告 dotnet 范围无关，略）：

| # | 提交 / PR | 性质 | 内容 | 文档影响 |
|---|---|---|---|---|
| 7 | `221963af6` #10494 | **破坏性：包拆分** | `Microsoft.Agents.AI.Foundry.Hosting` 拆为**核心包**（Agent 注册/SessionStore/CheckpointStore/Toolbox MCP/托管身份/监听端口）+ **`.Hosting.Responses`**（AddFoundryResponses/MapFoundryResponses/转换器/stored-output 检查）。扩展类改名 `ResponsesServiceCollectionExtensions`/`ResponsesHostApplicationBuilderExtensions`/`ResponsesEndpointRouteBuilderExtensions`；**命名空间不变**；`.Hosting.A2A` 仍空占位。决策文档 `docs/decisions/0057-dotnet-foundry-hosting-package-split.md` | 21.1 已补拆包说明与迁移指引 |
| 8 | `5eb26f992` #10505 | 依赖固定版本 | Microsoft.Copilot.SDK **回 pin 2.0.2** | 24 章版本演进链已注 |
| 9 | `2b97ed509` #10510 | 依赖升级 | 更新额外依赖；Copilot SDK **升到 2.0.3**（当前值，`Directory.Packages.props:118`） | 24 章已改现值 |
| 10 | `feda07a20` #10504 | 依赖升级 | **Aspire 升级到 17** | 无 API 影响（示例 AppHost 包版本随之更新） |
| 11 | `684bb4d89` #10506 | 工具升级 | analyzers / build / test tooling 更新 | 无文档影响 |
| 12 | `bbb8496f5` #10498 | 安全加固 | Foundry Toolbox MCP **响应读取加边界限制**；`McpResponseLimitHandler` 移到 `dotnet/src/Shared/McpResponseLimit`（供多项目共享） | 无 API 影响（防超大 MCP 响应拖垮内存） |
| 13 | `36115c5b9` #10499 | 示例增强 | `Agent_Step25_FoundryToolboxMcp` 启用 **tool search** | 27 章示例索引可留意 |
| 14 | `da094d208` #10007 | 功能完善 | Foundry hosting **保留 MCP 执行契约** | 无文档影响 |
| 15 | `0ff691aa7` #10497 | 仅测试 | 隔离 ResponsesProvider 单测；**撤销 #10495 的 flaky Skip** | 第一批条目 6 已注现状 |
| 16 | `21af79fa7` #10126 | 文档 | 新增公共 API 命名与服务选项评审指南（`.github/instructions/dotnet.instructions.md`） | 无文档影响 |

**怎么读第二批**：
- 唯一破坏性是 **#10494 拆包**：用 Responses 托管必须改包引用为 `.Hosting.Responses`；扩展方法语法不用改代码，静态类写法要换类名。核心包与协议包**必须同版本配套**（共享 internals，不支持新旧混搭）。
- Copilot SDK 版本三连跳（2.0.4→2.0.2→2.0.3）提醒：**报告写版本号要以 `Directory.Packages.props` 现值为准**，不要沿用某次提交说明里的数字。
- #10498 是安全加固：限制 MCP 响应读取大小，属运行时防护，不改公共 API。

**以后再同步上游时**：按本章格式追加新批次（提交范围 + 性质 + 文档影响），保持报告与代码一致。

---

## 30. 易误解点备注（别踩坑）

> 读文档 / 写代码时最容易想错的 **30** 个点。先扫一遍，能省很多调试时间。每条给「你以为 → 实际 → 详见」。

| # | 你以为 | 实际 | 详见 |
|---|---|---|---|
| 1 | RunAsync = 调一次模型 | 内部工具循环可能调模型**多轮** | 3.2 |
| 2 | 不传 session 就没记忆 / 或会自动记住上次 | 不传 = **新建临时 session**，本轮结束即丢；多轮必须传同一个 | 2.3 / 5 |
| 3 | AgentResponse.Text 是全部内容 | Text 只拼**文本**；工具调用/结果/审批请求在 **Messages** 里 | 3.5 |
| 4 | Agent 中间件能看到聊天历史 | 只看到**本轮输入**；历史在 ChatClientAgent 内部才加载 | 4.9 |
| 5 | 中间件 Post 脱敏会连历史一起改 | 历史**已先存**；Post 只改给调用者的那份 | 4.9 |
| 6 | Provider 注入的消息不进历史 | **默认进**（带来源戳），可用过滤器排除 | 4.9 / 5.2 |
| 7 | 先注册的中间件 Post 也先执行 | Pre 先注册先执行；**Post 反序冒泡** | 4.8 |
| 8 | 函数中间件改 context.Result | 工具结果靠**返回值**传递 | 4.3 |
| 9 | FICC.AdditionalTools 也过函数中间件 | **不过**回调，别用它做安全校验 | 4.3 |
| 10 | AllowMultipleToolCalls = 并行执行工具 | 它只让模型**一次回多个调用**；并行执行是 AllowConcurrentInvocation | 6.2 |
| 11 | UseProvidedChatClientAsIs 只是"少加中间件" | 会连 **FICC 一起关掉** → 工具不再自动执行 | 4.4 |
| 12 | Provider 实例字段能存会话状态 | 必须存 **session.StateBag**（一个 Provider 服务多个会话） | 5.1 |
| 13 | Compaction 会修改聊天历史 | 只改**本次请求视图**；ChatReducer 才真正削历史 | 18 |
| 14 | 审批 = 线程阻塞在那等 | 本次 Run **结束/存档**，材料到了再恢复 | 6.3 / 20.7 |
| 15 | checkpoint = 聊天记录 | 是**流程快照**；聊天历史另存 | 28.10 |
| 16 | A2A 断线重连 = 断点续传 | 是**重放**同一任务流（先快照后更新） | 15.3 |
| 17 | AsAIAgent(tools:) 覆盖默认工具 | 是**并集**。⚠️ 机制分两处：请求级工具并集发生在 `ChatClientAgent.cs:672-695`（RunAsync 时 concatenate，`ChatClientAgentRunOptions.cs:54` 明写 "unioned"）；`IChatClient.AsAIAgent(tools:)` 工厂只是赋值；Foundry 持久 Agent 的 `AsAIAgent(tools:)` 才有 in-proc tools 合并（`AIProjectClientExtensions.cs:363-364`） | 6.7 |
| 18 | 请求的 Instructions 覆盖默认人设 | 是**拼接** | 3.1 |
| 19 | 装上 OTel 就有遥测数据 | sourceName 必须与 TracerProvider 的 **AddSource 一致** | 12 |
| 20 | checkpoint 恢复时可以随便改图 | **拓扑与执行器 Id 必须一致**，否则对不上号 | 20.6 |
| 21 | ForwardMessage<T> 的 T 是函数参数 / 类型不匹配会报错 | T 是**消息类型**；不匹配=解包 null→**沉默跳过**，不报错 | 20.1 深入 |
| 22 | 多条 ForwardMessage 互斥只走一条 | 各边**独立**过滤，匹配几条走几条；**AddSwitch 才是首个匹配单选** | 20.1 深入 |
| 23 | WatchStreamAsync 是跑完才给结果 | **边跑边推送**事件；RequestInfo 时暂停等你回信 | 20.1 事件循环 |
| 24 | WorkflowOutputEvent 只跳一次 | 可**多次**（多输出节点/中间输出） | 20.1 事件循环 |
| 25 | switch 里父类 case 不影响子类 | 父类 case 写前面会**吞掉**子类事件；子类 case 须放前面 | 20.1 事件循环 |
| 26 | HandleAsync return 只送下一站 | 默认**既 SendMessage 又 YieldOutput**；手动 send 再 return 会送两次 | 20.1 两API |
| 27 | YieldOutputAsync = 结束流程 | 结束靠消息/请求 **drain**；yield 只报结果，中间节点也能 yield | 20.1 两API |
| 28 | 任何执行器 yield 都跳输出事件 | 须在 **WithOutputFrom 名单**里才跳 WorkflowOutputEvent | 20.1 两API |
| 29 | RunStreamingAsync 直接返回事件/结果 | 返回 **StreamingRun 句柄**；事件靠 WatchStreamAsync 读 | 20.1 句柄 |
| 30 | await using 可省 / WatchStream 可重读 | 省了泄漏资源/锁；WatchStream 是 **live 流**不可重读 | 20.1 句柄 |

---

*报告完成时间：2026-12-02*
*基于 dotnet/ 源码精读与示例验证；API 核对至 main 分支提交 `2b97ed509`（已同步上游破坏性变更：Shell 工作目录选项、Copilot 包改名+Permissions.OnRequest 挂点迁移、A2A Card 地址校验、Azure.AI.Projects 3.0.0 GA 的 GetResponsesClient 改名、**Foundry Hosting 包拆分 #10494**）。2026-12-03 全文按源码逐章复核修正（1 高危+12 中危+24 低危），详见第 29 章变更日志。*
