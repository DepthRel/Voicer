using System.Net;
using System.Text;
using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using Voicer.Core.Enums;
using Voicer.Downloads.Updates;

namespace Voicer.Downloads.Tests;

/// <summary>
/// Tests of the reading of the file of the project page that names the latest release.
/// </summary>
public sealed class ReleaseFeedTests
{
    /// <summary>
    /// The file of the page is read into the releases of the systems.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task ReadAsync_ReadsTheReleases()
    {
        var server = new FakeFileServer(Encoding.UTF8.GetBytes("""{ "windows": { "version": "0.2.0" } }"""));
        using var http = new HttpClient(server);

        var manifest = await new ReleaseFeed(http, new FakeTimeProvider()).ReadAsync(CancellationToken.None);

        manifest.For(ReleaseSystem.Windows)!.Version.Should().Be("0.2.0");
    }

    /// <summary>
    /// An answer with an error, nonsense or a file far too large fails the reading.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task ReadAsync_RefusesBadAnswers()
    {
        var missing = new FakeFileServer([]) { Status = HttpStatusCode.NotFound };
        var nonsense = new FakeFileServer(Encoding.UTF8.GetBytes("<html>Not found</html>"));
        var huge = new FakeFileServer(Encoding.UTF8.GetBytes("{\"windows\":{\"version\":\"" + new string('9', 70_000) + "\"}}"));

        await Read(missing).Should().ThrowAsync<HttpRequestException>();
        await Read(nonsense).Should().ThrowAsync<InvalidDataException>();
        await Read(huge).Should().ThrowAsync<InvalidDataException>();
    }

    /// <summary>
    /// Only an https:// address is read.
    /// </summary>
    [Fact]
    public void Constructor_RefusesAnAddressThatIsNotHttps()
    {
        using var http = new HttpClient(new FakeFileServer([]));

        var create = () => new ReleaseFeed(http, new FakeTimeProvider(), new Uri("http://example.org/updates.json"));

        create.Should().Throw<ArgumentException>();
    }

    /// <summary>
    /// Reads the file from a server.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <returns>A function that reads the file.</returns>
    private static Func<Task> Read(FakeFileServer server)
    {
        return async () =>
        {
            using var http = new HttpClient(server);
            await new ReleaseFeed(http, new FakeTimeProvider()).ReadAsync(CancellationToken.None);
        };
    }
}
