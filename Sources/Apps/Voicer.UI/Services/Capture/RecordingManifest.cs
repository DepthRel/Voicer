using Voicer.Core.Capture;

namespace Voicer.UI.Services.Capture;

/// <summary>
/// What a recording of the Transcription tab keeps next to its tracks (<c>manifest.json</c>), so a recording cut short
/// by a failure can be mixed later.
/// </summary>
/// <param name="CreatedAt">When the recording began.</param>
/// <param name="Tracks">The tracks, each with the moment it began at; a track not closed has no length yet.</param>
/// <param name="MixedFile">The mix of the tracks once made, or <see langword="null"/>.</param>
/// <param name="Kept">Whether its record entered the history with its sound, so the recording is no longer needed.</param>
public sealed record RecordingManifest(DateTimeOffset CreatedAt, IReadOnlyList<CaptureTrack> Tracks, string? MixedFile = null, bool Kept = false);
