using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace GlobalPayments.Server.Messages;

/// <summary>
/// One transaction as defined by the assignment: type, ID, amount and currency separated by '|'.
/// </summary>
public sealed record TransactionRecord(string TransactionType, string TransactionId, decimal Amount, string Currency)
{
    private const char FieldSeparator = '|';
    private const int FieldCount = 4;
    private const int CurrencyCodeLength = 3;

    // Thousands separators are not allowed: "1,000.00" would otherwise silently become 1000.
    private const NumberStyles AmountStyle = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;

    /// <summary>
    /// Splits a decoded message into transaction fields and checks each one. The amount is always read with '.' as the
    /// decimal separator; on a Croatian machine "100.50" would otherwise be read as 10050 without any error.
    /// </summary>
    public static bool TryParse(
        string decodedMessage,
        [NotNullWhen(true)] out TransactionRecord? transaction,
        out TransactionRejection rejection)
    {
        transaction = null;
        rejection = default;

        var fields = decodedMessage.Split(FieldSeparator);
        if (fields.Length != FieldCount)
        {
            rejection = TransactionRejection.WrongFieldCount;
            return false;
        }

        var transactionType = fields[0];
        var transactionId = fields[1];
        var amountText = fields[2];
        var currency = fields[3];

        if (!IsNonEmptyAndAlphanumeric(transactionType))
        {
            rejection = TransactionRejection.TransactionTypeNotAlphanumeric;
            return false;
        }

        if (!IsNonEmptyAndAlphanumeric(transactionId))
        {
            rejection = TransactionRejection.TransactionIdNotAlphanumeric;
            return false;
        }

        var isAmountDecimal = decimal.TryParse(amountText, AmountStyle, CultureInfo.InvariantCulture, out var amount);
        if (!isAmountDecimal)
        {
            rejection = TransactionRejection.AmountNotDecimal;
            return false;
        }

        // Format only: checking against the current ISO 4217 list would reject HRK, which the assignment samples use
        // although it was retired when Croatia adopted the euro.
        var isCurrencyCodeFormat = currency.Length == CurrencyCodeLength && currency.All(char.IsAsciiLetterOrDigit);
        if (!isCurrencyCodeFormat)
        {
            rejection = TransactionRejection.CurrencyNotThreeAlphanumericCharacters;
            return false;
        }

        transaction = new TransactionRecord(transactionType, transactionId, amount, currency);
        return true;
    }

    /// <summary>
    /// Accepts letters of any alphabet, because the Croatian sample uses "ČĆŽŠĐ" as a transaction ID.
    /// </summary>
    private static bool IsNonEmptyAndAlphanumeric(string field)
    {
        return field.Length > 0 && field.All(char.IsLetterOrDigit);
    }
}
