namespace PaymentGateway.Application.Abstractions;

public enum IdempotencyLookupStatus
{
    Miss,
    Replay,
    Conflict,
    InProgress
}

public sealed record IdempotencyLookupResult(
    IdempotencyLookupStatus Status,
    int? StatusCode = null,
    string? ResponseBody = null);

public interface IIdempotencyStore
{
    Task<IdempotencyLookupResult> TryBeginAsync(
        string key,
        string requestHash,
        CancellationToken cancellationToken = default);

    Task CompleteAsync(
        string key,
        int statusCode,
        string responseBody,
        CancellationToken cancellationToken = default);

    Task AbandonAsync(string key, CancellationToken cancellationToken = default);
}
