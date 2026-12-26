#:package Microsoft.Agents.AI.OpenAI@1.29.0
#:package OpenTelemetry.Exporter.Console@1.22.0
#:property PublishAot=false
#:property NoWarn=$(NoWarn);OPENAI001

// OpenTelemetry records what happened in each run: every model call, every tool call, time and tokens.
// It is built-in middleware, so it is added with AsBuilder() just like files 09 and 10.

using System.ClientModel;
using System.ComponentModel;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OpenAI;
using OpenAI.Responses;
using OpenTelemetry;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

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

const string sourceName = "ClaimsAssistant.Telemetry";

// The source name here must match the one given to UseOpenTelemetry below, or nothing is recorded.
// Swap AddConsoleExporter for an OTLP or Azure Monitor exporter to send traces to a dashboard.
using TracerProvider tracerProvider = Sdk.CreateTracerProviderBuilder()
    .SetResourceBuilder(ResourceBuilder.CreateDefault().AddService("claims-assistant"))
    .AddSource(sourceName)
    .AddConsoleExporter()
    .Build();

[Description("Look up the current status of an insurance claim.")]
string GetClaimStatus(
    [Description("The claim number, for example CLM-1001.")] string claimNumber) =>
    claimNumber == "CLM-1002"
        ? "Property claim. Status: loss adjuster visit booked for 12 January 2027."
        : $"No claim found with number {claimNumber}.";

AIAgent statusAgent = responsesClient.AsAIAgent(
    model: deployment,
    name: "StatusAssistant",
    instructions: "You help insurance claims handlers check claim status. Answer in one or two sentences. "
                + "Use the tool for every status question.",
    tools: [AIFunctionFactory.Create(GetClaimStatus, "GetClaimStatus")]);

// UseOpenTelemetry also switches on tracing inside statusAgent, so use tracedAgent from here on.
// Prompts and replies are left out of traces by default, because they can hold customer data.
// Setting EnableSensitiveData to true adds them; do that only with test data.
AIAgent tracedAgent = statusAgent
    .AsBuilder()
    .UseOpenTelemetry(sourceName, telemetry => telemetry.EnableSensitiveData = false)
    .Build();

string question = "What is happening with claim CLM-1002?";

// Expect four entries: a model call, the tool call, a second model call, then the whole agent run.
// They share one TraceId, and the first three point to the agent run through ParentSpanId.
Console.WriteLine(await tracedAgent.RunAsync(question));
