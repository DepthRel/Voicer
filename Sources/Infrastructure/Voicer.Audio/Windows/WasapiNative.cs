using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Runtime.Versioning;

namespace Voicer.Audio.Windows;

/// <summary>
/// The functions of Windows the capture of applications uses: COM, the activation of the sound of a process, and the
/// list of the processes.
/// </summary>
[SupportedOSPlatform("windows")]
internal static unsafe partial class WasapiNative
{
    /// <summary>
    /// The device path of the sound of a process.
    /// </summary>
    internal const string PROCESS_LOOPBACK_DEVICE = "VAD\\Process_Loopback";

    /// <summary>
    /// The value type of a blob in a <c>PROPVARIANT</c>.
    /// </summary>
    internal const ushort VT_BLOB = 65;

    /// <summary>
    /// The stream captures what is played.
    /// </summary>
    internal const uint AUDCLNT_STREAMFLAGS_LOOPBACK = 0x00020000;

    /// <summary>
    /// The stream sets an event when a buffer is ready.
    /// </summary>
    internal const uint AUDCLNT_STREAMFLAGS_EVENTCALLBACK = 0x00040000;

    /// <summary>
    /// Windows converts the sound into the format asked for.
    /// </summary>
    internal const uint AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM = 0x80000000;

    /// <summary>
    /// The conversion of the sample rate uses the default quality.
    /// </summary>
    internal const uint AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY = 0x08000000;

    /// <summary>
    /// A packet that holds silence.
    /// </summary>
    internal const uint AUDCLNT_BUFFERFLAGS_SILENT = 0x2;

    /// <summary>
    /// The objects of the classes of the system run in the process or out of it.
    /// </summary>
    internal const uint CLSCTX_ALL = 0x17;

    /// <summary>
    /// The class of the enumerator of the sound devices.
    /// </summary>
    internal static readonly Guid MMDeviceEnumeratorClass = new("BCDE0395-E52F-467C-8E3D-C4579291692E");

    /// <summary>
    /// The interface of a stream of sound.
    /// </summary>
    internal static readonly Guid AudioClientInterface = new("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2");

    /// <summary>
    /// The interface of the capturing side of a stream.
    /// </summary>
    internal static readonly Guid AudioCaptureClientInterface = new("C8ADBD64-E71E-48A0-A4DE-185C395CD317");

    /// <summary>
    /// The interface of the manager of the audio sessions.
    /// </summary>
    internal static readonly Guid AudioSessionManager2Interface = new("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F");

    /// <summary>
    /// The interface of the enumerator of the sound devices.
    /// </summary>
    internal static readonly Guid MMDeviceEnumeratorInterface = new("A95664D2-9614-4F35-A746-DE8DB63617E6");

    /// <summary>
    /// Turns the COM objects of Windows into managed objects and back.
    /// </summary>
    internal static readonly StrategyBasedComWrappers Wrappers = new();

    /// <summary>
    /// Takes a managed object over a COM pointer, which it releases.
    /// </summary>
    /// <typeparam name="T">The interface of the object.</typeparam>
    /// <param name="pointer">The pointer; its reference passes to the object.</param>
    /// <returns>The object.</returns>
    internal static T Wrap<T>(nint pointer)
        where T : class
    {
        try
        {
            return (T)Wrappers.GetOrCreateObjectForComInstance(pointer, CreateObjectFlags.UniqueInstance);
        }
        finally
        {
            Marshal.Release(pointer);
        }
    }

    /// <summary>
    /// Lets go of a COM object at once instead of at the next collection.
    /// </summary>
    /// <param name="instance">The object, or <see langword="null"/>.</param>
    internal static void Release(object? instance)
    {
        if (instance is ComObject com)
        {
            com.FinalRelease();
        }
    }

    /// <summary>
    /// Joins the thread to the multithreaded apartment of COM; nothing happens when it is already.
    /// </summary>
    internal static void EnsureMultithreaded()
    {
        // S_OK, S_FALSE (already) and RPC_E_CHANGED_MODE (another apartment) all leave a usable thread for the calls
        // made here, which only need the process to have the multithreaded apartment.
        _ = CoInitializeEx(IntPtr.Zero, 0);
    }

