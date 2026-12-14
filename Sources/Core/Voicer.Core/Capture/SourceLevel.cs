namespace Voicer.Core.Capture;

/// <summary>
/// How loud an open source was since the last report.
/// </summary>
/// <param name="SourceId">The identifier of the source.</param>
/// <param name="Peak">The loudest sample, from 0 (silence) to 1 (full scale).</param>
public sealed record SourceLevel(string SourceId, double Peak);
