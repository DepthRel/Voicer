using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace Voicer.Audio.Windows;

/// <summary>
/// The control of an audio session: its state and the process that plays in it. The methods not used are declared
/// for their places in the table only.
/// </summary>
[GeneratedComInterface]
[Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D")]
internal partial interface IAudioSessionControl2
{
    /// <summary>
    /// Reads the state: 0 inactive, 1 active, 2 expired.
    /// </summary>
    /// <param name="state">Receives the state.</param>
    void GetState(out int state);

    /// <summary>
    /// Not used.
    /// </summary>
    /// <param name="name">Not used.</param>
    /// <returns>Not used.</returns>
    [PreserveSig]
    int GetDisplayName(out nint name);

    /// <summary>
    /// Not used.
    /// </summary>
    /// <param name="name">Not used.</param>
    /// <param name="context">Not used.</param>
    /// <returns>Not used.</returns>
    [PreserveSig]
    int SetDisplayName(nint name, nint context);

    /// <summary>
    /// Not used.
    /// </summary>
    /// <param name="path">Not used.</param>
    /// <returns>Not used.</returns>
    [PreserveSig]
    int GetIconPath(out nint path);

    /// <summary>
    /// Not used.
    /// </summary>
    /// <param name="path">Not used.</param>
    /// <param name="context">Not used.</param>
    /// <returns>Not used.</returns>
    [PreserveSig]
    int SetIconPath(nint path, nint context);

    /// <summary>
    /// Not used.
    /// </summary>
    /// <param name="grouping">Not used.</param>
    /// <returns>Not used.</returns>
    [PreserveSig]
    int GetGroupingParam(out Guid grouping);

    /// <summary>
    /// Not used.
    /// </summary>
    /// <param name="grouping">Not used.</param>
    /// <param name="context">Not used.</param>
    /// <returns>Not used.</returns>
    [PreserveSig]
    int SetGroupingParam(in Guid grouping, nint context);

    /// <summary>
    /// Not used.
    /// </summary>
    /// <param name="client">Not used.</param>
    /// <returns>Not used.</returns>
    [PreserveSig]
    int RegisterAudioSessionNotification(nint client);

    /// <summary>
    /// Not used.
    /// </summary>
    /// <param name="client">Not used.</param>
    /// <returns>Not used.</returns>
    [PreserveSig]
    int UnregisterAudioSessionNotification(nint client);

    /// <summary>
    /// Not used.
    /// </summary>
    /// <param name="id">Not used.</param>
    /// <returns>Not used.</returns>
    [PreserveSig]
    int GetSessionIdentifier(out nint id);

    /// <summary>
    /// Not used.
    /// </summary>
    /// <param name="id">Not used.</param>
    /// <returns>Not used.</returns>
    [PreserveSig]
    int GetSessionInstanceIdentifier(out nint id);

    /// <summary>
    /// Reads the process that plays in the session.
    /// </summary>
    /// <param name="processId">Receives its id.</param>
    /// <returns>An HRESULT; a failure for a session of several processes.</returns>
    [PreserveSig]
    int GetProcessId(out uint processId);

    /// <summary>
    /// Tells whether the session is the one of the sounds of the system.
    /// </summary>
    /// <returns><c>0</c> (S_OK) for the sounds of the system; <c>1</c> (S_FALSE) otherwise.</returns>
    [PreserveSig]
    int IsSystemSoundsSession();
}
