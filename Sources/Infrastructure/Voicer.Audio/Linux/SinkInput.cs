namespace Voicer.Audio.Linux;

/// <summary>
/// A stream an application plays through PulseAudio or PipeWire (a sink input).
/// </summary>
/// <param name="Index">The index of the stream.</param>
/// <param name="Binary">The program of the application, such as <c>firefox</c>.</param>
/// <param name="Name">The name the application gives itself.</param>
internal sealed record SinkInput(int Index, string Binary, string Name);
