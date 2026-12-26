#:package Microsoft.Agents.AI.OpenAI@1.29.0
#:property PublishAot=false
#:property NoWarn=$(NoWarn);OPENAI001

// Some tools should not run until a person says yes. The agent asks, the handler decides.
// Run it twice and answer y, then n, to see both paths.

using System.ClientModel;
using System.ComponentModel;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OpenAI;
using OpenAI.Responses;

string endpoint = Environment.GetEnvironmentVariable("AZURE_OPENAI_ENDPOINT")
    ?? throw new InvalidOperationException("Set AZURE_OPENAI_ENDPOINT first.");
string deployment = Environment.GetEnvironmentVariable("AZURE_OPENAI_DEPLOYMENT_NAME")
    ?? throw new InvalidOperationException("Set AZURE_OPENAI_DEPLOYMENT_NAME first.");
string apiKey = Environment.GetEnvironmentVariable("AZURE_OPENAI_API_KEY")
    ?? throw new InvalidOperationException("Set AZURE_OPENAI_API_KEY first.");

var openAIClient = new OpenAIClient(
    new ApiKeyCredential(apiKey),
    new OpenAIClientOptions { Endpoint = new Uri($"{endpoint.TrimEnd('/')}/openai/v1/") });

ResponsesClient responsesClient = openAIClient.GetResponsesClient();

[Description("Look up the current status of an insurance claim.")]
string GetClaimStatus(
    [Description("The claim number, for example CLM-1001.")] string claimNumber)
{
    Console.WriteLine($"   [tool ran] GetClaimStatus(\"{claimNumber}\")");
    return claimNumber == "CLM-1001"
        ? "Motor claim. Status: repair estimate of GBP 850 accepted, payment not yet made."
        : $"No claim found with number {claimNumber}.";
}

[Description("Pay a repairer for an insurance claim.")]
string PayRepairer(
    [Description("The claim number, for example CLM-1001.")] string claimNumber,
    [Description("The amount to pay in GBP.")] decimal amount)
{
    // Demo only: no money moves.
    Console.WriteLine($"   [tool ran] PayRepairer(\"{claimNumber}\", {amount})");
    return $"Payment of GBP {amount} made for {claimNumber}.";
}

AIAgent paymentAgent = responsesClient.AsAIAgent(
    model: deployment,
    name: "PaymentAssistant",
    instructions: "You help insurance claims handlers check claims and pay repairers. "
                + "Answer in one or two sentences. Use the tools and never invent a result. "
                + "When asked to pay, call the payment tool straight away; the system asks for approval. "
                + "If a payment is rejected, say it was not made and do not try again.",
    tools:
    [
        AIFunctionFactory.Create(GetClaimStatus, "GetClaimStatus"),
        new ApprovalRequiredAIFunction(AIFunctionFactory.Create(PayRepairer, "PayRepairer")),
    ]);

// The session links the approval answer to the request that is waiting for it.
AgentSession session = await paymentAgent.CreateSessionAsync();

string[] requests =
[
    "What is the status of claim CLM-1001?",
    "Please pay the repairer GBP 850 for claim CLM-1001.",
];

foreach (string request in requests)
{
    Console.WriteLine($"Handler: {request}");
    AgentResponse response = await paymentAgent.RunAsync(request, session);

    // The run stops and returns when a tool needs approval. Answer, then run again to continue.
    while (GetApprovalRequests(response) is { Count: > 0 } approvals)
    {
        List<AIContent> answers = [];
        foreach (ToolApprovalRequestContent approval in approvals)
        {
            answers.Add(approval.CreateResponse(AskHandler(approval)));
        }

        response = await paymentAgent.RunAsync(new ChatMessage(ChatRole.User, answers), session);
    }

    Console.WriteLine($"Agent:   {response.Text}");
    Console.WriteLine();
}

static List<ToolApprovalRequestContent> GetApprovalRequests(AgentResponse response) =>
    response.Messages.SelectMany(m => m.Contents).OfType<ToolApprovalRequestContent>().ToList();

static bool AskHandler(ToolApprovalRequestContent approval)
{
    // Show the real arguments, so the handler approves what will run and not the model's description.
    string details = approval.ToolCall is FunctionCallContent call
        ? $"{call.Name}({string.Join(", ", call.Arguments?.Select(a => $"{a.Key}: {a.Value}") ?? [])})"
        : approval.ToolCall.ToString() ?? "unknown tool";

    Console.Write($"   [approval needed] {details}. Approve? (y/n): ");

    // Anything except a clear yes is a no.
    return Console.ReadLine()?.Trim().ToLowerInvariant() is "y" or "yes";
}
