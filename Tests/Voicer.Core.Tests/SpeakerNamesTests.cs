using FluentAssertions;
using Voicer.Core.Speakers;

namespace Voicer.Core.Tests;

/// <summary>
/// Tests of how a name the user gave a voice is cleaned.
/// </summary>
public sealed class SpeakerNamesTests
{
    /// <summary>
    /// White space and control characters become single spaces inside the name and go from its ends.
    /// </summary>
    [Fact]
    public void Clean_MakesOneLine()
    {
        SpeakerNames.Clean("  Anna \r\n\t Petrova\u0007 ").Should().Be("Anna Petrova");
        SpeakerNames.Clean("Анна").Should().Be("Анна");
    }

    /// <summary>
    /// A name of nothing but white space or control characters leaves nothing.
    /// </summary>
    /// <param name="name">The typed name.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \n\t ")]
    [InlineData("\u0001\u0002")]
    public void Clean_OfNothing_IsNull(string? name)
    {
        SpeakerNames.Clean(name).Should().BeNull();
    }

    /// <summary>
    /// A name longer than allowed is cut, without a space at its end.
    /// </summary>
    [Fact]
    public void Clean_CutsALongName()
    {
        var name = new string('a', SpeakerNames.MAX_LENGTH - 1) + " bcd";

        SpeakerNames.Clean(name).Should().Be(new string('a', SpeakerNames.MAX_LENGTH - 1));
    }
}
