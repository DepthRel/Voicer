using System.Globalization;
using Voicer.Core.Capture;
using Voicer.Core.Enums;
using Voicer.Core.Playback;
using Voicer.Core.Protocol;

namespace Voicer.Audio.Capture;

/// <summary>
/// The work of the capture process: the open sources with their levels, and while recording a WAV track per open
/// source, from the moment the source joined, pauses left out. It is driven from one thread: the commands, then
/// <see cref="Pump"/> and <see cref="ReportLevels"/> on a timer.
/// </summary>
public sealed class CaptureSession : IDisposable
{
    /// <summary>
    /// How many samples one read takes at most: a tenth of a second.
    /// </summary>
    private const int READ_SAMPLES = 4800;

    /// <summary>
    /// How many reads one pump makes of a source at most, so a source that never runs dry cannot hold the others.
    /// </summary>
    private const int MAX_READS = 64;

    /// <summary>
    /// The full scale of a 16-bit sample.
    /// </summary>
    private const double FULL_SCALE = 32768;

    /// <summary>
    /// How far a track may lag behind the time of the recording before silence fills it.
    /// </summary>
    private static readonly TimeSpan _padThreshold = TimeSpan.FromMilliseconds(250);

    /// <summary>
    /// How much lag is left after the silence, for samples that are still on their way.
    /// </summary>
    private static readonly TimeSpan _padMargin = TimeSpan.FromMilliseconds(50);

    /// <summary>
    /// The silence a lagging track is filled with, up to two seconds at a time.
    /// </summary>
    private static readonly short[] _silence = new short[PcmFormat.SAMPLE_RATE * 2];

    /// <summary>
    /// The sources the system offers.
    /// </summary>
    private readonly ICaptureBackend _backend;

    /// <summary>
    /// Receives what the session reports.
    /// </summary>
    private readonly Action<CaptureEvent> _emit;

    /// <summary>
    /// The time of the recording.
    /// </summary>
    private readonly RecordingTimeline _timeline;

    /// <summary>
    /// The open sources, in the order they were opened.
    /// </summary>
    private readonly List<OpenSource> _sources = [];

    /// <summary>
    /// The samples of one read.
    /// </summary>
    private readonly short[] _buffer = new short[READ_SAMPLES];

    /// <summary>
    /// The folder of the tracks of the recording, or <see langword="null"/> when nothing is recorded.
    /// </summary>
    private string? _folder;

    /// <summary>
    /// How many tracks the recording has opened.
    /// </summary>
    private int _trackCount;

    /// <summary>
    /// Initializes a new instance of the <see cref="CaptureSession"/> class.
    /// </summary>
    /// <param name="backend">The sources the system offers.</param>
    /// <param name="time">The clock of the recording.</param>
    /// <param name="emit">Receives what the session reports.</param>
    public CaptureSession(ICaptureBackend backend, TimeProvider time, Action<CaptureEvent> emit)
    {
        _backend = backend ?? throw new ArgumentNullException(nameof(backend));
        _emit = emit ?? throw new ArgumentNullException(nameof(emit));
        _timeline = new RecordingTimeline(time ?? throw new ArgumentNullException(nameof(time)));
    }

    /// <summary>
    /// Gets a value indicating whether a recording runs, paused or not.
    /// </summary>
    public bool IsRecording => _folder is not null;

    /// <summary>
    /// Does what a command of the application names.
    /// </summary>
    /// <param name="command">The command, or <see langword="null"/> for a line that was not one.</param>
    public void Execute(CaptureCommand? command)
    {
        switch (command?.Kind)
        {
            case CaptureCommandKind.Sources:
                ListSources();
                break;
            case CaptureCommandKind.Open:
                Open(command.SourceId);
                break;
            case CaptureCommandKind.Close:
                Close(command.SourceId);
                break;
            case CaptureCommandKind.Start:
                Start(command.Folder);
                break;
            case CaptureCommandKind.Pause:
                Pause();
                break;
            case CaptureCommandKind.Resume:
                Resume();
                break;
            case CaptureCommandKind.Stop:
                Stop();
                break;
            default:
                Fail(CaptureErrorCode.BadCommand, null, "The line is not a command.");
                break;
        }
    }

    /// <summary>
    /// Reports the sources the system offers.
    /// </summary>
    public void ListSources()
    {
        _emit(new CaptureEvent(CaptureEventKind.Sources) { Sources = _backend.List() });
    }

