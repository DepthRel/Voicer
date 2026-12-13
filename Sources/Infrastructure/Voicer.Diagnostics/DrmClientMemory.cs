namespace Voicer.Diagnostics;

/// <summary>
/// The memory of a video card one DRM client holds: several open files of a process can belong to one client.
/// </summary>
/// <param name="Client">The identifier of the client.</param>
/// <param name="Bytes">The memory of the card it holds.</param>
internal sealed record DrmClientMemory(string Client, long Bytes);
