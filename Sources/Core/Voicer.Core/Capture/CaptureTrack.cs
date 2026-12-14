namespace Voicer.Core.Capture;

/// <summary>
/// A track of a recording: the sound of one source, written to a WAV file of its own.
/// </summary>
/// <param name="SourceId">The identifier of the source.</param>
/// <param name="FilePath">The WAV file of the track (mono, 48 kHz, 16-bit).</param>
/// <param name="Start">The time of the recording the track begins at, pauses left out.</param>
/// <param name="Duration">How long the track lasts, once it is closed; <see langword="null"/> while it is written.</param>
public sealed record CaptureTrack(string SourceId, string FilePath, TimeSpan Start, TimeSpan? Duration = null);
