using CommunityToolkit.Mvvm.ComponentModel;
using Voicer.Core.Diagnostics;
using Voicer.Localization;
using Voicer.UI.ViewModels.Formatting;

namespace Voicer.UI.ViewModels.Items;

/// <summary>
/// What a recognition or a generation takes from the computer, as the page shows it: while the work runs, the share of
/// the processor, the memory and the memory of the video card in a quiet line beside its progress; once it ended, what it
/// took at most, under its result. The figures are approximate.
/// </summary>
public sealed partial class ResourceMeterViewModel : LocalizedViewModel
{
    /// <summary>
    /// What is shown for a share of the processor not measured yet.
    /// </summary>
    private const string UNKNOWN = "—";

    /// <summary>
    /// What stands between the parts of the line of the summary.
    /// </summary>
    private const string SEPARATOR = " · ";

    /// <summary>
    /// The least memory of the video card that is shown: less is the buffers of the driver, not a model on the card.
    /// </summary>
    private const long MIN_VIDEO_BYTES = 16L << 20;

    /// <summary>
    /// Measures the processes of the work.
    /// </summary>
    private readonly ResourceMeter _meter;

    /// <summary>
    /// Whether a reading runs, so the readings of a slow system do not pile up.
    /// </summary>
    private bool _reading;

    /// <summary>
    /// Whether the work runs and is measured.
    /// </summary>
    [ObservableProperty]
    private bool _isMeasuring;

    /// <summary>
    /// What the work takes now, or <see langword="null"/> before its first reading.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUsage), nameof(ProcessorText), nameof(MemoryText), nameof(VideoMemoryText), nameof(HasVideoMemory))]
    private ResourceUsage? _usage;

    /// <summary>
    /// What the last work took, or <see langword="null"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSummary), nameof(SummaryText))]
    private ResourceSummary? _summary;

    /// <summary>
    /// Initializes a new instance of the <see cref="ResourceMeterViewModel"/> class.
    /// </summary>
    /// <param name="localizer">The localizer of the texts.</param>
    /// <param name="meter">Measures the processes of the work.</param>
    public ResourceMeterViewModel(ILocalizer localizer, ResourceMeter meter)
        : base(localizer)
    {
        _meter = meter ?? throw new ArgumentNullException(nameof(meter));
    }

    /// <summary>
    /// Gets a value indicating whether there is a reading to show.
    /// </summary>
    public bool HasUsage => Usage is not null;

    /// <summary>
    /// Gets the share of the processor, in words.
    /// </summary>
    public string ProcessorText => Localizer.Format(
        "Metrics.Processor",
        Usage?.ProcessorPercent is { } percent ? percent.ToString("0", Localizer.Culture) : UNKNOWN);

    /// <summary>
    /// Gets the memory, in words.
    /// </summary>
    public string MemoryText => Localizer.Format("Metrics.Memory", DisplayText.Bytes(Localizer, Usage?.MemoryBytes ?? 0));

    /// <summary>
    /// Gets a value indicating whether the memory of the video card is known and taken.
    /// </summary>
    public bool HasVideoMemory => Usage?.VideoMemoryBytes >= MIN_VIDEO_BYTES;

    /// <summary>
    /// Gets the memory of the video card, in words.
    /// </summary>
    public string VideoMemoryText => Localizer.Format("Metrics.VideoMemory", DisplayText.Bytes(Localizer, Usage?.VideoMemoryBytes ?? 0));

    /// <summary>
    /// Gets a value indicating whether what the last work took is shown.
    /// </summary>
    public bool HasSummary => Summary is not null;

    /// <summary>
    /// Gets what the last work took, in words: the most memory, the most memory of the video card and the mean share of the
    /// processor, each when it was measured.
    /// </summary>
    public string SummaryText
    {
        get
        {
            if (Summary is not { } summary)
            {
                return string.Empty;
            }

            var parts = new List<string> { Localizer.Format("Metrics.PeakMemory", DisplayText.Bytes(Localizer, summary.PeakMemoryBytes)) };
            if (summary.PeakVideoMemoryBytes is { } video && video >= MIN_VIDEO_BYTES)
            {
                parts.Add(Localizer.Format("Metrics.PeakVideoMemory", DisplayText.Bytes(Localizer, video)));
            }

            if (summary.AverageProcessorPercent is { } percent)
            {
                parts.Add(Localizer.Format("Metrics.AverageProcessor", percent.ToString("0", Localizer.Culture)));
            }

            return string.Join(SEPARATOR, parts);
        }
    }

    /// <summary>
    /// Starts measuring a new work, forgetting the last one.
    /// </summary>
    public void Start()
    {
        _meter.Reset();
        Usage = null;
        Summary = null;
        IsMeasuring = true;
    }

    /// <summary>
    /// Stops measuring: the reading goes, what the work took stays.
    /// </summary>
    public void Stop()
    {
        IsMeasuring = false;
        Usage = null;
        Summary = _meter.Summary;
    }

    /// <summary>
    /// Reads the processes of the work again, away from the window, while it is measured.
    /// </summary>
    /// <returns>A task that completes when the reading is shown.</returns>
    public async Task RefreshAsync()
    {
        if (!IsMeasuring || _reading)
        {
            return;
        }

        _reading = true;
        try
        {
            var usage = await Task.Run(_meter.Measure);
            if (IsMeasuring)
            {
                Usage = usage;
            }
        }
        finally
        {
            _reading = false;
        }
    }
}
