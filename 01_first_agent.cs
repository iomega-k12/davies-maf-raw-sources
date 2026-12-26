#:package Microsoft.Agents.AI.OpenAI@1.29.0
#:property PublishAot=false
#:property NoWarn=$(NoWarn);OPENAI001

using System.ClientModel;
using Microsoft.Agents.AI;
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

AIAgent claimsAssistant = responsesClient.AsAIAgent(
    model: deployment,
    name: "ClaimsAssistant",
    instructions: "You help insurance claims handlers. Be brief and practical. "
                + "Never decide whether a claim is covered; the handler decides.");

AgentResponse result = await claimsAssistant.RunAsync(
    "A pipe burst under a customer's kitchen sink and damaged the floor. "
    + "What three things should I ask first?");

Console.WriteLine(result.Text);

Console.WriteLine();
Console.WriteLine($"Input tokens:  {result.Usage?.InputTokenCount}");
Console.WriteLine($"Output tokens: {result.Usage?.OutputTokenCount}");
