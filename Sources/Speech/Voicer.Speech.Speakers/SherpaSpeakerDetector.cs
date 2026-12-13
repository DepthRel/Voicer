using System.Reflection;
using System.Runtime.InteropServices;
using SherpaOnnx;
using Voicer.Core.Speakers;

namespace Voicer.Speech.Speakers;

/// <summary>
/// <see cref="ISpeakerDetector"/> on sherpa-onnx. The pyannote segmentation model of sherpa-onnx finds the turns: where
/// someone speaks and where the voice changes. The voices themselves are told apart here: every turn (a long one in
/// windows) gets a print of its voice from the model of voice prints, and <see cref="SpeakerClustering"/> groups the
/// prints. The clustering of sherpa-onnx joins two groups only when all their prints are close, so on a long recording
/// with noise one voice falls apart into dozens of voices; its numbers are not used. Everything runs on the processor:
/// the video card stays for Whisper.
/// </summary>
public sealed class SherpaSpeakerDetector : ISpeakerDetector
{
    /// <summary>
    /// The sample rate of the sound the models take.
    /// </summary>
    private const int SAMPLE_RATE = 16000;

    /// <summary>
    /// How unlike two stretches must be for sherpa-onnx to cut a turn between them. Its voices are not used, only the
    /// places where they change, so a fine cut does no harm.
    /// </summary>
    private const float TURN_THRESHOLD = 0.7f;

    /// <summary>
    /// The count of clusters that asks sherpa-onnx to find it by the threshold.
    /// </summary>
    private const int UNKNOWN_CLUSTERS = -1;

    /// <summary>
    /// The most threads the models take.
    /// </summary>
    private const int MAX_THREADS = 8;

    /// <summary>
    /// How far the window of the segmentation moves, as a share of its length. By default it moves a tenth, so every
    /// second of sound is cut and printed ten times; the voices are told apart here, so sherpa-onnx is asked only for the
    /// turns, and half a window keeps their places while taking a fifth of the time.
    /// </summary>
    private const float WINDOW_SHIFT_RATIO = 0.5f;

    /// <summary>
    /// The share of the progress the turns take; the prints take the rest.
    /// </summary>
    private const double TURNS_SHARE = 90;

    /// <summary>
    /// The longest stretch that gets one print: a longer turn is cut into windows, each with its own print.
    /// </summary>
    private static readonly TimeSpan _window = TimeSpan.FromSeconds(10);

    /// <summary>
    /// The shortest stretch that gets a print; a shorter one takes the voice of its neighbours.
    /// </summary>
    private static readonly TimeSpan _shortestPrint = TimeSpan.FromSeconds(1);

    /// <inheritdoc />
    public IReadOnlyList<SpeakerTurn> Detect(SpeakerSearch search, float[] samples, Action<double> progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(search);
        ArgumentNullException.ThrowIfNull(samples);
        ArgumentNullException.ThrowIfNull(progress);

        Require(search.SegmentationPath);
        Require(search.EmbeddingPath);
        cancellationToken.ThrowIfCancellationRequested();

        var threads = Math.Clamp(Environment.ProcessorCount / 2, 1, MAX_THREADS);
        var config = new OfflineSpeakerDiarizationConfig();
        config.Segmentation.Pyannote.Model = NativePaths.Narrow(search.SegmentationPath);
        config.Segmentation.Pyannote.WindowShiftRatio = WINDOW_SHIFT_RATIO;
        config.Segmentation.NumThreads = threads;
        config.Embedding.Model = NativePaths.Narrow(search.EmbeddingPath);
        config.Embedding.NumThreads = threads;
        config.Clustering.NumClusters = UNKNOWN_CLUSTERS;
        config.Clustering.Threshold = TURN_THRESHOLD;

        using var diarization = Created(() => new OfflineSpeakerDiarization(config), "the models of the speakers");
        using var extractor = Created(
            () => new SpeakerEmbeddingExtractor(new SpeakerEmbeddingExtractorConfig { Model = config.Embedding.Model, NumThreads = threads }),
            "the model of voice prints");
        if (diarization.SampleRate != SAMPLE_RATE)
        {
            throw new SpeakerDetectorException($"The models take sound of {diarization.SampleRate} Hz, not {SAMPLE_RATE} Hz.");
        }

        if (samples.Length == 0)
        {
            return [];
        }

        OfflineSpeakerDiarizationProgressCallback callback = (done, total, _) => Report(progress, TURNS_SHARE * done / Math.Max(total, 1));
        var segments = diarization.ProcessWithCallback(samples, callback, IntPtr.Zero);
        GC.KeepAlive(callback);
        cancellationToken.ThrowIfCancellationRequested();

        var stretches = Stretches(segments);
        var prints = new List<VoicePrint>(stretches.Count);
        for (var i = 0; i < stretches.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (start, end) = stretches[i];
            prints.Add(new VoicePrint(start, end, end - start >= _shortestPrint ? Print(extractor, samples, start, end) : null));
            Report(progress, TURNS_SHARE + ((100 - TURNS_SHARE) * (i + 1) / stretches.Count));
        }

        return SpeakerClustering.Assign(prints, search.Count);
    }

