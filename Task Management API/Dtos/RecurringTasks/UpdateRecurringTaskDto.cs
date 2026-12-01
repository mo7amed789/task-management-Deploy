using System.ComponentModel.DataAnnotations;
using Task_Management_API.Enums;

namespace Task_Management_API.Dtos.RecurringTasks;

public sealed class UpdateRecurringTaskDto
{
    [Required, MaxLength(200)]
    public required string Title { get; set; }
    [MaxLength(1000)]
    public string? Description { get; set; }
    public RecurringTaskFrequency Frequency { get; set; } = RecurringTaskFrequency.Daily;
    [Range(0, 127)]
    public int DaysOfWeekMask { get; set; }
    public List<string>? DaysOfWeek { get; set; }
    public TimeSpan? TimeOfDay { get; set; }
    public bool IsActive { get; set; } = true;
}
