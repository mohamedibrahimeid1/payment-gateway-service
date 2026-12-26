using System.Text.Json;
using System.Text.Json.Serialization;
using MediatR;
using Microsoft.Extensions.Logging;
using PaymentGateway.Application.Abstractions;
using PaymentGateway.Application.Contracts.Events;
using PaymentGateway.Application.Contracts.Payments;
using PaymentGateway.Application.Exceptions;
using PaymentGateway.Application.Mapping;
using PaymentGateway.Domain.Entities;
using PaymentGateway.Domain.Enums;

namespace PaymentGateway.Application.Features.Payments.Commands.CreatePayment;

public sealed class CreatePaymentCommandHandler : IRequestHandler<CreatePaymentCommand, PaymentDto>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly IPaymentRepository _payments;
    private readonly IPaymentProviderResolver _providers;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IIntegrationEventPublisher _events;
    private readonly IIdempotencyStore _idempotency;
    private readonly IClock _clock;
    private readonly ILogger<CreatePaymentCommandHandler> _logger;

    public CreatePaymentCommandHandler(
        IPaymentRepository payments,
        IPaymentProviderResolver providers,
        IUnitOfWork unitOfWork,
        IIntegrationEventPublisher events,
        IIdempotencyStore idempotency,
        IClock clock,
        ILogger<CreatePaymentCommandHandler> logger)
    {
        _payments = payments;
        _providers = providers;
        _unitOfWork = unitOfWork;
        _events = events;
        _idempotency = idempotency;
        _clock = clock;
        _logger = logger;
    }

    public async Task<PaymentDto> Handle(CreatePaymentCommand request, CancellationToken cancellationToken)
    {
        var requestHash = ComputeRequestHash(request);

        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            var lookup = await _idempotency.TryBeginAsync(request.IdempotencyKey, requestHash, cancellationToken);
            switch (lookup.Status)
            {
                case IdempotencyLookupStatus.Replay when lookup.ResponseBody is not null:
                    return JsonSerializer.Deserialize<PaymentDto>(lookup.ResponseBody, JsonOptions)
                           ?? throw new ConflictException("Stored idempotent response could not be deserialized.");
                case IdempotencyLookupStatus.Conflict:
                    throw new ConflictException("Idempotency-Key was reused with a different request payload.");
                case IdempotencyLookupStatus.InProgress:
                    throw new ConflictException("A request with this Idempotency-Key is already in progress.");
            }
        }

        try
        {
            var dto = await ProcessAsync(request, cancellationToken);

            if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
            {
                await _idempotency.CompleteAsync(
                    request.IdempotencyKey,
                    StatusCodes.Created,
                    JsonSerializer.Serialize(dto, JsonOptions),
                    cancellationToken);
            }

            return dto;
        }
        catch
        {
            if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
            {
                await _idempotency.AbandonAsync(request.IdempotencyKey, cancellationToken);
            }

            throw;
        }
    }

    private async Task<PaymentDto> ProcessAsync(CreatePaymentCommand request, CancellationToken cancellationToken)
    {
        var provider = _providers.Resolve(request.Method);
        var now = _clock.UtcNow;

        var payment = Payment.Create(
            request.MerchantReference,
            request.Amount,
            request.Currency,
            request.Method,
            provider.Name,
            request.CustomerEmail,
            request.PaymentToken,
            now);

        await _payments.AddAsync(payment, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Created payment {PaymentId} via {Provider} for {Amount} {Currency}",
            payment.Id,
            provider.Name,
            payment.Amount,
            payment.Currency);

        ProviderAuthorizationResult authorization;
        try
        {
            authorization = await provider.AuthorizeAsync(
                new ProviderAuthorizationRequest(
                    payment.Id,
                    payment.Amount,
                    payment.Currency,
                    payment.PaymentToken,
                    payment.CustomerEmail,
                    payment.MerchantReference),
                cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            payment.MarkFailed("Provider authorization failed.", _clock.UtcNow);
            await PublishFailedAsync(payment, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            throw new ProviderCommunicationException(provider.Name, "The payment provider could not authorize the payment.", ex);
        }

        if (!authorization.Succeeded || string.IsNullOrWhiteSpace(authorization.ProviderTransactionId))
        {
            payment.MarkFailed(authorization.FailureReason ?? "Authorization declined.", _clock.UtcNow);
            await PublishFailedAsync(payment, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return PaymentMapper.ToDto(payment);
        }

        payment.MarkAuthorized(authorization.ProviderTransactionId, _clock.UtcNow);

        if (request.CaptureImmediately)
        {
            await CaptureInternalAsync(payment, provider, cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return PaymentMapper.ToDto(payment);
    }

    private async Task CaptureInternalAsync(Payment payment, IPaymentProvider provider, CancellationToken cancellationToken)
    {
        ProviderCaptureResult capture;
        try
        {
            capture = await provider.CaptureAsync(
                new ProviderCaptureRequest(
                    payment.Id,
                    payment.ProviderTransactionId!,
                    payment.Amount,
                    payment.Currency),
                cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            payment.MarkFailed("Provider capture failed.", _clock.UtcNow);
            await PublishFailedAsync(payment, cancellationToken);
            throw new ProviderCommunicationException(provider.Name, "The payment provider could not capture the payment.", ex);
        }

        if (!capture.Succeeded)
        {
            payment.MarkFailed(capture.FailureReason ?? "Capture declined.", _clock.UtcNow);
            await PublishFailedAsync(payment, cancellationToken);
            return;
        }

        payment.MarkCaptured(_clock.UtcNow);
        await _events.PublishAsync(
            new PaymentCompleted(
                payment.Id,
                payment.MerchantReference,
                payment.Amount,
                payment.Currency,
                payment.ProviderName,
                payment.ProviderTransactionId!,
                payment.UpdatedAt),
            cancellationToken);
    }

    private Task PublishFailedAsync(Payment payment, CancellationToken cancellationToken) =>
        _events.PublishAsync(
            new PaymentFailed(
                payment.Id,
                payment.MerchantReference,
                payment.Amount,
                payment.Currency,
                payment.ProviderName,
                payment.FailureReason ?? "Payment failed.",
                payment.UpdatedAt),
            cancellationToken);

    private static string ComputeRequestHash(CreatePaymentCommand request)
    {
        var canonical = JsonSerializer.Serialize(
            new
            {
                request.MerchantReference,
                request.Amount,
                Currency = request.Currency.ToUpperInvariant(),
                request.Method,
                request.PaymentToken,
                request.CustomerEmail,
                request.CaptureImmediately
            },
            JsonOptions);

        var bytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexString(bytes);
    }

    // Avoid taking a dependency on ASP.NET in Application; 201 is the create status.
    private static class StatusCodes
    {
        public const int Created = 201;
    }
}
