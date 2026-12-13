using FluentAssertions;

namespace Voicer.Diagnostics.Tests;

/// <summary>
/// Tests of how the instances of the counters of Windows are matched to a process.
/// </summary>
public sealed class GpuProcessInstancesTests
{
    /// <summary>
    /// Every card of the process counts; a process whose identifier begins the same does not.
    /// </summary>
    [Fact]
    public void Total_AddsTheInstancesOfTheProcess()
    {
        (string, long)[] instances =
        [
            ("pid_12_luid_0x00000000_0x0000D1B5_phys_0", 100),
            ("pid_12_luid_0x00000000_0x0000E2C1_phys_0", 50),
            ("pid_123_luid_0x00000000_0x0000D1B5_phys_0", 7000),
            ("pid_9_luid_0x00000000_0x0000D1B5_phys_0", 1),
        ];

        GpuProcessInstances.Total(instances, 12).Should().Be(150);
        GpuProcessInstances.Total(instances, 5).Should().Be(0);
    }
}
