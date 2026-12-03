namespace GlobalPayments.Server.Messages;

/// <summary>
/// Recognises the closing messages of the sample batches ("END", "KRAJ"). They belong in the output file but are not
/// transactions, so they must not be reported as malformed records.
/// </summary>
public static class EndOfBatchMessage
{
    private static readonly HashSet<string> KnownEndOfBatchMessages = new(StringComparer.Ordinal) { "END", "KRAJ" };

    /// <summary>
    /// Tells whether the message closes a batch. Matching is exact, so "end" or "ENDX" are treated as ordinary messages.
    /// </summary>
    public static bool Matches(string decodedMessage)
    {
        return KnownEndOfBatchMessages.Contains(decodedMessage);
    }
}
