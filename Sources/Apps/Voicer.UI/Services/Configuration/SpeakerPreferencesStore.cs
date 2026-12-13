using System.Globalization;

namespace Voicer.UI.Services.Configuration;

/// <summary>
/// <see cref="ISpeakerPreferencesStore"/> over the settings file.
/// </summary>
public sealed class SpeakerPreferencesStore : ISpeakerPreferencesStore
{
    /// <summary>
    /// The key of whether a recognition tells the speakers apart.
    /// </summary>
    private const string FINDS_SPEAKERS = "speakers.enabled";

    /// <summary>
    /// The key of how many voices to look for.
    /// </summary>
    private const string COUNT = "speakers.count";

    /// <summary>
    /// The settings file.
    /// </summary>
    private readonly ISettingsStore _settings;

    /// <summary>
    /// Initializes a new instance of the <see cref="SpeakerPreferencesStore"/> class.
    /// </summary>
    /// <param name="settings">The settings file.</param>
    public SpeakerPreferencesStore(ISettingsStore settings)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    }

    /// <inheritdoc />
    public SpeakerPreferences Load()
    {
        var defaults = SpeakerPreferences.Default;
        var finds = bool.TryParse(_settings.Get(FINDS_SPEAKERS), out var enabled) ? enabled : defaults.FindsSpeakers;
        var count = int.TryParse(_settings.Get(COUNT), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) && value >= 0
            ? value
            : defaults.Count;

        return new SpeakerPreferences(finds, count);
    }

    /// <inheritdoc />
    public void Save(SpeakerPreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(preferences);

        _settings.Set(FINDS_SPEAKERS, preferences.FindsSpeakers.ToString(CultureInfo.InvariantCulture));
        _settings.Set(COUNT, preferences.Count.ToString(CultureInfo.InvariantCulture));
    }
}
