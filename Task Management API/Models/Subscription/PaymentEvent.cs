using System.ComponentModel.DataAnnotations;

namespace Task_Management_API.Models.Subscription;

public class PaymentEvent
{
    public int Id { get; set; }

    public int PaymentId { get; set; }

    public int? ActorUserId { get; set; }

    [MaxLength(50)]
    public required string Action { get; set; }

    [MaxLength(50)]
    public required string Outcome { get; set; }

    [MaxLength(500)]
    public string? Detail { get; set; }

    public long? AmountMinor { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Payment Payment { get; set; } = null!;
}
