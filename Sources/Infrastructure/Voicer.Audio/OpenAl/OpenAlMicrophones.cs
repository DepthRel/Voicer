using System.Runtime.InteropServices;
using Voicer.Audio.Capture;
using Voicer.Core.Capture;
using Voicer.Core.Enums;
using Voicer.Core.Playback;

namespace Voicer.Audio.OpenAl;

/// <summary>
/// <see cref="ICaptureBackend"/> of the microphones, through the capture devices of OpenAL Soft: mono, 48 kHz, 16-bit.
/// The default microphone of the system comes first.
/// </summary>
public sealed class OpenAlMicrophones : ICaptureBackend
{
    /// <summary>
    /// The prefix of the identifiers of the microphones.
    /// </summary>
    private const string ID_PREFIX = "mic:";

    /// <summary>
    /// The prefix OpenAL Soft puts before the name the system gives a device.
    /// </summary>
    private const string NAME_PREFIX = "OpenAL Soft on ";

    /// <inheritdoc />
    public IReadOnlyList<CaptureSource> List()
    {
        var names = ReadList(OpenAlNative.GetString(IntPtr.Zero, OpenAlNative.ALC_CAPTURE_DEVICE_SPECIFIER));
        var preferred = Marshal.PtrToStringUTF8(OpenAlNative.GetString(IntPtr.Zero, OpenAlNative.ALC_CAPTURE_DEFAULT_DEVICE_SPECIFIER));

        return [.. names
            .OrderBy(name => name == preferred ? 0 : 1)
            .Select(name => new CaptureSource(ID_PREFIX + name, CaptureSourceKind.Microphone, DisplayName(name)))];
    }

    /// <inheritdoc />
    public ICaptureStream? Open(string sourceId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
        if (!sourceId.StartsWith(ID_PREFIX, StringComparison.Ordinal))
        {
            return null;
        }

        var name = sourceId[ID_PREFIX.Length..];
        if (!ReadList(OpenAlNative.GetString(IntPtr.Zero, OpenAlNative.ALC_CAPTURE_DEVICE_SPECIFIER)).Contains(name))
        {
            return null;
        }

        // A second of samples waits in the device, so a late pump loses nothing.
        var device = OpenAlNative.CaptureOpenDevice(name, PcmFormat.SAMPLE_RATE, OpenAlNative.AL_FORMAT_MONO16, PcmFormat.SAMPLE_RATE);
        if (device == IntPtr.Zero)
        {
            throw new IOException($"OpenAL could not open the capture device \"{name}\".");
        }

        OpenAlNative.CaptureStart(device);

        return new MicrophoneStream(device);
    }

    /// <summary>
    /// Gives the name of a device as the system knows it.
    /// </summary>
    /// <param name="name">The name OpenAL gives.</param>
    /// <returns>The name to show.</returns>
    internal static string DisplayName(string name)
    {
        return name.StartsWith(NAME_PREFIX, StringComparison.Ordinal) ? name[NAME_PREFIX.Length..] : name;
    }

    /// <summary>
    /// Reads a list of names, each ended by a zero, the list by a second zero.
    /// </summary>
    /// <param name="list">The first byte of the list, or zero.</param>
    /// <returns>The names.</returns>
    private static List<string> ReadList(IntPtr list)
    {
        var names = new List<string>();
        if (list == IntPtr.Zero)
        {
            return names;
        }

        var offset = 0;
        while (Marshal.ReadByte(list, offset) != 0)
        {
            var name = Marshal.PtrToStringUTF8(list + offset) ?? string.Empty;
            names.Add(name);
            offset += System.Text.Encoding.UTF8.GetByteCount(name) + 1;
        }

        return names;
    }

    /// <summary>
    /// The sound of an open capture device.
    /// </summary>
    /// <param name="device">The open, started device.</param>
    private sealed class MicrophoneStream(IntPtr device) : ICaptureStream
    {
        /// <summary>
        /// The device, or zero once closed.
        /// </summary>
        private IntPtr _device = device;

        /// <inheritdoc />
        public unsafe int Read(Span<short> samples)
        {
            ObjectDisposedException.ThrowIf(_device == IntPtr.Zero, this);

            OpenAlNative.GetIntegerv(_device, OpenAlNative.ALC_CONNECTED, 1, out var connected);
            if (connected == 0)
            {
                throw new IOException("The capture device was disconnected.");
            }

            OpenAlNative.GetIntegerv(_device, OpenAlNative.ALC_CAPTURE_SAMPLES, 1, out var waiting);
            var count = Math.Min(waiting, samples.Length);
            if (count <= 0)
            {
                return 0;
            }

            fixed (short* buffer = samples)
            {
                OpenAlNative.CaptureSamples(_device, buffer, count);
            }

            return count;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_device == IntPtr.Zero)
            {
                return;
            }

            OpenAlNative.CaptureStop(_device);
            OpenAlNative.CaptureCloseDevice(_device);
            _device = IntPtr.Zero;
        }
    }
}