    /// <summary>
    /// Cuts the turns of sherpa-onnx into stretches of at most <see cref="_window"/>, in equal parts.
    /// </summary>
    /// <param name="segments">The turns.</param>
    /// <returns>The stretches in time order.</returns>
    private static List<(TimeSpan Start, TimeSpan End)> Stretches(IEnumerable<OfflineSpeakerDiarizationSegment> segments)
    {
        var stretches = new List<(TimeSpan Start, TimeSpan End)>();
        foreach (var segment in segments.Where(s => s.End > s.Start).OrderBy(s => s.Start))
        {
            var start = TimeSpan.FromSeconds(segment.Start);
            var length = TimeSpan.FromSeconds(segment.End) - start;
            var parts = (int)Math.Ceiling(length / _window);
            for (var k = 0; k < parts; k++)
            {
                stretches.Add((start + (length * k / parts), start + (length * (k + 1) / parts)));
            }
        }

        return stretches;
    }

    /// <summary>
    /// Takes the print of the voice of one stretch.
    /// </summary>
    /// <param name="extractor">The model of voice prints.</param>
    /// <param name="samples">The whole sound.</param>
    /// <param name="start">Where the stretch begins.</param>
    /// <param name="end">Where the stretch ends.</param>
    /// <returns>The print, or <see langword="null"/> when the stretch is too short for the model.</returns>
    private static float[]? Print(SpeakerEmbeddingExtractor extractor, float[] samples, TimeSpan start, TimeSpan end)
    {
        var from = Math.Clamp((int)(start.TotalSeconds * SAMPLE_RATE), 0, samples.Length);
        var to = Math.Clamp((int)(end.TotalSeconds * SAMPLE_RATE), from, samples.Length);
        if (to <= from)
        {
            return null;
        }

        using var stream = extractor.CreateStream();
        stream.AcceptWaveform(SAMPLE_RATE, samples[from..to]);
        stream.InputFinished();
        if (!extractor.IsReady(stream))
        {
            return null;
        }

        var print = extractor.Compute(stream);

        return print.Length > 0 && print.All(float.IsFinite) ? print : null;
    }

    /// <summary>
    /// Checks that a model file exists before the native code is asked to load it.
    /// </summary>
    /// <param name="path">The path of the model.</param>
    private static void Require(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            throw new SpeakerDetectorException($"The model file '{path}' does not exist.");
        }
    }

    /// <summary>
    /// Creates an object of sherpa-onnx and checks that its native part was made: the binding does not check it, and a
    /// model that does not load leaves an empty handle behind.
    /// </summary>
    /// <typeparam name="T">The type of the object.</typeparam>
    /// <param name="create">Creates the object.</param>
    /// <param name="what">What it is, for the diagnostic.</param>
    /// <returns>The object.</returns>
    private static T Created<T>(Func<T> create, string what)
        where T : IDisposable
    {
        T created;
        try
        {
            created = create();
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            throw new SpeakerDetectorException($"The native library of sherpa-onnx could not be loaded: {ex.Message}", ex);
        }

        var handle = typeof(T).GetField("_handle", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(created);
        if (handle is HandleRef reference && reference.Handle == IntPtr.Zero)
        {
            created.Dispose();

            throw new SpeakerDetectorException($"sherpa-onnx could not load {what}.");
        }

        return created;
    }

    /// <summary>
    /// Reports the progress of the search, ignoring a failure to report: the search goes on.
    /// </summary>
    /// <param name="progress">Receives the progress.</param>
    /// <param name="percent">How much is done, from 0 to 100.</param>
    /// <returns><c>0</c>: sherpa-onnx goes on.</returns>
    private static int Report(Action<double> progress, double percent)
    {
        try
        {
            progress(percent);
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
            // The output of the worker is gone: the application stopped listening, and the worker ends soon.
        }

        return 0;
    }
}
