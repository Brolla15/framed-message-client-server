namespace GlobalPayments.Server.Messages;

/// <summary>
/// Why a correctly framed message is not a transaction. Separate from framing errors: the next frame can still be read.
/// </summary>
public enum TransactionRejection
{
    WrongFieldCount,
    TransactionTypeNotAlphanumeric,
    TransactionIdNotAlphanumeric,
    AmountNotDecimal,
    CurrencyNotThreeAlphanumericCharacters,
}

/// <summary>
/// Human-readable explanations for the server log. They name the broken rule but never repeat the field values,
/// so payment data does not end up in log files.
/// </summary>
public static class TransactionRejectionDescriptions
{
    /// <summary>
    /// Explains a rejection in words an operator can act on.
    /// </summary>
    public static string Describe(this TransactionRejection rejection)
    {
        return rejection switch
        {
            TransactionRejection.WrongFieldCount => "expected 4 fields separated by '|'.",
            TransactionRejection.TransactionTypeNotAlphanumeric => "transaction type must be non-empty and alphanumeric.",
            TransactionRejection.TransactionIdNotAlphanumeric => "transaction ID must be non-empty and alphanumeric.",
            TransactionRejection.AmountNotDecimal => "amount must be a decimal number with '.' as the decimal separator.",
            TransactionRejection.CurrencyNotThreeAlphanumericCharacters => "currency must be exactly 3 alphanumeric ASCII characters.",
            _ => throw new ArgumentOutOfRangeException(nameof(rejection), rejection, "Unknown transaction rejection."),
        };
    }
}
