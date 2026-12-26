using MediatR;
using Microsoft.Extensions.Logging;
using PaymentGateway.Application.Abstractions;
using PaymentGateway.Application.Contracts.Events;
using PaymentGateway.Application.Contracts.Payments;
using PaymentGateway.Application.Exceptions;
using PaymentGateway.Application.Mapping;
using PaymentGateway.Domain.Enums;
using PaymentGateway.Domain.Exceptions;

namespace PaymentGateway.Application.Features.Payments.Commands.CapturePayment;

public sealed class CapturePaymentCommandHandler : IRequestHandler<CapturePaymentCommand, PaymentDto>
{
    private readonly IPaymentRepository _payments;
    private readonly IPaymentProviderResolver _providers;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IIntegrationEventPublisher _events;
    private readonly IClock _clock;
    private readonly ILogger<CapturePaymentCommandHandler> _logger;

    public CapturePaymentCommandHandler(
        IPaymentRepository payments,
        IPaymentProviderResolver providers,
        IUnitOfWork unitOfWork,
        IIntegrationEventPublisher events,
        IClock clock,
        ILogger<CapturePaymentCommandHandler> logger)
    {
        _payments = payments;
        _providers = providers;
        _unitOfWork = unitOfWork;
        _events = events;
        _clock = clock;
        _logger = logger;
    }

    public async Task<PaymentDto> Handle(CapturePaymentCommand request, CancellationToken cancellationToken)
    {
        var payment = await _payments.GetByIdAsync(request.PaymentId, cancellationToken)
                      ?? throw new PaymentNotFoundException(request.PaymentId);

        if (payment.Status == PaymentStatus.Captured)
        {
            return PaymentMapper.ToDto(payment);
        }

        if (payment.Status != PaymentStatus.Authorized)
        {
            throw new InvalidPaymentStateException(payment.Id, payment.Status, "capture");
        }

        var provider = _providers.ResolveByName(payment.ProviderName);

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
            throw new ProviderCommunicationException(provider.Name, "The payment provider could not capture the payment.", ex);
        }

        if (!capture.Succeeded)
        {
            payment.MarkFailed(capture.FailureReason ?? "Capture declined.", _clock.UtcNow);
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
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return PaymentMapper.ToDto(payment);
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
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Captured payment {PaymentId}", payment.Id);
        return PaymentMapper.ToDto(payment);
    }
}
