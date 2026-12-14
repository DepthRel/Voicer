using System.Runtime.InteropServices;

namespace Voicer.Audio.Windows;

/// <summary>
/// The parameters of an activation of the sound of a process (<c>AUDIOCLIENT_ACTIVATION_PARAMS</c> with
/// <c>AUDIOCLIENT_PROCESS_LOOPBACK_PARAMS</c>).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct ProcessLoopbackParams
{
    /// <summary>
    /// The kind of activation: 1 for the sound of a process.
    /// </summary>
    public int ActivationType;

    /// <summary>
    /// The process.
    /// </summary>
    public uint TargetProcessId;

    /// <summary>
    /// 0 to take the process with every process it started.
    /// </summary>
    public int LoopbackMode;
}
