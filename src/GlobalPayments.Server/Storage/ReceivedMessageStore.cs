using GlobalPayments.Server.Messages;
using GlobalPayments.Server.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GlobalPayments.Server.Storage;

/// <summary>
/// Stores every received message in the output file and every transaction also in the database.
/// </summary>
public sealed class ReceivedMessageStore(
    DecodedMessageFile decodedMessageFile,
    IDbContextFactory<PaymentsDbContext> paymentsDbContextFactory,
    TimeProvider timeProvider,
    ILogger<ReceivedMessageStore> logger)
{
    // One message at a time across all connections: lines never mix, and file and database see the same order.
    private readonly SemaphoreSlim oneMessageAtATime = new(initialCount: 1, maxCount: 1);

    /// <summary>
    /// Decodes the payload, appends it to the output file and, if it is a transaction, inserts it into the database.
    /// The file is written first; file and database share no transaction, so a database failure leaves the line in the
    /// file. Malformed content is logged and skipped for the database only, because its frame was valid.
    /// </summary>
    /// <exception cref="MessageStorageException">The file or the database could not be written.</exception>
    public async Task Store(byte[] payload, FrameOrigin origin)
    {
        await oneMessageAtATime.WaitAsync();
        try
        {
            var decodedMessage = Iso88592PayloadDecoder.Decode(payload);
            await AppendToOutputFile(decodedMessage, origin);

            if (EndOfBatchMessage.Matches(decodedMessage))
            {
                logger.LogInformation("{Origin}: end-of-batch message stored in the output file only.", origin);
                return;
            }

            var isTransaction = TransactionRecord.TryParse(decodedMessage, out var transaction, out var rejection);
            if (!isTransaction)
            {
                logger.LogError(
                    "{Origin}: message is not a valid transaction and was stored in the output file only: {Reason}",
                    origin,
                    rejection.Describe());
                return;
            }

            await InsertIntoDatabase(transaction!, origin);
        }
        finally
        {
            oneMessageAtATime.Release();
        }
    }

    /// <summary>
    /// Wraps file errors so the connection handler can tell a storage fault from a broken connection.
    /// </summary>
    private async Task AppendToOutputFile(string decodedMessage, FrameOrigin origin)
    {
        try
        {
            await decodedMessageFile.AppendMessageLine(decodedMessage);
        }
        catch (Exception fileError) when (fileError is IOException or UnauthorizedAccessException)
        {
            throw new MessageStorageException($"{origin}: could not append to the output file.", fileError);
        }
    }

    /// <summary>
    /// Inserts one transaction with the time it was received. Wraps database errors for the same reason as file errors.
    /// </summary>
    private async Task InsertIntoDatabase(TransactionRecord transaction, FrameOrigin origin)
    {
        var receivedTransaction = new ReceivedTransaction
        {
            TransactionType = transaction.TransactionType,
            TransactionId = transaction.TransactionId,
            Amount = transaction.Amount,
            Currency = transaction.Currency,
            ReceivedAtUtc = timeProvider.GetUtcNow().UtcDateTime,
        };

        try
        {
            await using var paymentsDb = await paymentsDbContextFactory.CreateDbContextAsync();
            paymentsDb.ReceivedTransactions.Add(receivedTransaction);
            await paymentsDb.SaveChangesAsync();
        }
        catch (Exception databaseError) when (databaseError is not OperationCanceledException)
        {
            throw new MessageStorageException($"{origin}: could not insert the transaction into the database.", databaseError);
        }

        logger.LogDebug("{Origin}: transaction stored as database row {RowId}.", origin, receivedTransaction.Id);
    }
}
