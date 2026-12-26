#:package Microsoft.Agents.AI.OpenAI@1.29.0
#:property PublishAot=false
#:property NoWarn=$(NoWarn);OPENAI001

// A context provider decides what the model KNOWS: it adds information before each run.
// Middleware (files 09 and 10) controls what HAPPENS around a run or a tool call.

using System.ClientModel;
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

string instructions = "You help insurance claims handlers. Answer in one or two sentences. "
                    + "If you do not know the handler's details, say so and do not guess.";
string question = "Can I approve a repair estimate of GBP 4,200 myself?";

AIAgent plainAgent = responsesClient.AsAIAgent(
    model: deployment,
    name: "PlainAssistant",
    instructions: instructions);

Console.WriteLine("--- Without a context provider ---");
Console.WriteLine(await plainAgent.RunAsync(question));
Console.WriteLine();

var signedIn = new SignedInHandler();

AIAgent handlerAgent = responsesClient.AsAIAgent(
    new ChatClientAgentOptions
    {
        Name = "HandlerAssistant",
        ChatOptions = new ChatOptions { Instructions = instructions },
        AIContextProviders = [new HandlerContextProvider(signedIn)],
    },
    model: deployment);

Handler[] handlers =
[
    new("Priya Nair", "Motor claims", AuthorityLimit: 2_500),
    new("Tom Reed", "Motor claims", AuthorityLimit: 10_000),
];

// The agent is created once. The provider runs again before every question.
foreach (Handler handler in handlers)
{
    signedIn.Current = handler;
    Console.WriteLine($"--- With a context provider, signed in as {handler.Name} ---");
    Console.WriteLine(await handlerAgent.RunAsync(question));
    Console.WriteLine();
}

public sealed record Handler(string Name, string Team, decimal AuthorityLimit);

// Stands in for your real sign-in. A web app would read the current user instead.
public sealed class SignedInHandler
{
    public Handler? Current { get; set; }
}

public sealed class HandlerContextProvider(SignedInHandler signedIn) : AIContextProvider
{
    protected override ValueTask<AIContext> ProvideAIContextAsync(
        InvokingContext context, CancellationToken cancellationToken = default)
    {
        if (signedIn.Current is not { } handler)
        {
            return ValueTask.FromResult(new AIContext());
        }

        Console.WriteLine($"   [context added] {handler.Name}, limit GBP {handler.AuthorityLimit:N0}");

        // Instructions apply to this run only. Messages would stay in the conversation history.
        // This informs the model; a real payment system must still enforce the limit in code.
        return ValueTask.FromResult(new AIContext
        {
            Instructions = $"The signed-in handler is {handler.Name} from {handler.Team}. "
                         + $"Their authority limit is GBP {handler.AuthorityLimit:N0} per claim. "
                         + "Anything above it goes to a team leader.",
        });
    }
}
