using Microsoft.EntityFrameworkCore;
using Task_Management_API.Data;
using Task_Management_API.Enums;
using Task_Management_API.Models.Subscription;
using Task_Management_API.Services.Interfaces;

namespace Task_Management_API.Services;

public sealed class EntitlementService : IEntitlementService
{
    private readonly AppDbContext _db;

    public EntitlementService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<Plan> GetCurrentPlanAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;

        var activeSubscription = await _db.Subscriptions
            .AsNoTracking()
            .Include(x => x.Plan)
            .Where(x =>
                x.UserId == userId &&
                x.Status == SubscriptionStatus.Active &&
                x.StartsAt <= now &&
                x.EndsAt > now)
            .OrderByDescending(x => x.EndsAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (activeSubscription is not null)
        {
            return activeSubscription.Plan;
        }

        return await _db.Plans
            .AsNoTracking()
            .SingleAsync(
                x => x.Code == PlanCode.Free,
                cancellationToken);
    }

    public async Task<int> GetActiveTaskCountAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        return await _db.Task
            .AsNoTracking()
            .CountAsync(
                task =>
                    task.UserId == userId &&
                    task.Status != TaskStatuse.Completed &&
                    task.Status != TaskStatuse.Cancelled,
                cancellationToken);
    }

    public async Task<bool> CanCreateTaskAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        var plan = await GetCurrentPlanAsync(
            userId,
            cancellationToken);

        var activeTaskCount = await GetActiveTaskCountAsync(
            userId,
            cancellationToken);

        return activeTaskCount < plan.ActiveTaskLimit;
    }

    public async Task<bool> CanUseMcpAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        var plan = await GetCurrentPlanAsync(
            userId,
            cancellationToken);

        return plan.McpEnabled;
    }
}