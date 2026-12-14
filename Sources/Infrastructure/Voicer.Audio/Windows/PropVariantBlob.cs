using System.Runtime.InteropServices;

namespace Voicer.Audio.Windows;

/// <summary>
/// A <c>PROPVARIANT</c> that holds a blob: the way the parameters of an activation are given.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct PropVariantBlob
{
    /// <summary>
    /// The type of the value: <c>VT_BLOB</c>.
    /// </summary>
    public ushort ValueType;

    /// <summary>
    /// Reserved.
    /// </summary>
    public ushort Reserved1;

    /// <summary>
    /// Reserved.
    /// </summary>
    public ushort Reserved2;

    /// <summary>
    /// Reserved.
    /// </summary>
    public ushort Reserved3;

    /// <summary>
    /// The size of the blob.
    /// </summary>
    public uint Size;

    /// <summary>
    /// The first byte of the blob.
    /// </summary>
    public nint Data;
}
