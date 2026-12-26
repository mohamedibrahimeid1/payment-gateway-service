using FluentValidation;

namespace PaymentGateway.Application.Features.Webhooks.ProcessWebhook;

public sealed class ProcessWebhookCommandValidator : AbstractValidator<ProcessWebhookCommand>
{
    public ProcessWebhookCommandValidator()
    {
        RuleFor(x => x.ProviderName).NotEmpty().MaximumLength(64);
        RuleFor(x => x.RawBody).NotEmpty();
    }
}
