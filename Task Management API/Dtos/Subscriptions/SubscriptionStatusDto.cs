namespace Task_Management_API.Dtos.Subscriptions;

public sealed class SubscriptionStatusDto
{
    public required string Plan { get; init; }

    public required string PlanName { get; init; }

    public required string Status { get; init; }

    public int ActiveTaskCount { get; init; }

    public int ActiveTaskLimit { get; init; }

    public bool McpEnabled { get; init; }

    public int McpUsage { get; init; }

    public int McpMonthlyLimit { get; init; }

    public DateTime? EndsAt { get; init; }
}
