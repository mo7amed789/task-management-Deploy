namespace Task_Management_API.Exceptions;

public sealed class PaymentValidationException : Exception
{
    public PaymentValidationException(string message) : base(message) { }
}

public sealed class PaymentConflictException : Exception
{
    public PaymentConflictException(string message) : base(message) { }
}

public sealed class PaymentConfigurationException : Exception
{
    public PaymentConfigurationException(string message) : base(message) { }
}

public sealed class PaymentProviderException : Exception
{
    public PaymentProviderException(string message) : base(message) { }
}
