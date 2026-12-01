namespace Task_Management_API.Services.Interfaces
{
    public interface INotificationService
    {
        Task CreateTaskDeadlineNotificationAsync(
            Models.Task task,
            CancellationToken cancellationToken);
    }
}