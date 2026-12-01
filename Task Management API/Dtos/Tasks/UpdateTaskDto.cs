using System.ComponentModel.DataAnnotations;
using Task_Management_API.Enums;

namespace Task_Management_API.Dtos.Tasks
{
    public class UpdateTaskDto
    {
        [Required]
        [MaxLength(200)]
        public required string Title { get; set; }

        [MaxLength(1000)]
        public string? Description { get; set; }

        public TaskStatuse Status { get; set; }

        public TaskPriority Priority { get; set; } = TaskPriority.Medium;

        public DateTimeOffset? DueDate { get; set; }
    }
}