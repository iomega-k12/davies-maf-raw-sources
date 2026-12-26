#:package Microsoft.Agents.AI.OpenAI@1.29.0
#:property PublishAot=false
#:property NoWarn=$(NoWarn);OPENAI001

// Agent middleware wraps the whole run: it controls what HAPPENS before and after the agent works.
// A context provider (files 07 and 08) decides what the model KNOWS.

using System.ClientModel;
using System.Diagnostics;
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

string message = "Write a one-sentence file note: Maria Lopez reported a kitchen leak today. "
               + "Call her on 07700 900123 or email maria.lopez@example.com.";

AIAgent noteAgent = responsesClient.AsAIAgent(
    model: deployment,
    name: "NoteAssistant",
    instructions: "You write short file notes for insurance claims handlers. "
                + "Include the contact details exactly as given, even if they are masked.");

// The first middleware added is the outermost, so the timer covers everything inside it.
AIAgent safeAgent = noteAgent
    .AsBuilder()
    .Use(TimeRunAsync)
    .Use(MaskContactDetailsAsync)
    .Build();

Console.WriteLine("--- Without middleware ---");
Console.WriteLine(await noteAgent.RunAsync(message));
Console.WriteLine();

Console.WriteLine("--- With middleware ---");
Console.WriteLine(await safeAgent.RunAsync(message));
Console.WriteLine();

Console.WriteLine("--- With middleware, streaming ---");
await foreach (AgentResponseUpdate update in safeAgent.RunStreamingAsync(message))
{
    Console.Write(update.Text);
}

Console.WriteLine();

// This form of Use covers RunAsync and RunStreamingAsync, and streaming stays live.
// To read or change the reply, use the form that takes two functions, one for each method.
// If you pass only the RunAsync one, streaming still works but the text arrives in one go.
async Task TimeRunAsync(
    IEnumerable<ChatMessage> messages,
    AgentSession? session,
    AgentRunOptions? options,
    Func<IEnumerable<ChatMessage>, AgentSession?, AgentRunOptions?, CancellationToken, Task> next,
    CancellationToken cancellationToken)
{
    var timer = Stopwatch.StartNew();
    try
    {
        await next(messages, session, options, cancellationToken);
    }
    finally
    {
        Console.WriteLine();
        Console.WriteLine($"   [timer] run took {timer.ElapsedMilliseconds} ms");
    }
}

async Task MaskContactDetailsAsync(
    IEnumerable<ChatMessage> messages,
    AgentSession? session,
    AgentRunOptions? options,
    Func<IEnumerable<ChatMessage>, AgentSession?, AgentRunOptions?, CancellationToken, Task> next,
    CancellationToken cancellationToken)
{
    List<ChatMessage> masked = messages.Select(MaskMessage).ToList();
    Console.WriteLine($"   [sent to model] {masked.LastOrDefault()?.Text}");
    await next(masked, session, options, cancellationToken);
}

static ChatMessage MaskMessage(ChatMessage message)
{
    ChatMessage copy = message.Clone();
    copy.Contents = message.Contents
        .Select(content => content is TextContent text ? new TextContent(MaskText(text.Text)) : content)
        .ToList();
    return copy;
}

// Simple patterns for the demo. Names are not masked; use a PII detection service for real data.
static string MaskText(string text)
{
    text = Regex.Replace(text, @"[\w.+-]+@[\w-]+(\.[\w-]+)+", "[email]");
    return Regex.Replace(text, @"(?<!\w)(\+44\s?|0)\d(\s?\d){8,9}(?!\w)", "[phone]");
}
