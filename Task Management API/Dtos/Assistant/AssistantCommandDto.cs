namespace Task_Management_API.Dtos.Assistant;

public sealed class AssistantCommandDto
{
    public string Intent { get; set; } = "help";
    public string Reply { get; set; } = string.Empty;
    public int? TaskId { get; set; }
    public string? Title { get; set; }
    public string? Priority { get; set; }
    public string? Status { get; set; }
    public string? Query { get; set; }
    public string? DueDate { get; set; }
    public string? Frequency { get; set; }
    public int? DaysOfWeekMask { get; set; }
    public List<string>? DaysOfWeek { get; set; }
    public string? TimeOfDay { get; set; }
    public bool? IsActive { get; set; }
}
