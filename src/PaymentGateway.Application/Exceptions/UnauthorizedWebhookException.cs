namespace PaymentGateway.Application.Exceptions;

public sealed class UnauthorizedWebhookException : Exception
{
    public UnauthorizedWebhookException()
        : base("Webhook signature verification failed.")
    {
    }
}
