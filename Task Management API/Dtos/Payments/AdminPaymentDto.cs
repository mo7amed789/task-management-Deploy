namespace Task_Management_API.Dtos.Payments;

public sealed class AdminPaymentDto
{
    public int PaymentId { get; init; }

    public int UserId { get; init; }

    public required string UserName { get; init; }

    public required string UserEmail { get; init; }

    public required string Plan { get; init; }

    public required string Status { get; init; }

    public long AmountMinor { get; init; }

    public required string Currency { get; init; }

    public required string Provider { get; init; }

    public string? FailureCode { get; init; }

    public DateTime CreatedAt { get; init; }

    public DateTime? PaidAt { get; init; }

    public DateTime? RefundedAt { get; init; }
}
