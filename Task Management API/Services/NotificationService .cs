using Task_Management_API.Data;
using Task_Management_API.Models;
using Task_Management_API.Services.Interfaces;

namespace Task_Management_API.Services
{
    public class NotificationService : INotificationService
    {
        private readonly AppDbContext _db;

        public NotificationService(AppDbContext db)
        {
            _db = db;
        }

        public System.Threading.Tasks.Task CreateTaskDeadlineNotificationAsync(
            Models.Task task,
            CancellationToken cancellationToken)
        {
            var notification = new Notification
            {
                UserId = task.UserId,
                Title = "Task Deadline Reached",
                Message = $"Did you finish '{task.Title}'?",
                Type = "TaskDeadline",
                TaskId = task.Id,
                IsRead = false,
                CreatedAt = DateTimeOffset.UtcNow
            };

            _db.Notifications.Add(notification);

            return System.Threading.Tasks.Task.CompletedTask;
        }
    }
}