using Voicer.Core.Enums;

namespace Voicer.Core.Capture;

/// <summary>
/// A source of a recording: a microphone or an application that plays sound.
/// </summary>
/// <param name="Id">The identifier the capture process knows the source by.</param>
/// <param name="Kind">What the source is.</param>
/// <param name="Name">The name of the source as the system gives it.</param>
public sealed record CaptureSource(string Id, CaptureSourceKind Kind, string Name);
