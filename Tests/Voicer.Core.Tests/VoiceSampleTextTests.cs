using FluentAssertions;
using Voicer.Core.Synthesis;

namespace Voicer.Core.Tests;

/// <summary>
/// Tests of how the name and the description of a sample of the voice library are cleaned.
/// </summary>
public sealed class VoiceSampleTextTests
{
    /// <summary>
    /// A name of nothing is no name, and a long one is cut to its limit.
    /// </summary>
    [Fact]
    public void CleanName_EmptyIsNull_LongIsCut()
    {
        VoiceSampleText.CleanName("   ").Should().BeNull();
        VoiceSampleText.CleanName(new string('n', 80))!.Length.Should().Be(VoiceSampleText.NAME_MAX_LENGTH);
    }

    /// <summary>
    /// A description of nothing is empty, a long one is cut, and one typed on several lines becomes one line.
    /// </summary>
    [Fact]
    public void CleanDescription_EmptyIsEmpty_LongIsCut()
    {
        VoiceSampleText.CleanDescription(null).Should().BeEmpty();
        VoiceSampleText.CleanDescription(new string('d', 200)).Length.Should().Be(VoiceSampleText.DESCRIPTION_MAX_LENGTH);
        VoiceSampleText.CleanDescription("calm,\n everyday").Should().Be("calm, everyday");
    }
}
