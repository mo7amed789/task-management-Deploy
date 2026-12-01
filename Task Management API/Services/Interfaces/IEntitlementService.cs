using Task_Management_API.Models.Subscription;

namespace Task_Management_API.Services.Interfaces
{
    public interface IEntitlementService
    {
        Task<Plan> GetCurrentPlanAsync(int userId,CancellationToken cancellationToken = default);

        Task<int> GetActiveTaskCountAsync(
            int userId,
            CancellationToken cancellationToken = default);

        Task<bool> CanCreateTaskAsync(
            int userId,
            CancellationToken cancellationToken = default);

        Task<bool> CanUseMcpAsync(
            int userId,
            CancellationToken cancellationToken = default);

        Task ConsumeMcpUsageAsync(
            int userId,
            CancellationToken cancellationToken = default);
    }
}