    /// <summary>
    /// Opens a source: its level is reported, and while recording it gets a track from now on. A source already open
    /// stays as it is.
    /// </summary>
    /// <param name="sourceId">The identifier of the source.</param>
    public void Open(string? sourceId)
    {
        if (string.IsNullOrWhiteSpace(sourceId))
        {
            Fail(CaptureErrorCode.BadCommand, null, "Open needs a source.");

            return;
        }

        if (Find(sourceId) is not null)
        {
            return;
        }

        ICaptureStream? stream;
        try
        {
            stream = _backend.Open(sourceId);
        }
        catch (IOException ex)
        {
            Fail(CaptureErrorCode.SourceFailed, sourceId, ex.Message);

            return;
        }

        if (stream is null)
        {
            Fail(CaptureErrorCode.SourceNotFound, sourceId, null);

            return;
        }

        var source = new OpenSource(sourceId, stream);
        _sources.Add(source);
        if (_folder is not null)
        {
            OpenTrack(source);
        }
    }

    /// <summary>
    /// Closes a source and ends its track; a source that is not open is left alone.
    /// </summary>
    /// <param name="sourceId">The identifier of the source.</param>
    public void Close(string? sourceId)
    {
        if (sourceId is not null && Find(sourceId) is { } source)
        {
            Remove(source);
        }
    }

