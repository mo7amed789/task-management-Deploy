using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Task_Management_API.Exceptions;
using Task_Management_API.Services.Interfaces;

namespace Task_Management_API.Services;

public sealed class PaymobPaymentProvider : IPaymentProvider
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<PaymobPaymentProvider> _logger;

    public PaymobPaymentProvider(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<PaymobPaymentProvider> logger)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    public string Name => "Paymob";

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(SecretKey) &&
        !string.IsNullOrWhiteSpace(PublicKey) &&
        !string.IsNullOrWhiteSpace(IntegrationId) &&
        !string.IsNullOrWhiteSpace(HmacSecret);

    private string BaseUrl =>
        (_configuration["Paymob:BaseUrl"] ?? "https://accept.paymob.com")
        .TrimEnd('/');

    private string CheckoutBaseUrl =>
        (_configuration["Paymob:CheckoutBaseUrl"] ?? "https://eg.checkout.paymob.com")
        .TrimEnd('/');

    private string SecretKey => _configuration["Paymob:SecretKey"] ?? string.Empty;

    private string PublicKey => _configuration["Paymob:PublicKey"] ?? string.Empty;

    private string IntegrationId => _configuration["Paymob:IntegrationId"] ?? string.Empty;

    private string HmacSecret => _configuration["Paymob:HmacSecret"] ?? string.Empty;

    private string BillingPhone =>
        _configuration["Paymob:BillingPhoneNumber"] ?? "NA";

    public async Task<PaymentIntention> CreateIntentionAsync(
        PaymentIntentionRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!IsConfigured)
        {
            throw new PaymentConfigurationException(
                "Online payments are not configured.");
        }

        if (!int.TryParse(IntegrationId, out var integrationId))
        {
            throw new PaymentConfigurationException(
                "The payment integration ID is not valid.");
        }

        var (firstName, lastName) = SplitName(request.CustomerName);

        var payload = new Dictionary<string, object?>
        {
            ["amount"] = request.AmountMinor,
            ["currency"] = request.Currency,
            ["payment_methods"] = new[] { integrationId },
            ["items"] = new[]
            {
                new Dictionary<string, object?>
                {
                    ["name"] = request.Description,
                    ["amount"] = request.AmountMinor,
                    ["quantity"] = 1
                }
            },
            ["billing_data"] = new Dictionary<string, object?>
            {
                ["first_name"] = firstName,
                ["last_name"] = lastName,
                ["email"] = request.CustomerEmail,
                ["phone_number"] = BillingPhone,
                ["street"] = "NA",
                ["building"] = "NA",
                ["floor"] = "NA",
                ["apartment"] = "NA",
                ["city"] = "NA",
                ["state"] = "NA",
                ["country"] = "EGY",
                ["postal_code"] = "NA"
            },
            ["customer"] = new Dictionary<string, object?>
            {
                ["first_name"] = firstName,
                ["last_name"] = lastName,
                ["email"] = request.CustomerEmail
            },
            ["special_reference"] = $"payment:{request.PaymentId}",
            ["notification_url"] = request.NotificationUrl,
            ["redirection_url"] = request.RedirectionUrl
        };

        using var httpRequest = new HttpRequestMessage(
            HttpMethod.Post,
            $"{BaseUrl}/v1/intention/");

        httpRequest.Headers.Authorization =
            new AuthenticationHeaderValue("Token", SecretKey);

        httpRequest.Content = JsonContent.Create(payload);

        var client = _httpClientFactory.CreateClient("Paymob");

        HttpResponseMessage response;

        try
        {
            response = await client.SendAsync(
                httpRequest,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new PaymentProviderException(
                "The payment provider did not respond in time.");
        }
        catch (HttpRequestException exception)
        {
            _logger.LogError(
                exception,
                "Paymob intention request failed for payment {PaymentId}.",
                request.PaymentId);

            throw new PaymentProviderException(
                "The payment provider could not be reached.");
        }

        using (response)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Paymob intention request rejected for payment {PaymentId} with status {Status}.",
                    request.PaymentId,
                    (int)response.StatusCode);

                throw new PaymentProviderException(
                    "The payment provider rejected the checkout request.");
            }

            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;

            var intentionId =
                root.TryGetProperty("id", out var idElement) &&
                idElement.ValueKind == JsonValueKind.String
                    ? idElement.GetString()
                    : null;

            var providerOrderId =
                root.TryGetProperty("intention_order_id", out var orderElement)
                    ? Scalar(orderElement)
                    : intentionId;

            var clientSecret =
                root.TryGetProperty("client_secret", out var secretElement) &&
                secretElement.ValueKind == JsonValueKind.String
                    ? secretElement.GetString()
                    : null;

            if (string.IsNullOrWhiteSpace(intentionId) ||
                string.IsNullOrWhiteSpace(clientSecret) ||
                string.IsNullOrWhiteSpace(providerOrderId))
            {
                _logger.LogError(
                    "Paymob intention response for payment {PaymentId} was incomplete.",
                    request.PaymentId);

                throw new PaymentProviderException(
                    "The payment provider returned an incomplete checkout response.");
            }

            var checkoutUrl =
                $"{CheckoutBaseUrl}/?publicKey={Uri.EscapeDataString(PublicKey)}" +
                $"&clientSecret={Uri.EscapeDataString(clientSecret)}";

            return new PaymentIntention
            {
                ProviderOrderId = providerOrderId,
                CheckoutUrl = checkoutUrl
            };
        }
    }

    public bool VerifyWebhookSignature(string rawPayload, string? hmac)
    {
        if (string.IsNullOrWhiteSpace(hmac) ||
            string.IsNullOrWhiteSpace(HmacSecret))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(rawPayload);

            if (!document.RootElement.TryGetProperty("obj", out var obj) ||
                !obj.TryGetProperty("order", out var order))
            {
                return false;
            }

            obj.TryGetProperty("source_data", out var sourceData);

            var values = new[]
            {
                Scalar(obj, "amount_cents"),
                Scalar(obj, "created_at"),
                Scalar(obj, "currency"),
                Scalar(obj, "error_occured"),
                Scalar(obj, "has_parent_transaction"),
                Scalar(obj, "id"),
                Scalar(obj, "integration_id"),
                Scalar(obj, "is_3d_secure"),
                Scalar(obj, "is_auth"),
                Scalar(obj, "is_capture"),
                Scalar(obj, "is_refunded"),
                Scalar(obj, "is_standalone_payment"),
                Scalar(obj, "is_voided"),
                Scalar(order, "id"),
                Scalar(obj, "owner"),
                Scalar(obj, "pending"),
                Scalar(sourceData, "pan"),
                Scalar(sourceData, "sub_type"),
                Scalar(sourceData, "type"),
                Scalar(obj, "success")
            };

            var concatenated = string.Concat(values);

            var computedBytes = HMACSHA512.HashData(
                Encoding.UTF8.GetBytes(HmacSecret),
                Encoding.UTF8.GetBytes(concatenated));

            var computed = Convert.ToHexString(computedBytes).ToLowerInvariant();
            var received = hmac.Trim().ToLowerInvariant();

            if (computed.Length != received.Length)
            {
                return false;
            }

            return CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(computed),
                Encoding.ASCII.GetBytes(received));
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public async Task<ProviderRefundResult> RefundAsync(
        string providerTransactionId,
        long amountMinor,
        CancellationToken cancellationToken = default)
    {
        if (!IsConfigured)
        {
            throw new PaymentConfigurationException(
                "Online payments are not configured.");
        }

        object transactionId = long.TryParse(
            providerTransactionId,
            out var numericTransactionId)
                ? numericTransactionId
                : providerTransactionId;

        var payload = new Dictionary<string, object?>
        {
            ["transaction_id"] = transactionId,
            ["amount_cents"] = amountMinor
        };

        using var httpRequest = new HttpRequestMessage(
            HttpMethod.Post,
            $"{BaseUrl}/api/acceptance/void_refund/refund");

        httpRequest.Headers.Authorization =
            new AuthenticationHeaderValue("Token", SecretKey);

        httpRequest.Content = JsonContent.Create(payload);

        var client = _httpClientFactory.CreateClient("Paymob");

        HttpResponseMessage response;

        try
        {
            response = await client.SendAsync(
                httpRequest,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new PaymentProviderException(
                "The payment provider did not respond in time.");
        }
        catch (HttpRequestException exception)
        {
            _logger.LogError(
                exception,
                "Paymob refund request failed for transaction {TransactionId}.",
                providerTransactionId);

            throw new PaymentProviderException(
                "The payment provider could not be reached.");
        }

        using (response)
        {
            if (response.IsSuccessStatusCode)
            {
                return new ProviderRefundResult { Succeeded = true };
            }

            _logger.LogWarning(
                "Paymob refund rejected for transaction {TransactionId} with status {Status}.",
                providerTransactionId,
                (int)response.StatusCode);

            return new ProviderRefundResult
            {
                Succeeded = false,
                FailureCode = "provider_rejected"
            };
        }
    }

    private static (string FirstName, string LastName) SplitName(string name)
    {
        var parts = (name ?? string.Empty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length == 0)
        {
            return ("Customer", "Customer");
        }

        if (parts.Length == 1)
        {
            return (parts[0], parts[0]);
        }

        return (parts[0], string.Join(' ', parts.Skip(1)));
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
}
