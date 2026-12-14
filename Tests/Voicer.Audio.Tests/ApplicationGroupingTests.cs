using FluentAssertions;
using Voicer.Audio.Windows;

namespace Voicer.Audio.Tests;

/// <summary>
/// Tests of how a process of Windows is grouped under its application: the helpers of an application count as the
/// application, and the climb stops below the launchers of the system.
/// </summary>
public sealed class ApplicationGroupingTests
{
    /// <summary>
    /// The processes of a running system: Teams with its WebView2, a browser with its sound process, a console tool.
    /// </summary>
    private static readonly Dictionary<int, ProcessNode> _table = new()
    {
        [4] = new ProcessNode(0, "System"),
        [100] = new ProcessNode(4, "wininit.exe"),
        [200] = new ProcessNode(100, "explorer.exe"),
        [300] = new ProcessNode(200, "ms-teams.exe"),
        [310] = new ProcessNode(300, "msedgewebview2.exe"),
        [311] = new ProcessNode(310, "msedgewebview2.exe"),
        [400] = new ProcessNode(200, "firefox.exe"),
        [410] = new ProcessNode(400, "firefox.exe"),
        [500] = new ProcessNode(200, "WindowsTerminal.exe"),
        [510] = new ProcessNode(500, "player.exe"),
        [600] = new ProcessNode(999, "orphan.exe"),
    };

    /// <summary>
    /// A helper process belongs to the application that started it.
    /// </summary>
    /// <param name="process">The process that plays.</param>
    /// <param name="application">The process of its application.</param>
    [Theory]
    [InlineData(311, 300)]
    [InlineData(310, 300)]
    [InlineData(300, 300)]
    [InlineData(410, 400)]
    [InlineData(510, 510)]
    [InlineData(600, 600)]
    [InlineData(777, 777)]
    public void TopLevel_IsTheApplication(int process, int application)
    {
        ApplicationGrouping.TopLevel(process, _table).Should().Be(application);
    }
}
