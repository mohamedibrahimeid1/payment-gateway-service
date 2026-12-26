using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PaymentGateway.Application.Abstractions;
using PaymentGateway.Application.Contracts.Events;
using PaymentGateway.Application.Exceptions;
using PaymentGateway.Application.Features.Payments.Commands.CreatePayment;
using PaymentGateway.Domain.Entities;
using PaymentGateway.Domain.Enums;

namespace PaymentGateway.UnitTests.Application;

public sealed class CreatePaymentCommandHandlerTests
{
    private readonly IPaymentRepository _payments = Substitute.For<IPaymentRepository>();
    private readonly IPaymentProviderResolver _providers = Substitute.For<IPaymentProviderResolver>();
    private readonly IPaymentProvider _provider = Substitute.For<IPaymentProvider>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IIntegrationEventPublisher _events = Substitute.For<IIntegrationEventPublisher>();
    private readonly IIdempotencyStore _idempotency = Substitute.For<IIdempotencyStore>();
    private readonly IClock _clock = Substitute.For<IClock>();
    private readonly CreatePaymentCommandHandler _handler;
    private Payment? _stored;

    public CreatePaymentCommandHandlerTests()
    {
        _clock.UtcNow.Returns(new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero));
        _provider.Name.Returns("FakeCard");
        _provider.SupportedMethod.Returns(PaymentMethod.Card);
        _providers.Resolve(PaymentMethod.Card).Returns(_provider);
        _payments.AddAsync(Arg.Any<Payment>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _stored = call.Arg<Payment>();
                return Task.CompletedTask;
            });
        _payments.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(_ => _stored);

        _handler = new CreatePaymentCommandHandler(
            _payments,
            _providers,
            _unitOfWork,
            _events,
            _idempotency,
            _clock,
            NullLogger<CreatePaymentCommandHandler>.Instance);
    }

    [Fact]
    public async Task Capture_immediately_publishes_completed_event()
    {
        _provider.AuthorizeAsync(Arg.Any<ProviderAuthorizationRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ProviderAuthorizationResult(true, "card_1", null));
        _provider.CaptureAsync(Arg.Any<ProviderCaptureRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ProviderCaptureResult(true, null));

        var result = await _handler.Handle(Command(capture: true), CancellationToken.None);

        result.Status.Should().Be(PaymentStatus.Captured);
        await _events.Received(1).PublishAsync(Arg.Any<PaymentCompleted>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Authorize_only_leaves_payment_authorized()
    {
        _provider.AuthorizeAsync(Arg.Any<ProviderAuthorizationRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ProviderAuthorizationResult(true, "card_1", null));

        var result = await _handler.Handle(Command(capture: false), CancellationToken.None);

        result.Status.Should().Be(PaymentStatus.Authorized);
        await _provider.DidNotReceive().CaptureAsync(Arg.Any<ProviderCaptureRequest>(), Arg.Any<CancellationToken>());
        await _events.DidNotReceive().PublishAsync(Arg.Any<PaymentCompleted>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Declined_authorization_publishes_failed_event()
    {
        _provider.AuthorizeAsync(Arg.Any<ProviderAuthorizationRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ProviderAuthorizationResult(false, null, "insufficient_funds"));

        var result = await _handler.Handle(Command(capture: true), CancellationToken.None);

        result.Status.Should().Be(PaymentStatus.Failed);
        result.FailureReason.Should().Be("insufficient_funds");
        await _events.Received(1).PublishAsync(Arg.Any<PaymentFailed>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Idempotent_replay_returns_stored_response()
    {
        var stored = """
            {"id":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","merchantReference":"ORD-1","amount":10,"capturedAmount":10,"refundedAmount":0,"currency":"USD","method":"Card","status":"Captured","providerName":"FakeCard","providerTransactionId":"card_1","failureReason":null,"customerEmail":"buyer@example.com","createdAt":"2026-04-01T08:00:00+00:00","updatedAt":"2026-04-01T08:00:00+00:00","refunds":[]}
            """;
        _idempotency.TryBeginAsync("key-1", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new IdempotencyLookupResult(IdempotencyLookupStatus.Replay, 201, stored));

        var result = await _handler.Handle(Command(capture: true) with { IdempotencyKey = "key-1" }, CancellationToken.None);

        result.MerchantReference.Should().Be("ORD-1");
        await _payments.DidNotReceive().AddAsync(Arg.Any<Payment>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Idempotency_conflict_throws()
    {
        _idempotency.TryBeginAsync("key-1", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new IdempotencyLookupResult(IdempotencyLookupStatus.Conflict));

        var act = () => _handler.Handle(Command(capture: true) with { IdempotencyKey = "key-1" }, CancellationToken.None);

        await act.Should().ThrowAsync<ConflictException>();
    }

    private static CreatePaymentCommand Command(bool capture) =>
        new("ORD-1", 10m, "USD", PaymentMethod.Card, "tok_visa", "buyer@example.com", capture, null);
}
