using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Runtime.Versioning;
using Voicer.Audio.Capture;
using Voicer.Core.Capture;
using Voicer.Core.Enums;
using Voicer.Core.Playback;

namespace Voicer.Audio.Windows;

/// <summary>
/// <see cref="ICaptureBackend"/> of the applications of Windows 10 2004 and later: the applications with an audio
/// session are listed, each under the program that started its helpers, and the sound of a chosen one, with every
/// process it started, is taken through the loopback of a process (WASAPI). Other applications are not heard.
/// </summary>
[SupportedOSPlatform("windows10.0.19041")]
public sealed class WasapiApplications : ICaptureBackend
{
    /// <summary>
    /// The prefix of the identifiers of the applications.
    /// </summary>
    private const string ID_PREFIX = "app:";

    /// <summary>
    /// The access that reads the path of a process.
    /// </summary>
    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

    /// <summary>
    /// How long the activation of a stream may take.
    /// </summary>
    private static readonly TimeSpan _activationTimeout = TimeSpan.FromSeconds(5);

    /// <inheritdoc />
    public IReadOnlyList<CaptureSource> List()
    {
        return [.. Applications().Select(a => new CaptureSource(ID_PREFIX + a.Exe, CaptureSourceKind.Application, a.Name))];
    }

    /// <inheritdoc />
    public ICaptureStream? Open(string sourceId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
        if (!sourceId.StartsWith(ID_PREFIX, StringComparison.Ordinal))
        {
            return null;
        }

        var exe = sourceId[ID_PREFIX.Length..];
        var application = Applications().FirstOrDefault(a => string.Equals(a.Exe, exe, StringComparison.OrdinalIgnoreCase));
        if (application is null)
        {
            return null;
        }

        try
        {
            return LoopbackStream.Open(application.ProcessId);
        }
        catch (COMException ex)
        {
            throw new IOException($"Windows could not take the sound of {exe}: 0x{ex.HResult:X8}.", ex);
        }
    }

