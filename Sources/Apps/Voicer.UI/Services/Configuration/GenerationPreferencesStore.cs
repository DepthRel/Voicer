using System.Globalization;

namespace Voicer.UI.Services.Configuration;

/// <summary>
/// <see cref="IGenerationPreferencesStore"/> in the settings of the data folder (<c>Data/settings.json</c>).
/// </summary>
public sealed class GenerationPreferencesStore : IGenerationPreferencesStore
{
    /// <summary>
    /// The setting of the voice model.
    /// </summary>
    private const string MODEL = "generation.model";

    /// <summary>
    /// The setting of the language.
    /// </summary>
    private const string LANGUAGE = "generation.language";

    /// <summary>
    /// The setting of the voice shipped with the model.
    /// </summary>
    private const string VOICE = "generation.voice";

    /// <summary>
    /// The setting of the sample of the voice library, by its identifier.
    /// </summary>
    private const string SAMPLE_ID = "generation.sample-id";

    /// <summary>
    /// The setting of the file with a sample, as a version before the voice library remembered it; written empty once
    /// the file is brought into the library.
    /// </summary>
    private const string LEGACY_SAMPLE = "generation.sample";

    /// <summary>
    /// The settings of the user.
    /// </summary>
    private readonly ISettingsStore _settings;

    /// <summary>
    /// Initializes a new instance of the <see cref="GenerationPreferencesStore"/> class.
    /// </summary>
    /// <param name="settings">The settings of the user.</param>
    public GenerationPreferencesStore(ISettingsStore settings)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    }

    /// <inheritdoc />
    public GenerationPreferences Load()
    {
        return new GenerationPreferences(
            Read(MODEL),
            Read(LANGUAGE),
            Read(VOICE),
            long.TryParse(Read(SAMPLE_ID), NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : null,
            Read(LEGACY_SAMPLE));
    }

    /// <inheritdoc />
    public void Save(GenerationPreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(preferences);

        _settings.Set(MODEL, preferences.ModelId ?? string.Empty);
        _settings.Set(LANGUAGE, preferences.Language ?? string.Empty);
        _settings.Set(VOICE, preferences.Voice ?? string.Empty);
        _settings.Set(SAMPLE_ID, preferences.SampleId?.ToString(CultureInfo.InvariantCulture) ?? string.Empty);
        _settings.Set(LEGACY_SAMPLE, preferences.LegacySamplePath ?? string.Empty);
    }

    /// <summary>
    /// Reads a setting; an empty value is no value.
    /// </summary>
    /// <param name="key">The name of the setting.</param>
    /// <returns>The value, or <see langword="null"/>.</returns>
    private string? Read(string key)
    {
        var value = _settings.Get(key);

        return string.IsNullOrWhiteSpace(value) ? null : value;
    }
}
