using Voicer.Core.Enums;

namespace Voicer.Core.Synthesis;

/// <summary>
/// A sample ready to enter the voice library: its sound file and what is kept about it.
/// </summary>
/// <param name="Name">The name of the sample.</param>
/// <param name="Description">What the voice of the sample is like, or an empty text.</param>
/// <param name="Origin">Where the sample came from.</param>
/// <param name="Duration">How long the sample lasts.</param>
/// <param name="CreatedAt">When the sample is added.</param>
/// <param name="FilePath">The FLAC file of the sample, copied into the library.</param>
public sealed record NewVoiceSample(
    string Name,
    string Description,
    VoiceSampleOrigin Origin,
    TimeSpan Duration,
    DateTimeOffset CreatedAt,
    string FilePath);
