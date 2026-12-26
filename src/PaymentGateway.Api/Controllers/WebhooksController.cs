using MediatR;
using Microsoft.AspNetCore.Mvc;
using PaymentGateway.Application.Features.Webhooks.ProcessWebhook;

namespace PaymentGateway.Api.Controllers;

[ApiController]
[Route("api/webhooks")]
public sealed class WebhooksController : ControllerBase
{
    private readonly IMediator _mediator;

    public WebhooksController(IMediator mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Provider callback. Requires X-Webhook-Signature: sha256=&lt;hex HMAC of the raw body&gt;.
    /// Duplicate event ids are acknowledged without reprocessing.
    /// </summary>
    [HttpPost("{provider}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Receive(
        string provider,
        [FromHeader(Name = "X-Webhook-Signature")] string? signature,
        CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(Request.Body);
        var rawBody = await reader.ReadToEndAsync(cancellationToken);

        var result = await _mediator.Send(
            new ProcessWebhookCommand(provider, rawBody, signature),
            cancellationToken);

        return Ok(new
        {
            duplicate = result.Duplicate,
            paymentId = result.Payment?.Id,
            status = result.Payment?.Status.ToString()
        });
    }
}
