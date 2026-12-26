namespace PaymentGateway.Application.Exceptions;

public sealed class ProviderCommunicationException : Exception
{
    public ProviderCommunicationException(string providerName, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        ProviderName = providerName;
    }

    public string ProviderName { get; }
}
