using GlobalPayments.Protocol;
using Microsoft.Extensions.Options;

namespace GlobalPayments.Client;

/// <summary>
/// Runs the client once and turns the outcome into an exit code. Kept out of Program.cs so the integration tests run
/// exactly what the command line runs.
/// </summary>
public static class ClientApplication
{
    private static readonly Dictionary<string, string> ShortCommandLineSwitches = new()
    {
        ["--input"] = "Client:InputFile",
        ["--host"] = "Client:ServerHost",
        ["--port"] = "Client:ServerPort",
        ["--timeout"] = "Client:TimeoutSeconds",
        ["--wait-for-server"] = "Client:WaitForServerSeconds",
    };

    /// <summary>
    /// Sends the configured input file and reports the result in the log and as an exit code.
    /// </summary>
    public static async Task<int> Run(string[] args)
    {
        using var host = CreateHost(args);
        var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(ClientApplication));
        try
        {
            var options = host.Services.GetRequiredService<IOptions<ClientOptions>>().Value;
            var sender = host.Services.GetRequiredService<FramedFileSender>();
            logger.LogInformation("Sending {InputFile} to {ServerHost}:{ServerPort}.", options.InputFile, options.ServerHost, options.ServerPort);

            var sentFrameCount = await sender.SendAllFrames();

            if (sentFrameCount == 0)
                logger.LogWarning("Input file is empty; no messages were sent.");
            else
                logger.LogInformation("Sent {SentFrameCount} messages; the server confirmed it stored them.", sentFrameCount);
            return (int)ClientExitCode.Success;
        }
        catch (OptionsValidationException invalidOptions)
        {
            logger.LogError("Invalid configuration: {Problem}", string.Join(" ", invalidOptions.Failures));
            return (int)ClientExitCode.InvalidConfiguration;
        }
        catch (Exception inputFileMissing) when (inputFileMissing is FileNotFoundException or DirectoryNotFoundException or UnauthorizedAccessException)
        {
            logger.LogError("Input file cannot be opened: {Problem}", inputFileMissing.Message);
            return (int)ClientExitCode.InvalidConfiguration;
        }
        catch (InvalidFrameException invalidFrame)
        {
            logger.LogError("Input file is malformed: {Problem} Frames before it were sent.", invalidFrame.Message);
            return (int)ClientExitCode.InvalidInputFile;
        }
        catch (ServerCommunicationException communicationFailure)
        {
            logger.LogError("{Problem}", communicationFailure.Message);
            return (int)ClientExitCode.ServerCommunicationFailed;
        }
    }

    /// <summary>
    /// Wires configuration and logging. Settings come from appsettings.json, environment variables and the command line,
    /// later sources winning.
    /// </summary>
    private static IHost CreateHost(string[] args)
    {
        var builderSettings = new HostApplicationBuilderSettings
        {
            Args = args,
            ContentRootPath = AppContext.BaseDirectory,
        };
        var builder = Host.CreateApplicationBuilder(builderSettings);
        builder.Configuration.AddCommandLine(args, ShortCommandLineSwitches);

        builder.Services
            .AddOptions<ClientOptions>()
            .BindConfiguration(ClientOptions.SectionName)
            .Validate(options => !string.IsNullOrWhiteSpace(options.InputFile), "Client:InputFile must be set, for example with --input <path>.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.ServerHost), "Client:ServerHost must be set.")
            .Validate(options => options.ServerPort is >= 1 and <= 65535, "Client:ServerPort must be between 1 and 65535.")
            .Validate(options => options.TimeoutSeconds > 0, "Client:TimeoutSeconds must be greater than 0.")
            .Validate(options => options.WaitForServerSeconds >= 0, "Client:WaitForServerSeconds must not be negative.");
        builder.Services.AddSingleton<FramedFileSender>();

        return builder.Build();
    }
}
