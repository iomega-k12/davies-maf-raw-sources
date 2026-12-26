#:package Microsoft.Agents.AI.OpenAI@1.29.0
#:property PublishAot=false
#:property NoWarn=$(NoWarn);OPENAI001

// Function middleware wraps each TOOL CALL. It can log the call, change it, or stop it.
// The rule lives in code, so the model cannot be talked out of it.

using System.ClientModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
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

var claims = new Dictionary<string, string>
{
    ["CLM-1001"] = "Motor claim. Status: repair estimate received, waiting for handler review.",
    ["CLM-1002"] = "Property claim. Status: loss adjuster visit booked for 12 January 2027.",
    ["CLM-1003"] = "Travel claim made by a member of staff. Status: under internal review.",
};

var restrictedClaims = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "CLM-1003" };

[Description("Look up the current status of an insurance claim.")]
string GetClaimStatus(
    [Description("The claim number, for example CLM-1001.")] string claimNumber)
{
    Console.WriteLine($"   [tool ran] GetClaimStatus(\"{claimNumber}\")");
    return claims.TryGetValue(claimNumber, out var status)
        ? status
        : $"No claim found with number {claimNumber}.";
}

AIAgent statusAgent = responsesClient.AsAIAgent(
    model: deployment,
    name: "StatusAssistant",
    instructions: "You help insurance claims handlers check claim status. Answer in one or two sentences. "
                + "Use the tool for every status question. "
                + "If access is denied, tell the handler and do not guess.",
    tools: [AIFunctionFactory.Create(GetClaimStatus, "GetClaimStatus")]);

// Order matters, and it is the reverse of file 09: the LAST function middleware added is the outermost.
// The audit log is added last, so it also records the calls that the access check stops.
AIAgent guardedAgent = statusAgent
    .AsBuilder()
    .Use(CheckClaimAccessAsync)
    .Use(AuditToolCallAsync)
    .Build();

string normalQuestion = "What is happening with claim CLM-1002?";
string restrictedQuestion = "What is happening with claim CLM-1003?";

Console.WriteLine("--- Without middleware ---");
await AskAsync(statusAgent, restrictedQuestion);

Console.WriteLine("--- With middleware ---");
await AskAsync(guardedAgent, normalQuestion);
await AskAsync(guardedAgent, restrictedQuestion);

async Task AskAsync(AIAgent agent, string question)
{
    Console.WriteLine($"Handler: {question}");
    Console.WriteLine($"Agent:   {await agent.RunAsync(question)}");
    Console.WriteLine();
}

async ValueTask<object?> AuditToolCallAsync(
    AIAgent agent,
    FunctionInvocationContext context,
    Func<FunctionInvocationContext, CancellationToken, ValueTask<object?>> next,
    CancellationToken cancellationToken)
{
    var timer = Stopwatch.StartNew();
    Console.WriteLine($"   [audit] {context.Function.Name} {JsonSerializer.Serialize(context.Arguments)}");

    object? result = await next(context, cancellationToken);

    Console.WriteLine($"   [audit] finished in {timer.ElapsedMilliseconds} ms: {result}");
    return result;
}

async ValueTask<object?> CheckClaimAccessAsync(
    AIAgent agent,
    FunctionInvocationContext context,
    Func<FunctionInvocationContext, CancellationToken, ValueTask<object?>> next,
    CancellationToken cancellationToken)
{
    if (context.Arguments.TryGetValue("claimNumber", out object? value)
        && restrictedClaims.Contains(value?.ToString() ?? ""))
    {
        // Not calling next means the tool never runs. The model sees this text as the result.
        return "Access denied. This claim is restricted.";
    }

    return await next(context, cancellationToken);
}
