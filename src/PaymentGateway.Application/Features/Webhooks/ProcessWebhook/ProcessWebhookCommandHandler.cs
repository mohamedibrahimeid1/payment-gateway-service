using System.Text.Json;
using MediatR;
using Microsoft.Extensions.Logging;
using PaymentGateway.Application.Abstractions;
using PaymentGateway.Application.Contracts.Events;
using PaymentGateway.Application.Contracts.Payments;
using PaymentGateway.Application.Contracts.Webhooks;
using PaymentGateway.Application.Exceptions;
using PaymentGateway.Application.Mapping;
using PaymentGateway.Domain.Entities;
using PaymentGateway.Domain.Enums;
using PaymentGateway.Domain.Exceptions;

namespace PaymentGateway.Application.Features.Webhooks.ProcessWebhook;

public sealed class ProcessWebhookCommandHandler : IRequestHandler<ProcessWebhookCommand, WebhookProcessResult>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IWebhookSignatureVerifier _signatureVerifier;
    private readonly IWebhookEventStore _webhookEvents;
    private readonly IPaymentRepository _payments;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IIntegrationEventPublisher _events;
    private readonly IClock _clock;
    private readonly ILogger<ProcessWebhookCommandHandler> _logger;

    public ProcessWebhookCommandHandler(
        IWebhookSignatureVerifier signatureVerifier,
        IWebhookEventStore webhookEvents,
        IPaymentRepository payments,
        IUnitOfWork unitOfWork,
        IIntegrationEventPublisher events,
        IClock clock,
        ILogger<ProcessWebhookCommandHandler> logger)
    {
        _signatureVerifier = signatureVerifier;
        _webhookEvents = webhookEvents;
        _payments = payments;
        _unitOfWork = unitOfWork;
        _events = events;
        _clock = clock;
        _logger = logger;
    }

    public async Task<WebhookProcessResult> Handle(ProcessWebhookCommand request, CancellationToken cancellationToken)
    {
        if (!_signatureVerifier.Verify(request.ProviderName, request.RawBody, request.SignatureHeader))
        {
            throw new UnauthorizedWebhookException();
        }

        ProviderWebhookPayload payload;
        try
        {
            payload = JsonSerializer.Deserialize<ProviderWebhookPayload>(request.RawBody, JsonOptions)
                      ?? throw new ApplicationValidationException(new Dictionary<string, string[]>
                      {
                          ["body"] = ["Webhook payload is empty."]
                      });
        }
        catch (JsonException)
        {
            throw new ApplicationValidationException(new Dictionary<string, string[]>
            {
                ["body"] = ["Webhook payload is not valid JSON."]
            });
        }

        if (string.IsNullOrWhiteSpace(payload.EventId) || string.IsNullOrWhiteSpace(payload.EventType))
        {
            throw new ApplicationValidationException(new Dictionary<string, string[]>
            {
                ["eventId"] = ["EventId and EventType are required."]
            });
        }

        var recorded = await _webhookEvents.TryRecordAsync(
            request.ProviderName,
            payload.EventId,
            payload.EventType,
            cancellationToken);

        if (!recorded)
        {
            _logger.LogInformation(
                "Ignoring duplicate webhook {EventId} from {Provider}",
                payload.EventId,
                request.ProviderName);

            var existing = await FindPaymentAsync(payload, cancellationToken);
            return new WebhookProcessResult(true, existing is null ? null : PaymentMapper.ToDto(existing));
        }

        var payment = await FindPaymentAsync(payload, cancellationToken)
                      ?? throw new PaymentNotFoundException(payload.PaymentId ?? Guid.Empty);

        await ApplyEventAsync(payment, payload, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new WebhookProcessResult(false, PaymentMapper.ToDto(payment));
    }

    private async Task<Payment?> FindPaymentAsync(ProviderWebhookPayload payload, CancellationToken cancellationToken)
    {
        if (payload.PaymentId is { } paymentId && paymentId != Guid.Empty)
        {
            return await _payments.GetByIdAsync(paymentId, cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(payload.ProviderTransactionId))
        {
            return await _payments.GetByProviderTransactionIdAsync(payload.ProviderTransactionId, cancellationToken);
        }

        return null;
    }

    private async Task ApplyEventAsync(Payment payment, ProviderWebhookPayload payload, CancellationToken cancellationToken)
    {
        var eventType = payload.EventType.Trim().ToLowerInvariant();
        var now = _clock.UtcNow;

        switch (eventType)
        {
            case "payment.authorized":
                if (payment.Status == PaymentStatus.Pending)
                {
                    var txId = payload.ProviderTransactionId ?? payment.ProviderTransactionId
                               ?? throw new DomainException("Webhook is missing providerTransactionId.");
                    payment.MarkAuthorized(txId, now);
                }
                break;

            case "payment.captured":
            case "payment.completed":
                if (payment.Status is PaymentStatus.Captured or PaymentStatus.PartiallyRefunded or PaymentStatus.Refunded)
                {
                    break;
                }

                var captureTx = payload.ProviderTransactionId ?? payment.ProviderTransactionId
                                ?? throw new DomainException("Webhook is missing providerTransactionId.");
                payment.ApplyProviderCapture(captureTx, now);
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
                break;

            case "payment.failed":
                if (payment.Status is PaymentStatus.Failed)
                {
                    break;
                }

                payment.MarkFailed(payload.FailureReason ?? "Provider reported failure.", now);
                await _events.PublishAsync(
                    new PaymentFailed(
                        payment.Id,
                        payment.MerchantReference,
                        payment.Amount,
                        payment.Currency,
                        payment.ProviderName,
                        payment.FailureReason!,
                        payment.UpdatedAt),
                    cancellationToken);
                break;

            default:
                _logger.LogInformation("Unhandled webhook event type {EventType} for payment {PaymentId}", payload.EventType, payment.Id);
                break;
        }
    }
}
