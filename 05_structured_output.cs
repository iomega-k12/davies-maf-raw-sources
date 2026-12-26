#:package Microsoft.Agents.AI.OpenAI@1.29.0
#:property PublishAot=false
#:property NoWarn=$(NoWarn);OPENAI001

using System.ClientModel;
using System.ComponentModel;
using System.Text.Json.Serialization;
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

string email = """
    Hello, my name is Daniel Okoro. On 14 December 2026 another car ran into the back of mine
    at the traffic lights on Mill Road, Cambridge. The rear bumper and the boot are damaged.
    Nobody was hurt. Please tell me what to do next.
    """;

AIAgent intakeAgent = responsesClient.AsAIAgent(
    model: deployment,
    name: "IntakeAgent",
    instructions: "Extract claim details from customer emails. "
                + "Use only what the email says. Use null for anything it does not state.");

AgentResponse<ClaimRecord> response = await intakeAgent.RunAsync<ClaimRecord>(email);
ClaimRecord record = response.Result;

Console.WriteLine($"Claim type:    {record.ClaimType}");
Console.WriteLine($"Customer:      {record.CustomerName ?? "(not stated)"}");
Console.WriteLine($"Policy number: {record.PolicyNumber ?? "(not stated)"}");
Console.WriteLine($"Incident date: {record.IncidentDate?.ToString("yyyy-MM-dd") ?? "(not stated)"}");
Console.WriteLine($"Location:      {record.Location ?? "(not stated)"}");
Console.WriteLine($"Injuries:      {record.AnyoneInjured?.ToString() ?? "(not stated)"}");
Console.WriteLine($"Summary:       {record.Summary}");

if (record.PolicyNumber is null)
{
    Console.WriteLine();
    Console.WriteLine("Next step: ask the customer for the policy number.");
}

[JsonConverter(typeof(JsonStringEnumConverter<ClaimType>))]
public enum ClaimType { Motor, Property, Travel, Liability, Other }

public sealed class ClaimRecord
{
    public ClaimType ClaimType { get; set; }

    [Description("Full name, or null if not stated")]
    public string? CustomerName { get; set; }

    [Description("Policy number exactly as written, or null if not stated")]
    public string? PolicyNumber { get; set; }

    [Description("Date of the incident, or null if not stated")]
    public DateOnly? IncidentDate { get; set; }

    [Description("Where it happened, or null if not stated")]
    public string? Location { get; set; }

    [Description("Null if the email does not say")]
    public bool? AnyoneInjured { get; set; }

    [Description("One sentence, facts only")]
    public string Summary { get; set; } = "";
}
