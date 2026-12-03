namespace GlobalPayments.Server;

/// <summary>
/// Settings of the TCP server, read from the "Server" configuration section.
/// </summary>
public sealed class ServerOptions
{
    public const string SectionName = "Server";

    /// <summary>
    /// Loopback by default, so a developer machine does not expose an unauthenticated port to the network.
    /// </summary>
    public string ListenAddress { get; set; } = "127.0.0.1";

    /// <summary>
    /// 0 lets the operating system pick a free port, which the integration tests use.
    /// </summary>
    public int ListenPort { get; set; } = 5000;

    public string OutputFile { get; set; } = "received-messages.txt";

    /// <summary>
    /// How long a connection may stay silent before the server gives up on it, so a stuck client cannot hold a
    /// connection forever.
    /// </summary>
    public int IdleTimeoutSeconds { get; set; } = 30;
}
