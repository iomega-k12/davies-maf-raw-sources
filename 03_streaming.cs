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

string notes = """
    Visitor slipped near the entrance of a supermarket at about 10:15. It was raining.
    A wet-floor sign was present but had fallen over. Visitor reports a sore wrist and saw a
    doctor the same day. One member of staff saw the fall. CCTV has been requested but not received.
    """;

AIAgent summaryAgent = responsesClient.AsAIAgent(
    model: deployment,
    name: "SummaryAgent",
    instructions: "Summarise liability claim notes for a handler in one short paragraph, "
                + "then list what is still missing. Use only the notes. Do not decide who is at fault.");

await foreach (AgentResponseUpdate update in summaryAgent.RunStreamingAsync(notes))
{
    Console.Write(update.Text);
}

Console.WriteLine();
