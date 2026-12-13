using Avalonia;
using Avalonia.Controls;

namespace Voicer.UI.Views.Controls;

/// <summary>
/// A model the recognition uses besides Whisper, in the settings: its icon, name and purpose, whether it is downloaded
/// (marked when it is not), and its download.
/// </summary>
public partial class HelperModelView : UserControl
{
    /// <summary>
    /// Defines the <see cref="IconKey"/> property.
    /// </summary>
    public static readonly StyledProperty<string?> IconKeyProperty =
        AvaloniaProperty.Register<HelperModelView, string?>(nameof(IconKey));

    /// <summary>
    /// Defines the <see cref="Title"/> property.
    /// </summary>
    public static readonly StyledProperty<string?> TitleProperty =
        AvaloniaProperty.Register<HelperModelView, string?>(nameof(Title));

    /// <summary>
    /// Defines the <see cref="Hint"/> property.
    /// </summary>
    public static readonly StyledProperty<string?> HintProperty =
        AvaloniaProperty.Register<HelperModelView, string?>(nameof(Hint));

    /// <summary>
    /// Initializes a new instance of the <see cref="HelperModelView"/> class.
    /// </summary>
    public HelperModelView()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Gets or sets the key of the icon of the model.
    /// </summary>
    public string? IconKey
    {
        get => GetValue(IconKeyProperty);
        set => SetValue(IconKeyProperty, value);
    }

    /// <summary>
    /// Gets or sets the name of the model.
    /// </summary>
    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>
    /// Gets or sets what the model is for.
    /// </summary>
    public string? Hint
    {
        get => GetValue(HintProperty);
        set => SetValue(HintProperty, value);
    }
}
