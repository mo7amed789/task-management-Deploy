using Task_Management_API.Dtos.Payments;
using Task_Management_API.Enums;

namespace Task_Management_API.Services.Interfaces;

public enum PaymentWebhookOutcome
{
    Accepted,
    Ignored,
    InvalidSignature,
    InvalidPayload,
    AmountMismatch
}

public interface IPaymentService
{
    Task<CreatePaymentResponse> CreateAsync(
        int userId,
        PlanCode plan,
        string? idempotencyKey,
        CancellationToken cancellationToken = default);

    Task<PaymentStatusDto> GetAsync(
        int userId,
        bool isAdmin,
        int paymentId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AdminPaymentDto>> GetAllAsync(
        int take,
        CancellationToken cancellationToken = default);

    Task<PaymentWebhookOutcome> HandleWebhookAsync(
        string rawPayload,
        string? hmac,
        CancellationToken cancellationToken = default);

    Task<RefundPaymentResponse> RefundAsync(
        int adminUserId,
        int paymentId,
        string? reason,
        CancellationToken cancellationToken = default);
}
