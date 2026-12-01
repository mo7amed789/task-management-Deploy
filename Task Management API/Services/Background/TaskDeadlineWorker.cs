using Microsoft.EntityFrameworkCore;
using Task_Management_API.Data;
using Task_Management_API.Services.Interfaces;

namespace Task_Management_API.Services.Background
{
    public class TaskDeadlineWorker : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<TaskDeadlineWorker> _logger;

        public TaskDeadlineWorker(
            IServiceScopeFactory scopeFactory,
            ILogger<TaskDeadlineWorker> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }
        protected override async Task ExecuteAsync(
                  CancellationToken stoppingToken)
        {
            _logger.LogInformation("Task Deadline Worker started.");

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();

                    var db = scope.ServiceProvider
                        .GetRequiredService<AppDbContext>();

                    var now = DateTimeOffset.UtcNow;

                    var expiredTasks = await db.Task
                        .Where(t =>
                            !t.IsCompleted &&
                             t.DueDate.HasValue &&
                             t.DueDate <= now &&
                            !t.DeadlineNotificationSent)
                        .ToListAsync(stoppingToken);

                    var notificationService =
                    scope.ServiceProvider
                        .GetRequiredService<INotificationService>();

                    foreach (var task in expiredTasks)
                    {
                        await notificationService
                            .CreateTaskDeadlineNotificationAsync(
                                task,
                                stoppingToken);

                        task.DeadlineNotificationSent = true;
                    }

                    if (expiredTasks.Count > 0)
                    {
                        await db.SaveChangesAsync(stoppingToken);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Error while checking task deadlines.");
                }
                await Task.Delay(
                    TimeSpan.FromSeconds(30),
                    stoppingToken);
            }
        }
    }
}
