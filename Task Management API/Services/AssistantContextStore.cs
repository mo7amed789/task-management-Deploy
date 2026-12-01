using System.Collections.Concurrent;
using Task_Management_API.Services.Interfaces;

namespace Task_Management_API.Services;

public sealed class AssistantContextStore : IAssistantContextStore
{
    private readonly ConcurrentDictionary<string, LinkedList<AssistantTurn>> _conversations = new();
    private const int MaxTurns = 20;

    public IReadOnlyList<AssistantTurn> Get(int userId, string conversationId)
    {
        if (!_conversations.TryGetValue(Key(userId, conversationId), out var turns)) return Array.Empty<AssistantTurn>();
        lock (turns) return turns.ToList();
    }

    public void Add(int userId, string conversationId, string role, string text)
    {
        var turns = _conversations.GetOrAdd(Key(userId, conversationId), _ => new LinkedList<AssistantTurn>());
        lock (turns)
        {
            turns.AddLast(new AssistantTurn(role, text));
            while (turns.Count > MaxTurns) turns.RemoveFirst();
        }
    }

    public void Clear(int userId, string conversationId) => _conversations.TryRemove(Key(userId, conversationId), out _);
    private static string Key(int userId, string conversationId) => $"{userId}:{conversationId.Trim()}";
}
