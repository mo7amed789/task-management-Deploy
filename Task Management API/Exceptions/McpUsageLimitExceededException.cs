namespace Task_Management_API.Exceptions;

public sealed class McpUsageLimitExceededException : Exception
{
    public McpUsageLimitExceededException(int monthlyLimit)
        : base($"The monthly MCP usage limit of {monthlyLimit} operations has been reached.")
    {
    }
}
