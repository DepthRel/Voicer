using FluentAssertions;
using Voicer.Speech.Speakers;
using Voicer.Speech.Whisper.Worker;

namespace Voicer.Speech.Whisper.Tests;

/// <summary>
/// Tests of the command line of the worker.
/// </summary>
public sealed class WorkerCommandLineTests
{
    /// <summary>
    /// A recognition names the model, the audio and the device.
    /// </summary>
    [Fact]
    public void TryParse_ReadsARecognition()
    {
        WorkerCommandLine.TryParse(["transcribe", "--model", "m.bin", "--audio", "a.wav", "--device", "1"], out var commandLine, out _).Should().BeTrue();

        commandLine.Should().Be(new WorkerCommandLine("transcribe", "m.bin", "a.wav", 1));
    }

    /// <summary>
    /// A recognition may name the detector of speech; without it the whole sound is recognized.
    /// </summary>
    [Fact]
    public void TryParse_ReadsTheDetectorOfSpeech()
    {
        WorkerCommandLine.TryParse(["transcribe", "--model", "m.bin", "--audio", "a.wav", "--device", "1", "--vad", "vad.bin"], out var commandLine, out _).Should().BeTrue();

        commandLine.Should().Be(new WorkerCommandLine("transcribe", "m.bin", "a.wav", 1, "vad.bin"));
    }

    /// <summary>
    /// The processor is the device when none is named.
    /// </summary>
    [Fact]
    public void TryParse_TakesTheProcessorByDefault()
    {
        WorkerCommandLine.TryParse(["transcribe", "--model", "m.bin", "--audio", "a.wav"], out var commandLine, out _).Should().BeTrue();

        commandLine!.DeviceIndex.Should().Be(-1);
    }

    /// <summary>
    /// A recognition may ask to tell the speakers apart with both models and a count of voices; without a count the count
    /// is found out.
    /// </summary>
    [Fact]
    public void TryParse_ReadsTheSpeakers()
    {
        string[] line = ["transcribe", "--model", "m.bin", "--audio", "a.wav", "--segmentation", "s.onnx", "--embedding", "e.onnx"];

        WorkerCommandLine.TryParse([.. line, "--speakers", "3"], out var counted, out _).Should().BeTrue();
        WorkerCommandLine.TryParse(line, out var found, out _).Should().BeTrue();

        counted!.Speakers.Should().Be(new SpeakerSearch("s.onnx", "e.onnx", 3));
        found!.Speakers.Should().Be(new SpeakerSearch("s.onnx", "e.onnx", SpeakerSearch.AUTO_COUNT));
    }

    /// <summary>
    /// Without the models of the speakers a recognition does not tell them apart.
    /// </summary>
    [Fact]
    public void TryParse_WithoutSpeakerModels_DoesNotTellThemApart()
    {
        WorkerCommandLine.TryParse(["transcribe", "--model", "m.bin", "--audio", "a.wav"], out var commandLine, out _).Should().BeTrue();

        commandLine!.Speakers.Should().BeNull();
    }

    /// <summary>
    /// Command lines that cannot be run are refused with a reason.
    /// </summary>
    /// <param name="line">The command line, its arguments separated by spaces.</param>
    [Theory]
    [InlineData("")]
    [InlineData("dance")]
    [InlineData("transcribe --model m.bin")]
    [InlineData("transcribe --model m.bin --audio a.wav --device gpu")]
    [InlineData("transcribe --model m.bin --audio a.wav --device -2")]
    [InlineData("transcribe --model")]
    [InlineData("transcribe --model m.bin --audio a.wav --segmentation s.onnx")]
    [InlineData("transcribe --model m.bin --audio a.wav --embedding e.onnx")]
    [InlineData("transcribe --model m.bin --audio a.wav --segmentation s.onnx --embedding e.onnx --speakers -1")]
    [InlineData("transcribe --model m.bin --audio a.wav --segmentation s.onnx --embedding e.onnx --speakers two")]
    public void TryParse_RefusesInvalidLines(string line)
    {
        var args = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        WorkerCommandLine.TryParse(args, out var commandLine, out var problem).Should().BeFalse();

        commandLine.Should().BeNull();
        problem.Should().NotBeNullOrWhiteSpace();
    }
}
