using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Voicer.Audio.Windows;

/// <summary>
/// The audio sessions of a device.
/// </summary>
[GeneratedComInterface]
[Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8")]
internal partial interface IAudioSessionEnumerator
{
    /// <summary>
    /// Counts the sessions.
    /// </summary>
    /// <param name="count">Receives how many there are.</param>
    void GetCount(out int count);

    /// <summary>
    /// Takes a session.
    /// </summary>
    /// <param name="index">Its place.</param>
    /// <param name="session">Receives its control.</param>
    void GetSession(int index, out nint session);
}
