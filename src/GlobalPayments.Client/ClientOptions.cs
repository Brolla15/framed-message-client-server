namespace GlobalPayments.Client;

/// <summary>
/// Settings of the client, read from the "Client" configuration section.
/// </summary>
public sealed class ClientOptions
{
    public const string SectionName = "Client";

    public string InputFile { get; set; } = "";

    public string ServerHost { get; set; } = "127.0.0.1";

    public int ServerPort { get; set; } = 5000;

    /// <summary>
    /// Limit for connecting and for waiting until the server confirms it has stored everything.
    /// </summary>
    public int TimeoutSeconds { get; set; } = 30;

    /// <summary>
    /// How long to keep retrying while the server is not listening yet, so client and server can be started together.
    /// 0 by default: from a terminal a server that is not running should be reported at once.
    /// </summary>
    public int WaitForServerSeconds { get; set; }
}
