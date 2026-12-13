using Voicer.Core.Enums;

namespace Voicer.Core.Transcripts;

/// <summary>
/// A text with the moments of its pieces in a recording, and how it was made: the result of a recognition, or the text
/// of a generated speech.
/// </summary>
/// <param name="SourcePath">The file whose sound was recognized, or the generated sound.</param>
/// <param name="ModelName">The name of the model that recognized or spoke it.</param>
/// <param name="DeviceName">The name of the device the model ran on.</param>
/// <param name="Language">The language of the speech, as a code (<c>en</c>, <c>ru</c>), or <see langword="null"/>.</param>
/// <param name="CreatedAt">When the recognition or the generation finished.</param>
/// <param name="Segments">The pieces of speech, in the order of the recording.</param>
/// <param name="Kind">Whether the speech was recognized or generated.</param>
public sealed record Transcript(
    string SourcePath,
    string ModelName,
    string DeviceName,
    string? Language,
    DateTimeOffset CreatedAt,
    IReadOnlyList<TranscriptSegment> Segments,
    RecordKind Kind = RecordKind.Transcription)
{
    /// <summary>
    /// Gets the names of the voices of the record, at the number of each voice; empty when the speakers were not told
    /// apart.
    /// </summary>
    public IReadOnlyList<string> Speakers { get; init; } = [];

    /// <summary>
    /// Gets the recognized text: a line per piece of speech, without empty pieces; with voices, a paragraph per turn of a
    /// voice, under its name (<see cref="TranscriptLayout"/>).
    /// </summary>
    public string Text => TranscriptLayout.Compose(this).Text;

    /// <summary>
    /// Gets the name of the recognized file without its folder.
    /// </summary>
    public string SourceName => Path.GetFileName(SourcePath);

    /// <summary>
    /// Gets how long the recognized speech lasts: the end of its last fragment, or zero without speech.
    /// </summary>
    public TimeSpan Duration => Segments.Count == 0 ? TimeSpan.Zero : Segments.Max(s => s.End);

    /// <summary>
    /// Finds the name of a voice of the record.
    /// </summary>
    /// <param name="speaker">The number of the voice, or <see langword="null"/>.</param>
    /// <returns>The name, or <see langword="null"/> for no voice or a number the record has no name for.</returns>
    public string? SpeakerName(int? speaker)
    {
        return speaker is { } number && number >= 0 && number < Speakers.Count ? Speakers[number] : null;
    }
}
