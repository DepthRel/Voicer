using System.Runtime.InteropServices;

namespace Voicer.Diagnostics;

/// <summary>
/// The functions of the performance counters of Windows (pdh.dll) the reader of the memory of the video cards needs.
/// </summary>
internal static partial class PdhNative
{
    /// <summary>
    /// The result of a call that succeeded.
    /// </summary>
    public const uint SUCCESS = 0;

    /// <summary>
    /// The result of a call whose buffer is too small: the size it needs is given back.
    /// </summary>
    private const uint MORE_DATA = 0x800007D2;

    /// <summary>
    /// Asks for the values as 64-bit integers.
    /// </summary>
    private const uint FORMAT_LARGE = 0x00000400;

    /// <summary>
    /// The state of a value that is valid and was read before.
    /// </summary>
    private const uint VALID_DATA = 0;

    /// <summary>
    /// The state of a value that is valid and new.
    /// </summary>
    private const uint NEW_DATA = 1;

    /// <summary>
    /// Where the state of a value is in an item of the array, in bytes.
    /// </summary>
    private const int STATUS_OFFSET = 8;

    /// <summary>
    /// Where the value is in an item of the array, in bytes.
    /// </summary>
    private const int VALUE_OFFSET = 16;

    /// <summary>
    /// The size of an item of the array, in bytes: a pointer to the name, then the state and the value aligned to 8.
    /// </summary>
    private const int ITEM_SIZE = 24;

    /// <summary>
    /// Reads every instance of a counter of the last collection.
    /// </summary>
    /// <param name="counter">The counter.</param>
    /// <returns>The instances with valid values; <see langword="null"/> when the counter cannot be read.</returns>
    public static IReadOnlyList<(string Name, long Value)>? ReadInstances(nint counter)
    {
        uint size = 0;
        var result = PdhGetFormattedCounterArray(counter, FORMAT_LARGE, ref size, out _, 0);
        if (result == SUCCESS)
        {
            return [];
        }

        if (result != MORE_DATA || size == 0)
        {
            return null;
        }

        var buffer = Marshal.AllocHGlobal((nint)size);
        try
        {
            result = PdhGetFormattedCounterArray(counter, FORMAT_LARGE, ref size, out var count, buffer);
            if (result != SUCCESS)
            {
                return null;
            }

            var instances = new List<(string Name, long Value)>((int)count);
            for (var i = 0; i < count; i++)
            {
                var item = buffer + (i * ITEM_SIZE);
                var status = (uint)Marshal.ReadInt32(item, STATUS_OFFSET);
                if (status is not (VALID_DATA or NEW_DATA))
                {
                    continue;
                }

                var name = Marshal.PtrToStringUni(Marshal.ReadIntPtr(item)) ?? string.Empty;
                instances.Add((name, Marshal.ReadInt64(item, VALUE_OFFSET)));
            }

            return instances;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    /// <summary>
    /// Opens a query of counters.
    /// </summary>
    /// <param name="dataSource">The log to read, or <see langword="null"/> for the live counters.</param>
    /// <param name="userData">A value of the caller; unused.</param>
    /// <param name="query">The query.</param>
    /// <returns>The result of the call.</returns>
    [LibraryImport("pdh.dll", EntryPoint = "PdhOpenQueryW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial uint PdhOpenQuery(string? dataSource, nint userData, out nint query);

    /// <summary>
    /// Adds a counter, named in English whatever the language of Windows, to a query.
    /// </summary>
    /// <param name="query">The query.</param>
    /// <param name="fullCounterPath">The path of the counter; <c>*</c> stands for every instance.</param>
    /// <param name="userData">A value of the caller; unused.</param>
    /// <param name="counter">The counter.</param>
    /// <returns>The result of the call.</returns>
    [LibraryImport("pdh.dll", EntryPoint = "PdhAddEnglishCounterW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial uint PdhAddEnglishCounter(nint query, string fullCounterPath, nint userData, out nint counter);

    /// <summary>
    /// Reads the current values of every counter of a query.
    /// </summary>
    /// <param name="query">The query.</param>
    /// <returns>The result of the call.</returns>
    [LibraryImport("pdh.dll")]
    public static partial uint PdhCollectQueryData(nint query);

    /// <summary>
    /// Closes a query and its counters.
    /// </summary>
    /// <param name="query">The query.</param>
    /// <returns>The result of the call.</returns>
    [LibraryImport("pdh.dll")]
    public static partial uint PdhCloseQuery(nint query);

    /// <summary>
    /// Copies the values of every instance of a counter into a buffer.
    /// </summary>
    /// <param name="counter">The counter.</param>
    /// <param name="format">The form of the values.</param>
    /// <param name="bufferSize">The size of the buffer; the size it needs comes back.</param>
    /// <param name="itemCount">How many instances were copied.</param>
    /// <param name="itemBuffer">The buffer, or <c>0</c> to ask for its size.</param>
    /// <returns>The result of the call.</returns>
    [LibraryImport("pdh.dll", EntryPoint = "PdhGetFormattedCounterArrayW")]
    private static partial uint PdhGetFormattedCounterArray(nint counter, uint format, ref uint bufferSize, out uint itemCount, nint itemBuffer);
}
