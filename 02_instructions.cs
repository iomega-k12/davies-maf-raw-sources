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

string question = "A parked car was hit overnight and the other driver left no details. What happens next?";

AIAgent customerAgent = responsesClient.AsAIAgent(
    model: deployment,
    name: "CustomerGuide",
    instructions: "You speak to an insurance customer who has just had a loss. "
                + "Use plain, kind language with no insurance jargon. "
                + "Answer in at most three sentences. Do not promise any payment.");

AIAgent handlerAgent = responsesClient.AsAIAgent(
    model: deployment,
    name: "HandlerGuide",
    instructions: "You brief an experienced insurance claims handler. "
                + "Answer only as a numbered checklist of at most five short steps. "
                + "Use standard industry terms. Do not decide coverage.");

foreach (AIAgent agent in new[] { customerAgent, handlerAgent })
{
    Console.WriteLine($"--- {agent.Name} ---");
    Console.WriteLine(await agent.RunAsync(question));
    Console.WriteLine();
}
