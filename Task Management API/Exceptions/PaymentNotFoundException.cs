namespace Task_Management_API.Exceptions;

public sealed class PaymentNotFoundException : Exception
{
    public PaymentNotFoundException() : base("Payment not found.") { }
}
