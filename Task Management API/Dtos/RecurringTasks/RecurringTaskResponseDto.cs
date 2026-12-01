using Task_Management_API.Enums;

namespace Task_Management_API.Dtos.RecurringTasks;

public sealed class RecurringTaskResponseDto
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public RecurringTaskFrequency Frequency { get; set; }
    public int DaysOfWeekMask { get; set; }
    public List<string> DaysOfWeek { get; set; } = new();
    public TimeSpan? TimeOfDay { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTimeOffset? NextOccurrence { get; set; }
    public string ScheduleLabel { get; set; } = string.Empty;
}
