// Copyright (c) Microsoft. All rights reserved.

using Azure.AI.OpenAI;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Agents.AI.Workflows.Checkpointing;
using Microsoft.Agents.AI.Workflows.Declarative;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using OpenAI.Chat;

namespace DeclarativeInprocess;

/// <summary>
/// Customer Support Declarative Workflow Demo — Fully In-Process
///
/// Architecture (mirrors the Python WorkflowFactory(agents={...}) pattern):
///
///   1. Three agents are created locally via ChatClient.AsAIAgent()
///   2. Agents are registered by name in a LocalAgentProvider
///   3. The YAML workflow uses InvokeAzureAgent — names resolve locally
///   4. Each agent has a tool that runs locally and prints to console
///   5. Only LLM inference calls go to Azure OpenAI
///   6. NO agents are deployed to Azure AI Foundry
///
/// This is the C# equivalent of the Python sample at:
///   github.com/microsoft/agent-framework/.../customer_support/main.py
/// </summary>
internal sealed class Program
{
    private const string FoundryEndpointKey = "AZURE_AI_PROJECT_ENDPOINT";
    private const string ModelDeploymentKey = "AZURE_AI_MODEL_DEPLOYMENT_NAME";

    public static async Task Main(string[] args)
    {
        // ---------------------------------------------------------------
        // 1. Load configuration
        // ---------------------------------------------------------------
        IConfiguration configuration = new ConfigurationBuilder()
            .AddUserSecrets<Program>()
            .AddEnvironmentVariables()
            .Build();

        string foundryEndpointStr = configuration[FoundryEndpointKey]
            ?? throw new InvalidOperationException(
                $"{FoundryEndpointKey} not configured. Run:\n" +
                $"  dotnet user-secrets set \"{FoundryEndpointKey}\" \"https://your-project.services.ai.azure.com\"");

        string modelDeployment = configuration[ModelDeploymentKey]
            ?? throw new InvalidOperationException(
                $"{ModelDeploymentKey} not configured. Run:\n" +
                $"  dotnet user-secrets set \"{ModelDeploymentKey}\" \"gpt-4o\"");

        Uri foundryEndpoint = new(foundryEndpointStr);

        Console.WriteLine("============================================");
        Console.WriteLine(" Customer Support - Declarative Workflow Demo");
        Console.WriteLine(" Microsoft Agent Framework (In-Process)");
        Console.WriteLine("============================================");
        Console.WriteLine($"  Foundry Endpoint : {foundryEndpoint}");
        Console.WriteLine($"  Model Deployment : {modelDeployment}");
        Console.WriteLine($"  Execution        : In-Process (local)");
        Console.WriteLine($"  LLM calls        : Azure OpenAI");
        Console.WriteLine($"  Foundry agents   : NONE (all local)");
        Console.WriteLine();

        // ---------------------------------------------------------------
        // 2. Create the AzureOpenAI ChatClient for LLM calls
        //    This is the ONLY connection to Azure — used for inference.
        //    NOTE: For AzureOpenAIClient, we use only the base resource
        //    endpoint (without /api/projects/...) since chat completions
        //    are a resource-level API, not a project-level API.
        // ---------------------------------------------------------------
        // Strip project path if present (e.g., /api/projects/my-project)
        string baseEndpoint = foundryEndpointStr;
        int apiProjectsIndex = baseEndpoint.IndexOf("/api/projects", StringComparison.OrdinalIgnoreCase);
        if (apiProjectsIndex > 0)
        {
            baseEndpoint = baseEndpoint[..apiProjectsIndex];
        }

        AzureOpenAIClient openAIClient = new(
            new Uri(baseEndpoint),
            new DefaultAzureCredential());
        var chatClient = openAIClient.GetChatClient(modelDeployment);

        // ---------------------------------------------------------------
        // 3. Create local in-process agents (like Python's client.as_agent())
        //    Each agent has instructions + a tool. They run entirely locally.
        // ---------------------------------------------------------------
        AIAgent diagnosticAgent = chatClient.AsAIAgent(
            instructions: """
                You are a Diagnostic Agent specializing in computer performance analysis.
                When the user reports an issue, you MUST:
                1. Call the RunDiagnostics tool with their issue description
                2. Analyze the diagnostic results returned
                3. Present a clear, concise summary of findings with bullet points
                Always call the tool first. Do not make up diagnostic data.
                """,
            name: "DiagnosticAgent",
            tools: [AIFunctionFactory.Create(CustomerSupportTools.RunDiagnostics)]);

        AIAgent troubleshootAgent = chatClient.AsAIAgent(
            instructions: """
                You are a Troubleshoot Agent specializing in applying computer fixes.
                Based on the conversation history (which contains diagnostic results):
                1. Call the ApplyFix tool with the diagnostic findings
                2. Review the fix actions that were applied
                3. Present a clear summary of all fixes in user-friendly language
                Always call the tool first. Do not make up fix actions.
                """,
            name: "TroubleshootAgent",
            tools: [AIFunctionFactory.Create(CustomerSupportTools.ApplyFix)]);

        AIAgent verificationAgent = chatClient.AsAIAgent(
            instructions: """
                You are a Verification Agent specializing in confirming issue resolution.
                Based on the conversation history (which contains fixes applied):
                1. Call the VerifyResolution tool with the fix summary
                2. Present a clear before/after comparison with specific metrics
                3. End with a definitive RESOLVED or UNRESOLVED status
                Always call the tool first. Do not make up metrics.
                """,
            name: "VerificationAgent",
            tools: [AIFunctionFactory.Create(CustomerSupportTools.VerifyResolution)]);

        // ---------------------------------------------------------------
        // 4. Register agents in LocalAgentProvider (like Python's agents dict)
        //    This is the C# equivalent of:
        //      agents = {"DiagnosticAgent": diagnostic_agent, ...}
        //      factory = WorkflowFactory(agents=agents)
        // ---------------------------------------------------------------
        LocalAgentProvider agentProvider = new();
        agentProvider.RegisterAgent("DiagnosticAgent", diagnosticAgent);
        agentProvider.RegisterAgent("TroubleshootAgent", troubleshootAgent);
        agentProvider.RegisterAgent("VerificationAgent", verificationAgent);

        Console.WriteLine("Registered 3 in-process agents:");
        Console.WriteLine("  - DiagnosticAgent    (tool: RunDiagnostics)");
        Console.WriteLine("  - TroubleshootAgent  (tool: ApplyFix)");
        Console.WriteLine("  - VerificationAgent  (tool: VerifyResolution)");
        Console.WriteLine();

        // ---------------------------------------------------------------
        // 5. Get user input
        // ---------------------------------------------------------------
        string workflowInput;
        if (args.Length > 0)
        {
            workflowInput = string.Join(" ", args);
        }
        else
        {
            Console.Write("Describe your issue (or press Enter for default): ");
            string? userInput = Console.ReadLine();
            workflowInput = string.IsNullOrWhiteSpace(userInput)
                ? "My computer is slow"
                : userInput;
        }

        Console.WriteLine();
        Console.WriteLine($">> User issue: \"{workflowInput}\"");
        Console.WriteLine(new string('=', 50));
        Console.WriteLine();

        // ---------------------------------------------------------------
        // 6. Build the workflow from YAML
        //    InvokeAzureAgent actions in the YAML will resolve agent names
        //    from our LocalAgentProvider — no Foundry lookup needed.
        // ---------------------------------------------------------------
        DeclarativeWorkflowOptions options = new(agentProvider)
        {
            Configuration = configuration,
        };

        string workflowPath = Path.Combine(AppContext.BaseDirectory, "CustomerSupportWorkflow.yaml");

        if (!File.Exists(workflowPath))
        {
            throw new FileNotFoundException(
                $"Workflow YAML not found at: {workflowPath}. " +
                "Ensure CustomerSupportWorkflow.yaml CopyToOutputDirectory=Always.");
        }

        Workflow workflow = DeclarativeWorkflowBuilder.Build<string>(workflowPath, options);
        Console.WriteLine($"Workflow loaded: {Path.GetFileName(workflowPath)}");
        Console.WriteLine();

        // ---------------------------------------------------------------
        // 7. Execute the workflow in-process
        // ---------------------------------------------------------------
        CheckpointManager checkpointManager = CheckpointManager.CreateInMemory();

        StreamingRun run = await InProcessExecution.RunStreamingAsync(
            workflow,
            workflowInput,
            checkpointManager);

        // ---------------------------------------------------------------
        // 8. Process workflow events
        // ---------------------------------------------------------------
        await foreach (WorkflowEvent workflowEvent in run.WatchStreamAsync())
        {
            switch (workflowEvent)
            {
                case MessageActivityEvent activityEvent:
                    Console.ForegroundColor = ConsoleColor.Magenta;
                    Console.WriteLine($"\n>> {activityEvent.Message}");
                    Console.ResetColor();
                    break;

                case AgentResponseUpdateEvent streamEvent:
                    Console.Write(streamEvent.Update.Text);
                    break;

                case AgentResponseEvent responseEvent:
                    Console.ForegroundColor = ConsoleColor.White;
                    Console.WriteLine("\n[Agent Step Complete]");
                    Console.ResetColor();
                    break;

                case WorkflowErrorEvent errorEvent:
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine($"\n[Error]: {errorEvent.Data}");
                    Console.ResetColor();
                    break;

                case SuperStepCompletedEvent:
                    break;
            }
        }

        Console.WriteLine();
        Console.WriteLine("============================================");
        Console.WriteLine(" Workflow completed successfully!");
        Console.WriteLine("============================================");
    }
}
