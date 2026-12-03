namespace GlobalPayments.Server.Persistence;

/// <summary>
/// A transaction as stored in the database, one column per field of the received message.
/// </summary>
public sealed class ReceivedTransaction
{
    /// <summary>
    /// Grows in the order transactions were stored, which is also the order they were received.
    /// </summary>
    public long Id { get; private set; }

    public required string TransactionType { get; init; }

    public required string TransactionId { get; init; }

    public required decimal Amount { get; init; }

    public required string Currency { get; init; }

    public required DateTime ReceivedAtUtc { get; init; }
}
