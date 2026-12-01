namespace Task_Management_API.Exceptions;

public sealed class ProSubscriptionRequiredException : Exception
{
    public ProSubscriptionRequiredException()
        : base("An active Pro subscription is required to use MCP.")
    {
    }
}