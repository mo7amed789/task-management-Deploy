using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Task_Management_API.Dtos.Payments;
using Task_Management_API.Services.Interfaces;

namespace Task_Management_API.Controllers;

[Route("[controller]")]
[ApiController]
[Authorize]
public sealed class PaymentsController : ControllerBase
{
    private readonly IPaymentService _paymentService;

    public PaymentsController(IPaymentService paymentService)
    {
        _paymentService = paymentService;
    }

    [HttpPost]
    [EnableRateLimiting("payments-create")]
    public async Task<ActionResult<CreatePaymentResponse>> Create(
        [FromBody] CreatePaymentRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized(new { message = "Invalid user identity." });
        }

        var response = await _paymentService.CreateAsync(
            userId,
            request.Plan,
            idempotencyKey,
            cancellationToken);

        return Ok(response);
    }

    [HttpGet]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<IEnumerable<AdminPaymentDto>>> List(
        [FromQuery] int? take,
        CancellationToken cancellationToken)
    {
        var payments = await _paymentService.GetAllAsync(
            take ?? 50,
            cancellationToken);

        return Ok(payments);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<PaymentStatusDto>> Get(
        int id,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized(new { message = "Invalid user identity." });
        }

        var payment = await _paymentService.GetAsync(
            userId,
            User.IsInRole("Admin"),
            id,
            cancellationToken);

        return Ok(payment);
    }

    [HttpPost("{id:int}/refund")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<RefundPaymentResponse>> Refund(
        int id,
        [FromBody] RefundPaymentRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var adminUserId))
        {
            return Unauthorized(new { message = "Invalid user identity." });
        }

        var response = await _paymentService.RefundAsync(
            adminUserId,
            id,
            request.Reason,
            cancellationToken);

        return Ok(response);
    }

    [HttpPost("webhook/paymob")]
    [AllowAnonymous]
    public async Task<IActionResult> PaymobWebhook(
        [FromQuery] string? hmac,
        CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(Request.Body);
        var rawPayload = await reader.ReadToEndAsync(cancellationToken);

        var outcome = await _paymentService.HandleWebhookAsync(
            rawPayload,
            hmac,
            cancellationToken);

        return outcome switch
        {
            PaymentWebhookOutcome.Accepted or PaymentWebhookOutcome.Ignored =>
                Ok(new { received = true }),
            PaymentWebhookOutcome.InvalidSignature => Unauthorized(),
            PaymentWebhookOutcome.InvalidPayload => BadRequest(),
            PaymentWebhookOutcome.AmountMismatch => BadRequest(),
            _ => Ok(new { received = true })
        };
    }

    private bool TryGetUserId(out int userId)
    {
        var claim = User.FindFirst(ClaimTypes.NameIdentifier);

        return int.TryParse(claim?.Value, out userId);
    }
}
