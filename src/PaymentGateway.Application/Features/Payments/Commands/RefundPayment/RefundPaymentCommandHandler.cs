using MediatR;
using Microsoft.Extensions.Logging;
using PaymentGateway.Application.Abstractions;
using PaymentGateway.Application.Contracts.Events;
using PaymentGateway.Application.Contracts.Payments;
using PaymentGateway.Application.Exceptions;
using PaymentGateway.Application.Mapping;
using PaymentGateway.Domain.Enums;
using PaymentGateway.Domain.Exceptions;

namespace PaymentGateway.Application.Features.Payments.Commands.RefundPayment;

public sealed class RefundPaymentCommandHandler : IRequestHandler<RefundPaymentCommand, PaymentDto>
{
    private readonly IPaymentRepository _payments;
    private readonly IPaymentProviderResolver _providers;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IIntegrationEventPublisher _events;
    private readonly IClock _clock;
    private readonly ILogger<RefundPaymentCommandHandler> _logger;

    public RefundPaymentCommandHandler(
        IPaymentRepository payments,
        IPaymentProviderResolver providers,
        IUnitOfWork unitOfWork,
        IIntegrationEventPublisher events,
        IClock clock,
        ILogger<RefundPaymentCommandHandler> logger)
    {
        _payments = payments;
        _providers = providers;
        _unitOfWork = unitOfWork;
        _events = events;
        _clock = clock;
        _logger = logger;
    }

    public async Task<PaymentDto> Handle(RefundPaymentCommand request, CancellationToken cancellationToken)
    {
        var payment = await _payments.GetByIdAsync(request.PaymentId, cancellationToken)
                      ?? throw new PaymentNotFoundException(request.PaymentId);

        if (payment.Status is not (PaymentStatus.Captured or PaymentStatus.PartiallyRefunded))
        {
            throw new InvalidPaymentStateException(payment.Id, payment.Status, "refund");
        }

        var amount = request.Amount ?? payment.RemainingRefundableAmount;
        if (amount > payment.RemainingRefundableAmount)
        {
            throw new DomainException(
                $"Refund amount {amount} exceeds remaining refundable amount {payment.RemainingRefundableAmount}.");
        }

        var provider = _providers.ResolveByName(payment.ProviderName);

        ProviderRefundResult refundResult;
        try
        {
            refundResult = await provider.RefundAsync(
                new ProviderRefundRequest(
                    payment.Id,
                    payment.ProviderTransactionId!,
                    amount,
                    payment.Currency),
                cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new ProviderCommunicationException(provider.Name, "The payment provider could not refund the payment.", ex);
        }

        if (!refundResult.Succeeded || string.IsNullOrWhiteSpace(refundResult.ProviderRefundId))
        {
            throw new ConflictException(refundResult.FailureReason ?? "The provider declined the refund.");
        }

        var refund = payment.ApplyRefund(amount, refundResult.ProviderRefundId, _clock.UtcNow);
        _payments.AddRefund(refund);
        await _events.PublishAsync(
            new PaymentRefunded(
                payment.Id,
                refund.Id,
                payment.MerchantReference,
                refund.Amount,
                payment.RefundedAmount,
                payment.Currency,
                payment.ProviderName,
                payment.Status == PaymentStatus.Refunded,
                refund.CreatedAt),
            cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Refunded {Amount} {Currency} on payment {PaymentId}",
            refund.Amount,
            refund.Currency,
            payment.Id);

        return PaymentMapper.ToDto(payment);
    }
}
