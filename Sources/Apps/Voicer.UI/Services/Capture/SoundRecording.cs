using Voicer.UI.ViewModels.Pages;

namespace Voicer.UI.Services.Capture;

/// <summary>
/// What the Transcription tab needs to record sound: the panel, the recordings, their mixing, and whether this window
/// offers to restore the recordings left from before (only the window that holds the data folder does).
/// </summary>
/// <param name="CreateRecorder">Creates the panel that records sound.</param>
/// <param name="Store">The recordings.</param>
/// <param name="Mixdown">Mixes a recording into its source.</param>
/// <param name="CanRecover">Whether this window offers to restore the recordings left from before.</param>
public sealed record SoundRecording(Func<SoundRecorderViewModel> CreateRecorder, RecordingStore Store, RecordingMixdown Mixdown, bool CanRecover);
