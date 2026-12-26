using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using PaymentGateway.Application.Exceptions;
using PaymentGateway.Domain.Exceptions;

namespace PaymentGateway.Api.Middleware;

public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;
    private readonly IHostEnvironment _environment;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger, IHostEnvironment environment)
    {
        _logger = logger;
        _environment = environment;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (status, title, errors) = Map(exception);

        if (status >= StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(exception, "Unhandled exception");
        }
        else
        {
            _logger.LogWarning(exception, "Request failed with {StatusCode}", status);
        }

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = status >= 500 && !_environment.IsDevelopment()
                ? "An unexpected error occurred."
                : exception.Message,
            Instance = httpContext.Request.Path
        };

        if (errors is not null)
        {
            problem.Extensions["errors"] = errors;
        }

        problem.Extensions["traceId"] = httpContext.TraceIdentifier;

        httpContext.Response.StatusCode = status;
        await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
        return true;
    }

    private static (int Status, string Title, IDictionary<string, string[]>? Errors) Map(Exception exception) =>
        exception switch
        {
            ApplicationValidationException validation => (
                StatusCodes.Status400BadRequest,
                "Validation failed",
                validation.Errors),
            PaymentNotFoundException => (
                StatusCodes.Status404NotFound,
                "Payment not found",
                null),
            InvalidPaymentStateException => (
                StatusCodes.Status409Conflict,
                "Invalid payment state",
                null),
            ConflictException => (
                StatusCodes.Status409Conflict,
                "Conflict",
                null),
            UnsupportedPaymentMethodException => (
                StatusCodes.Status400BadRequest,
                "Unsupported payment method",
                null),
            DomainException => (
                StatusCodes.Status400BadRequest,
                "Domain rule violated",
                null),
            UnauthorizedWebhookException => (
                StatusCodes.Status401Unauthorized,
                "Invalid webhook signature",
                null),
            ProviderCommunicationException => (
                StatusCodes.Status502BadGateway,
                "Payment provider unavailable",
                null),
            _ => (
                StatusCodes.Status500InternalServerError,
                "Server error",
                null)
        };
}
