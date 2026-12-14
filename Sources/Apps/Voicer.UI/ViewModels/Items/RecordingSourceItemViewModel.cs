using CommunityToolkit.Mvvm.ComponentModel;
using Voicer.Core.Capture;
using Voicer.Core.Enums;

namespace Voicer.UI.ViewModels.Items;

/// <summary>
/// A source in the panel that records sound: a microphone or an application, checked to be recorded, with its level.
/// </summary>
public sealed partial class RecordingSourceItemViewModel : ObservableObject
{
    /// <summary>
    /// Told when the user checks or unchecks the source.
    /// </summary>
    private readonly Action<RecordingSourceItemViewModel> _toggled;

    /// <summary>
    /// Whether the source is recorded.
    /// </summary>
    [ObservableProperty]
    private bool _isChecked;

    /// <summary>
    /// The level of the source, from 0 to 1.
    /// </summary>
    [ObservableProperty]
    private double _level;

    /// <summary>
    /// Whether the system offers the source now: an application that stopped playing is not offered.
    /// </summary>
    [ObservableProperty]
    private bool _isAvailable = true;

    /// <summary>
    /// The source as the capture process names it.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Name))]
    private CaptureSource _source;

    /// <summary>
    /// Initializes a new instance of the <see cref="RecordingSourceItemViewModel"/> class.
    /// </summary>
    /// <param name="source">The source.</param>
    /// <param name="isChecked">Whether it is checked from the start.</param>
    /// <param name="toggled">Told when the user checks or unchecks it.</param>
    public RecordingSourceItemViewModel(CaptureSource source, bool isChecked, Action<RecordingSourceItemViewModel> toggled)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _isChecked = isChecked;
        _toggled = toggled ?? throw new ArgumentNullException(nameof(toggled));
    }

    /// <summary>
    /// Gets the identifier of the source.
    /// </summary>
    public string Id => Source.Id;

    /// <summary>
    /// Gets the name of the source.
    /// </summary>
    public string Name => Source.Name;

    /// <summary>
    /// Gets a value indicating whether the source is an application.
    /// </summary>
    public bool IsApplication => Source.Kind == CaptureSourceKind.Application;

    /// <summary>
    /// Gets or sets a value indicating whether the capture process holds the source open.
    /// </summary>
    public bool IsOpen { get; set; }

    /// <summary>
    /// Tells the panel that the user checked or unchecked the source.
    /// </summary>
    /// <param name="value">Whether it is checked now.</param>
    partial void OnIsCheckedChanged(bool value)
    {
        _toggled(this);
    }
}
