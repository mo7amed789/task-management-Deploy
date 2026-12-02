using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Task_Management_API.Data;
using Task_Management_API.Dtos.Payments;
using Task_Management_API.Enums;
using Task_Management_API.Exceptions;
using Task_Management_API.Models.Subscription;
using Task_Management_API.Services.Interfaces;

namespace Task_Management_API.Services;

public sealed class PaymentService : IPaymentService
{
    private readonly AppDbContext _db;
    private readonly IPaymentProvider _provider;
    private readonly IConfiguration _configuration;
    private readonly ILogger<PaymentService> _logger;

    public PaymentService(
        AppDbContext db,
        IPaymentProvider provider,
        IConfiguration configuration,
        ILogger<PaymentService> logger)
    {
        _db = db;
        _provider = provider;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<CreatePaymentResponse> CreateAsync(
        int userId,
        PlanCode plan,
        string? idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            throw new PaymentValidationException(
                "An Idempotency-Key header is required.");
        }

        idempotencyKey = idempotencyKey.Trim();

        if (idempotencyKey.Length > 200)
        {
            throw new PaymentValidationException(
                "The Idempotency-Key header is too long.");
        }

        if (plan == PlanCode.Free)
        {
            throw new PaymentValidationException(
                "The free plan cannot be purchased.");
        }

        if (!_provider.IsConfigured)
        {
            throw new PaymentConfigurationException(
                "Online payments are not configured yet.");
        }

        var user = await _db.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == userId, cancellationToken);

        if (user is null)
        {
            throw new PaymentNotFoundException();
        }

