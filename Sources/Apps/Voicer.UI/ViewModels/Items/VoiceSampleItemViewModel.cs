using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Voicer.Core.Synthesis;
using Voicer.Localization;
using Voicer.UI.ViewModels.Formatting;

namespace Voicer.UI.ViewModels.Items;

/// <summary>
/// A row of the voice library: the name and the description the user edits in place, how long the sample lasts and
/// where it came from, with the buttons that play and delete it.
/// </summary>
public sealed partial class VoiceSampleItemViewModel : ObservableObject
{
    /// <summary>
    /// What the row asks its window to do.
    /// </summary>
    private readonly IVoiceSampleActions _actions;

    /// <summary>
    /// The name being typed.
    /// </summary>
    [ObservableProperty]
    private string _name;

    /// <summary>
    /// The description being typed.
    /// </summary>
    [ObservableProperty]
    private string _description;

    /// <summary>
    /// Whether the sample of the row plays.
    /// </summary>
    [ObservableProperty]
    private bool _isPlaying;

    /// <summary>
    /// Initializes a new instance of the <see cref="VoiceSampleItemViewModel"/> class.
    /// </summary>
    /// <param name="localizer">The localizer of the texts.</param>
    /// <param name="sample">The sample as the library keeps it.</param>
    /// <param name="actions">What the row asks its window to do.</param>
    public VoiceSampleItemViewModel(ILocalizer localizer, VoiceSample sample, IVoiceSampleActions actions)
    {
        ArgumentNullException.ThrowIfNull(localizer);

        Sample = sample ?? throw new ArgumentNullException(nameof(sample));
        _actions = actions ?? throw new ArgumentNullException(nameof(actions));
        _name = sample.Name;
        _description = sample.Description;
        OriginText = localizer.Get($"VoiceLibrary.Origin.{sample.Origin}");
    }

    /// <summary>
    /// Gets the sample as the library keeps it.
    /// </summary>
    public VoiceSample Sample { get; private set; }

    /// <summary>
    /// Gets the identifier of the sample.
    /// </summary>
    public long Id => Sample.Id;

    /// <summary>
    /// Gets how long the sample lasts, in words.
    /// </summary>
    public string DurationText => DisplayText.Duration(Sample.Duration);

    /// <summary>
    /// Gets where the sample came from, in words.
    /// </summary>
    public string OriginText { get; }

    /// <summary>
    /// Makes what the library keeps now the value of the row.
    /// </summary>
    /// <param name="saved">The sample as the library keeps it now.</param>
    public void Accept(VoiceSample saved)
    {
        Sample = saved ?? throw new ArgumentNullException(nameof(saved));
        Name = saved.Name;
        Description = saved.Description;
    }

    /// <summary>
    /// Puts the kept name and description back into the fields: on Escape, or when a change cannot be kept.
    /// </summary>
    [RelayCommand]
    public void Revert()
    {
        Name = Sample.Name;
        Description = Sample.Description;
    }

    /// <summary>
    /// Keeps what was typed: when a field is left, by a click elsewhere or on Enter.
    /// </summary>
    /// <returns>A task that completes when it is kept or put back.</returns>
    [RelayCommand]
    private Task CommitAsync()
    {
        return _actions.CommitAsync(this);
    }

    /// <summary>
    /// Plays the sample, or stops it.
    /// </summary>
    /// <returns>A task that completes when the sample plays or stopped.</returns>
    [RelayCommand]
    private Task PlayAsync()
    {
        return _actions.PlayAsync(this);
    }

    /// <summary>
    /// Deletes the sample after asking.
    /// </summary>
    /// <returns>A task that completes when the sample is deleted or kept.</returns>
    [RelayCommand]
    private Task DeleteAsync()
    {
        return _actions.DeleteAsync(this);
    }
}
