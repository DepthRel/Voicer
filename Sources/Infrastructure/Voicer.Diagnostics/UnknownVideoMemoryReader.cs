using Voicer.Core.Diagnostics;

namespace Voicer.Diagnostics;

/// <summary>
/// <see cref="IVideoMemoryReader"/> of a system that does not tell the memory of the video cards of a process.
/// </summary>
public sealed class UnknownVideoMemoryReader : IVideoMemoryReader
{
    /// <inheritdoc />
    public long? Read(int processId)
    {
        return null;
    }
}
