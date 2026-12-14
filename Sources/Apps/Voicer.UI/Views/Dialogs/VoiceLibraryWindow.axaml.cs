using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Voicer.UI.Views.Dialogs;

/// <summary>
/// The window of the voice library: a row per sample, named and described in place, listened to and deleted, and the
/// button that adds a sample from a file.
/// </summary>
public partial class VoiceLibraryWindow : Window
{
    /// <summary>
    /// Initializes a new instance of the <see cref="VoiceLibraryWindow"/> class.
    /// </summary>
    public VoiceLibraryWindow()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Closes the window.
    /// </summary>
    /// <param name="sender">The button.</param>
    /// <param name="e">The event arguments.</param>
    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
}