    /// <summary>
    /// Initializes COM on the thread.
    /// </summary>
    /// <param name="reserved">Zero.</param>
    /// <param name="model">0 for the multithreaded apartment.</param>
    /// <returns>An HRESULT.</returns>
    [LibraryImport("ole32.dll")]
    internal static partial int CoInitializeEx(nint reserved, uint model);

    /// <summary>
    /// Creates an object of a class of the system.
    /// </summary>
    /// <param name="classId">The class.</param>
    /// <param name="outer">Zero.</param>
    /// <param name="context">Where it may run.</param>
    /// <param name="interfaceId">The interface asked for.</param>
    /// <param name="instance">Receives the object.</param>
    /// <returns>An HRESULT.</returns>
    [LibraryImport("ole32.dll")]
    internal static partial int CoCreateInstance(in Guid classId, nint outer, uint context, in Guid interfaceId, out nint instance);

    /// <summary>
    /// Starts the activation of a stream of sound that completes later.
    /// </summary>
    /// <param name="deviceInterfacePath">The device: the sound of a process.</param>
    /// <param name="interfaceId">The interface asked for.</param>
    /// <param name="activationParams">The parameters.</param>
    /// <param name="completionHandler">The handler of the completion.</param>
    /// <param name="operation">Receives the operation.</param>
    /// <returns>An HRESULT.</returns>
    [LibraryImport("mmdevapi.dll", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int ActivateAudioInterfaceAsync(
        string deviceInterfacePath,
        in Guid interfaceId,
        PropVariantBlob* activationParams,
        nint completionHandler,
        out nint operation);

    /// <summary>
    /// Takes a snapshot of the processes.
    /// </summary>
    /// <param name="flags">2 for the processes.</param>
    /// <param name="processId">Zero.</param>
    /// <returns>The snapshot, or -1.</returns>
    [LibraryImport("kernel32.dll", SetLastError = true)]
    internal static partial nint CreateToolhelp32Snapshot(uint flags, uint processId);

    /// <summary>
    /// Reads the first process of a snapshot.
    /// </summary>
    /// <param name="snapshot">The snapshot.</param>
    /// <param name="entry">Receives the process; its size is set before.</param>
    /// <returns>Whether there was one.</returns>
    [LibraryImport("kernel32.dll", EntryPoint = "Process32FirstW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool Process32First(nint snapshot, ref ProcessEntry entry);

    /// <summary>
    /// Reads the next process of a snapshot.
    /// </summary>
    /// <param name="snapshot">The snapshot.</param>
    /// <param name="entry">Receives the process.</param>
    /// <returns>Whether there was one.</returns>
    [LibraryImport("kernel32.dll", EntryPoint = "Process32NextW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool Process32Next(nint snapshot, ref ProcessEntry entry);

    /// <summary>
    /// Opens a process.
    /// </summary>
    /// <param name="access">The access asked for.</param>
    /// <param name="inherit">Whether children inherit the handle.</param>
    /// <param name="processId">The process.</param>
    /// <returns>The handle, or zero.</returns>
    [LibraryImport("kernel32.dll")]
    internal static partial nint OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint processId);

    /// <summary>
    /// Reads the full path of the program of a process.
    /// </summary>
    /// <param name="process">The process.</param>
    /// <param name="flags">0 for a path of Win32.</param>
    /// <param name="buffer">Receives the path.</param>
    /// <param name="size">The size of the buffer, then the length of the path.</param>
    /// <returns>Whether it worked.</returns>
    [LibraryImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool QueryFullProcessImageName(nint process, uint flags, char* buffer, ref uint size);

    /// <summary>
    /// Closes a handle.
    /// </summary>
    /// <param name="handle">The handle.</param>
    /// <returns>Whether it worked.</returns>
    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool CloseHandle(nint handle);
}
