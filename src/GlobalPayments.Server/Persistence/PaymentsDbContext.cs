using Microsoft.EntityFrameworkCore;

namespace GlobalPayments.Server.Persistence;

/// <summary>
/// The database of received payments. The schema is defined here and turned into migrations, so no SQL is written by
/// hand.
/// </summary>
public sealed class PaymentsDbContext(DbContextOptions<PaymentsDbContext> options) : DbContext(options)
{
    public DbSet<ReceivedTransaction> ReceivedTransactions => Set<ReceivedTransaction>();

    /// <summary>
    /// Uses lowercase table and column names, so the data can be queried in psql without quoting every identifier.
    /// </summary>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var receivedTransaction = modelBuilder.Entity<ReceivedTransaction>();
        receivedTransaction.ToTable("received_transactions");
        receivedTransaction.HasKey(transaction => transaction.Id);
        receivedTransaction.Property(transaction => transaction.Id).HasColumnName("id");
        receivedTransaction.Property(transaction => transaction.TransactionType).HasColumnName("transaction_type");
        receivedTransaction.Property(transaction => transaction.TransactionId).HasColumnName("transaction_id");

        // No precision on purpose: the assignment does not limit decimal places, and a fixed scale would round silently.
        receivedTransaction.Property(transaction => transaction.Amount).HasColumnName("amount").HasColumnType("numeric");
        receivedTransaction.Property(transaction => transaction.Currency).HasColumnName("currency").HasMaxLength(3);
        receivedTransaction.Property(transaction => transaction.ReceivedAtUtc).HasColumnName("received_at_utc");
    }
}
