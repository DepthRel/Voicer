using System.Runtime.Versioning;
using Voicer.Core.Diagnostics;

namespace Voicer.Diagnostics;

/// <summary>
/// <see cref="IVideoMemoryReader"/> of Windows: the counters "GPU Process Memory" Windows keeps for every process and
/// video card, as the task manager shows them. The memory of the card itself is taken; a card without its own memory
/// (one built into the processor) gives its share of the memory of the computer instead.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsVideoMemoryReader : IVideoMemoryReader, IDisposable
{
    /// <summary>
    /// The counter of the memory of the card itself, every instance.
    /// </summary>
    private const string DEDICATED_PATH = @"\GPU Process Memory(*)\Dedicated Usage";

    /// <summary>
    /// The counter of the memory of the computer a card uses, every instance.
    /// </summary>
    private const string SHARED_PATH = @"\GPU Process Memory(*)\Shared Usage";

    /// <summary>
    /// Guards the query, which is read from a worker thread.
    /// </summary>
    private readonly Lock _gate = new();

    /// <summary>
    /// The query of the counters, or <c>0</c> before it is opened.
    /// </summary>
    private nint _query;

    /// <summary>
    /// The counter of the memory of the card itself.
    /// </summary>
    private nint _dedicated;

    /// <summary>
    /// The counter of the memory of the computer a card uses.
    /// </summary>
    private nint _shared;

    /// <summary>
    /// Whether the counters cannot be had on this computer, so they are not asked for again.
    /// </summary>
    private bool _unavailable;

    /// <inheritdoc />
    public long? Read(int processId)
    {
        lock (_gate)
        {
            if (!Open() || PdhNative.PdhCollectQueryData(_query) != PdhNative.SUCCESS)
            {
                return null;
            }

            var dedicated = PdhNative.ReadInstances(_dedicated);
            if (dedicated is null)
            {
                return null;
            }

            var own = GpuProcessInstances.Total(dedicated, processId);
            if (own > 0)
            {
                return own;
            }

            return PdhNative.ReadInstances(_shared) is { } shared ? GpuProcessInstances.Total(shared, processId) : own;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_gate)
        {
            if (_query != 0)
            {
                _ = PdhNative.PdhCloseQuery(_query);
                _query = 0;
            }

            _unavailable = true;
        }
    }

    /// <summary>
    /// Opens the query and its counters once.
    /// </summary>
    /// <returns><see langword="true"/> when the counters can be read.</returns>
    private bool Open()
    {
        if (_query != 0)
        {
            return true;
        }

        if (_unavailable)
        {
            return false;
        }

        if (PdhNative.PdhOpenQuery(null, 0, out var query) != PdhNative.SUCCESS)
        {
            _unavailable = true;

            return false;
        }

        if (PdhNative.PdhAddEnglishCounter(query, DEDICATED_PATH, 0, out _dedicated) != PdhNative.SUCCESS ||
            PdhNative.PdhAddEnglishCounter(query, SHARED_PATH, 0, out _shared) != PdhNative.SUCCESS)
        {
            // Windows before the counters of the video cards, or the counters are switched off.
            _ = PdhNative.PdhCloseQuery(query);
            _unavailable = true;

            return false;
        }

        _query = query;

        return true;
    }
}
