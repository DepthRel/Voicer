using Voicer.Core.Enums;

namespace Voicer.Core.Protocol;

/// <summary>
/// A line the application writes to the standard input of its capture process. Only the members of the kind are set.
/// </summary>
/// <param name="Kind">What the process is asked to do.</param>
public sealed record CaptureCommand(CaptureCommandKind Kind)
{
    /// <summary>
    /// Gets the identifier of the source, for <see cref="CaptureCommandKind.Open"/> and <see cref="CaptureCommandKind.Close"/>.
    /// </summary>
    public string? SourceId { get; init; }

    /// <summary>
    /// Gets the folder the tracks are written to, for <see cref="CaptureCommandKind.Start"/>.
    /// </summary>
    public string? Folder { get; init; }
}