    /// <summary>
    /// Starts a recording in a folder: every open source gets a track.
    /// </summary>
    /// <param name="folder">The folder of the tracks; it is created when missing.</param>
    public void Start(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
        {
            Fail(CaptureErrorCode.BadCommand, null, "Start needs a folder.");

            return;
        }

        if (_folder is not null)
        {
            Fail(CaptureErrorCode.AlreadyRecording, null, null);

            return;
        }

        try
        {
            Directory.CreateDirectory(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Fail(CaptureErrorCode.WriteFailed, null, ex.Message);

            return;
        }

        _folder = Path.GetFullPath(folder);
        _trackCount = 0;
        _timeline.Start();
        foreach (var source in _sources.ToList())
        {
            OpenTrack(source);
        }
    }

    /// <summary>
    /// Pauses the recording: what the sources give meanwhile is not written.
    /// </summary>
    public void Pause()
    {
        if (RequireRecording())
        {
            _timeline.Pause();
        }
    }

    /// <summary>
    /// Goes on with a paused recording.
    /// </summary>
    public void Resume()
    {
        if (RequireRecording())
        {
            _timeline.Resume();
        }
    }

    /// <summary>
    /// Ends the recording: every track is closed; the sources stay open.
    /// </summary>
    public void Stop()
    {
        if (!RequireRecording())
        {
            return;
        }

        _timeline.Stop();
        foreach (var source in _sources)
        {
            CloseTrack(source);
        }

        _folder = null;
        _emit(new CaptureEvent(CaptureEventKind.Stopped) { Elapsed = _timeline.Elapsed });
    }

    /// <summary>
    /// Takes what the open sources gave, keeps their peaks, and writes it to their tracks unless the recording is paused.
    /// A source that fails is closed and reported lost.
    /// </summary>
    public void Pump()
    {
        var writing = _folder is not null && !_timeline.IsPaused;
        foreach (var source in _sources.ToList())
        {
            try
            {
                for (var reads = 0; reads < MAX_READS; reads++)
                {
                    var count = source.Stream.Read(_buffer);
                    if (count == 0)
                    {
                        break;
                    }

                    var samples = _buffer.AsSpan(0, count);
                    source.Peak = Math.Max(source.Peak, PeakOf(samples));
                    if (writing)
                    {
                        Write(source, samples);
                    }
                }

                if (writing)
                {
                    Pad(source);
                }
            }
            catch (IOException ex)
            {
                Remove(source);
                _emit(new CaptureEvent(CaptureEventKind.SourceLost) { SourceId = source.Id, Detail = ex.Message });
            }
        }
    }

    /// <summary>
    /// Fills the track of a source that gave less than the time of the recording (an application that plays nothing
    /// gives nothing) with silence, so the track keeps to the time when it is mixed. A short lag is left alone: the
    /// clock of a device runs a little apart, and its samples arrive in bursts.
    /// </summary>
    /// <param name="source">The source.</param>
    private void Pad(OpenSource source)
    {
        if (source.Writer is not { } writer || source.Track is not { } track)
        {
            return;
        }

        var lag = _timeline.Elapsed - track.Start - writer.Duration;
        if (lag <= _padThreshold)
        {
            return;
        }

        var missing = (int)Math.Min((lag - _padMargin).TotalSeconds * PcmFormat.SAMPLE_RATE, _silence.Length);
        if (missing > 0)
        {
            Write(source, _silence.AsSpan(0, missing));
        }
    }

    /// <summary>
    /// Reports the peak of every open source since the last report, with the time of the recording while recording.
    /// </summary>
    public void ReportLevels()
    {
        var levels = _sources.Select(s => new SourceLevel(s.Id, s.Peak)).ToList();
        foreach (var source in _sources)
        {
            source.Peak = 0;
        }

        _emit(new CaptureEvent(CaptureEventKind.Levels)
        {
            Levels = levels,
            Elapsed = _timeline.IsRecording ? _timeline.Elapsed : null,
        });
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (var source in _sources.ToList())
        {
            source.Writer?.Dispose();
            source.Stream.Dispose();
        }

        _sources.Clear();
    }

    /// <summary>
    /// Gives the loudest sample of a piece, from 0 to 1.
    /// </summary>
    /// <param name="samples">The samples.</param>
    /// <returns>The peak.</returns>
    private static double PeakOf(ReadOnlySpan<short> samples)
    {
        var peak = 0;
        foreach (var sample in samples)
        {
            peak = Math.Max(peak, Math.Abs((int)sample));
        }

        return peak / FULL_SCALE;
    }

    /// <summary>
    /// Finds an open source.
    /// </summary>
    /// <param name="sourceId">The identifier of the source.</param>
    /// <returns>The source, or <see langword="null"/>.</returns>
    private OpenSource? Find(string sourceId)
    {
        return _sources.Find(s => s.Id == sourceId);
    }

    /// <summary>
    /// Closes a source with its track and forgets it.
    /// </summary>
    /// <param name="source">The source.</param>
    private void Remove(OpenSource source)
    {
        CloseTrack(source);
        source.Stream.Dispose();
        _sources.Remove(source);
    }

    /// <summary>
    /// Opens the track of a source at the current time of the recording.
    /// </summary>
    /// <param name="source">The source.</param>
    private void OpenTrack(OpenSource source)
    {
        var name = string.Create(CultureInfo.InvariantCulture, $"track-{++_trackCount:00}.wav");
        var path = Path.Combine(_folder!, name);
        try
        {
            source.Writer = new WaveTrackWriter(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Fail(CaptureErrorCode.WriteFailed, source.Id, ex.Message);

            return;
        }

        source.Track = new CaptureTrack(source.Id, path, _timeline.Elapsed);
        _emit(new CaptureEvent(CaptureEventKind.TrackOpened) { Track = source.Track });
    }

    /// <summary>
    /// Closes the track of a source, if it has one, and reports its length.
    /// </summary>
    /// <param name="source">The source.</param>
    private void CloseTrack(OpenSource source)
    {
        if (source.Writer is not { } writer || source.Track is not { } track)
        {
            return;
        }

        var duration = writer.Duration;
        writer.Dispose();
        source.Writer = null;
        source.Track = null;
        _emit(new CaptureEvent(CaptureEventKind.TrackClosed) { Track = track with { Duration = duration } });
    }

    /// <summary>
    /// Writes samples to the track of a source; a failure closes the track and is reported.
    /// </summary>
    /// <param name="source">The source.</param>
    /// <param name="samples">The samples.</param>
    private void Write(OpenSource source, ReadOnlySpan<short> samples)
    {
        if (source.Writer is not { } writer)
        {
            return;
        }

        try
        {
            writer.Append(samples);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            CloseTrack(source);
            Fail(CaptureErrorCode.WriteFailed, source.Id, ex.Message);
        }
    }

    /// <summary>
    /// Tells whether a recording runs, and reports a failure when it does not.
    /// </summary>
    /// <returns><see langword="true"/> when a recording runs.</returns>
    private bool RequireRecording()
    {
        if (_folder is not null)
        {
            return true;
        }

        Fail(CaptureErrorCode.NotRecording, null, null);

        return false;
    }

    /// <summary>
    /// Reports a failure.
    /// </summary>
    /// <param name="code">Why it failed.</param>
    /// <param name="sourceId">The source it is about, or <see langword="null"/>.</param>
    /// <param name="detail">The technical detail, or <see langword="null"/>.</param>
    private void Fail(CaptureErrorCode code, string? sourceId, string? detail)
    {
        _emit(new CaptureEvent(CaptureEventKind.Error) { Error = code, SourceId = sourceId, Detail = detail });
    }

    /// <summary>
    /// An open source: its sound, its peak since the last report, and its track while recording.
    /// </summary>
    /// <param name="id">The identifier of the source.</param>
    /// <param name="stream">The sound of the source.</param>
    private sealed class OpenSource(string id, ICaptureStream stream)
    {
        /// <summary>
        /// Gets the identifier of the source.
        /// </summary>
        public string Id { get; } = id;

        /// <summary>
        /// Gets the sound of the source.
        /// </summary>
        public ICaptureStream Stream { get; } = stream;

        /// <summary>
        /// Gets or sets the loudest sample since the last report, from 0 to 1.
        /// </summary>
        public double Peak { get; set; }

        /// <summary>
        /// Gets or sets the writer of the track, or <see langword="null"/>.
        /// </summary>
        public WaveTrackWriter? Writer { get; set; }

        /// <summary>
        /// Gets or sets the track being written, or <see langword="null"/>.
        /// </summary>
        public CaptureTrack? Track { get; set; }
    }
}
