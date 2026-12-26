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

AIAgent travelAgent = responsesClient.AsAIAgent(
    model: deployment,
    name: "TravelClaimsAssistant",
    instructions: "You help insurance claims handlers with travel claims. Answer in one or two sentences. "
                + "If you do not have a detail, say so and do not guess.");

string first = "I am working on a claim for Asha Verma. Her suitcase was lost on a flight to Lisbon.";
string followUp = "Which customer and which destination are we talking about?";

Console.WriteLine("--- Without a session ---");
await travelAgent.RunAsync(first);
Console.WriteLine(await travelAgent.RunAsync(followUp));

Console.WriteLine();
Console.WriteLine("--- With a session ---");
AgentSession session = await travelAgent.CreateSessionAsync();
await travelAgent.RunAsync(first, session);
Console.WriteLine(await travelAgent.RunAsync(followUp, session));
