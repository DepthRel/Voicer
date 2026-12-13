using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using Voicer.UI.Enums;
using Voicer.UI.ViewModels.Pages;

namespace Voicer.UI.Views.Pages;

/// <summary>
/// The settings: the language, the models, the tools and the server of language models. While the page is on the
/// screen it follows the llama-servers of the models of Voicer; when a page led the user here, it scrolls to the place
/// that was lit up and opens it.
/// </summary>
public partial class SettingsView : UserControl
{
    /// <summary>
    /// How often the state of the llama-servers of the models of Voicer is read.
    /// </summary>
    private static readonly TimeSpan _refreshInterval = TimeSpan.FromSeconds(2);

    /// <summary>
    /// How much of the page is kept above and below the lit place when it is scrolled to, so it does not stick to an edge.
    /// </summary>
    private static readonly Thickness _spotMargin = new(0, 120);

    /// <summary>
    /// Follows the llama-servers of the models of Voicer while the page is shown.
    /// </summary>
    private readonly DispatcherTimer _refresh;

    /// <summary>
    /// The settings whose lit place is followed, or <see langword="null"/>.
    /// </summary>
    private SettingsViewModel? _settings;

    /// <summary>
    /// Initializes a new instance of the <see cref="SettingsView"/> class.
    /// </summary>
    public SettingsView()
    {
        InitializeComponent();
        _refresh = new DispatcherTimer(_refreshInterval, DispatcherPriority.Background, OnRefresh);
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _refresh.Start();
        ShowHighlighted();
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _refresh.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    /// <inheritdoc />
    protected override void OnDataContextChanged(EventArgs e)
    {
        if (_settings is not null)
        {
            _settings.PropertyChanged -= OnSettingsChanged;
        }

        _settings = DataContext as SettingsViewModel;
        if (_settings is not null)
        {
            _settings.PropertyChanged += OnSettingsChanged;
        }

        base.OnDataContextChanged(e);
        ShowHighlighted();
    }

    /// <summary>
    /// Shows the place that was lit up once it changes.
    /// </summary>
    /// <param name="sender">The settings.</param>
    /// <param name="e">The changed property.</param>
    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SettingsViewModel.Highlighted))
        {
            ShowHighlighted();
        }
    }

    /// <summary>
    /// Opens the lit place when it folds, and scrolls to it once the page is laid out.
    /// </summary>
    private void ShowHighlighted()
    {
        if (_settings?.Highlighted is not { } section || VisualRoot is null)
        {
            return;
        }

        if (Toggle(section) is { } toggle)
        {
            toggle.IsChecked = true;
        }

        var spot = this.FindControl<Control>(section + "Spot");
        Dispatcher.UIThread.Post(
            () => spot?.BringIntoView(new Rect(spot.Bounds.Size).Inflate(_spotMargin)),
            DispatcherPriority.Loaded);
    }

    /// <summary>
    /// Gives the button that folds a place, for the places that fold.
    /// </summary>
    /// <param name="section">The place.</param>
    /// <returns>Its button, or <see langword="null"/> when it does not fold.</returns>
    private ToggleButton? Toggle(SettingsSection section)
    {
        return section switch
        {
            SettingsSection.Summaries => SummaryToggle,
            SettingsSection.Search => SearchToggle,
            _ => null,
        };
    }

    /// <summary>
    /// Reads the state of the llama-servers of the models of Voicer, of the summaries and of the search, again.
    /// </summary>
    /// <param name="sender">The timer.</param>
    /// <param name="e">The event arguments.</param>
    private void OnRefresh(object? sender, EventArgs e)
    {
        if (DataContext is SettingsViewModel settings)
        {
            settings.Summaries.Refresh();
            settings.Search.Refresh();
        }
    }
}
