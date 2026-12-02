using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Task_Management_API.Data;
using Task_Management_API.Dtos.Subscriptions;
using Task_Management_API.Enums;
using Task_Management_API.Services.Interfaces;

namespace Task_Management_API.Controllers;

[Route("[controller]")]
[ApiController]
[Authorize]
public sealed class SubscriptionController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IEntitlementService _entitlementService;

    public SubscriptionController(
        AppDbContext db,
        IEntitlementService entitlementService)
    {
        _db = db;
        _entitlementService = entitlementService;
    }

    [HttpGet("me")]
    public async Task<ActionResult<SubscriptionStatusDto>> GetMine(
        CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);

        if (userIdClaim is null ||
            !int.TryParse(userIdClaim.Value, out var userId))
        {
            return Unauthorized(new { message = "Invalid user identity." });
        }

        var plan = await _entitlementService.GetCurrentPlanAsync(
            userId,
            cancellationToken);

        var activeTaskCount =
            await _entitlementService.GetActiveTaskCountAsync(
                userId,
                cancellationToken);

        var upgradePlan = plan.Code == PlanCode.Pro
            ? null
            : await _db.Plans
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    x => x.Code == PlanCode.Pro,
                    cancellationToken);

        var now = DateTime.UtcNow;
        var month = new DateTime(
            now.Year,
            now.Month,
            1,
            0,
            0,
            0,
            DateTimeKind.Utc);

        var usage = await _db.McpUsages
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.UserId == userId && x.Month == month,
                cancellationToken);

        var subscription = await _db.Subscriptions
            .AsNoTracking()
            .Where(x =>
                x.UserId == userId &&
                x.Status == SubscriptionStatus.Active &&
                x.StartsAt <= now &&
                x.EndsAt > now)
            .OrderByDescending(x => x.EndsAt)
            .FirstOrDefaultAsync(cancellationToken);

        return Ok(new SubscriptionStatusDto
        {
            Plan = plan.Code.ToString(),
            PlanName = plan.Name,
            PriceMinor = plan.PriceMinor,
            UpgradePriceMinor = upgradePlan?.PriceMinor ?? 0,
            Currency = plan.Currency,
            Status = subscription?.Status.ToString() ?? "Active",
            ActiveTaskCount = activeTaskCount,
            ActiveTaskLimit = plan.ActiveTaskLimit,
            McpEnabled = plan.McpEnabled,
            McpUsage = usage?.UsageCount ?? 0,
            McpMonthlyLimit = plan.MonthlyMcpLimit,
            EndsAt = subscription?.EndsAt
        });
    }
}
