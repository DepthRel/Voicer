using Avalonia.Controls;
using Avalonia.Input;
using Voicer.UI.Enums;

namespace Voicer.UI.Controls;

/// <summary>
/// The keys of the player of a record: Space plays or pauses, the arrows jump ten seconds back and forward. While text is
/// being typed or a list is chosen from, the keys do what they always do there.
/// </summary>
public static class PlayerKeys
{
    /// <summary>
    /// Tells what a key does to the player.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="modifiers">The modifier keys held with it.</param>
    /// <param name="editing">Whether the focus is in a field or a list that uses the key itself.</param>
    /// <returns>The action, or <see langword="null"/> when the key is not for the player.</returns>
    public static PlayerKeyAction? Map(Key key, KeyModifiers modifiers, bool editing)
    {
        if (editing || modifiers != KeyModifiers.None)
        {
            return null;
        }

        return key switch
        {
            Key.Space => PlayerKeyAction.TogglePlay,
            Key.Left => PlayerKeyAction.Back,
            Key.Right => PlayerKeyAction.Forward,
            _ => null,
        };
    }

    /// <summary>
    /// Tells whether the focused element uses the keys of the player itself: a text field or a list to choose from.
    /// </summary>
    /// <param name="focused">The focused element, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the keys belong to the element.</returns>
    public static bool IsEditing(IInputElement? focused)
    {
        return focused is TextBox or ComboBox or ComboBoxItem;
    }
}
