using System.ComponentModel.DataAnnotations;

namespace Task_Management_API.Dtos.Assistant;

public sealed class AssistantRequestDto
{
    [Required]
    [MaxLength(2000)]
    public required string Message { get; set; }
    public string? ConversationId { get; set; }
}
