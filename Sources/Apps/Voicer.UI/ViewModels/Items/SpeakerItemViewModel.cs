using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Voicer.UI.ViewModels.Items;

/// <summary>
/// A voice of a record in the window of the record: its name, which the user can change.
/// </summary>
public sealed partial class SpeakerItemViewModel : ObservableObject
{
    /// <summary>
    /// Keeps the typed name of the voice, or puts the kept one back.
    /// </summary>
    private readonly Func<SpeakerItemViewModel, Task> _rename;

    /// <summary>
    /// The name being typed.
    /// </summary>
    [ObservableProperty]
    private string _name;

    /// <summary>
    /// Initializes a new instance of the <see cref="SpeakerItemViewModel"/> class.
    /// </summary>
    /// <param name="number">The number of the voice in the record.</param>
    /// <param name="name">The name the record keeps for it.</param>
    /// <param name="label">What the voice is called by its number, for the tip and the screen readers.</param>
    /// <param name="canRename">Whether the record is in the history, where a new name is kept.</param>
    /// <param name="rename">Keeps the typed name of the voice, or puts the kept one back.</param>
    public SpeakerItemViewModel(int number, string name, string label, bool canRename, Func<SpeakerItemViewModel, Task> rename)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(number);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(label);

        Number = number;
        _name = name;
        SavedName = name;
        Label = label;
        CanRename = canRename;
        _rename = rename ?? throw new ArgumentNullException(nameof(rename));
    }

    /// <summary>
    /// Gets the number of the voice in the record.
    /// </summary>
    public int Number { get; }

    /// <summary>
    /// Gets what the voice is called by its number.
    /// </summary>
    public string Label { get; }

    /// <summary>
    /// Gets a value indicating whether a new name can be kept.
    /// </summary>
    public bool CanRename { get; }

    /// <summary>
    /// Gets or sets the name the record keeps for the voice.
    /// </summary>
    public string SavedName { get; set; }

    /// <summary>
    /// Keeps the typed name: on Enter, or when the field is left.
    /// </summary>
    /// <returns>A task that completes when the name is kept or put back.</returns>
    [RelayCommand]
    private Task CommitAsync()
    {
        return _rename(this);
    }
}
