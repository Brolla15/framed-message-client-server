namespace GlobalPayments.Client;

/// <summary>
/// Process exit codes, so scripts can tell whose fault a failure was without parsing the log.
/// </summary>
public enum ClientExitCode
{
    Success = 0,
    InvalidConfiguration = 1,
    InvalidInputFile = 2,
    ServerCommunicationFailed = 3,
}
