namespace Task_Management_API.Dtos.Payments;

public sealed class CreatePaymentResponse
{
    public int PaymentId { get; init; }

    public required string Status { get; init; }

    public required string CheckoutUrl { get; init; }

    public long AmountMinor { get; init; }

    public required string Currency { get; init; }
}
