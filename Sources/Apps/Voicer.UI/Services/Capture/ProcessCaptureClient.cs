using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using Voicer.Core.Protocol;
using Voicer.UI.Services.Worker;

namespace Voicer.UI.Services.Capture;

/// <summary>
/// <see cref="ICaptureClient"/> over a process of the program started with <see cref="CaptureProtocol.CAPTURE_SWITCH"/>,
/// without a shell: commands go to its standard input, events come from its standard output.
/// </summary>
public sealed class ProcessCaptureClient : ICaptureClient
{
    /// <summary>
    /// How long the process is given to close its tracks after its input closes.
    /// </summary>
    private static readonly TimeSpan _exitTimeout = TimeSpan.FromSeconds(3);

    /// <summary>
    /// How the program is started.
    /// </summary>
    private readonly WorkerLaunch _launch;

    /// <summary>
    /// The thread the events are raised on, or <see langword="null"/> to raise them where they are read.
    /// </summary>
    private readonly SynchronizationContext? _context;

    /// <summary>
    /// The process, or <see langword="null"/> before the start and after the end.
    /// </summary>
    private Process? _process;

    /// <summary>
    /// Whether the client is being disposed, so the end of the process is expected.
    /// </summary>
    private bool _disposing;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProcessCaptureClient"/> class.
    /// </summary>
    /// <param name="launch">How the program is started.</param>
    public ProcessCaptureClient(WorkerLaunch launch)
    {
        _launch = launch ?? throw new ArgumentNullException(nameof(launch));
        _context = SynchronizationContext.Current;
    }

    /// <inheritdoc />
    public event EventHandler<CaptureEvent>? EventReceived;

    /// <inheritdoc />
    public event EventHandler? Exited;

    /// <inheritdoc />
    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposing, this);
        if (_process is not null)
        {
            return;
        }

        var start = new ProcessStartInfo(_launch.FileName)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            StandardInputEncoding = new UTF8Encoding(false),
        };
        foreach (var argument in _launch.ArgumentsFor(CaptureProtocol.CAPTURE_SWITCH, []))
        {
            start.ArgumentList.Add(argument);
        }

        var process = new Process { StartInfo = start };
        process.Start();
        process.StandardInput.AutoFlush = true;
        _process = process;

        _ = Task.Run(() => ReadEventsAsync(process), CancellationToken.None);
        _ = Task.Run(() => DrainLogAsync(process), CancellationToken.None);
    }

    /// <inheritdoc />
    public void Send(CaptureCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (_process is not { } process)
        {
            return;
        }

        try
        {
            process.StandardInput.WriteLine(CaptureProtocol.Serialize(command));
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
            // The process ended; its end is reported by the reading of its output.
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposing)
        {
            return;
        }

        _disposing = true;
        if (_process is not { } process)
        {
            return;
        }

        _process = null;
        try
        {
            // The end of the input asks the process to close its tracks and leave.
            process.StandardInput.Close();
            if (!process.WaitForExit(_exitTimeout))
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or Win32Exception)
        {
            // The process ended on its own meanwhile.
        }
        finally
        {
            process.Dispose();
        }
    }

    /// <summary>
    /// Reads the events of the process until it ends, then reports an end nobody asked for.
    /// </summary>
    /// <param name="process">The process.</param>
    /// <returns>A task that completes when the process ended.</returns>
    private async Task ReadEventsAsync(Process process)
    {
        try
        {
            while (await process.StandardOutput.ReadLineAsync(CancellationToken.None).ConfigureAwait(false) is { } line)
            {
                if (CaptureProtocol.TryParseEvent(line, out var captureEvent))
                {
                    Raise(() => EventReceived?.Invoke(this, captureEvent!));
                }
            }
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
            // The process is gone.
        }

        Raise(() =>
        {
            if (!_disposing)
            {
                _process = null;
                Exited?.Invoke(this, EventArgs.Empty);
            }
        });
    }

    /// <summary>
    /// Reads the log of the process, so a full pipe never stops it.
    /// </summary>
    /// <param name="process">The process.</param>
    /// <returns>A task that completes when the process ended.</returns>
    private static async Task DrainLogAsync(Process process)
    {
        try
        {
            while (await process.StandardError.ReadLineAsync(CancellationToken.None).ConfigureAwait(false) is not null)
            {
                // Native libraries may print here; nothing of it is needed.
            }
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
            // The process is gone.
        }
    }

    /// <summary>
    /// Runs an action on the thread the client was created on.
    /// </summary>
    /// <param name="action">The action.</param>
    private void Raise(Action action)
    {
        if (_context is null)
        {
            action();
        }
        else
        {
            _context.Post(_ => action(), null);
        }
    }
}
