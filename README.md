# Microsoft Agent Framework samples in C#

Small, single-file C# samples for learning the
[Microsoft Agent Framework](https://github.com/microsoft/agent-framework) (MAF)
with Azure OpenAI. Every sample uses an insurance claims scenario and runs on
its own, with no project file.

## Samples

| Sample | What it shows |
| --- | --- |
| [01_first_agent.cs](beginner/01_first_agent.cs) | Create an agent, run it once and read its token usage |
| [02_instructions.cs](beginner/02_instructions.cs) | Give two agents different instructions and compare their answers to the same question |
| [03_streaming.cs](beginner/03_streaming.cs) | Print a response as it is generated |
| [04_session.cs](beginner/04_session.cs) | Use a session so the agent remembers earlier messages |
| [05_structured_output.cs](beginner/05_structured_output.cs) | Extract a typed C# object from a customer email |
| [06_function_tool.cs](beginner/06_function_tool.cs) | Let an agent call a C# function to look up a claim |

The samples build on each other, so start with the first.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download) or later, which can run a single `.cs` file directly
- An Azure OpenAI resource with a deployed chat model that supports the Responses API

## Setup

Set these environment variables:

| Variable | Value |
| --- | --- |
| `AZURE_OPENAI_ENDPOINT` | Resource endpoint, such as `https://<your-resource>.openai.azure.com` |
| `AZURE_OPENAI_DEPLOYMENT_NAME` | Name of your model deployment |
| `AZURE_OPENAI_API_KEY` | API key for the resource |

PowerShell:

```powershell
$env:AZURE_OPENAI_ENDPOINT = "https://<your-resource>.openai.azure.com"
$env:AZURE_OPENAI_DEPLOYMENT_NAME = "<your-deployment>"
$env:AZURE_OPENAI_API_KEY = "<your-key>"
```

Bash:

```bash
export AZURE_OPENAI_ENDPOINT="https://<your-resource>.openai.azure.com"
export AZURE_OPENAI_DEPLOYMENT_NAME="<your-deployment>"
export AZURE_OPENAI_API_KEY="<your-key>"
```

Never commit your API key.

## Run a sample

From the repository root:

```bash
dotnet run beginner/01_first_agent.cs
```

The first run restores the NuGet packages, so it takes longer. Each run calls
your Azure OpenAI deployment and may incur charges.

## Notes

All names, claims and policy details in the samples are fictional.

## License

[MIT](LICENSE)
