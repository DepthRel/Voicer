using FluentAssertions;
using Voicer.Core.Text;

namespace Voicer.Core.Tests;

/// <summary>
/// Tests of how a text typed by the user becomes one clean line of a limited length.
/// </summary>
public sealed class OneLineTests
{
    /// <summary>
    /// White space inside becomes single spaces, the ends are trimmed, a long text is cut, and nothing leaves nothing.
    /// </summary>
    [Fact]
    public void Clean_JoinsWhiteSpaceAndCuts()
    {
        OneLine.Clean("  a\t\nb  ", 10).Should().Be("a b");
        OneLine.Clean(new string('x', 70), 60)!.Length.Should().Be(60);
        OneLine.Clean(" \n ", 5).Should().BeNull();
    }
}
