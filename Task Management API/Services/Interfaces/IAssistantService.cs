using Task_Management_API.Dtos.Assistant;

namespace Task_Management_API.Services.Interfaces;

public interface IAssistantService
{
    Task<AssistantCommandDto> InterpretAsync(int userId, string conversationId, string message, CancellationToken cancellationToken);
}
