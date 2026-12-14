using Voicer.Core.Capture;

namespace Voicer.Audio.Capture;

/// <summary>
/// The sources of several backends as one: the microphones and the applications. A backend that fails to list its
/// sources lists none; the others still do.
/// </summary>
public sealed class CompositeCaptureBackend : ICaptureBackend
{
    /// <summary>
    /// The backends, in the order their sources are listed.
    /// </summary>
    private readonly IReadOnlyList<ICaptureBackend> _backends;

    /// <summary>
    /// Initializes a new instance of the <see cref="CompositeCaptureBackend"/> class.
    /// </summary>
    /// <param name="backends">The backends, in the order their sources are listed.</param>
    public CompositeCaptureBackend(IReadOnlyList<ICaptureBackend> backends)
    {
        _backends = backends ?? throw new ArgumentNullException(nameof(backends));
    }

    /// <inheritdoc />
    public IReadOnlyList<CaptureSource> List()
    {
        var sources = new List<CaptureSource>();
        foreach (var backend in _backends)
        {
            try
            {
                sources.AddRange(backend.List());
            }
            catch (IOException)
            {
                // The sources of this kind cannot be listed now (a system service is missing): the others still are.
            }
        }

        return sources;
    }

    /// <inheritdoc />
    public ICaptureStream? Open(string sourceId)
    {
        foreach (var backend in _backends)
        {
            if (backend.Open(sourceId) is { } stream)
            {
                return stream;
            }
        }

        return null;
    }
}
