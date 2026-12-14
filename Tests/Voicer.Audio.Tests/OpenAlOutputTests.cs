using FluentAssertions;
using Voicer.Audio.OpenAl;

namespace Voicer.Audio.Tests;

/// <summary>
/// Tests of the sound output on a real OpenAL device: several players live side by side. A machine without a sound
/// device has nothing to test, and the tests pass there.
/// </summary>
public sealed class OpenAlOutputTests
{
    /// <summary>
    /// One player that opened and closed while another one lives does not break the other: the current context of OpenAL
    /// is one for the whole process.
    /// </summary>
    [Fact]
    public void AnotherOutputClosed_DoesNotBreakThisOne()
    {
        if (Open() is not { } first)
        {
            return;
        }

        using (first)
        {
            using (var second = Open())
            {
                second?.Queue(new byte[960]);
            }

            var queue = () => first.Queue(new byte[960]);

            queue.Should().NotThrow();
            first.FreeBuffers.Should().Be(3);
        }
    }

    /// <summary>
    /// Opens an output on the default device.
    /// </summary>
    /// <returns>The output, or <see langword="null"/> when the machine has no sound device.</returns>
    private static OpenAlOutput? Open()
    {
        try
        {
            return new OpenAlOutput();
        }
        catch (Exception ex) when (ex is InvalidOperationException or DllNotFoundException)
        {
            return null;
        }
    }
}
