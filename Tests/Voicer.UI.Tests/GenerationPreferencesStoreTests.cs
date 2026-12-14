using FluentAssertions;
using NSubstitute;
using Voicer.UI.Services.Configuration;

namespace Voicer.UI.Tests;

/// <summary>
/// Tests of the remembered choices of the Generation tab: the sample is remembered by its identifier in the library,
/// and the path a previous version remembered is read once, to be brought into the library.
/// </summary>
public sealed class GenerationPreferencesStoreTests
{
    /// <summary>
    /// The settings of the test, kept in memory.
    /// </summary>
    private readonly Dictionary<string, string> _values = [];

    /// <summary>
    /// The settings store over <see cref="_values"/>.
    /// </summary>
    private readonly ISettingsStore _settings = Substitute.For<ISettingsStore>();

    /// <summary>
    /// Initializes a new instance of the <see cref="GenerationPreferencesStoreTests"/> class.
    /// </summary>
    public GenerationPreferencesStoreTests()
    {
        _settings.Get(Arg.Any<string>()).Returns(call => _values.GetValueOrDefault(call.Arg<string>()));
        _settings.When(s => s.Set(Arg.Any<string>(), Arg.Any<string>())).Do(call => _values[call.ArgAt<string>(0)] = call.ArgAt<string>(1));
    }

    /// <summary>
    /// The old path is read as the legacy sample; the identifier is written and read back, the old path written empty;
    /// an identifier that is not a number is no identifier.
    /// </summary>
    [Fact]
    public void SampleId_RoundTrips_AndTheOldPathIsReadAsLegacy()
    {
        _values["generation.sample"] = @"C:\v.wav";
        var store = new GenerationPreferencesStore(_settings);

        store.Load().LegacySamplePath.Should().Be(@"C:\v.wav");

        store.Save(new GenerationPreferences("kokoro-82m", "en", "af_heart", 7));

        _values["generation.sample-id"].Should().Be("7");
        _values["generation.sample"].Should().BeEmpty();
        store.Load().Should().Be(new GenerationPreferences("kokoro-82m", "en", "af_heart", 7));

        _values["generation.sample-id"] = "x";
        store.Load().SampleId.Should().BeNull();
    }
}
