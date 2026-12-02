using System.ComponentModel.DataAnnotations;

namespace Task_Management_API.Dtos.Payments;

public sealed class RefundPaymentRequest
{
    [MaxLength(500)]
    public string? Reason { get; set; }
}
