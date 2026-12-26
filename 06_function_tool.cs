#:package Microsoft.Agents.AI.OpenAI@1.29.0
#:property PublishAot=false
#:property NoWarn=$(NoWarn);OPENAI001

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

var claims = new Dictionary<string, string>
{
    ["CLM-1001"] = "Motor claim. Status: repair estimate received, waiting for handler review.",
    ["CLM-1002"] = "Property claim. Status: loss adjuster visit booked for 12 January 2027.",
    ["CLM-1003"] = "Travel claim. Status: waiting for the customer's baggage receipts.",
};

[Description("Look up the current status of an insurance claim.")]
string GetClaimStatus(
    [Description("The claim number, for example CLM-1001.")] string claimNumber)
{
    Console.WriteLine($"   [tool called] GetClaimStatus(\"{claimNumber}\")");
    return claims.TryGetValue(claimNumber, out var status)
        ? status
        : $"No claim found with number {claimNumber}.";
}

AIAgent statusAgent = responsesClient.AsAIAgent(
    model: deployment,
    name: "StatusAssistant",
    instructions: "You help insurance claims handlers check claim status. "
                + "Use the tool for every status question. "
                + "If a claim is not found, say so and never guess.",
    tools: [AIFunctionFactory.Create(GetClaimStatus)]);

string[] questions =
[
    "What is happening with claim CLM-1002?",
    "And what about claim CLM-9999?",
];

foreach (string question in questions)
{
    Console.WriteLine($"Handler: {question}");
    Console.WriteLine($"Agent:   {await statusAgent.RunAsync(question)}");
    Console.WriteLine();
}
