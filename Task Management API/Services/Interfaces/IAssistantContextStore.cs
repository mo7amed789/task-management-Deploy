namespace Task_Management_API.Services.Interfaces;

public sealed record AssistantTurn(string Role, string Text);

public interface IAssistantContextStore
{
    IReadOnlyList<AssistantTurn> Get(int userId, string conversationId);
    void Add(int userId, string conversationId, string role, string text);
    void Clear(int userId, string conversationId);
}
