// Copyright (c) Microsoft. All rights reserved.

// ============================================================================
// 示例：Agent_Step01_UsingFunctionToolsWithApprovals —— 需要人工审批的函数工具
// （基于 DashScope 通义千问）
// ============================================================================
//
// 【本示例的作用】
//   演示“人在回路（human-in-the-loop）”的工具调用：把一个普通函数包装成
//   ApprovalRequiredAIFunction，模型每次想调用它时，都先在控制台询问用户是否批准，
//   用户回复 Y 才真正执行。适合用在“发邮件、删数据、扣款”等有副作用的操作上。
//   同时演示了非流式（RunAsync）与流式（RunStreamingAsync）两种用法。
//   如果把 Agent 部署成服务，可结合 PersistedConversations 示例在等待用户输入期间
//   持久化对话历史。
//
// 【学习点】
//   1. ApprovalRequiredAIFunction：把任意 AIFunction 包装成“需审批”的工具，
//      模型调用时会生成 ToolApprovalRequestContent 而不是直接执行。
//   2. 从 AgentResponse.Messages 里收集 ToolApprovalRequestContent，逐个向用户确认。
//   3. functionApprovalRequest.CreateResponse(bool) 生成用户审批结果消息，
//      再通过 RunAsync(userInputResponses, session) 把审批结果回传给 Agent。
//   4. 循环处理，直到没有新的审批请求为止。
//
// 【运行前准备】
//   $env:DASHSCOPE_API_KEY="<你的通义千问 API 密钥>"
//   $env:DASHSCOPE_MODEL_NAME="qwen-plus"   # 可选
//   dotnet run
//
// 【ASCII 流程图】
//
//   用户: "阿姆斯特丹天气怎么样？"
//              │
//              ▼
//   ┌────────────────────────────────────────┐
//   │  AIAgent (DashScope / qwen-plus)        │
//   │  Tools: [ GetWeather (需审批) ]          │
//   └──────────────────┬─────────────────────┘
//                      │ 模型想调用 GetWeather
//                      ▼
//   ┌────────────────────────────────────────┐
//   │  返回 ToolApprovalRequestContent        │
//   │  控制台提示: "是否批准调用 GetWeather?"  │
//   └──────────────────┬─────────────────────┘
//                      │ 用户输入 Y / n
//                      ▼
//   ┌────────────────────────────────────────┐
//   │  CreateResponse(approved) → 回传 Agent  │
//   │  批准 → 真正执行 GetWeather 并返回结果   │
//   │  拒绝 → 模型据拒接原因重新组织回答       │
//   └──────────────────┬─────────────────────┘
//                      ▼
//                Console 输出最终回答
// ============================================================================

// Function Tools with Approvals — Human-in-the-loop tool execution
//
// This sample demonstrates how to use function tools that require human
// approval before execution. It shows both non-streaming and streaming
// agent interactions using menu-related tools.
// If the agent is hosted in a service, combine this with the Persisted
// Conversations sample to persist chat history while waiting for user input.

using System.ComponentModel;
using Azure.AI.Projects;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using ChatMessage = Microsoft.Extensions.AI.ChatMessage;

var endpoint = Environment.GetEnvironmentVariable("FOUNDRY_PROJECT_ENDPOINT") ?? throw new InvalidOperationException("FOUNDRY_PROJECT_ENDPOINT is not set.");
var deploymentName = Environment.GetEnvironmentVariable("FOUNDRY_MODEL") ?? "gpt-5.4-mini";

// Create a sample function tool that the agent can use.
[Description("Get the weather for a given location.")]
static string GetWeather([Description("The location to get the weather for.")] string location)
    => $"The weather in {location} is cloudy with a high of 15°C.";

// Create the chat client and agent.
// Note that we are wrapping the function tool with ApprovalRequiredAIFunction to require user approval before invoking it.
// WARNING: DefaultAzureCredential is convenient for development but requires careful consideration in production.
// In production, consider using a specific credential (e.g., ManagedIdentityCredential) to avoid
// latency issues, unintended credential probing, and potential security risks from fallback mechanisms.
AIAgent agent = new AIProjectClient(
    new Uri(endpoint),
    new DefaultAzureCredential())
    .AsAIAgent(model: deploymentName, instructions: "You are a helpful assistant", tools: [new ApprovalRequiredAIFunction(AIFunctionFactory.Create(GetWeather))]);

// Call the agent and check if there are any function approval requests to handle.
// For simplicity, we are assuming here that only function approvals are pending.
AgentSession session = await agent.CreateSessionAsync();
AgentResponse response = await agent.RunAsync("What is the weather like in Amsterdam?", session);
List<ToolApprovalRequestContent> approvalRequests = response.Messages.SelectMany(m => m.Contents).OfType<ToolApprovalRequestContent>().ToList();

// For streaming use:
// var updates = await agent.RunStreamingAsync("What is the weather like in Amsterdam?", session).ToListAsync();
// approvalRequests = updates.SelectMany(x => x.Contents).OfType<ToolApprovalRequestContent>().ToList();

while (approvalRequests.Count > 0)
{
    // Ask the user to approve each function call request.
    List<ChatMessage> userInputResponses = approvalRequests
        .ConvertAll(functionApprovalRequest =>
        {
            Console.WriteLine($"The agent would like to invoke the following function, please reply Y to approve: Name {((FunctionCallContent)functionApprovalRequest.ToolCall).Name}");
            bool approved = Console.ReadLine()?.Equals("Y", StringComparison.OrdinalIgnoreCase) ?? false;

            // When rejecting, tell the model not to retry the call.
            return new ChatMessage(ChatRole.User, [approved
                ? functionApprovalRequest.CreateResponse(approved: true)
                : functionApprovalRequest.CreateResponse(approved: false, reason: "The user rejected this tool call. Do not retry it.")]);
        });

    // Pass the user input responses back to the agent for further processing.
    // With the default approval checks, requests left unanswered on the next run are rejected automatically.
    response = await agent.RunAsync(userInputResponses, session);

    approvalRequests = response.Messages.SelectMany(m => m.Contents).OfType<ToolApprovalRequestContent>().ToList();

    // For streaming use:
    // updates = await agent.RunStreamingAsync(userInputResponses, session).ToListAsync();
    // approvalRequests = updates.SelectMany(x => x.Contents).OfType<ToolApprovalRequestContent>().ToList();
}

Console.WriteLine($"\nAgent: {response}");

// For streaming use:
// Console.WriteLine($"\nAgent: {updates.ToAgentResponse()}");
