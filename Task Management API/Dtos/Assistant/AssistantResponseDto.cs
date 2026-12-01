namespace Task_Management_API.Dtos.Assistant;

public sealed class AssistantResponseDto
{
    public bool Success { get; init; }
    public string Reply { get; init; } = string.Empty;
    public string Intent { get; init; } = string.Empty;
    public string ConversationId { get; set; } = string.Empty;
    public object? Data { get; init; }
}
