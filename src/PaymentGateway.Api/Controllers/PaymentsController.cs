using MediatR;
using Microsoft.AspNetCore.Mvc;
using PaymentGateway.Api.Contracts;
using PaymentGateway.Application.Contracts.Payments;
using PaymentGateway.Application.Features.Payments.Commands.CapturePayment;
using PaymentGateway.Application.Features.Payments.Commands.CreatePayment;
using PaymentGateway.Application.Features.Payments.Commands.RefundPayment;
using PaymentGateway.Application.Features.Payments.Queries.GetPayment;
using PaymentGateway.Application.Features.Payments.Queries.ListPayments;
using PaymentGateway.Domain.Enums;

namespace PaymentGateway.Api.Controllers;

[ApiController]
[Route("api/payments")]
[Produces("application/json")]
public sealed class PaymentsController : ControllerBase
{
    private readonly IMediator _mediator;

    public PaymentsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    /// <summary>Create a payment. Honors the optional Idempotency-Key header.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(PaymentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PaymentDto>> Create(
        [FromBody] CreatePaymentRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(
            new CreatePaymentCommand(
                request.MerchantReference,
                request.Amount,
                request.Currency,
                request.Method,
                request.PaymentToken,
                request.CustomerEmail,
                request.CaptureImmediately,
                idempotencyKey),
            cancellationToken);

        return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
    }

    /// <summary>Get payment status by id.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(PaymentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PaymentDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetPaymentQuery(id), cancellationToken);
        return Ok(result);
    }

    /// <summary>List payments with optional status and method filters.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<PaymentDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<PaymentDto>>> List(
        [FromQuery] PaymentStatus? status,
        [FromQuery] PaymentMethod? method,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _mediator.Send(new ListPaymentsQuery(status, method, page, pageSize), cancellationToken);
        return Ok(result);
    }

    /// <summary>Capture a previously authorized payment.</summary>
    [HttpPost("{id:guid}/capture")]
    [ProducesResponseType(typeof(PaymentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PaymentDto>> Capture(Guid id, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new CapturePaymentCommand(id), cancellationToken);
        return Ok(result);
    }

    /// <summary>Refund a captured payment. Omit amount for a full refund.</summary>
    [HttpPost("{id:guid}/refund")]
    [ProducesResponseType(typeof(PaymentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PaymentDto>> Refund(
        Guid id,
        [FromBody] RefundPaymentRequest? request,
        CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new RefundPaymentCommand(id, request?.Amount), cancellationToken);
        return Ok(result);
    }
}
