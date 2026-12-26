#:package Microsoft.Agents.AI.OpenAI@1.29.0
#:property PublishAot=false
#:property NoWarn=$(NoWarn);OPENAI001

// Document search (RAG): find the relevant policy wording first, then let the model answer from it.
// TextSearchProvider is a built-in context provider, so it plugs in just like file 07.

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

PolicySection[] policy =
[
    new("Section 2.1 Escape of water",
        "Damage caused by water escaping from a burst or leaking pipe is insured. "
        + "The excess is GBP 350. The cost of repairing the pipe itself is not insured."),
    new("Section 3.4 Accidental damage to carpets",
        "Accidental damage to carpets is insured only if the optional accidental damage cover was bought."),
    new("Section 5.2 Unoccupied homes",
        "Theft and water damage are not insured if the home has been empty for more than 45 days in a row."),
];

string instructions = "You help insurance claims handlers find policy wording. Answer in one or two sentences. "
                    + "Use only the policy wording you are given and name the section. "
                    + "If the wording does not answer the question, say so. Do not decide coverage.";

string[] questions =
[
    "What excess applies to a burst pipe?",
    "What does the policy say about storm damage to fences?",
];

AIAgent plainAgent = responsesClient.AsAIAgent(
    model: deployment,
    name: "PlainAssistant",
    instructions: instructions);

Console.WriteLine("--- Without document search ---");
Console.WriteLine($"Handler: {questions[0]}");
Console.WriteLine($"Agent:   {await plainAgent.RunAsync(questions[0])}");
Console.WriteLine();

var policySearch = new TextSearchProvider(
    SearchPolicyAsync,
    new TextSearchProviderOptions
    {
        // Search before every run. OnDemandFunctionCalling lets the model choose when to search.
        SearchTime = TextSearchProviderOptions.TextSearchBehavior.BeforeAIInvoke,
    });

AIAgent policyAgent = responsesClient.AsAIAgent(
    new ChatClientAgentOptions
    {
        Name = "PolicyAssistant",
        ChatOptions = new ChatOptions { Instructions = instructions },
        AIContextProviders = [policySearch],
    },
    model: deployment);

Console.WriteLine("--- With document search ---");
foreach (string question in questions)
{
    Console.WriteLine($"Handler: {question}");
    Console.WriteLine($"Agent:   {await policyAgent.RunAsync(question)}");
    Console.WriteLine();
}

// Simple word matching keeps the demo small. In a real app, call Azure AI Search or a vector store here.
Task<IEnumerable<TextSearchProvider.TextSearchResult>> SearchPolicyAsync(
    string query, CancellationToken cancellationToken)
{
    HashSet<string> queryWords = GetKeywords(query);

    List<PolicySection> matches = policy
        .Select(section => (Section: section,
                            Score: GetKeywords($"{section.Title} {section.Text}").Count(queryWords.Contains)))
        .Where(match => match.Score > 0)
        .OrderByDescending(match => match.Score)
        .Take(2)
        .Select(match => match.Section)
        .ToList();

    string found = matches.Count == 0 ? "nothing" : string.Join("; ", matches.Select(m => m.Title));
    Console.WriteLine($"   [search found] {found}");

    return Task.FromResult(matches.Select(section => new TextSearchProvider.TextSearchResult
    {
        SourceName = section.Title,
        Text = section.Text,
    }));
}

static HashSet<string> GetKeywords(string text)
{
    string[] ignored = ["what", "does", "policy", "about", "applies", "damage", "that", "this", "with", "from"];
    return text.ToLowerInvariant()
        .Split([' ', '.', ',', '?', '!', ';', ':'], StringSplitOptions.RemoveEmptyEntries)
        .Where(word => word.Length > 3 && !ignored.Contains(word))
        .ToHashSet();
}

public sealed record PolicySection(string Title, string Text);