    /// <summary>
    /// Lists the applications that have an audio session, one per program, this application left out.
    /// </summary>
    /// <returns>The applications.</returns>
    private static List<Application> Applications()
    {
        WasapiNative.EnsureMultithreaded();
        var table = ProcessTable();
        var own = Environment.ProcessId;
        var ownExe = table.TryGetValue(own, out var self) ? self.Exe : string.Empty;

        var applications = new List<Application>();
        foreach (var processId in SessionProcesses())
        {
            var top = ApplicationGrouping.TopLevel(processId, table);
            if (!table.TryGetValue(top, out var node) || string.Equals(node.Exe, ownExe, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (applications.Exists(a => string.Equals(a.Exe, node.Exe, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            applications.Add(new Application(top, node.Exe.ToLowerInvariant(), DisplayName(top, node.Exe)));
        }

        return applications;
    }

    /// <summary>
    /// Reads the processes that play, or played, in an audio session of an active output device.
    /// </summary>
    /// <returns>The ids of the processes.</returns>
    private static HashSet<int> SessionProcesses()
    {
        var processes = new HashSet<int>();
        var hr = WasapiNative.CoCreateInstance(
            WasapiNative.MMDeviceEnumeratorClass, 0, WasapiNative.CLSCTX_ALL, WasapiNative.MMDeviceEnumeratorInterface, out var enumeratorPointer);
        Marshal.ThrowExceptionForHR(hr);
        var enumerator = WasapiNative.Wrap<IMMDeviceEnumerator>(enumeratorPointer);
        try
        {
            enumerator.EnumAudioEndpoints(0, 1, out var collectionPointer);
            var devices = WasapiNative.Wrap<IMMDeviceCollection>(collectionPointer);
            devices.GetCount(out var count);
            for (uint i = 0; i < count; i++)
            {
                devices.Item(i, out var devicePointer);
                var device = WasapiNative.Wrap<IMMDevice>(devicePointer);
                try
                {
                    AddSessionProcesses(device, processes);
                }
                catch (COMException)
                {
                    // A device that cannot list its sessions (being removed) is skipped.
                }
                finally
                {
                    WasapiNative.Release(device);
                }
            }

            WasapiNative.Release(devices);
        }
        finally
        {
            WasapiNative.Release(enumerator);
        }

        return processes;
    }

    /// <summary>
    /// Adds the processes of the sessions of a device.
    /// </summary>
    /// <param name="device">The device.</param>
    /// <param name="processes">Receives the ids.</param>
    private static void AddSessionProcesses(IMMDevice device, HashSet<int> processes)
    {
        device.Activate(WasapiNative.AudioSessionManager2Interface, WasapiNative.CLSCTX_ALL, 0, out var managerPointer);
        var manager = WasapiNative.Wrap<IAudioSessionManager2>(managerPointer);
        try
        {
            manager.GetSessionEnumerator(out var sessionsPointer);
            var sessions = WasapiNative.Wrap<IAudioSessionEnumerator>(sessionsPointer);
            sessions.GetCount(out var count);
            for (var i = 0; i < count; i++)
            {
                sessions.GetSession(i, out var sessionPointer);
                var session = WasapiNative.Wrap<IAudioSessionControl2>(sessionPointer);
                try
                {
                    session.GetState(out var state);
                    if (state != 2 && session.IsSystemSoundsSession() != 0 && session.GetProcessId(out var processId) >= 0 && processId != 0)
                    {
                        processes.Add((int)processId);
                    }
                }
                finally
                {
                    WasapiNative.Release(session);
                }
            }

            WasapiNative.Release(sessions);
        }
        finally
        {
            WasapiNative.Release(manager);
        }
    }

    /// <summary>
    /// Reads every process of the system with who started it and its program.
    /// </summary>
    /// <returns>The processes by id.</returns>
    private static unsafe Dictionary<int, ProcessNode> ProcessTable()
    {
        var table = new Dictionary<int, ProcessNode>();
        var snapshot = WasapiNative.CreateToolhelp32Snapshot(2, 0);
        if (snapshot == -1)
        {
            return table;
        }

        try
        {
            var entry = new ProcessEntry { Size = (uint)sizeof(ProcessEntry) };
            for (var more = WasapiNative.Process32First(snapshot, ref entry); more; more = WasapiNative.Process32Next(snapshot, ref entry))
            {
                table[(int)entry.ProcessId] = new ProcessNode((int)entry.ParentProcessId, new string(entry.ExeFile));
            }
        }
        finally
        {
            WasapiNative.CloseHandle(snapshot);
        }

        return table;
    }

    /// <summary>
    /// Gives the name of an application as its program describes itself, or the name of its program.
    /// </summary>
    /// <param name="processId">The process of the application.</param>
    /// <param name="exe">The name of its program file.</param>
    /// <returns>The name to show.</returns>
    private static unsafe string DisplayName(int processId, string exe)
    {
        var fallback = Path.GetFileNameWithoutExtension(exe);
        var process = WasapiNative.OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)processId);
        if (process == 0)
        {
            return fallback;
        }

        try
        {
            var buffer = stackalloc char[1024];
            uint size = 1024;
            if (!WasapiNative.QueryFullProcessImageName(process, 0, buffer, ref size))
            {
                return fallback;
            }

            var description = FileVersionInfo.GetVersionInfo(new string(buffer, 0, (int)size)).FileDescription;

            return string.IsNullOrWhiteSpace(description) ? fallback : description.Trim();
        }
        catch (FileNotFoundException)
        {
            return fallback;
        }
        finally
        {
            WasapiNative.CloseHandle(process);
        }
    }

    /// <summary>
    /// An application with an audio session.
    /// </summary>
    /// <param name="ProcessId">The process that stands for it.</param>
    /// <param name="Exe">The name of its program file, in lower case.</param>
    /// <param name="Name">The name to show.</param>
    private sealed record Application(int ProcessId, string Exe, string Name);

    /// <summary>
    /// The sound of a process and every process it started, as Windows mixes it, converted to mono, 48 kHz, 16-bit.
    /// </summary>
    private sealed class LoopbackStream : ICaptureStream
    {
        /// <summary>
        /// The HRESULT of a capture that has no packet waiting.
        /// </summary>
        private const int AUDCLNT_S_BUFFER_EMPTY = 0x08890001;

        /// <summary>
        /// The stream.
        /// </summary>
        private readonly IAudioClient _client;

        /// <summary>
        /// The capturing side of the stream.
        /// </summary>
        private readonly IAudioCaptureClient _capture;

        /// <summary>
        /// The process whose sound is taken; its end ends the stream.
        /// </summary>
        private readonly Process _process;

        /// <summary>
        /// The event the stream sets when a packet is ready.
        /// </summary>
        private readonly AutoResetEvent _ready;

        /// <summary>
        /// The channels of the format Windows gives.
        /// </summary>
        private readonly int _channels;

        /// <summary>
        /// The samples taken from the stream and not read yet.
        /// </summary>
        private readonly Queue<short> _pending = new();

        /// <summary>
        /// Whether the stream is closed.
        /// </summary>
        private bool _disposed;

        /// <summary>
        /// Initializes a new instance of the <see cref="LoopbackStream"/> class over a started stream.
        /// </summary>
        /// <param name="client">The stream.</param>
        /// <param name="capture">The capturing side.</param>
        /// <param name="process">The process.</param>
        /// <param name="channels">The channels of the format.</param>
        /// <param name="ready">The event the stream sets when a packet is ready.</param>
        private LoopbackStream(IAudioClient client, IAudioCaptureClient capture, Process process, int channels, AutoResetEvent ready)
        {
            _client = client;
            _capture = capture;
            _process = process;
            _channels = channels;
            _ready = ready;
        }

        /// <summary>
        /// Opens the sound of a process and every process it started.
        /// </summary>
        /// <param name="processId">The process.</param>
        /// <returns>The started stream.</returns>
        /// <exception cref="COMException">Windows refused.</exception>
        /// <exception cref="IOException">The activation did not complete or the process is gone.</exception>
        internal static unsafe LoopbackStream Open(int processId)
        {
            WasapiNative.EnsureMultithreaded();
            Process process;
            try
            {
                process = Process.GetProcessById(processId);
            }
            catch (ArgumentException ex)
            {
                throw new IOException("The application has ended.", ex);
            }

            IAudioClient? client = null;
            try
            {
                // Mono first; a system that cannot convert to it gets stereo, mixed down here.
                client = Activate(processId);
                if (Start(client, process, 1) is { } mono)
                {
                    return mono;
                }

                client = Activate(processId);

                return Start(client, process, 2) ?? throw new IOException("Windows offers no format the capture can take.");
            }
            catch
            {
                WasapiNative.Release(client);
                process.Dispose();
                throw;
            }
        }

        /// <inheritdoc />
        public unsafe int Read(Span<short> samples)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_process.HasExited)
            {
                throw new IOException("The application has ended.");
            }

            try
            {
                Fill();
            }
            catch (COMException ex)
            {
                throw new IOException($"The sound of the application was lost: 0x{ex.HResult:X8}.", ex);
            }

            var count = 0;
            while (count < samples.Length && _pending.TryDequeue(out var sample))
            {
                samples[count++] = sample;
            }

            return count;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _ = _client.Stop();
            WasapiNative.Release(_capture);
            WasapiNative.Release(_client);
            _ready.Dispose();
            _process.Dispose();
        }

        /// <summary>
        /// Activates the stream of the sound of a process and waits for the activation.
        /// </summary>
        /// <param name="processId">The process.</param>
        /// <returns>The stream, not prepared yet.</returns>
        private static unsafe IAudioClient Activate(int processId)
        {
            var parameters = new ProcessLoopbackParams { ActivationType = 1, TargetProcessId = (uint)processId, LoopbackMode = 0 };
            var blob = new PropVariantBlob { ValueType = WasapiNative.VT_BLOB, Size = (uint)sizeof(ProcessLoopbackParams), Data = (nint)(&parameters) };

            using var completion = new ActivationCompletion();
            var handler = (nint)ComInterfaceMarshaller<IActivateAudioInterfaceCompletionHandler>.ConvertToUnmanaged(completion);
            try
            {
                var hr = WasapiNative.ActivateAudioInterfaceAsync(
                    WasapiNative.PROCESS_LOOPBACK_DEVICE, WasapiNative.AudioClientInterface, &blob, handler, out var operationPointer);
                Marshal.ThrowExceptionForHR(hr);
                var operation = WasapiNative.Wrap<IActivateAudioInterfaceAsyncOperation>(operationPointer);
                try
                {
                    if (!completion.Completed.Wait(_activationTimeout))
                    {
                        throw new IOException("Windows did not open the sound of the application in time.");
                    }

                    operation.GetActivateResult(out var result, out var clientPointer);
                    Marshal.ThrowExceptionForHR(result);

                    return WasapiNative.Wrap<IAudioClient>(clientPointer);
                }
                finally
                {
                    WasapiNative.Release(operation);
                }
            }
            finally
            {
                Marshal.Release(handler);
            }
        }

        /// <summary>
        /// Prepares and starts a stream in 48 kHz, 16-bit samples of a number of channels.
        /// </summary>
        /// <param name="client">The activated stream.</param>
        /// <param name="process">The process.</param>
        /// <param name="channels">The channels asked for.</param>
        /// <returns>The started stream, or <see langword="null"/> when Windows refuses the format.</returns>
        private static LoopbackStream? Start(IAudioClient client, Process process, int channels)
        {
            var format = new WaveFormatEx
            {
                FormatTag = 1,
                Channels = (ushort)channels,
                SamplesPerSecond = PcmFormat.SAMPLE_RATE,
                BitsPerSample = 16,
                BlockAlign = (ushort)(channels * 2),
                AverageBytesPerSecond = (uint)(PcmFormat.SAMPLE_RATE * channels * 2),
            };
            const uint FLAGS = WasapiNative.AUDCLNT_STREAMFLAGS_LOOPBACK | WasapiNative.AUDCLNT_STREAMFLAGS_EVENTCALLBACK |
                WasapiNative.AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM | WasapiNative.AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY;

            try
            {
                // Two seconds of buffer: the capture process reads every 20 ms, and a late read loses nothing.
                client.Initialize(0, FLAGS, 20_000_000, 0, format, 0);
            }
            catch (COMException) when (channels == 1)
            {
                WasapiNative.Release(client);

                return null;
            }

            var ready = new AutoResetEvent(false);
            client.SetEventHandle(ready.SafeWaitHandle.DangerousGetHandle());
            client.GetService(WasapiNative.AudioCaptureClientInterface, out var capturePointer);
            var capture = WasapiNative.Wrap<IAudioCaptureClient>(capturePointer);
            client.Start();

            return new LoopbackStream(client, capture, process, channels, ready);
        }

        /// <summary>
        /// Takes every waiting packet into the queue of samples, mixed down to mono.
        /// </summary>
        private unsafe void Fill()
        {
            while (true)
            {
                _capture.GetNextPacketSize(out var waiting);
                if (waiting == 0)
                {
                    return;
                }

                var hr = _capture.GetBuffer(out var data, out var frames, out var flags, out _, out _);
                if (hr == AUDCLNT_S_BUFFER_EMPTY)
                {
                    return;
                }

                Marshal.ThrowExceptionForHR(hr);
                var source = (short*)data;
                for (var frame = 0; frame < frames; frame++)
                {
                    if ((flags & WasapiNative.AUDCLNT_BUFFERFLAGS_SILENT) != 0)
                    {
                        _pending.Enqueue(0);

                        continue;
                    }

                    var sum = 0;
                    for (var channel = 0; channel < _channels; channel++)
                    {
                        sum += source[(frame * _channels) + channel];
                    }

                    _pending.Enqueue((short)(sum / _channels));
                }

                _capture.ReleaseBuffer(frames);
            }
        }
    }
}
