using System.Globalization;

namespace Voicer.Diagnostics;

/// <summary>
/// Adds the values of the instances of the counters of Windows that belong to one process: the counters of the memory
/// of the video cards have an instance per process and card, named <c>pid_&lt;id&gt;_luid_…</c>.
/// </summary>
internal static class GpuProcessInstances
{
    /// <summary>
    /// Adds the values of the instances of a process.
    /// </summary>
    /// <param name="instances">The instances: their names and values.</param>
    /// <param name="processId">The identifier of the process.</param>
    /// <returns>The sum of its instances; <c>0</c> when it has none.</returns>
    public static long Total(IEnumerable<(string Name, long Value)> instances, int processId)
    {
        ArgumentNullException.ThrowIfNull(instances);

        var prefix = string.Create(CultureInfo.InvariantCulture, $"pid_{processId}_");

        return instances
            .Where(i => i.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .Sum(i => Math.Max(0, i.Value));
    }
}
