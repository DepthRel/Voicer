namespace Voicer.Speech.Speakers;

/// <summary>
/// What telling the speakers of a sound apart needs: the files of its two models and how many voices to look for.
/// </summary>
/// <param name="SegmentationPath">The file of the model that finds where and how many people speak.</param>
/// <param name="EmbeddingPath">The file of the model of voice prints that tells the voices apart.</param>
/// <param name="Count">How many voices the sound has, or <see cref="AUTO_COUNT"/> to find it out.</param>
public sealed record SpeakerSearch(string SegmentationPath, string EmbeddingPath, int Count)
{
    /// <summary>
    /// The count of voices that asks to find out how many there are.
    /// </summary>
    public const int AUTO_COUNT = 0;
}
