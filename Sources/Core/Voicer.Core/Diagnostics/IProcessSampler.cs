namespace Voicer.Core.Diagnostics;

/// <summary>
/// Reads what the followed processes take from the computer right now.
/// </summary>
public interface IProcessSampler
{
    /// <summary>
    /// Reads every followed process that still runs.
    /// </summary>
    /// <returns>A reading per running process; empty when none runs.</returns>
    IReadOnlyList<ProcessSample> Sample();
}
