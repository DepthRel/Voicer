using Voicer.Core.Enums;

namespace Voicer.Core.Synthesis;

/// <summary>
/// A sample of the voice library: a short recording of one voice a model can speak in, with what the user calls it.
/// </summary>
/// <param name="Id">The identifier of the sample in the library.</param>
/// <param name="Name">The name of the sample.</param>
/// <param name="Description">What the voice of the sample is like, or an empty text.</param>
/// <param name="Origin">Where the sample came from.</param>
/// <param name="Duration">How long the sample lasts.</param>
/// <param name="CreatedAt">When the sample was added, with the offset of the clock it was added by.</param>
public sealed record VoiceSample(
    long Id,
    string Name,
    string Description,
    VoiceSampleOrigin Origin,
    TimeSpan Duration,
    DateTimeOffset CreatedAt);
