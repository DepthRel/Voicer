using FluentAssertions;

namespace Voicer.Diagnostics.Tests;

/// <summary>
/// Tests of how the DRM statistics of an open file of a video card are read.
/// </summary>
public sealed class DrmFdInfoTests
{
    /// <summary>
    /// The statistics of amdgpu: the memory of the card is in <c>drm-memory-vram</c>, the other regions do not count.
    /// </summary>
    [Fact]
    public void Parse_Amdgpu_TakesVram()
    {
        const string TEXT = "pos:\t0\nflags:\t02100002\ndrm-driver:\tamdgpu\ndrm-client-id:\t42\n" +
            "drm-memory-vram:\t2048 KiB\ndrm-memory-gtt:\t512 KiB\ndrm-memory-cpu:\t0 KiB\n";

        var client = DrmFdInfo.Parse(TEXT);

        client.Should().Be(new DrmClientMemory("42", 2048L * 1024));
    }

    /// <summary>
    /// The memory a region holds now is preferred to what is allocated for it, and every region of the card counts.
    /// </summary>
    [Fact]
    public void Parse_PrefersResidentAndAddsRegions()
    {
        const string TEXT = "drm-client-id: 7\ndrm-total-vram0: 3 MiB\ndrm-resident-vram0: 2 MiB\n" +
            "drm-total-local1: 1 MiB\ndrm-total-system0: 9 MiB\n";

        var client = DrmFdInfo.Parse(TEXT);

        client.Should().Be(new DrmClientMemory("7", 3L * 1024 * 1024));
    }

    /// <summary>
    /// A file that is not of a video card gives nothing; a size in bytes without a unit is read as it is.
    /// </summary>
    [Fact]
    public void Parse_KnowsFilesOfOtherKinds()
    {
        DrmFdInfo.Parse("pos:\t0\nflags:\t02\nmnt_id:\t15\n").Should().BeNull();
        DrmFdInfo.Parse("drm-client-id:\t3\ndrm-memory-vram:\t4096\n").Should().Be(new DrmClientMemory("3", 4096));
    }

    /// <summary>
    /// A size of an unknown unit is left out instead of being read wrongly.
    /// </summary>
    [Fact]
    public void Parse_LeavesOutUnknownUnits()
    {
        DrmFdInfo.Parse("drm-client-id:\t3\ndrm-memory-vram:\t4 TiB\n").Should().Be(new DrmClientMemory("3", 0));
    }
}
