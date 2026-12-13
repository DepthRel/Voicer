using Avalonia.Input;
using FluentAssertions;
using Voicer.UI.Controls;
using Voicer.UI.Enums;

namespace Voicer.UI.Tests;

/// <summary>
/// Tests of the keys of the player of a record.
/// </summary>
public sealed class PlayerKeysTests
{
    /// <summary>
    /// Space plays or pauses, the arrows jump back and forward.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="action">What it does.</param>
    [Theory]
    [InlineData(Key.Space, PlayerKeyAction.TogglePlay)]
    [InlineData(Key.Left, PlayerKeyAction.Back)]
    [InlineData(Key.Right, PlayerKeyAction.Forward)]
    public void Map_TheKeysOfThePlayer(Key key, PlayerKeyAction action)
    {
        PlayerKeys.Map(key, KeyModifiers.None, editing: false).Should().Be(action);
    }

    /// <summary>
    /// While a text is typed the keys do what they always do; so do other keys and the keys held with a modifier.
    /// </summary>
    [Fact]
    public void Map_LeavesOtherKeysAlone()
    {
        PlayerKeys.Map(Key.Space, KeyModifiers.None, editing: true).Should().BeNull();
        PlayerKeys.Map(Key.Left, KeyModifiers.None, editing: true).Should().BeNull();
        PlayerKeys.Map(Key.Left, KeyModifiers.Control, editing: false).Should().BeNull();
        PlayerKeys.Map(Key.Enter, KeyModifiers.None, editing: false).Should().BeNull();
    }

    /// <summary>
    /// Nothing focused is no text being typed.
    /// </summary>
    [Fact]
    public void IsEditing_NothingFocused_IsNot()
    {
        PlayerKeys.IsEditing(null).Should().BeFalse();
    }
}
