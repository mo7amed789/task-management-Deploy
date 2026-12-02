
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Task_Management_API.Exceptions;

namespace Task_Management_API.Exceptions;

public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;
    private readonly IProblemDetailsService _problemDetailsService;

    public GlobalExceptionHandler(
        ILogger<GlobalExceptionHandler> logger,
        IProblemDetailsService problemDetailsService)
    {
        _logger = logger;
        _problemDetailsService = problemDetailsService;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        _logger.LogError(
            exception,
            "An unhandled exception occurred. TraceId: {TraceId}",
            httpContext.TraceIdentifier);
        if (exception is PlanLimitExceededException)
        {
            httpContext.Response.StatusCode =
                StatusCodes.Status403Forbidden;

            var limitProblem = new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Plan limit reached.",
                Detail = exception.Message,
                Instance = httpContext.Request.Path
            };

            return await _problemDetailsService.TryWriteAsync(
                new ProblemDetailsContext
                {
                    HttpContext = httpContext,
                    Exception = exception,
                    ProblemDetails = limitProblem
                });
        }
        if (exception is ProSubscriptionRequiredException)
        {
            httpContext.Response.StatusCode =
                StatusCodes.Status403Forbidden;

            var problem = new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Pro subscription required.",
                Detail = exception.Message,
                Instance = httpContext.Request.Path
            };

            return await _problemDetailsService.TryWriteAsync(
                new ProblemDetailsContext
                {
                    HttpContext = httpContext,
                    Exception = exception,
                    ProblemDetails = problem
                });
        }
        if (exception is McpUsageLimitExceededException)
        {
            httpContext.Response.StatusCode =
                StatusCodes.Status403Forbidden;

            var usageProblem = new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "MCP usage limit reached.",
                Detail = exception.Message,
                Instance = httpContext.Request.Path
            };

            return await _problemDetailsService.TryWriteAsync(
                new ProblemDetailsContext
                {
                    HttpContext = httpContext,
                    Exception = exception,
                    ProblemDetails = usageProblem
                });
        }
        if (exception is PaymentNotFoundException)
        {
            httpContext.Response.StatusCode = StatusCodes.Status404NotFound;

            var notFoundProblem = new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Payment not found.",
                Detail = exception.Message,
                Instance = httpContext.Request.Path
            };

            return await _problemDetailsService.TryWriteAsync(
                new ProblemDetailsContext
                {
                    HttpContext = httpContext,
                    Exception = exception,
                    ProblemDetails = notFoundProblem
                });
        }
        if (exception is PaymentValidationException)
        {
            httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;

            var validationProblem = new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Invalid payment request.",
                Detail = exception.Message,
                Instance = httpContext.Request.Path
            };

            return await _problemDetailsService.TryWriteAsync(
                new ProblemDetailsContext
                {
                    HttpContext = httpContext,
                    Exception = exception,
                    ProblemDetails = validationProblem
                });
        }
        if (exception is PaymentConflictException)
        {
            httpContext.Response.StatusCode = StatusCodes.Status409Conflict;

            var conflictProblem = new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Payment already in progress.",
                Detail = exception.Message,
                Instance = httpContext.Request.Path
            };

            return await _problemDetailsService.TryWriteAsync(
                new ProblemDetailsContext
                {
                    HttpContext = httpContext,
                    Exception = exception,
                    ProblemDetails = conflictProblem
                });
        }
        if (exception is PaymentConfigurationException)
        {
            httpContext.Response.StatusCode =
                StatusCodes.Status503ServiceUnavailable;

            var configurationProblem = new ProblemDetails
            {
                Status = StatusCodes.Status503ServiceUnavailable,
                Title = "Payments are not available.",
                Detail = exception.Message,
                Instance = httpContext.Request.Path
            };

            return await _problemDetailsService.TryWriteAsync(
                new ProblemDetailsContext
                {
                    HttpContext = httpContext,
                    Exception = exception,
                    ProblemDetails = configurationProblem
                });
        }
        if (exception is PaymentProviderException)
        {
            httpContext.Response.StatusCode = StatusCodes.Status502BadGateway;

            var providerProblem = new ProblemDetails
            {
                Status = StatusCodes.Status502BadGateway,
                Title = "Payment provider error.",
                Detail = exception.Message,
                Instance = httpContext.Request.Path
            };

            return await _problemDetailsService.TryWriteAsync(
                new ProblemDetailsContext
                {
                    HttpContext = httpContext,
                    Exception = exception,
                    ProblemDetails = providerProblem
                });
        }
        var problemDetails = new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "An unexpected error occurred.",
            Detail = "The server could not complete the request.",
            Instance = httpContext.Request.Path
        };

        problemDetails.Extensions["traceId"] = httpContext.TraceIdentifier;

        httpContext.Response.StatusCode =
            StatusCodes.Status500InternalServerError;

        return await _problemDetailsService.TryWriteAsync(
            new ProblemDetailsContext
            {
                HttpContext = httpContext,
                Exception = exception,
                ProblemDetails = problemDetails
            });
    }
}
