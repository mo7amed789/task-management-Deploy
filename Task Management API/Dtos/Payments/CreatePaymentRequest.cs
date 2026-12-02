using Task_Management_API.Enums;

namespace Task_Management_API.Dtos.Payments;

public sealed class CreatePaymentRequest
{
    public PlanCode Plan { get; set; }
}
