namespace Voicer.Core.Capture;

/// <summary>
/// The time of a recording: it runs while recording and stands still in a pause and after the end.
/// </summary>
public sealed class RecordingTimeline
{
    /// <summary>
    /// The clock.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// The time recorded before the current run.
    /// </summary>
    private TimeSpan _before;

    /// <summary>
    /// The timestamp the current run began at, or <see langword="null"/> while paused or stopped.
    /// </summary>
    private long? _runStarted;

    /// <summary>
    /// Initializes a new instance of the <see cref="RecordingTimeline"/> class.
    /// </summary>
    /// <param name="time">The clock.</param>
    public RecordingTimeline(TimeProvider time)
    {
        _time = time ?? throw new ArgumentNullException(nameof(time));
    }

    /// <summary>
    /// Gets a value indicating whether a recording runs, paused or not.
    /// </summary>
    public bool IsRecording { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the recording is paused.
    /// </summary>
    public bool IsPaused => IsRecording && _runStarted is null;

    /// <summary>
    /// Gets the time of the recording, pauses left out.
    /// </summary>
    public TimeSpan Elapsed => _runStarted is { } started ? _before + _time.GetElapsedTime(started) : _before;

    /// <summary>
    /// Starts a new recording from nothing.
    /// </summary>
    public void Start()
    {
        _before = TimeSpan.Zero;
        _runStarted = _time.GetTimestamp();
        IsRecording = true;
    }

    /// <summary>
    /// Pauses the recording; nothing happens when it is not running.
    /// </summary>
    public void Pause()
    {
        if (_runStarted is not { } started)
        {
            return;
        }

        _before += _time.GetElapsedTime(started);
        _runStarted = null;
    }

    /// <summary>
    /// Goes on with a paused recording; nothing happens when it is not paused.
    /// </summary>
    public void Resume()
    {
        if (IsPaused)
        {
            _runStarted = _time.GetTimestamp();
        }
    }

    /// <summary>
    /// Ends the recording; its time stays as it was.
    /// </summary>
    public void Stop()
    {
        Pause();
        IsRecording = false;
    }
}
