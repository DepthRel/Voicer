using System.Net.Http.Headers;
using Voicer.Core.Updates;

namespace Voicer.Downloads.Updates;

/// <summary>
/// Reads <c>updates.json</c> of the project page over HTTPS: a small file, refused when it is larger than
/// <see cref="ReleaseManifest.MAX_BYTES"/> or comes from an address that is not HTTPS. Nothing is downloaded or
/// installed here: the user is told about the new version and downloads it from the page.
/// </summary>
public sealed class ReleaseFeed : IReleaseFeed
{
    /// <summary>
    /// How long the page is given to answer.
    /// </summary>
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// The HTTP client.
    /// </summary>
    private readonly HttpClient _http;

    /// <summary>
    /// The clock of the time allowed for an answer.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// The address of the file.
    /// </summary>
    private readonly Uri _source;

    /// <summary>
    /// Initializes a new instance of the <see cref="ReleaseFeed"/> class.
    /// </summary>
    /// <param name="http">The HTTP client.</param>
    /// <param name="time">The clock of the time allowed for an answer.</param>
    /// <param name="source">The address of the file; the one of the project page when not given.</param>
    public ReleaseFeed(HttpClient http, TimeProvider time, Uri? source = null)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _source = source ?? new Uri(ProjectSite.UPDATES_URL);
        if (_source.Scheme != Uri.UriSchemeHttps)
        {
            throw new ArgumentException($"The update manifest '{_source}' is not an https:// address.", nameof(source));
        }
    }

    /// <inheritdoc />
    public async Task<ReleaseManifest> ReadAsync(CancellationToken cancellationToken)
    {
        using var timeout = new CancellationTokenSource(_timeout, _time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, _source);
            request.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true };
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            // A redirect may lead elsewhere: the answer is taken only from an HTTPS address.
            if (response.RequestMessage?.RequestUri is { } final && final.Scheme != Uri.UriSchemeHttps)
            {
                throw new InvalidDataException($"The update manifest was redirected to '{final}', which is not https://.");
            }

            if (response.Content.Headers.ContentLength > ReleaseManifest.MAX_BYTES)
            {
                throw new InvalidDataException($"The update manifest is larger than {ReleaseManifest.MAX_BYTES} bytes.");
            }

            var body = await ReadLimitedAsync(response, linked.Token).ConfigureAwait(false);

            return ReleaseManifest.Parse(body);
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"The update manifest did not come in {_timeout.TotalSeconds:0} seconds.");
        }
    }

    /// <summary>
    /// Reads the body of an answer, one byte past the limit at most, so a file that is too large is told apart.
    /// </summary>
    /// <param name="response">The answer.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The bytes read.</returns>
    private static async Task<byte[]> ReadLimitedAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        var buffer = new byte[ReleaseManifest.MAX_BYTES + 1];
        var total = 0;
        int read;

        while (total < buffer.Length && (read = await stream.ReadAsync(buffer.AsMemory(total), cancellationToken).ConfigureAwait(false)) > 0)
        {
            total += read;
        }

        return buffer[..total];
    }
}
