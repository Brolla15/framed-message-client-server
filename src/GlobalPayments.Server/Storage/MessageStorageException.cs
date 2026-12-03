namespace GlobalPayments.Server.Storage;

/// <summary>
/// A message was received correctly but could not be stored. Kept apart from framing errors because the fault is on
/// the server side, not in the client's data.
/// </summary>
public sealed class MessageStorageException(string message, Exception innerException) : Exception(message, innerException);
