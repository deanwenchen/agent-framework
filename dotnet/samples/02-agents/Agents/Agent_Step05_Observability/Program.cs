// Copyright (c) Microsoft. All rights reserved.

// ============================================================================
// 示例：Agent_Step05_Observability —— 用 OpenTelemetry 给 Agent 加可观测性
// （基于 DashScope 通义千问）
// ============================================================================
//
// 【本示例的作用】
//   演示如何为 AI Agent 接入 OpenTelemetry 分布式追踪：
//   - 默认把 trace 数据输出到控制台（Console Exporter）；
//   - 若设置了 APPLICATIONINSIGHTS_CONNECTION_STRING，则同时上报到 Azure Application Insights。
//   通过 UseOpenTelemetry 中间件，每次 Agent 运行都会产生一条带 span 的追踪记录，
//   方便排查“模型调用慢、工具调用耗时、多轮对话链路”等问题。
//
// 【学习点】
//   1. Sdk.CreateTracerProviderBuilder() 构建 TracerProvider，AddSource 指定要采集的活动源。
//   2. AddConsoleExporter / AddAzureMonitorTraceExporter：分别输出到控制台和 App Insights。
//   3. AIAgent.AsBuilder().UseOpenTelemetry(sourceName:) 给 Agent 装上 OTel 埋点中间件。
//   4. 同一个 Agent 既可一次性调用（RunAsync），也可流式调用（RunStreamingAsync）。
//
// 【运行前准备】
//   $env:DASHSCOPE_API_KEY="<你的通义千问 API 密钥>"
//   $env:DASHSCOPE_MODEL_NAME="qwen-plus"   # 可选
//   # 可选：上报到 Azure Application Insights
//   $env:APPLICATIONINSIGHTS_CONNECTION_STRING="<你的 App Insights 连接串>"
//   dotnet run
//
// 【ASCII 流程图】
//
//   环境变量: DASHSCOPE_API_KEY / (可选) APPLICATIONINSIGHTS_CONNECTION_STRING
//                         │
//                         ▼
//   ┌──────────────────────────────────────────────┐
//   │  TracerProvider                                │
//   │  ├─ AddSource(<随机 sourceName>)               │
//   │  ├─ AddConsoleExporter()      → 控制台         │
//   │  └─ AddAzureMonitorTraceExporter() (可选)      │
//   └────────────────────┬─────────────────────────┘
//                        ▼
//   ┌──────────────────────────────────────────────┐
//   │  AIAgent (DashScope / qwen-plus)              │
//   │  .AsBuilder().UseOpenTelemetry(sourceName)    │
//   │  .Build()                                     │
//   └────────────────────┬─────────────────────────┘
//                        ▼
//   ┌──────────────────────────────────────────────┐
//   │  RunAsync / RunStreamingAsync                 │
//   │  → 每次运行产生一条带 span 的 trace           │
//   └──────────────────────────────────────────────┘
// ============================================================================

// Agent Observability — OpenTelemetry tracing with Microsoft Foundry
//
// This sample shows how to instrument an AI agent with OpenTelemetry
// for distributed tracing and telemetry logging.

using Azure.AI.Projects;
using Azure.Identity;
using Azure.Monitor.OpenTelemetry.Exporter;
using Microsoft.Agents.AI;
using OpenTelemetry;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

var endpoint = Environment.GetEnvironmentVariable("FOUNDRY_PROJECT_ENDPOINT") ?? throw new InvalidOperationException("FOUNDRY_PROJECT_ENDPOINT is not set.");
var deploymentName = Environment.GetEnvironmentVariable("FOUNDRY_MODEL") ?? "gpt-5.4-mini";
var applicationInsightsConnectionString = Environment.GetEnvironmentVariable("APPLICATIONINSIGHTS_CONNECTION_STRING");

// Create TracerProvider with console exporter
// This will output the telemetry data to the console.
string sourceName = Guid.NewGuid().ToString("N");
var tracerProviderBuilder = Sdk.CreateTracerProviderBuilder()
    .ConfigureResource(resource => resource.AddAttributes([new("microsoft.agent-framework", "True")]))
    .AddSource(sourceName)
    .AddConsoleExporter();
if (!string.IsNullOrWhiteSpace(applicationInsightsConnectionString))
{
    tracerProviderBuilder.AddAzureMonitorTraceExporter(options => options.ConnectionString = applicationInsightsConnectionString);
}
using var tracerProvider = tracerProviderBuilder.Build();

// Create the agent, and enable OpenTelemetry instrumentation.
// WARNING: DefaultAzureCredential is convenient for development but requires careful consideration in production.
// In production, consider using a specific credential (e.g., ManagedIdentityCredential) to avoid
// latency issues, unintended credential probing, and potential security risks from fallback mechanisms.
AIAgent agent = new AIProjectClient(new Uri(endpoint), new DefaultAzureCredential())
    .AsAIAgent(model: deploymentName, instructions: "You are good at telling jokes.", name: "Joker")
    .AsBuilder()
    .UseOpenTelemetry(sourceName: sourceName)
    .Build();

// Invoke the agent and output the text result.
Console.WriteLine(await agent.RunAsync("Tell me a joke about a pirate."));

// Invoke the agent with streaming support.
await foreach (var update in agent.RunStreamingAsync("Tell me a joke about a pirate."))
{
    Console.WriteLine(update);
}
