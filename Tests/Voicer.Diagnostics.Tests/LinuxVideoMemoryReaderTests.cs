using FluentAssertions;

namespace Voicer.Diagnostics.Tests;

/// <summary>
/// Tests of the reader of the memory of the video cards on Linux, over a made-up folder of processes.
/// </summary>
public sealed class LinuxVideoMemoryReaderTests : IDisposable
{
    /// <summary>
    /// The made-up folder of the processes.
    /// </summary>
    private readonly string _root = Path.Combine(Path.GetTempPath(), "voicer-proc-" + Guid.NewGuid().ToString("N"));

    /// <summary>
    /// Two open files of one client count once; files of other kinds and other clients are added up as they are.
    /// </summary>
    [Fact]
    public void Read_CountsEveryClientOnce()
    {
        var fdinfo = Directory.CreateDirectory(Path.Combine(_root, "1234", "fdinfo")).FullName;
        File.WriteAllText(Path.Combine(fdinfo, "3"), "drm-client-id:\t5\ndrm-memory-vram:\t1024 KiB\n");
        File.WriteAllText(Path.Combine(fdinfo, "4"), "drm-client-id:\t5\ndrm-memory-vram:\t1024 KiB\n");
        File.WriteAllText(Path.Combine(fdinfo, "5"), "drm-client-id:\t6\ndrm-memory-vram:\t1 MiB\n");
        File.WriteAllText(Path.Combine(fdinfo, "6"), "pos:\t0\nflags:\t02\n");

        new LinuxVideoMemoryReader(_root).Read(1234).Should().Be(2L * 1024 * 1024);
    }

    /// <summary>
    /// A process without a client of a video card, or one that is gone, has no known memory of the card.
    /// </summary>
    [Fact]
    public void Read_WithoutClients_IsUnknown()
    {
        var fdinfo = Directory.CreateDirectory(Path.Combine(_root, "77", "fdinfo")).FullName;
        File.WriteAllText(Path.Combine(fdinfo, "0"), "pos:\t0\n");
        var reader = new LinuxVideoMemoryReader(_root);

        reader.Read(77).Should().BeNull();
        reader.Read(78).Should().BeNull();
    }

    /// <summary>
    /// Removes the made-up folder.
    /// </summary>
    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}
