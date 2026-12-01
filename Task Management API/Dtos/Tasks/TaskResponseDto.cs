using Task_Management_API.Enums;

namespace Task_Management_API.Dtos.Tasks
{
    public class TaskResponseDto
    {
        public int Id { get; set; }

        public string Title { get; set; }

        public string? Description { get; set; }

        public TaskStatuse Status { get; set; }

        public TaskPriority Priority { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTimeOffset? DueDate { get; set; }
    }
}