namespace Voicer.Core.Diagnostics;

/// <summary>
/// What a process takes from the computer at one moment.
/// </summary>
/// <param name="ProcessId">The identifier of the process.</param>
/// <param name="MemoryBytes">Its working set: the memory of the computer it holds.</param>
/// <param name="ProcessorTime">The processor time it used since it started, over all cores.</param>
public sealed record ProcessSample(int ProcessId, long MemoryBytes, TimeSpan ProcessorTime);
