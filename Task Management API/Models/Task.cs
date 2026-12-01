using Task_Management_API.Enums;
using TaskStatusEnum = Task_Management_API.Enums.TaskStatuse;
namespace Task_Management_API.Models
{
    public class Task
    {
        public int Id { get; set; }

        public required string Title { get; set; }

        public string? Description { get; set; }

        public TaskStatusEnum Status { get; set; } = TaskStatusEnum.Todo;

        public TaskPriority Priority { get; set; } = TaskPriority.Medium;

        public DateTime CreatedAt { get; set; }
        public bool IsCompleted { get; set; } = false;
        public bool DeadlineNotificationSent { get; set; } = false;
        public int UserId { get; set; }
        public DateTimeOffset? DueDate { get; set; }

        public User? User { get; set; }
    }
}