        var planEntity = await _db.Plans
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.Code == plan, cancellationToken);

        if (planEntity is null || planEntity.PriceMinor <= 0)
        {
            throw new PaymentConfigurationException(
                "This plan does not have a configured price.");
        }

        var requestHash = ComputeRequestHash(userId, planEntity.Id);

        var existing = await _db.Payments
            .Include(x => x.Plan)
            .SingleOrDefaultAsync(
                x => x.IdempotencyKey == idempotencyKey,
                cancellationToken);

        if (existing is not null)
        {
            if (existing.UserId != userId)
            {
                throw new PaymentConflictException(
                    "This idempotency key is already in use.");
            }

            if (!string.Equals(
                    existing.IdempotencyRequestHash,
                    requestHash,
                    StringComparison.Ordinal))
            {
                throw new PaymentConflictException(
                    "This idempotency key was used for a different request.");
            }

            if (existing.Status == PaymentStatus.Paid)
            {
                return new CreatePaymentResponse
                {
                    PaymentId = existing.Id,
                    Status = existing.Status.ToString(),
                    CheckoutUrl = string.Empty,
                    AmountMinor = existing.AmountMinor,
                    Currency = existing.Currency
                };
            }

            if (existing.Status == PaymentStatus.Pending &&
                !string.IsNullOrWhiteSpace(existing.CheckoutUrl))
            {
                return new CreatePaymentResponse
                {
                    PaymentId = existing.Id,
                    Status = existing.Status.ToString(),
                    CheckoutUrl = existing.CheckoutUrl,
                    AmountMinor = existing.AmountMinor,
                    Currency = existing.Currency
                };
            }

            throw new PaymentConflictException(
                "A payment for this request is already in progress.");
        }

        var now = DateTime.UtcNow;

        var payment = new Payment
        {
            UserId = userId,
            PlanId = planEntity.Id,
            AmountMinor = planEntity.PriceMinor,
            Currency = planEntity.Currency,
            Status = PaymentStatus.Pending,
            Provider = _provider.Name,
            IdempotencyKey = idempotencyKey,
            IdempotencyRequestHash = requestHash,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.Payments.Add(payment);

        _db.PaymentEvents.Add(new PaymentEvent
        {
            Payment = payment,
            ActorUserId = userId,
            Action = "created",
            Outcome = "pending",
            AmountMinor = payment.AmountMinor,
            CreatedAt = now
        });

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            throw new PaymentConflictException(
                "A payment for this request is already in progress.");
        }

        var frontendBaseUrl = (_configuration["Payments:FrontendBaseUrl"] ??
                               "http://localhost:3000").TrimEnd('/');

        var publicBaseUrl = (_configuration["Payments:PublicBaseUrl"] ??
                             "https://localhost:7276").TrimEnd('/');

        var intentionRequest = new PaymentIntentionRequest
        {
            PaymentId = payment.Id,
            AmountMinor = payment.AmountMinor,
            Currency = payment.Currency,
            Description = $"{planEntity.Name} plan",
            CustomerName = user.Name,
            CustomerEmail = user.Email,
            NotificationUrl = $"{publicBaseUrl}/Payments/webhook/paymob",
            RedirectionUrl = $"{frontendBaseUrl}/?payment={payment.Id}"
        };

        PaymentIntention intention;

        try
        {
            intention = await _provider.CreateIntentionAsync(
                intentionRequest,
                cancellationToken);
        }
        catch (Exception exception) when (
            exception is PaymentProviderException or PaymentConfigurationException)
        {
            payment.Status = PaymentStatus.Unknown;
            payment.FailureCode = "provider_unavailable";
            payment.UpdatedAt = DateTime.UtcNow;

            _db.PaymentEvents.Add(new PaymentEvent
            {
                PaymentId = payment.Id,
                ActorUserId = userId,
                Action = "checkout",
                Outcome = "failed",
                Detail = "Checkout creation failed; reconcile with the provider.",
                AmountMinor = payment.AmountMinor,
                CreatedAt = payment.UpdatedAt
            });

            await _db.SaveChangesAsync(cancellationToken);

            throw;
        }

        payment.ProviderOrderId = intention.ProviderOrderId;
        payment.CheckoutUrl = intention.CheckoutUrl;
        payment.UpdatedAt = DateTime.UtcNow;

        _db.PaymentEvents.Add(new PaymentEvent
        {
            PaymentId = payment.Id,
            ActorUserId = userId,
            Action = "checkout",
            Outcome = "created",
            AmountMinor = payment.AmountMinor,
            CreatedAt = payment.UpdatedAt
        });

        await _db.SaveChangesAsync(cancellationToken);

        return new CreatePaymentResponse
        {
            PaymentId = payment.Id,
            Status = payment.Status.ToString(),
            CheckoutUrl = payment.CheckoutUrl,
            AmountMinor = payment.AmountMinor,
            Currency = payment.Currency
        };
    }

    public async Task<PaymentStatusDto> GetAsync(
        int userId,
        bool isAdmin,
        int paymentId,
        CancellationToken cancellationToken = default)
    {
        var payment = await _db.Payments
            .AsNoTracking()
            .Include(x => x.Plan)
            .SingleOrDefaultAsync(x => x.Id == paymentId, cancellationToken);

        if (payment is null || (!isAdmin && payment.UserId != userId))
        {
            throw new PaymentNotFoundException();
        }

        return new PaymentStatusDto
        {
            PaymentId = payment.Id,
            Plan = payment.Plan.Code.ToString(),
            Status = payment.Status.ToString(),
            AmountMinor = payment.AmountMinor,
            Currency = payment.Currency,
            Provider = payment.Provider,
            FailureCode = payment.FailureCode,
            CreatedAt = payment.CreatedAt,
            PaidAt = payment.PaidAt,
            RefundedAt = payment.RefundedAt
        };
    }

    public async Task<IReadOnlyList<AdminPaymentDto>> GetAllAsync(
        int take,
        CancellationToken cancellationToken = default)
    {
        var limit = take is <= 0 or > 200 ? 50 : take;

        return await _db.Payments
            .AsNoTracking()
            .OrderByDescending(x => x.Id)
            .Take(limit)
            .Select(x => new AdminPaymentDto
            {
                PaymentId = x.Id,
                UserId = x.UserId,
                UserName = x.User.Name,
                UserEmail = x.User.Email,
                Plan = x.Plan.Code.ToString(),
                Status = x.Status.ToString(),
                AmountMinor = x.AmountMinor,
                Currency = x.Currency,
                Provider = x.Provider,
                FailureCode = x.FailureCode,
                CreatedAt = x.CreatedAt,
                PaidAt = x.PaidAt,
                RefundedAt = x.RefundedAt
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<PaymentWebhookOutcome> HandleWebhookAsync(
        string rawPayload,
        string? hmac,
        CancellationToken cancellationToken = default)
    {
        if (!_provider.VerifyWebhookSignature(rawPayload, hmac))
        {
            _logger.LogWarning(
                "Rejected a payment webhook with an invalid HMAC signature.");

            return PaymentWebhookOutcome.InvalidSignature;
        }

        JsonDocument document;

        try
        {
            document = JsonDocument.Parse(rawPayload);
        }
        catch (JsonException)
        {
            return PaymentWebhookOutcome.InvalidPayload;
        }

        using (document)
        {
            if (!document.RootElement.TryGetProperty("obj", out var obj) ||
                !obj.TryGetProperty("order", out var order))
            {
                return PaymentWebhookOutcome.InvalidPayload;
            }

            var orderId = Scalar(order, "id");

            int? paymentId = null;
            var reference = order.TryGetProperty(
                "merchant_order_id",
                out var referenceElement) &&
                referenceElement.ValueKind == JsonValueKind.String
                    ? referenceElement.GetString()
                    : null;

            if (!string.IsNullOrWhiteSpace(reference) &&
                reference.StartsWith("payment:", StringComparison.Ordinal) &&
                int.TryParse(reference["payment:".Length..], out var parsedId))
            {
                paymentId = parsedId;
            }

            Payment? payment = null;

            if (paymentId.HasValue)
            {
                payment = await _db.Payments
                    .Include(x => x.Plan)
                    .SingleOrDefaultAsync(
                        x => x.Id == paymentId.Value,
                        cancellationToken);
            }

            if (payment is null && !string.IsNullOrWhiteSpace(orderId))
            {
                payment = await _db.Payments
                    .Include(x => x.Plan)
                    .SingleOrDefaultAsync(
                        x => x.ProviderOrderId == orderId,
                        cancellationToken);
            }

            if (payment is null)
            {
                _logger.LogWarning(
                    "Received a payment webhook for an unknown order {OrderId}.",
                    orderId);

                return PaymentWebhookOutcome.Ignored;
            }

            if (TryGetInt64(obj, "amount_cents", out var amountMinor) &&
                amountMinor != payment.AmountMinor)
            {
                _logger.LogWarning(
                    "Payment webhook amount mismatch for payment {PaymentId}.",
                    payment.Id);

                return PaymentWebhookOutcome.AmountMismatch;
            }

            var currency = Scalar(obj, "currency");

            if (!string.IsNullOrWhiteSpace(currency) &&
                !string.Equals(currency, payment.Currency, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning(
                    "Payment webhook currency mismatch for payment {PaymentId}.",
                    payment.Id);

                return PaymentWebhookOutcome.AmountMismatch;
            }

            var transactionId = Scalar(obj, "id");

            if (string.IsNullOrWhiteSpace(transactionId))
            {
                return PaymentWebhookOutcome.InvalidPayload;
            }

            if (payment.ProviderTransactionId == transactionId &&
                payment.Status == PaymentStatus.Paid)
            {
                return PaymentWebhookOutcome.Accepted;
            }

            if (payment.Status == PaymentStatus.Refunded)
            {
                return PaymentWebhookOutcome.Ignored;
            }

            var duplicate = await _db.Payments
                .AsNoTracking()
                .AnyAsync(
                    x => x.ProviderTransactionId == transactionId &&
                         x.Id != payment.Id,
                    cancellationToken);

            if (duplicate)
            {
                _logger.LogWarning(
                    "Payment webhook transaction {TransactionId} is already attached to another payment.",
                    transactionId);

                return PaymentWebhookOutcome.Ignored;
            }

            var success = TryGetBoolean(obj, "success", out var successValue) && successValue;
            var pending = TryGetBoolean(obj, "pending", out var pendingValue) && pendingValue;
            var errorOccured = TryGetBoolean(obj, "error_occured", out var errorValue) && errorValue;

            if (pending)
            {
                return PaymentWebhookOutcome.Ignored;
            }

            var isCancelled =
                TryGetBoolean(order, "is_cancel", out var cancelValue) && cancelValue;

            if (success && !errorOccured)
            {
                if (payment.Status is not (PaymentStatus.Pending or PaymentStatus.Unknown))
                {
                    return PaymentWebhookOutcome.Ignored;
                }

                await FulfillAsync(
                    payment,
                    transactionId,
                    cancellationToken);

                return PaymentWebhookOutcome.Accepted;
            }

            if (payment.Status == PaymentStatus.Paid)
            {
                return PaymentWebhookOutcome.Ignored;
            }

            var now = DateTime.UtcNow;

            payment.Status = isCancelled
                ? PaymentStatus.Cancelled
                : PaymentStatus.Failed;

            payment.FailureCode = FailureCode(obj);
            payment.UpdatedAt = now;

            _db.PaymentEvents.Add(new PaymentEvent
            {
                PaymentId = payment.Id,
                Action = "webhook",
                Outcome = payment.Status.ToString().ToLowerInvariant(),
                Detail = payment.FailureCode,
                AmountMinor = payment.AmountMinor,
                CreatedAt = now
            });

            await _db.SaveChangesAsync(cancellationToken);

            return PaymentWebhookOutcome.Accepted;
        }
    }

    public async Task<RefundPaymentResponse> RefundAsync(
        int adminUserId,
        int paymentId,
        string? reason,
        CancellationToken cancellationToken = default)
    {
        var payment = await _db.Payments
            .Include(x => x.Plan)
            .SingleOrDefaultAsync(x => x.Id == paymentId, cancellationToken);

        if (payment is null)
        {
            throw new PaymentNotFoundException();
        }

        if (payment.Status != PaymentStatus.Paid)
        {
            throw new PaymentConflictException(
                "Only paid payments can be refunded.");
        }

        if (string.IsNullOrWhiteSpace(payment.ProviderTransactionId))
        {
            throw new PaymentConflictException(
                "This payment has no provider transaction to refund.");
        }

        var result = await _provider.RefundAsync(
            payment.ProviderTransactionId,
            payment.AmountMinor,
            cancellationToken);

        var now = DateTime.UtcNow;

        if (!result.Succeeded)
        {
            _db.PaymentEvents.Add(new PaymentEvent
            {
                PaymentId = payment.Id,
                ActorUserId = adminUserId,
                Action = "refund",
                Outcome = "failed",
                Detail = string.IsNullOrWhiteSpace(reason)
                    ? "Refund request was rejected by the provider."
                    : Truncate(reason, 500),
                AmountMinor = payment.AmountMinor,
                CreatedAt = now
            });

            await _db.SaveChangesAsync(cancellationToken);

            throw new PaymentProviderException(
                "The payment provider rejected the refund.");
        }

        await using var transaction =
            await _db.Database.BeginTransactionAsync(cancellationToken);

        payment.Status = PaymentStatus.Refunded;
        payment.RefundedAt = now;
        payment.UpdatedAt = now;

        if (payment.SubscriptionId.HasValue)
        {
            var subscription = await _db.Subscriptions
                .SingleOrDefaultAsync(
                    x => x.Id == payment.SubscriptionId.Value,
                    cancellationToken);

            if (subscription is not null &&
                subscription.Status == SubscriptionStatus.Active)
            {
                subscription.Status = SubscriptionStatus.Cancelled;
            }
        }

        _db.PaymentEvents.Add(new PaymentEvent
        {
            PaymentId = payment.Id,
            ActorUserId = adminUserId,
            Action = "refund",
            Outcome = "succeeded",
            Detail = string.IsNullOrWhiteSpace(reason)
                ? "Full refund processed."
                : Truncate(reason, 500),
            AmountMinor = payment.AmountMinor,
            CreatedAt = now
        });

        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new RefundPaymentResponse
        {
            PaymentId = payment.Id,
            Status = payment.Status.ToString(),
            AmountMinor = payment.AmountMinor,
            RefundedAt = payment.RefundedAt
        };
    }

    private async Task FulfillAsync(
        Payment payment,
        string transactionId,
        CancellationToken cancellationToken)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync(cancellationToken);

        var now = DateTime.UtcNow;

        payment.Status = PaymentStatus.Paid;
        payment.ProviderTransactionId = transactionId;
        payment.PaidAt = now;
        payment.UpdatedAt = now;
        payment.FailureCode = null;

        var durationDays = _configuration.GetValue<int?>(
            "Payments:SubscriptionDurationDays") ?? 30;

        var subscription = await _db.Subscriptions
            .Where(x =>
                x.UserId == payment.UserId &&
                x.PlanId == payment.PlanId &&
                x.Status == SubscriptionStatus.Active &&
                x.EndsAt > now)
            .OrderByDescending(x => x.EndsAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (subscription is null)
        {
            subscription = new Subscription
            {
                UserId = payment.UserId,
                PlanId = payment.PlanId,
                Status = SubscriptionStatus.Active,
                StartsAt = now,
                EndsAt = now.AddDays(durationDays),
                CreatedAt = now
            };

            _db.Subscriptions.Add(subscription);
        }
        else
        {
            subscription.EndsAt = subscription.EndsAt.AddDays(durationDays);
        }

        payment.Subscription = subscription;

        _db.PaymentEvents.Add(new PaymentEvent
        {
            PaymentId = payment.Id,
            Action = "paid",
            Outcome = "succeeded",
            AmountMinor = payment.AmountMinor,
            CreatedAt = now
        });

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            await transaction.RollbackAsync(cancellationToken);

            _logger.LogError(
                exception,
                "Failed to fulfill payment {PaymentId}.",
                payment.Id);

            throw;
        }
    }

    private static string ComputeRequestHash(int userId, int planId)
    {
        var bytes = SHA256.HashData(
            Encoding.UTF8.GetBytes($"user:{userId}|plan:{planId}"));

        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static bool TryGetBoolean(
        JsonElement element,
        string name,
        out bool value)
    {
        value = false;

        if (!element.TryGetProperty(name, out var property))
        {
            return false;
        }

        if (property.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            value = property.GetBoolean();
            return true;
        }

        return false;
    }

    private static bool TryGetInt64(
        JsonElement element,
        string name,
        out long value)
    {
        value = 0;

        if (!element.TryGetProperty(name, out var property))
        {
            return false;
        }

        if (property.ValueKind == JsonValueKind.Number &&
            property.TryGetInt64(out value))
        {
            return true;
        }

        return property.ValueKind == JsonValueKind.String &&
               long.TryParse(property.GetString(), out value);
    }

    private static string Scalar(JsonElement element, string name)
    {
        return element.ValueKind == JsonValueKind.Object &&
               element.TryGetProperty(name, out var value)
            ? Scalar(value)
            : string.Empty;
    }

    private static string Scalar(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString() ?? string.Empty,
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            JsonValueKind.Number => value.GetRawText(),
            _ => string.Empty
        };
    }

    private static string FailureCode(JsonElement obj)
    {
        var code = Scalar(obj, "txn_response_code");

        if (string.IsNullOrWhiteSpace(code) &&
            obj.TryGetProperty("data", out var data))
        {
            code = Scalar(data, "message");
        }

        return string.IsNullOrWhiteSpace(code)
            ? "declined"
            : Truncate(code, 100);
    }

    private static string Truncate(string value, int maxLength)
    {
        return value.Length <= maxLength
            ? value
            : value[..maxLength];
    }
}
