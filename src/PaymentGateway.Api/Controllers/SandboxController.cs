using Microsoft.AspNetCore.Mvc;
using PaymentGateway.Infrastructure.Providers.Sandbox;

namespace PaymentGateway.Api.Controllers;

/// <summary>
/// In-process sandbox that stands in for card and wallet processors.
/// Decline tokens: tok_decline, wallet_decline. Amount 13.13 also declines.
/// </summary>
[ApiController]
[Route("sandbox")]
[ApiExplorerSettings(GroupName = "sandbox")]
public sealed class SandboxController : ControllerBase
{
    [HttpPost("card/authorize")]
    public ActionResult<SandboxAuthorizeResponse> AuthorizeCard([FromBody] SandboxAuthorizeRequest request) =>
        Ok(Authorize("card", request, "tok_decline"));

    [HttpPost("wallet/authorize")]
    public ActionResult<SandboxAuthorizeResponse> AuthorizeWallet([FromBody] SandboxAuthorizeRequest request) =>
        Ok(Authorize("wallet", request, "wallet_decline"));

    [HttpPost("card/capture")]
    [HttpPost("wallet/capture")]
    public ActionResult<SandboxCaptureResponse> Capture([FromBody] SandboxCaptureRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.TransactionId))
        {
            return Ok(new SandboxCaptureResponse(false, "Missing transaction id."));
        }

        return Ok(new SandboxCaptureResponse(true, null));
    }

    [HttpPost("card/refund")]
    [HttpPost("wallet/refund")]
    public ActionResult<SandboxRefundResponse> Refund([FromBody] SandboxRefundRequest request)
    {
        if (request.Amount <= 0)
        {
            return Ok(new SandboxRefundResponse(false, null, "Refund amount must be positive."));
        }

        var refundId = $"rfnd_{Guid.NewGuid():N}";
        return Ok(new SandboxRefundResponse(true, refundId, null));
    }

    private static SandboxAuthorizeResponse Authorize(string prefix, SandboxAuthorizeRequest request, string declineToken)
    {
        if (string.Equals(request.PaymentToken, declineToken, StringComparison.OrdinalIgnoreCase)
            || request.Amount == 13.13m)
        {
            return new SandboxAuthorizeResponse(false, null, "Sandbox processor declined the payment.");
        }

        var transactionId = $"{prefix}_{Guid.NewGuid():N}";
        return new SandboxAuthorizeResponse(true, transactionId, null);
    }
}
