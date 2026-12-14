namespace Voicer.UI.Services.Capture;

/// <summary>
/// Lets one recording run at a time in the window: the Transcription tab and the voice library do not record together.
/// </summary>
public sealed class RecordingGate
{
    /// <summary>
    /// Guards <see cref="_busy"/>.
    /// </summary>
    private readonly Lock _lock = new();

    /// <summary>
    /// Whether a recording runs.
    /// </summary>
    private bool _busy;

    /// <summary>
    /// Takes the gate for a recording.
    /// </summary>
    /// <returns><see langword="false"/> when another recording runs.</returns>
    public bool TryEnter()
    {
        lock (_lock)
        {
            if (_busy)
            {
                return false;
            }

            _busy = true;

            return true;
        }
    }

    /// <summary>
    /// Gives the gate back when the recording ends.
    /// </summary>
    public void Exit()
    {
        lock (_lock)
        {
            _busy = false;
        }
    }
}
