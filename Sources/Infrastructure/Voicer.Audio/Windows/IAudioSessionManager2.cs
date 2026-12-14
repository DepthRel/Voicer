using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Voicer.Audio.Windows;

/// <summary>
/// The manager of the audio sessions of a device: the applications that play on it.
/// </summary>
[GeneratedComInterface]
[Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F")]
internal partial interface IAudioSessionManager2
{
    /// <summary>
    /// A method of the base interface, not used; declared for its place in the table.
    /// </summary>
    /// <param name="sessionGuid">Not used.</param>
    /// <param name="flags">Not used.</param>
    /// <param name="control">Not used.</param>
    /// <returns>Not used.</returns>
    [PreserveSig]
    int GetAudioSessionControl(nint sessionGuid, uint flags, nint control);

    /// <summary>
    /// A method of the base interface, not used; declared for its place in the table.
    /// </summary>
    /// <param name="sessionGuid">Not used.</param>
    /// <param name="flags">Not used.</param>
    /// <param name="volume">Not used.</param>
    /// <returns>Not used.</returns>
    [PreserveSig]
    int GetSimpleAudioVolume(nint sessionGuid, uint flags, nint volume);

    /// <summary>
    /// Lists the sessions of the device.
    /// </summary>
    /// <param name="sessions">Receives the enumerator.</param>
    void GetSessionEnumerator(out nint sessions);
}
