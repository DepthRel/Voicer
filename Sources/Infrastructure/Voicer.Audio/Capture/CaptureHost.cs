using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using Voicer.Audio.OpenAl;
using Voicer.Core.Protocol;

namespace Voicer.Audio.Capture;

/// <summary>
/// The capture process: the program started with <see cref="CaptureProtocol.CAPTURE_SWITCH"/>. It reads commands from
/// its standard input, records the microphones, and writes events to its standard output. It ends, closing its tracks,
/// when the input closes or the application ends; a native failure of an audio interface ends only this process.
/// </summary>
public static class CaptureHost
{
    /// <summary>
    /// How often the sources are read.
    /// </summary>
    private static readonly TimeSpan _pumpInterval = TimeSpan.FromMilliseconds(20);

    /// <summary>
    /// How many reads of the sources pass between two reports of their levels: a tenth of a second.
    /// </summary>
    private const int PUMPS_PER_LEVELS = 5;

    /// <summary>
    /// Runs the capture process until its input closes or the application ends.
    /// </summary>
    /// <param name="args">The arguments after <see cref="CaptureProtocol.CAPTURE_SWITCH"/>.</param>
    /// <returns>The exit code.</returns>
    public static async Task<int> RunConsoleAsync(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);

        using var cancellation = new CancellationTokenSource();
        if (args.Count >= 2 && args[0] == CaptureProtocol.PARENT_OPTION &&
            int.TryParse(args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var parent))
        {
            ParentProcess.CancelWhenEnded(parent, cancellation);
        }

        await using var output = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true };
        using var input = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8);
        var commands = new ConcurrentQueue<CaptureCommand?>();
        var reading = ReadCommandsAsync(input, commands, cancellation);

        ICaptureBackend[] backends = ApplicationBackends.ForCurrentSystem() is { } applications
            ? [new OpenAlMicrophones(), applications]
            : [new OpenAlMicrophones()];

        // On the pool, not the thread of Main: the COM objects of Windows are made, used and released in the
        // multithreaded apartment.
        await Task.Run(
            async () =>
            {
                using var session = new CaptureSession(new CompositeCaptureBackend(backends), TimeProvider.System, e => output.WriteLine(CaptureProtocol.Serialize(e)));
                await RunLoopAsync(session, commands, cancellation.Token).ConfigureAwait(false);
                if (session.IsRecording)
                {
                    session.Stop();
                }
            },
            CancellationToken.None).ConfigureAwait(false);

        await reading.ConfigureAwait(false);

        return 0;
    }

    /// <summary>
    /// Reads the commands of the application until its input closes, then ends the work.
    /// </summary>
    /// <param name="input">The standard input.</param>
    /// <param name="commands">Receives the commands; <see langword="null"/> for a line that is not one.</param>
    /// <param name="cancellation">Ends the work when the input closes.</param>
    /// <returns>A task that completes when the input closes.</returns>
    private static Task ReadCommandsAsync(TextReader input, ConcurrentQueue<CaptureCommand?> commands, CancellationTokenSource cancellation)
    {
        return Task.Run(
            async () =>
            {
                try
                {
                    while (await input.ReadLineAsync(cancellation.Token).ConfigureAwait(false) is { } line)
                    {
                        if (!string.IsNullOrWhiteSpace(line))
                        {
                            commands.Enqueue(CaptureProtocol.TryParseCommand(line, out var command) ? command : null);
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    // The application ended first.
                }

                await cancellation.CancelAsync().ConfigureAwait(false);
            },
            CancellationToken.None);
    }

    /// <summary>
    /// Runs the commands and reads the sources on one thread until the work ends.
    /// </summary>
    /// <param name="session">The session.</param>
    /// <param name="commands">The commands waiting.</param>
    /// <param name="cancellationToken">Ends the loop.</param>
    /// <returns>A task that completes when the loop ends.</returns>
    private static async Task RunLoopAsync(CaptureSession session, ConcurrentQueue<CaptureCommand?> commands, CancellationToken cancellationToken)
    {
        var pumps = 0;
        while (!cancellationToken.IsCancellationRequested)
        {
            while (commands.TryDequeue(out var command))
            {
                session.Execute(command);
            }

            session.Pump();
            if (++pumps % PUMPS_PER_LEVELS == 0)
            {
                session.ReportLevels();
            }

            try
            {
                await Task.Delay(_pumpInterval, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // The work ends.
            }
        }

        // Commands that came with the end of the input (a last Stop) still count.
        while (commands.TryDequeue(out var command))
        {
            session.Execute(command);
        }
    }
}
