#:package Microsoft.Agents.AI.OpenAI@1.29.0
#:property PublishAot=false
#:property NoWarn=$(NoWarn);OPENAI001

// A context provider can also learn AFTER each run and use what it learned before the next one.
// A session already remembers what was said. This provider remembers a fact your code can use:
// it notes the claim number, then loads the claim record for later questions.

using System.ClientModel;
using System.Text.RegularExpressions;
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
    ["CLM-1003"] = "Travel claim. Status: waiting for the customer's baggage receipts.",
};

string instructions = "You help insurance claims handlers. Answer in one or two sentences. "
                    + "Use only claim details you have been given. If you have none, say so.";
string first = "I am picking up claim CLM-1002 now.";
string followUp = "What is its status?";

AIAgent plainAgent = responsesClient.AsAIAgent(
    model: deployment,
    name: "PlainAssistant",
    instructions: instructions);

Console.WriteLine("--- Session only ---");
AgentSession plainSession = await plainAgent.CreateSessionAsync();
await plainAgent.RunAsync(first, plainSession);
Console.WriteLine(await plainAgent.RunAsync(followUp, plainSession));
Console.WriteLine();

var claimMemory = new ActiveClaimProvider(claims);

AIAgent memoryAgent = responsesClient.AsAIAgent(
    new ChatClientAgentOptions
    {
        Name = "MemoryAssistant",
        ChatOptions = new ChatOptions { Instructions = instructions },
        AIContextProviders = [claimMemory],
    },
    model: deployment);

Console.WriteLine("--- Session and memory provider ---");
AgentSession session = await memoryAgent.CreateSessionAsync();
await memoryAgent.RunAsync(first, session);
Console.WriteLine(await memoryAgent.RunAsync(followUp, session));
Console.WriteLine();

// The memory belongs to the session, so a new session starts empty.
AgentSession otherSession = await memoryAgent.CreateSessionAsync();
Console.WriteLine($"Active claim in this session:  {claimMemory.GetActiveClaim(session) ?? "(none)"}");
Console.WriteLine($"Active claim in a new session: {claimMemory.GetActiveClaim(otherSession) ?? "(none)"}");

public sealed class ActiveClaim
{
    public string? ClaimNumber { get; set; }
}

public sealed class ActiveClaimProvider(IReadOnlyDictionary<string, string> claims) : AIContextProvider
{
    // One provider serves every session, so keep per-conversation data here and never in a field.
    private readonly ProviderSessionState<ActiveClaim> _state =
        new(_ => new ActiveClaim(), nameof(ActiveClaimProvider));

    public override IReadOnlyList<string> StateKeys => [_state.StateKey];

    public string? GetActiveClaim(AgentSession session) =>
        _state.GetOrInitializeState(session).ClaimNumber;

    // Before each run: use what was remembered.
    protected override ValueTask<AIContext> ProvideAIContextAsync(
        InvokingContext context, CancellationToken cancellationToken = default)
    {
        string? claimNumber = _state.GetOrInitializeState(context.Session).ClaimNumber;
        if (claimNumber is null || !claims.TryGetValue(claimNumber, out var details))
        {
            return ValueTask.FromResult(new AIContext());
        }

        Console.WriteLine($"   [memory used] {claimNumber}");
        return ValueTask.FromResult(new AIContext
        {
            Instructions = $"The handler is working on claim {claimNumber}. {details}",
        });
    }

    // After each successful run: remember the last claim number the handler mentioned.
    protected override ValueTask StoreAIContextAsync(
        InvokedContext context, CancellationToken cancellationToken = default)
    {
        string userText = string.Join("\n", context.RequestMessages
            .Where(m => m.Role == ChatRole.User)
            .Select(m => m.Text));

        Match? match = Regex.Matches(userText, @"\bCLM-\d{4}\b", RegexOptions.IgnoreCase).LastOrDefault();
        if (match is not null)
        {
            string claimNumber = match.Value.ToUpperInvariant();
            _state.SaveState(context.Session, new ActiveClaim { ClaimNumber = claimNumber });
            Console.WriteLine($"   [memory saved] {claimNumber}");
        }

        return ValueTask.CompletedTask;
    }
}
