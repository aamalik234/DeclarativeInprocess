// Copyright (c) Microsoft. All rights reserved.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows.Declarative;
using Microsoft.Extensions.AI;

namespace DeclarativeInprocess;

/// <summary>
/// A local, in-process implementation of <see cref="ResponseAgentProvider"/>
/// that resolves agent names from a local dictionary instead of Azure AI Foundry.
///
/// This mirrors the Python SDK's <c>WorkflowFactory(agents={...})</c> pattern,
/// enabling <c>InvokeAzureAgent</c> in YAML to dispatch to locally-created
/// <see cref="AIAgent"/> instances while keeping all execution in-process.
///
/// Only LLM inference calls leave the local machine (via Azure OpenAI).
/// Conversations are managed in-memory.
/// </summary>
public sealed class LocalAgentProvider : ResponseAgentProvider
{
    private readonly Dictionary<string, AIAgent> _agents = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, ConversationState> _conversations = new();

    // -----------------------------------------------------------------
    // Agent registration
    // -----------------------------------------------------------------

    /// <summary>
    /// Registers a local in-process agent by name.
    /// The YAML workflow references this name via <c>agent.name</c> in
    /// <c>InvokeAzureAgent</c> actions.
    /// </summary>
    public void RegisterAgent(string name, AIAgent agent)
    {
        _agents[name] = agent;
    }

    // -----------------------------------------------------------------
    // Conversation management (in-memory)
    // -----------------------------------------------------------------

    public override Task<string> CreateConversationAsync(CancellationToken cancellationToken = default)
    {
        string id = Guid.NewGuid().ToString("N");
        _conversations[id] = new ConversationState();
        return Task.FromResult(id);
    }

    public override Task<ChatMessage> CreateMessageAsync(
        string conversationId,
        ChatMessage message,
        CancellationToken cancellationToken = default)
    {
        var state = GetOrCreateConversation(conversationId);
        string messageId = Guid.NewGuid().ToString("N");
        state.Messages.Add(new StoredMessage(messageId, message));
        return Task.FromResult(message);
    }

    public override Task<ChatMessage> GetMessageAsync(
        string conversationId,
        string messageId,
        CancellationToken cancellationToken = default)
    {
        var state = GetOrCreateConversation(conversationId);
        var stored = state.Messages.FirstOrDefault(m => m.Id == messageId);
        return Task.FromResult(
            stored?.Message
            ?? throw new KeyNotFoundException(
                $"Message '{messageId}' not found in conversation '{conversationId}'."));
    }

    public override async IAsyncEnumerable<ChatMessage> GetMessagesAsync(
        string conversationId,
        int? limit,
        string? after,
        string? before,
        bool newestFirst,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var state = GetOrCreateConversation(conversationId);

        IEnumerable<StoredMessage> messages = newestFirst
            ? state.Messages.AsEnumerable().Reverse()
            : state.Messages;

        if (limit.HasValue)
            messages = messages.Take(limit.Value);

        foreach (var stored in messages)
        {
            yield return stored.Message;
        }

        await Task.CompletedTask; // satisfy async requirement
    }

    // -----------------------------------------------------------------
    // Agent invocation — the core dispatch to local agents
    // -----------------------------------------------------------------

    public override async IAsyncEnumerable<AgentResponseUpdate> InvokeAgentAsync(
        string agentId,
        string? agentVersion,
        string? conversationId,
        IEnumerable<ChatMessage>? messages,
        IDictionary<string, object?>? inputArguments,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        // 1. Resolve agent locally
        if (!_agents.TryGetValue(agentId, out AIAgent? agent))
        {
            throw new KeyNotFoundException(
                $"Agent '{agentId}' is not registered. " +
                $"Available agents: [{string.Join(", ", _agents.Keys)}]");
        }

        Console.ForegroundColor = ConsoleColor.DarkCyan;
        Console.WriteLine($"\n  >> Invoking in-process agent: {agentId}");
        Console.ResetColor();

        // 2. Build message context from conversation history + any new messages
        List<ChatMessage> allMessages = [];

        if (conversationId is not null)
        {
            var state = GetOrCreateConversation(conversationId);
            allMessages.AddRange(state.Messages.Select(m => m.Message));
        }

        if (messages is not null)
        {
            allMessages.AddRange(messages);
        }

        // 3. Convert input arguments to context (template substitution alternative)
        if (inputArguments is { Count: > 0 })
        {
            var sb = new StringBuilder("Additional context:\n");
            foreach (var (key, value) in inputArguments)
            {
                sb.AppendLine($"- {key}: {value}");
            }

            allMessages.Add(new ChatMessage(ChatRole.User, sb.ToString()));
        }

        // 4. Invoke the local agent and stream results
        var responseText = new StringBuilder();

        await foreach (var update in agent.RunStreamingAsync(allMessages, cancellationToken: cancellationToken))
        {
            if (update.Text is not null)
            {
                responseText.Append(update.Text);
            }

            yield return update;
        }

        // 5. Store the agent's response in the conversation for subsequent agents
        if (conversationId is not null && responseText.Length > 0)
        {
            var state = GetOrCreateConversation(conversationId);
            var assistantMessage = new ChatMessage(ChatRole.Assistant, responseText.ToString());
            state.Messages.Add(new StoredMessage(Guid.NewGuid().ToString("N"), assistantMessage));
        }
    }

    // -----------------------------------------------------------------
    // Helpers
    // -----------------------------------------------------------------

    private ConversationState GetOrCreateConversation(string conversationId)
    {
        return _conversations.GetOrAdd(conversationId, _ => new ConversationState());
    }

    private sealed class ConversationState
    {
        public List<StoredMessage> Messages { get; } = [];
    }

    private sealed record StoredMessage(string Id, ChatMessage Message);
}
