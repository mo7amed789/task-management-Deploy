using System.ComponentModel.DataAnnotations;
using Task_Management_API.Enums;
using Task_Management_API.Models;

namespace Task_Management_API.Models.Subscription;

public class Payment
{
    public int Id { get; set; }

    public int UserId { get; set; }

    public int PlanId { get; set; }

    public int? SubscriptionId { get; set; }

    public long AmountMinor { get; set; }

    [MaxLength(3)]
    public string Currency { get; set; } = "EGP";

    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;

    [MaxLength(50)]
    public string Provider { get; set; } = "Paymob";

    [MaxLength(200)]
    public string? ProviderOrderId { get; set; }

    [MaxLength(200)]
    public string? ProviderTransactionId { get; set; }

    [MaxLength(2000)]
    public string? CheckoutUrl { get; set; }

    [MaxLength(200)]
    public required string IdempotencyKey { get; set; }

    [MaxLength(64)]
    public string? IdempotencyRequestHash { get; set; }

    [MaxLength(100)]
    public string? FailureCode { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? PaidAt { get; set; }

    public DateTime? RefundedAt { get; set; }

    public User User { get; set; } = null!;

    public Plan Plan { get; set; } = null!;

    public Subscription? Subscription { get; set; }

    public ICollection<PaymentEvent> Events { get; set; } = new List<PaymentEvent>();
}