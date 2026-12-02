namespace Task_Management_API.Dtos.Payments;

public sealed class RefundPaymentResponse
{
    public int PaymentId { get; init; }

    public required string Status { get; init; }

    public long AmountMinor { get; init; }

    public DateTime? RefundedAt { get; init; }
}
