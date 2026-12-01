namespace Task_Management_API.Exceptions;

public sealed class PlanLimitExceededException : Exception
{
    public PlanLimitExceededException(string message)
        : base(message)
    {
    }
}