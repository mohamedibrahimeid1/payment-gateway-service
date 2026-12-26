namespace PaymentGateway.Infrastructure.Persistence.Entities;

public sealed class IdempotencyRecord
{
    public string Key { get; set; } = string.Empty;
    public string RequestHash { get; set; } = string.Empty;
    public string Status { get; set; } = IdempotencyStatuses.InProgress;
    public int? ResponseStatusCode { get; set; }
    public string? ResponseBody { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}

public static class IdempotencyStatuses
{
    public const string InProgress = "InProgress";
    public const string Completed = "Completed";
}
