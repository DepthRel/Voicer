using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Voicer.UI.Controls;

/// <summary>
/// Makes a text field edit a value in place, as the name of a voice is edited: leaving the field keeps what was typed,
/// Enter leaves the field and so keeps it too, and Escape puts the kept value back and leaves the field. Both keys stay
/// in the field, so Escape never closes the window around it.
/// </summary>
public static class InlineEdit
{
    /// <summary>
    /// Defines the <c>CommitCommand</c> attached property: keeps what was typed when the field is left.
    /// </summary>
    public static readonly AttachedProperty<ICommand?> CommitCommandProperty =
        AvaloniaProperty.RegisterAttached<TextBox, ICommand?>("CommitCommand", typeof(InlineEdit));

    /// <summary>
    /// Defines the <c>RevertCommand</c> attached property: puts the kept value back on Escape.
    /// </summary>
    public static readonly AttachedProperty<ICommand?> RevertCommandProperty =
        AvaloniaProperty.RegisterAttached<TextBox, ICommand?>("RevertCommand", typeof(InlineEdit));

    /// <summary>
    /// Initializes static members of the <see cref="InlineEdit"/> class.
    /// </summary>
    static InlineEdit()
    {
        // Tunnelling: the keys are taken before the field or the window does anything with them.
        InputElement.KeyDownEvent.AddClassHandler<TextBox>(OnKeyDown, RoutingStrategies.Tunnel);
        InputElement.LostFocusEvent.AddClassHandler<TextBox>(OnLostFocus);
    }

    /// <summary>
    /// Gets the command that keeps what was typed in a field.
    /// </summary>
    /// <param name="box">The field.</param>
    /// <returns>The command, or <see langword="null"/>.</returns>
    public static ICommand? GetCommitCommand(TextBox box)
    {
        ArgumentNullException.ThrowIfNull(box);

        return box.GetValue(CommitCommandProperty);
    }

    /// <summary>
    /// Sets the command that keeps what was typed in a field.
    /// </summary>
    /// <param name="box">The field.</param>
    /// <param name="value">The command, or <see langword="null"/>.</param>
    public static void SetCommitCommand(TextBox box, ICommand? value)
    {
        ArgumentNullException.ThrowIfNull(box);

        box.SetValue(CommitCommandProperty, value);
    }

    /// <summary>
    /// Gets the command that puts the kept value of a field back.
    /// </summary>
    /// <param name="box">The field.</param>
    /// <returns>The command, or <see langword="null"/>.</returns>
    public static ICommand? GetRevertCommand(TextBox box)
    {
        ArgumentNullException.ThrowIfNull(box);

        return box.GetValue(RevertCommandProperty);
    }

    /// <summary>
    /// Sets the command that puts the kept value of a field back.
    /// </summary>
    /// <param name="box">The field.</param>
    /// <param name="value">The command, or <see langword="null"/>.</param>
    public static void SetRevertCommand(TextBox box, ICommand? value)
    {
        ArgumentNullException.ThrowIfNull(box);

        box.SetValue(RevertCommandProperty, value);
    }

    /// <summary>
    /// Leaves an edited field on Enter, and on Escape after putting its kept value back.
    /// </summary>
    /// <param name="box">The field.</param>
    /// <param name="e">The event arguments.</param>
    private static void OnKeyDown(TextBox box, KeyEventArgs e)
    {
        if (GetCommitCommand(box) is null || e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        if (e.Key == Key.Escape)
        {
            Run(GetRevertCommand(box));
        }
        else if (e.Key != Key.Enter)
        {
            return;
        }

        e.Handled = true;
        TopLevel.GetTopLevel(box)?.FocusManager?.Focus(null);
    }

    /// <summary>
    /// Keeps what was typed when an edited field is left.
    /// </summary>
    /// <param name="box">The field.</param>
    /// <param name="e">The event arguments.</param>
    private static void OnLostFocus(TextBox box, RoutedEventArgs e)
    {
        Run(GetCommitCommand(box));
    }

    /// <summary>
    /// Runs a command when there is one and it can run.
    /// </summary>
    /// <param name="command">The command, or <see langword="null"/>.</param>
    private static void Run(ICommand? command)
    {
        if (command?.CanExecute(null) == true)
        {
            command.Execute(null);
        }
    }
}
