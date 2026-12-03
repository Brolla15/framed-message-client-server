namespace GlobalPayments.Client;

/// <summary>
/// The server could not be reached, broke the connection, or did not confirm that it stored every message.
/// </summary>
public sealed class ServerCommunicationException(string message, Exception? innerException = null)
    : Exception(message, innerException);
