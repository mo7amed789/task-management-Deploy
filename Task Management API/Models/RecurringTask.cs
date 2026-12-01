using Task_Management_API.Enums;

namespace Task_Management_API.Models;

public sealed class RecurringTask
{
    public int Id { get; set; }
    public required string Title { get; set; }
    public string? Description { get; set; }
    public RecurringTaskFrequency Frequency { get; set; } = RecurringTaskFrequency.Daily;
    // Sunday = 1, Monday = 2, Tuesday = 4 ... Saturday = 64.
    // Used for weekly schedules; daily schedules ignore this value.
    public int DaysOfWeekMask { get; set; }
    public TimeSpan? TimeOfDay { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
}
