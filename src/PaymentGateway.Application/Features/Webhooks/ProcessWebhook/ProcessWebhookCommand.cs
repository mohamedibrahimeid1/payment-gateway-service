using MediatR;
using PaymentGateway.Application.Contracts.Payments;

namespace PaymentGateway.Application.Features.Webhooks.ProcessWebhook;

public sealed record ProcessWebhookCommand(
    string ProviderName,
    string RawBody,
    string? SignatureHeader) : IRequest<WebhookProcessResult>;

public sealed record WebhookProcessResult(
    bool Duplicate,
    PaymentDto? Payment);
