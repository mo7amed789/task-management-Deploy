namespace Task_Management_API.Services.Interfaces;

public sealed class PaymentIntentionRequest
{
    public int PaymentId { get; init; }

    public long AmountMinor { get; init; }

    public required string Currency { get; init; }

    public required string Description { get; init; }

    public required string CustomerName { get; init; }

    public required string CustomerEmail { get; init; }

    public required string NotificationUrl { get; init; }

    public required string RedirectionUrl { get; init; }
}

public sealed class PaymentIntention
{
    public required string ProviderOrderId { get; init; }

    public required string CheckoutUrl { get; init; }
}

public sealed class ProviderRefundResult
{
    public required bool Succeeded { get; init; }

    public string? FailureCode { get; init; }
}

public interface IPaymentProvider
{
    string Name { get; }

    bool IsConfigured { get; }

    Task<PaymentIntention> CreateIntentionAsync(
        PaymentIntentionRequest request,
        CancellationToken cancellationToken = default);

    bool VerifyWebhookSignature(string rawPayload, string? hmac);

    Task<ProviderRefundResult> RefundAsync(
        string providerTransactionId,
        long amountMinor,
        CancellationToken cancellationToken = default);
}
