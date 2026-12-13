namespace Voicer.Core.Diagnostics;

/// <summary>
/// What a kind of work takes from the computer right now, over all of its processes.
/// </summary>
/// <param name="ProcessorPercent">
/// The share of all cores of the processor since the last reading, from 0 to 100, or <see langword="null"/> before a
/// second reading of a process.
/// </param>
/// <param name="MemoryBytes">The memory of the computer it holds.</param>
/// <param name="VideoMemoryBytes">The memory of the video cards it holds, or <see langword="null"/> when not known.</param>
public sealed record ResourceUsage(double? ProcessorPercent, long MemoryBytes, long? VideoMemoryBytes);
