namespace Voicer.UI.ViewModels.Items;

/// <summary>
/// What the row of a sample of the voice library asks its window to do.
/// </summary>
public interface IVoiceSampleActions
{
    /// <summary>
    /// Keeps the name and the description typed in the row, or puts the kept ones back.
    /// </summary>
    /// <param name="item">The row.</param>
    /// <returns>A task that completes when they are kept or put back.</returns>
    Task CommitAsync(VoiceSampleItemViewModel item);

    /// <summary>
    /// Plays the sample of the row, or stops it when it plays.
    /// </summary>
    /// <param name="item">The row.</param>
    /// <returns>A task that completes when the sample plays or stopped.</returns>
    Task PlayAsync(VoiceSampleItemViewModel item);

    /// <summary>
    /// Deletes the sample of the row after asking the user.
    /// </summary>
    /// <param name="item">The row.</param>
    /// <returns>A task that completes when the sample is deleted or kept.</returns>
    Task DeleteAsync(VoiceSampleItemViewModel item);
}
