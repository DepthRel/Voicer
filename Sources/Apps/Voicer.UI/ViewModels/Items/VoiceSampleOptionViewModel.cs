using Voicer.Core.Synthesis;
using Voicer.UI.ViewModels.Formatting;

namespace Voicer.UI.ViewModels.Items;

/// <summary>
/// A sample of the voice library in the list of the Generation tab: its name, description and length in one line.
/// </summary>
public sealed class VoiceSampleOptionViewModel
{
    /// <summary>
    /// The separator of the parts of the line.
    /// </summary>
    private const string SEPARATOR = " · ";

    /// <summary>
    /// Initializes a new instance of the <see cref="VoiceSampleOptionViewModel"/> class.
    /// </summary>
    /// <param name="sample">The sample.</param>
    public VoiceSampleOptionViewModel(VoiceSample sample)
    {
        Sample = sample ?? throw new ArgumentNullException(nameof(sample));

        var parts = new List<string> { sample.Name };
        if (sample.Description.Length > 0)
        {
            parts.Add(sample.Description);
        }

        parts.Add(DisplayText.Duration(sample.Duration));
        Title = string.Join(SEPARATOR, parts);
    }

    /// <summary>
    /// Gets the sample.
    /// </summary>
    public VoiceSample Sample { get; }

    /// <summary>
    /// Gets the identifier of the sample.
    /// </summary>
    public long Id => Sample.Id;

    /// <summary>
    /// Gets the line shown in the list.
    /// </summary>
    public string Title { get; }
}
