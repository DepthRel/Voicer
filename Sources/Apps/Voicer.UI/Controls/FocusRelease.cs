using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Voicer.UI.Controls;

/// <summary>
/// Takes the focus away from a text field when the user clicks anywhere else in its window, so the caret does not stay in a
/// field that is no longer worked on and the field keeps what was typed, as it does when it is left (a name of a voice is
/// kept then). A click on another field or on a control that takes the focus itself moves the focus there as before.
/// </summary>
public static class FocusRelease
{
    /// <summary>
    /// Listens to the clicks of every window of the application; called once, when the application starts.
    /// </summary>
    public static void Install()
    {
        InputElement.PointerPressedEvent.AddClassHandler<TopLevel>(OnPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    /// <summary>
    /// Takes the focus away from a text field when the left button is pressed outside it.
    /// </summary>
    /// <param name="top">The window.</param>
    /// <param name="e">The event arguments.</param>
    private static void OnPressed(TopLevel top, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(top).Properties.IsLeftButtonPressed || top.FocusManager?.GetFocusedElement() is not TextBox)
        {
            return;
        }

        if (e.Source is Visual clicked && clicked.FindAncestorOfType<TextBox>(includeSelf: true) is not null)
        {
            return;
        }

        top.FocusManager.Focus(null);
    }
}
