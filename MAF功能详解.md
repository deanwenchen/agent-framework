# Microsoft Agent Framework (MAF) 完整功能清单

> 基于源码和示例的详细功能分析
> 
> 最后更新：2026-12-01

---

## 📋 目录

1. [Agent 核心功能](#1-agent-核心功能)
2. [工具系统](#2-工具系统)
3. [MCP 协议](#3-mcp-协议)
4. [MCP Skills 系统](#4-mcp-skills-系统)
5. [A2A 协议](#5-a2a-协议)
6. [记忆系统](#6-记忆系统)
7. [RAG 系统](#7-rag-系统)
8. [工作流编排](#8-工作流编排)
9. [Harness 框架](#9-harness-框架)
10. [托管部署](#10-托管部署)
11. [可观测性](#11-可观测性)
12. [DevUI 调试](#12-devui-调试)
13. [AG-UI 协议](#13-ag-ui-协议)
14. [评估测试](#14-评估测试)

---

## 1. Agent 核心功能

### 1.1 AIAgent 基类

```
功能点:
├── RunAsync(message, session)           - 同步执行，返回完整响应
├── RunStreamingAsync(message, session)  - 流式执行，逐块返回
├── CreateSessionAsync()                 - 创建会话
├── WithAIContext(provider)              - 添加上下文提供者
├── Use(middleware)                      - 添加中间件
├── UseHook(hook)                        - 添加钩子
└── GetService<T>()                      - 获取服务
```

**源码位置**: `dotnet/src/Microsoft.Agents.AI.Abstractions/`

---

### 1.2 ChatClientAgent

```
功能点:
├── ChatClientAgentOptions
│   ├── Instructions                       - 系统指令
│   ├── Tools                              - 工具列表
│   ├── AIContextProviders                 - 上下文提供者列表
│   ├── AllowMultipleToolCalls             - 允许多工具调用
│   ├── RequirePerServiceCallChatHistoryPersistence - 每次服务调用后持久化
│   └── ResponseFormat                     - 响应格式（JSON Schema）
│
├── ChatClientAgentRunOptions
│   ├── AdditionalProperties               - 额外属性
│   └── ContinuationToken                  - 续传令牌
│
└── ChatClientAgentSession
    ├── Serialize()                        - 序列化会话
    └── Deserialize()                      - 反序列化会话
```

**源码位置**: `dotnet/src/Microsoft.Agents.AI/ChatClient/ChatClientAgent.cs`

---

### 1.3 AgentSession 会话管理

```
功能点:
├── 状态管理
│   ├── State                              - 会话状态字典
│   └── Messages                           - 消息历史
│
├── 序列化
│   ├── Serialize()                        - 序列化为 JSON
│   └── Deserialize(json)                  - 从 JSON 恢复
│
└── 路由状态
    └── RoutingState                       - 多模型路由状态
```

**示例**: `dotnet/samples/01-get-started/03_multi_turn/`

---

### 1.4 结构化输出

```
功能点:
├── ResponseFormat
│   ├── ForJsonSchema<T>()                 - JSON Schema 格式
│   └── CreateJsonSchema(type)             - 动态类型
│
├── RunAsync<T>()                          - 泛型方法直接返回类型化对象
│
├── 流式结构化输出
│   └── 组装流式内容后反序列化
│
└── StructuredOutput Middleware            - 为不支持的模型添加结构化输出
```

**示例**: `dotnet/samples/02-agents/Agents/Agent_Step02_StructuredOutput/`

---

### 1.5 多模态支持

```
功能点:
├── 图像输入
│   ├── UriContent                         - URI 引用图像
│   ├── ImageContent                       - 内联图像
│   └── ResponseImageDetailLevel           - 图像细节级别
│
├── 图像生成
│   └── 支持图像生成的模型
│
└── 多模态消息
    └── ChatMessage 包含多种 AIContent
```

**示例**: `dotnet/samples/02-agents/Agents/Agent_Step08_UsingImages/`

---

### 1.6 上下文压缩 (Compaction)

```
功能点:
├── CompactionProvider                     - 上下文压缩提供者
│
├── CompactionStrategy                     - 压缩策略接口
│   ├── ChatReducerCompactionStrategy      - 聊天缩减策略
│   ├── ToolResultCompactionStrategy       - 工具结果压缩
│   ├── SummarizationCompactionStrategy    - LLM 摘要压缩
│   ├── SlidingWindowCompactionStrategy    - 滑动窗口
│   └── TruncationCompactionStrategy       - 截断策略
│
├── PipelineCompactionStrategy             - 管道压缩（链式策略）
│
├── CompactionTriggers                     - 触发器
│   ├── MessagesExceed(count)              - 消息数超过
│   ├── TokensExceed(count)                - Token 数超过
│   ├── TurnsExceed(count)                 - 轮次超过
│   ├── GroupsExceed(count)                - 分组超过
│   └── HasToolCalls()                     - 有工具调用
│
└── CompactionGroupKind                    - 分组类型
    ├── User                               - 用户消息组
    ├── Assistant                          - 助手消息组
    └── Tool                               - 工具调用组
```

**源码位置**: `dotnet/src/Microsoft.Agents.AI/Compaction/`

**示例**: `dotnet/samples/02-agents/Agents/Agent_Step18_CompactionPipeline/`

---

### 1.7 后台响应 (Background Responses)

```
功能点:
├── 轮询完成
│   └── 启动后台操作，返回续传令牌
│
├── 流式中断恢复
│   └── 从中断点恢复流式响应
│
├── 工具调用支持
│   └── 后台执行期间可调用工具
│
└── 状态持久化
    └── 线程和令牌可持久化
```

**示例**: 
- `Agent_Step10_BackgroundResponsesWithToolsAndPersistence/`
- `Agent_Step14_BackgroundResponses/`

---

### 1.8 中间件系统

```
功能点:
├── Chat Client 中间件
│   ├── ChatClientBuilder.Use(middleware)  - 全局中间件
│   └── PerRequestMiddleware               - 每请求中间件
│
├── Agent Run 中间件
│   ├── 前置处理（guardrails）
│   ├── 后置处理
│   └── PII 过滤
│
├── Function Invocation 中间件
│   ├── 日志记录
│   ├── 结果覆盖
│   └── 审批流程
│
├── MessageAIContextProvider 中间件
│   └── 注入额外上下文消息
│
└── AIContextProvider 中间件
    ├── 丰富消息
    ├── 丰富工具
    └── 丰富指令
```

**示例**: `dotnet/samples/02-agents/Agents/Agent_Step11_Middleware/`

---

### 1.9 深度研究 (Deep Research)

```
功能点:
├── Deep Research Tool                     - 深度研究工具
├── Bing Grounding                         - Bing 搜索接地
├── o3-deep-research 模型集成
└── 综合研究报告生成
```

**示例**: `dotnet/samples/02-agents/Agents/Agent_Step15_DeepResearch/`

---

### 1.10 多模型路由 (Multi-Model Routing)

```
功能点:
├── RoutePersistingRoutingChatClient       - 路由持久化客户端
│   ├── AddRoute(name, client)             - 添加路由
│   ├── RemoveRoute(name)                  - 移除路由
│   └── DefaultRoute                       - 默认路由
│
├── 路由状态持久化
│   └── 路由选择保存在会话状态
│
└── 会话历史共享
    └── 切换路由保留完整历史
```

**源码**: `dotnet/src/Microsoft.Agents.AI/ChatClient/RoutePersistingRoutingChatClient.cs`

**示例**: `dotnet/samples/02-agents/Agents/Agent_Step24_MultiModelRouting/`

---

### 1.11 动态函数工具 (Dynamic Function Tools)

```
功能点:
├── 运行时扩展工具集
│   └── FunctionInvokingChatClient.CurrentContext
│
├── 动态添加工具
│   └── ChatOptions.Tools.Add(tool)
│
├── 工具目录
│   └── 关键词匹配添加工具
│
└── 函数调用循环
    └── 新工具在下次迭代生效
```

**示例**: `dotnet/samples/02-agents/Agents/Agent_Step20_DynamicFunctionTools/`

---

## 2. 工具系统

### 2.1 AIFunction 函数工具

```
功能点:
├── AIFunctionFactory.Create(method)       - 从方法创建
├── Description 属性                        - 工具描述
├── 参数 Description                        - 参数描述
├── 复杂参数类型
│   ├── 基本类型
│   ├── 枚举
│   └── 嵌套对象
└── 异步方法支持
```

**示例**: `dotnet/samples/01-get-started/02_add_tools/`

---

### 2.2 工具审批 (Approval Required)

```
功能点:
├── ApprovalRequiredAIFunction             - 审批包装器
│
├── ApprovalRequirement                    - 审批要求
│   ├── 函数级审批
│   └── 参数级审批
│
├── ApprovalResponseBindingChatClient      - 审批响应绑定
│
├── ToolApprovalRequestContent             - 审批请求内容
│
├── CreateResponse(approved)               - 创建审批响应
│
└── 工具审批中间件
```

**示例**: `dotnet/samples/02-agents/Agents/Agent_Step01_UsingFunctionToolsWithApprovals/`

---

### 2.3 Shell 工具

```
功能点:
├── LocalShellExecutor                     - 本地 Shell 执行器
│   ├── AllowedCommands                    - 允许的命令列表
│   ├── WorkingDirectory                   - 工作目录
│   └── Timeout                            - 超时设置
│
├── DockerShellExecutor                    - Docker Shell 执行器
│   └── 容器化执行
│
└── ShellPathValidation                    - 路径验证
```

**源码**: `dotnet/src/Microsoft.Agents.AI.Tools.Shell/`

**示例**: `dotnet/samples/02-agents/Agents/Agent_Step21_ShellWithEnvironment/`

---

### 2.4 CodeAct 代码执行

```
功能点:
├── LocalCodeActAgent                      - 本地代码执行 Agent
│   ├── 生成代码
│   ├── 执行代码
│   └── 返回结果
│
├── 支持语言
│   ├── Python
│   └── 其他（可扩展）
│
└── 沙箱执行
```

**源码**: `dotnet/src/Microsoft.Agents.AI.LocalCodeAct/`

**示例**: `dotnet/samples/02-agents/AgentWithCodeAct/`

---

### 2.5 动态工具加载

```
功能点:
├── 运行时决定工具集
│   └── 根据用户权限/上下文
│
├── 条件工具注册
│   └── if (user.IsAdmin) AddTool(...)
│
└── 工具集切换
    └── 不同模式使用不同工具
```

---

## 3. MCP 协议

### 3.1 MCP 客户端

```
功能点:
├── McpClient.ConnectAsync(url)            - 连接服务器
│
├── ListToolsAsync()                       - 列出工具
├── CallToolAsync(name, args)              - 调用工具
│
├── ListResourcesAsync()                   - 列出资源
├── ReadResourceAsync(uri)                 - 读取资源
│
├── AsAIFunctions()                        - 转换为 AI 函数
│
└── 认证
    ├── ApiKeyAuthentication               - API Key
    ├── OAuthAuthentication                - OAuth
    └── CustomAuthentication               - 自定义
```

**源码**: `dotnet/src/Microsoft.Agents.AI.Mcp/`

**示例**: `dotnet/samples/02-agents/ModelContextProtocol/`

---

### 3.2 MCP 服务器

```
功能点:
├── MapMcpServer(agent)                    - 暴露为 MCP 服务
├── 工具暴露
├── 资源暴露
└── Agent 作为 MCP 工具
```

**示例**: `dotnet/samples/02-agents/Agents/Agent_Step07_AsMcpTool/`

---

### 3.3 MCP 长时任务

```
功能点:
├── CallToolWithTaskSupportAsync           - 带任务支持的工具调用
├── 自动轮询
├── 续传令牌
└── 超时处理
```

**示例**: `Agent_MCP_LongRunningTask_Client/`

---

### 3.4 MCP 认证

```
功能点:
├── Per-Run 认证头
│   └── 每次运行刷新认证
│
├── HttpClient Handler
│   └── AsyncLocal 作用域
│
└── 受保护的 MCP 服务器
```

**示例**: `Agent_MCP_Server_Auth/`、`Agent_MCP_PerRun_AuthHeaders/`

---

## 4. MCP Skills 系统

### 4.1 AgentMcpSkill

```
功能点:
├── Frontmatter                            - 前置元数据
│   ├── Name                               - 技能名称
│   ├── Description                        - 技能描述
│   ├── License                            - 许可证
│   ├── Compatibility                      - 兼容性
│   └── Metadata                           - 自定义元数据
│
├── Resources                              - 资源
│   ├── SKILL.md                           - 主文档
│   ├── references/                        - 参考资源
│   └── manifest                           - 资源清单
│
├── GetInstructionsAsync()                 - 获取使用指南
├── GetResourceAsync(name)                 - 获取资源
│
├── NeedsRefresh                           - 是否需要刷新
│
└── 缓存
    ├── 资源缓存
    ├── TTL 管理
    └── SHA256 校验
```

**源码**: `dotnet/src/Microsoft.Agents.AI.Mcp/Skills/AgentMcpSkill.cs`

---

### 4.2 AgentMcpSkillsSource

```
功能点:
├── GetSkillsAsync(ct)                     - 获取技能列表
│
├── 技能发现
│   ├── skills/list                        - 列出技能
│   └── skills/get                         - 获取单个技能
│
├── 分页支持
│   └── cursor 分页
│
└── 刷新机制
    ├── 自动刷新过期技能
    └── 手动标记刷新
```

**源码**: `dotnet/src/Microsoft.Agents.AI.Mcp/Skills/AgentMcpSkillsSource.cs`

---

### 4.3 McpSkillsCatalog

```
功能点:
├── 技能目录缓存
│   ├── 缓存技能列表
│   └── TTL 过期管理
│
├── 限制配置
│   ├── MaxPageCount (默认 10)             - 最大页数
│   ├── MaxSkillCount (默认 100)           - 最大技能数
│   ├── ResourceMaxCount (默认 512)        - 最大资源数
│   └── MaxResourceSizeBytes (默认 16MB)   - 最大资源大小
│
├── 并发控制
│   └── 单线程刷新
│
└── 错误处理
    └── 刷新失败保留旧列表
```

**源码**: `dotnet/src/Microsoft.Agents.AI.Mcp/Skills/McpSkillsCatalog.cs`

---

### 4.4 AgentMcpSkillsSourceOptions

```
功能点:
├── DefaultTimeToLive                      - 默认缓存时间
├── MaxSkillCount                          - 最大技能数
├── MaxPageCount                           - 最大页数
├── ResourceMaxCount                       - 最大资源数
├── MaxResourceSizeBytes                   - 最大资源大小
├── TtlResolver                            - TTL 解析器
├── CacheIsolationKeySelector              - 缓存隔离键
└── Logger                                 - 日志记录器
```

**源码**: `dotnet/src/Microsoft.Agents.AI.Mcp/Skills/AgentMcpSkillsSourceOptions.cs`

---

### 4.5 动态加载 Skills

```
功能点:
├── AgentSkillsProviderBuilder             - 构建器
│   └── WithMcpSkills(client)              - 添加 MCP 技能
│
├── 多服务器聚合
│   └── 多个 WithMcpSkills 调用
│
├── 运行时过滤
│   └── 根据权限/上下文过滤
│
└── 自动发现
    └── Agent 自动选择合适技能
```

---

### 4.6 Skill 资源管理

```
功能点:
├── 资源类型
│   ├── Manifest Resources                 - 清单资源（有列表）
│   └── Dynamic Resources                  - 动态资源（无列表）
│
├── 资源验证
│   ├── SHA256 校验和
│   ├── 大小检查
│   └── URI 安全检查
│
├── 资源缓存
│   ├── TTL 过期
│   └── 校验失败刷新
│
└── 资源读取
    └── 目录限制（不能超出技能目录）
```

---

### 4.7 缓存作用域

```
功能点:
├── CacheScope.Public                      - 公共缓存
├── CacheScope.Private                     - 私有缓存
│   └── 需要 CacheIsolationKey
│
└── 缓存分区
    └── 不同用户不同缓存
```

---

## 5. A2A 协议

### 5.1 A2AAgent

```
功能点:
├── GetAgentCardAsync()                    - 获取 Agent Card
├── RunAsync(message)                      - 运行
├── RunStreamingAsync(message)             - 流式运行
│
├── 协议选择
│   ├── HTTP+JSON                          - 默认
│   ├── JSON-RPC
│   └── gRPC
│
└── 续传令牌
    └── ContinuationToken
```

**源码**: `dotnet/src/Microsoft.Agents.AI.A2A/A2AAgent.cs`

---

### 5.2 A2A 服务器

```
功能点:
├── MapA2AServer(agent)                    - 暴露为 A2A 服务
│
├── Agent Card 发布
│   ├── Name
│   ├── Description
│   ├── Skills
│   └── Endpoints
│
└── 任务管理
    ├── 创建任务
    ├── 查询状态
    └── 获取结果
```

---

### 5.3 A2A 作为工具

```
功能点:
├── AsAIAgent()                            - Card 转 Agent
├── AsAIFunction()                         - Agent 转单工具
├── AsAIFunctions()                        - Skills 转多工具
│
├── 技能元数据
│   ├── 名称
│   ├── 描述
│   ├── 标签
│   ├── 示例
│   └── 支持的模式
│
└── 工具注册
    └── 主 Agent 调用远程 Agent
```

**示例**: 
- `A2AAgent_AsFunctionTool/`
- `A2AAgent_Skills/`

---

### 5.4 A2A 长时任务

```
功能点:
├── SubmitTaskAsync(request)               - 提交任务
├── GetTaskStatusAsync(taskId)             - 查询状态
├── 轮询模式
│   └── 定期检查直到完成
│
└── 续传令牌
    └── 中断后恢复
```

**示例**: `A2AAgent_PollingForTaskCompletion/`

---

### 5.5 A2A 流重连

```
功能点:
├── 捕获续传令牌
│   └── 从流中获取
│
├── 中断恢复
│   └── ResumeStreamingAsync(token)
│
└── 网络中断处理
```

**示例**: `A2AAgent_StreamReconnection/`

---

### 5.6 A2A 日志

```
功能点:
├── 协议诊断日志
│   └── A2A 通信详情
│
├── Agent 运行日志
│   └── LoggingAgent 包装
│
└── 日志级别配置
```

**示例**: `A2AAgent_Logging/`

---

## 6. 记忆系统

### 6.1 ChatHistoryMemoryProvider

```
功能点:
├── 聊天历史存储
│   ├── 内存存储
│   └── 会话状态
│
├── ChatHistoryMemoryProviderOptions
│   └── Scope                              - 作用域
│
└── 跨会话检索
```

**源码**: `dotnet/src/Microsoft.Agents.AI/Memory/ChatHistoryMemoryProvider.cs`

**示例**: `AgentWithMemory_Step01_ChatHistoryMemory/`

---

### 6.2 BoundedChatHistoryProvider

```
功能点:
├── 有界窗口
│   └── 保留最近 N 条消息
│
├── 向量存储溢出
│   └── 旧消息存入向量库
│
├── TruncatingChatReducer                  - 截断缩减器
│
└── 语义搜索
    └── 检索相关旧消息
```

**示例**: `AgentWithMemory_Step05_BoundedChatHistory/`

---

### 6.3 Mem0MemoryProvider

```
功能点:
├── 语义记忆
│   └── Mem0 云服务
│
├── 自动提取
│   └── 从对话提取记忆
│
└── 相关检索
    └── 语义相似度匹配
```

**示例**: `AgentWithMemory_Step02_MemoryUsingMem0/`

---

### 6.4 ValkeyMemoryProvider

```
功能点:
├── ValkeyChatHistoryProvider              - Redis/Valkey 存储
│   ├── 列表存储
│   └── 跨会话持久化
│
├── Amazon Bedrock 集成
│   └── AWS.Bedrock.MEAI 适配器
│
└── 高性能读写
```

**示例**: 
- `AgentWithMemory_Step03_MemoryUsingValkey/`
- `AgentWithMemory_Step03_MemoryUsingValkey_Bedrock/`

---

### 6.5 FoundryMemoryProvider

```
功能点:
├── 托管记忆服务
│   └── Azure Foundry 管理
│
├── 自动创建存储
│
├── 记忆提取
│   └── 自动从对话提取
│
└── 记忆检索
    └── 跨会话召回
```

**示例**: `AgentWithMemory_Step04_MemoryUsingFoundry/`

---

### 6.6 CosmosNoSqlMemoryProvider

```
功能点:
├── CosmosVectorStore                      - 向量存储
├── ChatHistoryMemoryProvider 集成
├── 自动创建数据库/容器
└── 向量相似度检索
```

**示例**: `AgentWithMemory_Step08_MemoryUsingCosmosNoSql/`

---

### 6.7 FileMemoryProvider

```
功能点:
├── 文件存储记忆
│   └── 每个记忆一个文件
│
├── 记忆工具
│   ├── remember                           - 记住
│   ├── recall                             - 回忆
│   └── forget                             - 忘记
│
└── 跨会话持久化
```

**源码**: `dotnet/src/Microsoft.Agents.AI/Harness/FileMemory/`

**示例**: `AgentWithMemory_Step07_FileMemoryProvider/`

---

### 6.8 AgentMemory (Neo4j)

```
功能点:
├── 图数据库记忆
│   └── Neo4j 存储
│
├── 图遍历检索
│
├── 用户偏好学习
│
└── 产品推荐
```

**示例**: `AgentWithMemory_Step06_MemoryUsingAgentMemory/`

---

### 6.9 Mem0Sharp

```
功能点:
├── .NET 独立记忆库
│
├── 存储后端
│   ├── 内存
│   ├── PostgreSQL + pgvector
│   ├── SQLite
│   ├── Qdrant
│   └── 自定义
│
└── 跨会话记忆
```

**示例**: `AgentWithMemory_Step09_MemoryUsingMem0Sharp/`

---

## 7. RAG 系统

### 7.1 BasicTextRAG

```
功能点:
├── 文本检索
├── 简单匹配
└── 上下文注入
```

**示例**: `AgentWithRAG_Step01_BasicTextRAG/`

---

### 7.2 VectorStoreRAG

```
功能点:
├── 向量存储
├── 语义检索
└── 相似度排序
```

**示例**: `AgentWithRAG_Step02_CustomVectorStoreRAG/`

---

### 7.3 FoundryServiceRAG

```
功能点:
├── Azure AI Search 集成
├── 托管搜索服务
└── 企业级检索
```

**示例**: `AgentWithRAG_Step04_FoundryServiceRAG/`

---

### 7.4 Neo4jGraphRAG

```
功能点:
├── 知识图谱
├── 图遍历查询
└── 关系推理
```

**示例**: `AgentWithRAG_Step05_Neo4jGraphRAG/`

---

## 8. 工作流编排

### 8.1 基础工作流

```
功能点:
├── WorkflowBuilder                        - 构建器
├── Executor<TIn, TOut>                    - 执行器
├── Edge                                   - 边
├── Build<TIn, TOut>()                     - 构建工作流
└── RunAsync(input)                        - 运行
```

**源码**: `dotnet/src/Microsoft.Agents.AI.Workflows/`

---

### 8.2 执行器类型

```
功能点:
├── Executor                               - 基础执行器
├── StatefulExecutor                       - 有状态执行器
├── FunctionExecutor                       - 函数执行器
├── ChatProtocolExecutor                   - 聊天协议执行器
├── AggregatingExecutor                    - 聚合执行器
├── ChatForwardingExecutor                 - 聊天转发执行器
└── IResettableExecutor                    - 可重置执行器
```

---

### 8.3 条件边

```
功能点:
├── AddConditionalEdge                     - 条件边
├── 条件表达式
│   ├── 简单条件
│   ├── 多分支
│   └── 多选择
│
└── SwitchBuilder                          - Switch 构建器
```

**示例**: `dotnet/samples/03-workflows/ConditionalEdges/`

---

### 8.4 并发执行

```
功能点:
├── Fan-Out                                - 扇出（并行）
├── Fan-In                                 - 扇入（合并）
├── ConcurrentWorkflowBuilder              - 并发构建器
└── SuperStep                              - 超级步骤
```

**示例**: `dotnet/samples/03-workflows/Concurrent/`

---

### 8.5 循环

```
功能点:
├── 循环边
├── 终止条件
└── 最大迭代安全
```

**示例**: `dotnet/samples/03-workflows/Loop/`

---

### 8.6 子工作流

```
功能点:
├── SubworkflowBinding                     - 子工作流绑定
├── 嵌套工作流
└── 层级组合
```

**示例**: `dotnet/samples/03-workflows/_StartHere/05_SubWorkflows/`

---

### 8.7 检查点

```
功能点:
├── CheckpointManager                      - 检查点管理器
├── CheckpointInfo                         - 检查点信息
├── 存储后端
│   ├── Redis
│   └── 自定义
│
├── 保存/恢复
│   ├── SaveCheckpointAsync
│   └── RestoreFromCheckpointAsync
│
└── 中断恢复
```

**源码**: `dotnet/src/Microsoft.Agents.AI.Workflows/Checkpointing/`

**示例**: `dotnet/samples/03-workflows/Checkpoint/`

---

### 8.8 共享状态

```
功能点:
├── WorkflowSession                        - 工作流会话
├── 状态共享
└── 执行器间通信
```

**示例**: `dotnet/samples/03-workflows/SharedStates/`

---

### 8.9 编排模式

```
功能点:
├── Handoff                                - 交接编排
│   └── HandoffWorkflowBuilder
│
├── Magentic                               - 磁性编排
│   ├── MagenticWorkflowBuilder
│   ├── GroupChatManager                   - 群聊管理
│   └── RoundRobinGroupChatManager
│
└── GroupChat                              - 群聊
    └── GroupChatWorkflowBuilder
```

**示例**: `dotnet/samples/03-workflows/Orchestration/`

---

### 8.10 声明式工作流

```
功能点:
├── DeclarativeWorkflowBuilder             - 声明式构建器
├── YAML 定义
│   ├── steps
│   ├── edges
│   └── conditions
│
├── PowerFx 表达式
│
├── 动作类型
│   ├── Agent Action
│   ├── HTTP Request Action
│   ├── MCP Tool Action
│   ├── Function Tool Action
│   └── Code Generation
│
└── 解释器
```

**源码**: `dotnet/src/Microsoft.Agents.AI.Workflows.Declarative/`

**示例**: `dotnet/samples/03-workflows/Declarative/`

---

### 8.11 人工介入

```
功能点:
├── RequestInfo                            - 请求信息
├── RequestHalt                            - 请求暂停
├── ExternalRequest                        - 外部请求
├── ExternalResponse                       - 外部响应
├── Approval                               - 审批
└── ConfirmInput                           - 确认输入
```

**示例**: `dotnet/samples/03-workflows/HumanInTheLoop/`

---

## 9. Harness 框架

### 9.1 HarnessAgent

```
功能点:
├── 可组合的 AIContextProviders
│
├── TodoProvider                           - 待办管理
│   ├── todos_add
│   ├── todos_complete
│   ├── todos_remove
│   ├── todos_get_remaining
│   └── todos_get_all
│
├── AgentModeProvider                      - 模式管理
│   ├── plan 模式
│   ├── execute 模式
│   ├── mode_get
│   └── mode_set
│
└── BackgroundAgentsProvider               - 后台 Agent
```

**源码**: `dotnet/src/Microsoft.Agents.AI/Harness/`

**示例**: `dotnet/samples/02-agents/Harness/`

---

### 9.2 FileAccessProvider

```
功能点:
├── 文件访问工具
│   ├── 读取文件
│   ├── 写入文件
│   └── 列表目录
│
├── AgentFileStore                         - 文件存储
│
└── CSV 数据处理
```

**示例**: `Harness_Step03_DataProcessing/`

---

### 9.3 LoopAgent

```
功能点:
├── 循环执行
├── LoopEvaluator                          - 循环评估器
│   ├── 完成标记
│   ├── 谓词
│   ├── AI 判断
│   └── 审批感知
│
└── 最大迭代保护
```

**示例**: `Harness_Step05_Loop/`

---

### 9.4 ToolApproval

```
功能点:
├── 工具审批流程
└── 用户确认
```

---

## 10. 托管部署

### 10.1 Foundry Hosting

```
功能点:
├── AddFoundryResponses                    - 添加 Foundry 响应
├── FoundryHostedAgentSource               - Agent 源
│   ├── Singleton 生命周期
│   ├── Scoped 生命周期
│   └── Transient 生命周期
│
├── MapFoundryResponses                    - 映射端点
│
└── ComputerToolItemConverter              - 计算机工具转换
```

**源码**: `dotnet/src/Microsoft.Agents.AI.Foundry.Hosting/`

**示例**: `dotnet/samples/04-hosting/FoundryHostedAgents/`

---

### 10.2 托管场景

```
功能点:
├── Hosted-ChatClientAgent                 - 基础 Agent
├── Hosted-MemoryAgent                     - 带记忆 Agent
├── Hosted-McpTools                        - MCP 工具
├── Hosted-ToolboxMcpSkills                - MCP Skills
├── Hosted-LocalCodeAct                    - 代码执行
├── Hosted-Observability                   - 可观测性
├── Hosted-Steering                        - 引导
├── Hosted-Harness-Research                - Harness 研究
├── Hosted-Workflow-Handoff                - 工作流交接
├── Hosted-Workflow-Resilient              - 弹性工作流
├── Hosted-AzureSearchRag                  - Azure 搜索 RAG
├── Hosted-TextRag                         - 文本 RAG
└── Hosted-AgentSkills                     - Agent Skills
```

---

### 10.3 Azure Functions Hosting

```
功能点:
├── Functions 集成
├── 队列触发
└── 无服务器部署
```

**源码**: `dotnet/src/Microsoft.Agents.AI.Hosting.AzureFunctions/`

---

### 10.4 A2A Hosting

```
功能点:
├── MapA2AServer                           - A2A 服务器
├── AspNetCore 集成
└── A2A 协议托管
```

**源码**: 
- `dotnet/src/Microsoft.Agents.AI.Hosting.A2A/`
- `dotnet/src/Microsoft.Agents.AI.Foundry.Hosting.A2A/`

---

### 10.5 AG-UI Hosting

```
功能点:
├── MapAgentUIProtocol                     - AG-UI 协议
├── AspNetCore 集成
└── 实时 UI 更新
```

**源码**: `dotnet/src/Microsoft.Agents.AI.Hosting.AGUI.AspNetCore/`

---

## 11. 可观测性

### 11.1 OpenTelemetryAgent

```
功能点:
├── 追踪
│   ├── Agent 运行
│   ├── 工具调用
│   └── LLM 调用
│
├── 指标
│   ├── 延迟
│   ├── 错误率
│   └── Token 使用
│
└── 日志
```

**源码**: `dotnet/src/Microsoft.Agents.AI/OpenTelemetryAgent.cs`

**示例**: `dotnet/samples/02-agents/AgentOpenTelemetry/`

---

## 12. DevUI 调试

### 12.1 DevUI 功能

```
功能点:
├── UseDevUI()                             - 启用 DevUI
│
├── 对话查看
│   ├── 消息历史
│   ├── 工具调用
│   └── 错误信息
│
├── 安全控制
│   ├── DevUIAccessControlMiddleware       - 访问控制
│   ├── DevUIAuthFilter                    - 认证过滤
│   └── DevUIRequestValidator              - 请求验证
│
├── 反框架
│   ├── frame-ancestors: none
│   └── X-Frame-Options: DENY
│
└── API
    ├── Entities API
    └── Meta API
```

**源码**: `dotnet/src/Microsoft.Agents.AI.DevUI/`

**示例**: `dotnet/samples/02-agents/DevUI/`

---

## 13. AG-UI 协议

### 13.1 AG-UI 功能

```
功能点:
├── 实时 UI 更新
│   ├── 文本流
│   ├── 工具调用状态
│   └── 进度指示
│
├── 状态管理
│
├── 人工介入
│   └── 审批请求
│
└── 前后端工具
    ├── 后端工具
    └── 前端工具
```

**示例**: `dotnet/samples/02-agents/AGUI/`

---

## 14. 评估测试

### 14.1 评估功能

```
功能点:
├── ExpectedOutputEval                     - 期望输出评估
├── 自定义评估
├── 多模态评估
└── 工作流评估
```

**源码**: `dotnet/src/Microsoft.Agents.AI/Evaluation/`

**示例**: 
- `dotnet/samples/02-agents/Evaluation/`
- `dotnet/samples/03-workflows/Evaluation/`

---

## 附录：示例目录完整清单

```
dotnet/samples/
├── 01-get-started/                        # 入门教程
│   ├── 01_hello_agent
│   ├── 02_add_tools
│   ├── 03_multi_turn
│   ├── 04_memory
│   ├── 05_first_workflow
│   ├── 06_host_your_agent
│   ├── 07_agent_with_di
│   └── 08_web_api_agent
│
├── 02-agents/                             # Agent 深入
│   ├── Agents/                            # 核心 Agent (24 个步骤)
│   ├── AgentProviders/                    # 模型提供商
│   ├── AgentSkills/                       # Agent Skills
│   ├── AgentWithCodeAct/                  # 代码执行
│   ├── AgentWithMemory/                   # 记忆 (9 个步骤)
│   ├── AgentWithRAG/                      # RAG (5 个步骤)
│   ├── A2A/                               # A2A 协议 (8 个示例)
│   ├── AGUI/                              # AG-UI (5 个步骤)
│   ├── ModelContextProtocol/              # MCP
│   ├── Harness/                           # Harness
│   ├── DevUI/                             # DevUI
│   ├── Evaluation/                        # 评估
│   └── AgentOpenTelemetry/                # 可观测性
│
├── 03-workflows/                          # 工作流
│   ├── _StartHere/                        # 入门 (7 个)
│   ├── Agents/                            # Agent 在工作流
│   ├── Checkpoint/                        # 检查点
│   ├── Concurrent/                        # 并发
│   ├── ConditionalEdges/                  # 条件边
│   ├── Declarative/                       # 声明式
│   ├── HumanInTheLoop/                    # 人工介入
│   ├── Loop/                              # 循环
│   ├── Orchestration/                     # 编排模式
│   ├── SharedStates/                      # 共享状态
│   └── Evaluation/                        # 评估
│
├── 04-hosting/                            # 托管
│   ├── FoundryHostedAgents/               # Foundry 托管
│   └── DurableAgents/                     # 持久化 Agent
│
└── 05-end-to-end/                         # 端到端
    ├── A2AClientServer/
    ├── AGUIClientServer/
    ├── AGUIWebChat/
    ├── AgentWebChat/
    └── M365Agent/
```

---

*报告生成时间: 2026-12-01*  
*基于源码和示例分析*

---

## 📌 补充：深入源码发现的额外功能

> 以下是二次检查后发现之前遗漏的功能

---

### S1. 会话持久化 (Session Persistence)

```
功能点:
├── SerializeSessionAsync(session)       - 序列化会话状态
├── DeserializeSessionAsync(json)        - 反序列化恢复会话
│
├── 存储方式
│   ├── 文件系统
│   ├── 数据库
│   └── 任何可序列化存储
│
└── 跨进程恢复
    └── 进程重启后继续对话
```

**示例**: `Agent_Step03_PersistedConversations/`

```csharp
// 序列化
JsonElement serialized = await agent.SerializeSessionAsync(session);
File.WriteAllText("session.json", serialized.ToString());

// 恢复
var loaded = JsonDocument.Parse(File.ReadAllText("session.json")).RootElement;
AgentSession resumed = await agent.DeserializeSessionAsync(loaded);
```

---

### S2. 插件系统 (Plugin System)

```
功能点:
├── Plugin 类
│   ├── 依赖注入支持
│   ├── 多方法组织
│   └── AsAITools() 方法指定暴露的工具
│
├── 服务注入
│   ├── 构造函数注入
│   └── ServiceProvider 传递
│
└── 选择性暴露
    └── 只暴露特定方法为 AI 工具
```

**示例**: `Agent_Step12_Plugins/`

```csharp
// 定义插件类
class AgentPlugin(WeatherProvider weatherProvider)
{
    [Description("获取天气")]
    public string GetWeather(string location) => ...;
    
    // 只暴露这个方法
    public IEnumerable<AIFunction> AsAITools() => [AIFunctionFactory.Create(GetWeather)];
}

// 注册和使用
services.AddSingleton<AgentPlugin>();
var agent = client.AsAIAgent(tools: plugin.AsAITools(), services: serviceProvider);
```

---

### S3. Agent 作为函数工具 (Agent as Function Tool)

```
功能点:
├── AsAIFunction()                         - Agent 转单工具
│
├── 嵌套 Agent
│   ├── 主 Agent 调用子 Agent
│   └── 子 Agent 有独立工具
│
└── 工具组合
    └── 多个 Agent 作为工具
```

**示例**: `Agent_Step09_AsFunctionTool/`

```csharp
// 创建子 Agent
AIAgent weatherAgent = client.AsAIAgent(
    instructions: "你是天气助手",
    tools: [AIFunctionFactory.Create(GetWeather)]);

// 主 Agent 使用子 Agent 作为工具
AIAgent mainAgent = client.AsAIAgent(
    instructions: "你是法语助手",
    tools: [weatherAgent.AsAIFunction()]);  // Agent 变工具
```

---

### S4. 声明式 Agent (Declarative Agent)

```
功能点:
├── YAML 定义 Agent
│   ├── instructions
│   ├── tools
│   ├── model
│   └── 其他配置
│
├── 运行时加载
│   └── 从文件加载 Agent 定义
│
└── 动态配置
    └── 不同 YAML 不同行为
```

**示例**: `DeclarativeAgents/ChatClient/`

```csharp
// 从 YAML 加载 Agent
var yaml = await File.ReadAllTextAsync("agent.yaml");
var agent = DeclarativeAgentLoader.LoadFromYaml(yaml, chatClient);
```

---

### S5. Computer Use (计算机使用)

```
功能点:
├── FoundryAITool.CreateComputerTool()     - 创建计算机工具
│
├── 功能
│   ├── 截图识别
│   ├── 鼠标操作
│   ├── 键盘输入
│   └── 屏幕理解
│
├── 动作批次
│   └── 一次返回多个动作
│
└── 安全机制
    └── 安全检查列表
```

**示例**: `Agent_With_AzureOpenAIResponses_ComputerUse/`

```csharp
// 创建带计算机工具的 Agent
AIAgent agent = projectClient
    .GetProjectOpenAIClient()
    .GetResponsesClient()
    .AsIChatClient(deploymentName)
    .AsAIAgent(
        instructions: "你是计算机自动化助手",
        tools: [FoundryAITool.CreateComputerTool()]);

// Agent 可以操作电脑
await agent.RunAsync("打开浏览器搜索新闻");
```

---

### S6. Durable Agents (持久化 Agent)

```
功能点:
├── Azure Functions 托管
│   ├── 自动持久化
│   └── 中断恢复
│
├── Console Apps
│   └── 本地持久化
│
└── 长时间运行
    └── 跨请求状态保持
```

**示例**: `dotnet/samples/04-hosting/DurableAgents/`

```
DurableAgents/
├── AzureFunctions/
│   └── 01_SingleAgent/
└── ConsoleApps/
    └── 01_SingleAgent/
```

---

### S7. Durable Workflows (持久化工作流)

```
功能点:
├── Azure Functions 托管
├── 检查点自动保存
├── 长时间运行工作流
└── 故障恢复
```

**示例**: `dotnet/samples/04-hosting/DurableWorkflows/`

---

### S8. Azure Functions 托管 (af-hosting)

```
功能点:
├── local_responses                        - 本地 Responses 托管
├── local_responses_workflow               - 本地工作流托管
│
├── Server/Client 分离
│   ├── Server: Agent 服务
│   └── Client: 调用方
│
└── 无服务器部署
```

**示例**: `dotnet/samples/04-hosting/af-hosting/`

---

### S9. 额外上下文 (Additional AI Context)

```
功能点:
├── 注入额外上下文
│   ├── 系统信息
│   ├── 用户信息
│   └── 环境信息
│
├── AIContextProvider 扩展
│
└── 动态上下文
```

**示例**: `Agent_Step17_AdditionalAIContext/`

---

### S10. Chat Reduction (聊天缩减)

```
功能点:
├── IChatReducer 接口
├── 减少消息数量
├── 保留关键信息
└── Token 优化
```

**示例**: `Agent_Step13_ChatReduction/`

---

### S11. 声明式工作流场景

```
功能点:
├── CustomerSupport                        - 客户支持工作流
├── DeepResearch                           - 深度研究工作流（Magentic 模式）
├── Marketing                              - 营销工作流（分析师→作家→编辑）
├── StudentTeacher                         - 师生工作流
├── ExecuteCode                            - 代码执行工作流
├── GenerateCode                           - 代码生成工作流
├── InvokeHttpRequest                      - HTTP 请求工作流
├── InvokeMcpTool                          - MCP 工具工作流
├── InvokeFoundryToolboxMcp                - Foundry Toolbox 工作流
├── ToolApproval                           - 工具审批工作流
├── ConfirmInput                           - 确认输入工作流
├── FileInput                              - 文件输入工作流
├── AotCheckpointing                       - AOT 检查点
└── HostedWorkflow                         - 托管工作流
```

**示例**: `dotnet/samples/03-workflows/Declarative/`

---

### S12. 端到端应用场景

```
功能点:
├── A2AClientServer                        - A2A 客户端/服务器完整示例
├── AGUIClientServer                       - AG-UI 客户端/服务器
├── AGUIWebChat                            - AG-UI Web 聊天
├── AgentWebChat                           - Agent Web 聊天（Aspire）
├── AgentWithPurview                       - 带 Purview 数据治理
├── AspNetAgentAuthorization               - ASP.NET Agent 授权
├── DevUIAspireIntegration                 - DevUI + Aspire 集成
├── Evaluation/*                           - 评估完整示例
│   ├── Evaluation_ConversationSplits
│   ├── Evaluation_FoundryQuality
│   ├── Evaluation_FoundryRubric
│   └── Evaluation_MixedProviders
└── M365Agent                              - Microsoft 365 Agent
```

**示例**: `dotnet/samples/05-end-to-end/`

---

## 📊 完整功能统计

| 类别 | 功能数 | 示例数 |
|---|---|---|
| Agent 核心 | 24+ | 24 个步骤 |
| 模型提供商 | 14+ | 14+ 个示例 |
| 工具系统 | 10+ | - |
| MCP | 10+ | 5+ 个示例 |
| MCP Skills | 15+ | - |
| A2A | 15+ | 8 个示例 |
| 记忆系统 | 10+ | 9 个步骤 |
| RAG | 5+ | 5 个步骤 |
| 工作流 | 30+ | 50+ 个示例 |
| Harness | 10+ | 5+ 个步骤 |
| 托管部署 | 20+ | 20+ 个示例 |
| 端到端 | 10+ | 10+ 个示例 |
| **总计** | **200+** | **258 个项目** |

---

*补充完成时间: 2026-12-01*  
*基于二次源码检查*

