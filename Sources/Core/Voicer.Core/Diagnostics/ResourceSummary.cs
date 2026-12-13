namespace Voicer.Core.Diagnostics;

/// <summary>
/// What a kind of work took from the computer from its start: the most memory it held at once and the share of the
/// processor it took on average.
/// </summary>
/// <param name="AverageProcessorPercent">
/// The mean share of all cores of the processor, from 0 to 100, or <see langword="null"/> when it was not measured.
/// </param>
/// <param name="PeakMemoryBytes">The most memory of the computer it held at once.</param>
/// <param name="PeakVideoMemoryBytes">The most memory of the video cards it held at once, or <see langword="null"/> when not known.</param>
public sealed record ResourceSummary(double? AverageProcessorPercent, long PeakMemoryBytes, long? PeakVideoMemoryBytes);
