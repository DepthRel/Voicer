using System.Runtime.InteropServices;

namespace Voicer.Audio.Windows;

/// <summary>
/// A process in a snapshot of the processes of Windows (<c>PROCESSENTRY32W</c>).
/// </summary>
[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal unsafe struct ProcessEntry
{
    /// <summary>
    /// The size of the structure, set before the call.
    /// </summary>
    public uint Size;

    /// <summary>
    /// Not used.
    /// </summary>
    public uint Usage;

    /// <summary>
    /// The id of the process.
    /// </summary>
    public uint ProcessId;

    /// <summary>
    /// Not used.
    /// </summary>
    public nuint DefaultHeapId;

    /// <summary>
    /// Not used.
    /// </summary>
    public uint ModuleId;

    /// <summary>
    /// The threads of the process.
    /// </summary>
    public uint Threads;

    /// <summary>
    /// The id of the process that started it.
    /// </summary>
    public uint ParentProcessId;

    /// <summary>
    /// Not used.
    /// </summary>
    public int PriorityBase;

    /// <summary>
    /// Not used.
    /// </summary>
    public uint Flags;

    /// <summary>
    /// The name of the program file.
    /// </summary>
    public fixed char ExeFile[260];
}
