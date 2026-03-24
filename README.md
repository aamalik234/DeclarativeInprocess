# Customer Support - Declarative Workflow Demo (In-Process)

A demo of **Microsoft Agent Framework** declarative workflows running entirely in-process.
Three AI agents orchestrated by a YAML workflow handle a "my computer is slow" customer support scenario.

This is the **C# equivalent** of the Python sample pattern:
```python
agents = {"DiagnosticAgent": diagnostic_agent, ...}
factory = WorkflowFactory(agents=agents)
```

Since the C# SDK doesn't yet have a built-in `agents` dictionary on `WorkflowFactory`,
this demo implements a `LocalAgentProvider` (subclass of `ResponseAgentProvider`) that
provides the same capability — registering named in-process agents that `InvokeAzureAgent`
resolves locally.

## Architecture

```
YAML Workflow (local)
  ├── InvokeAzureAgent → "DiagnosticAgent"    (resolved locally)
  │     └── In-process AIAgent + RunDiagnostics tool
  ├── InvokeAzureAgent → "TroubleshootAgent"  (resolved locally)
  │     └── In-process AIAgent + ApplyFix tool
  └── InvokeAzureAgent → "VerificationAgent"  (resolved locally)
        └── In-process AIAgent + VerifyResolution tool
```

- **Workflow**: YAML with `InvokeAzureAgent` actions, executed locally via `InProcessExecution`
- **Agent resolution**: `LocalAgentProvider` maps agent names to local `AIAgent` instances
- **Agents**: Created in-process via `ChatClient.AsAIAgent()` — no Foundry agent deployment
- **Tools**: Run locally, print to console, return results
- **Conversations**: Managed in-memory by `LocalAgentProvider`
- **LLM calls**: Only outbound connection — Azure OpenAI inference via Foundry endpoint

## Prerequisites

- [.NET 10.0 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- Azure AI Foundry project with a deployed model (e.g., `gpt-4o`)
- Azure CLI (`az login` for authentication)

## Setup

1. **Login to Azure**:
   ```bash
   az login
   ```

2. **Configure secrets**:
   ```bash
   dotnet user-secrets set "AZURE_AI_PROJECT_ENDPOINT" "https://your-project.services.ai.azure.com"
   dotnet user-secrets set "AZURE_AI_MODEL_DEPLOYMENT_NAME" "gpt-4o"
   ```

## Run

```bash
dotnet run
```

Or provide the issue directly:

```bash
dotnet run -- "My computer is very slow when opening files"
```

## Project Structure

| File | Purpose |
|------|---------|
| `LocalAgentProvider.cs` | Custom `ResponseAgentProvider` — maps agent names to local `AIAgent` instances (C# equivalent of Python's `WorkflowFactory(agents={...})`) |
| `CustomerSupportWorkflow.yaml` | Declarative workflow — 3-step pipeline using `InvokeAzureAgent` with locally-resolved agent names |
| `CustomerSupportTools.cs` | Simple tools — print diagnostics to console, return data |
| `Program.cs` | Entry point — creates agents via `AsAIAgent()`, registers in provider, runs workflow |

## Key Packages

| Package | Purpose |
|---------|---------|
| `Microsoft.Agents.AI.Workflows.Declarative` | YAML workflow engine + `ResponseAgentProvider` base class |
| `Microsoft.Agents.AI.OpenAI` | `AsAIAgent()` extension for in-process agent creation |
| `Azure.AI.OpenAI` | Azure OpenAI client for LLM inference |

## How It Works

1. Three agents are created locally via `ChatClient.AsAIAgent()` with instructions and tools
2. Agents are registered by name in `LocalAgentProvider` (a custom `ResponseAgentProvider`)
3. The YAML workflow uses `InvokeAzureAgent` with agent names — `LocalAgentProvider` resolves them locally
4. All agents share the same conversation (`System.ConversationId`) so each step sees prior results
5. Each agent calls its tool (prints to console) and summarizes results via LLM
6. Only LLM inference calls leave the local machine

## Python vs C# Comparison

| Concept | Python | C# (this demo) |
|---------|--------|-----------------|
| Create local agent | `client.as_agent(name=..., instructions=..., tools=[...])` | `chatClient.AsAIAgent(name: ..., instructions: ..., tools: [...])` |
| Register agents | `WorkflowFactory(agents={"Name": agent})` | `LocalAgentProvider` + `RegisterAgent("Name", agent)` |
| YAML action | `InvokeAzureAgent` with `agent.name` | Same — `InvokeAzureAgent` with `agent.name` |
| Agent resolution | Built into `WorkflowFactory` | Custom `ResponseAgentProvider` subclass |
