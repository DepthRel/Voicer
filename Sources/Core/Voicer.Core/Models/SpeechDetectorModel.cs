namespace Voicer.Core.Models;

/// <summary>
/// A model of a detector that runs before a recognition, its file pinned like every download: the detector of speech
/// finds where people speak, so silence, music and noise never reach the speech model, which would make up text for them;
/// the two models of the speakers tell who speaks when.
/// </summary>
/// <param name="Name">The name of the detector.</param>
/// <param name="Folder">The folder of the detector in the models folder.</param>
/// <param name="FileName">The name of its file.</param>
/// <param name="DownloadUri">Where the file is downloaded from, over HTTPS.</param>
/// <param name="SizeBytes">The exact size of the file.</param>
/// <param name="Sha256">The SHA-256 of the file, in lower-case hexadecimal.</param>
public sealed record SpeechDetectorModel(string Name, string Folder, string FileName, Uri DownloadUri, long SizeBytes, string Sha256)
{
    /// <summary>
    /// Gets Silero VAD 6.2.0 in the ggml format of whisper.cpp (MIT), from a fixed revision of
    /// <c>ggml-org/whisper-vad</c>.
    /// </summary>
    public static SpeechDetectorModel SileroVad { get; } = new(
        "Silero VAD 6.2.0",
        "silero-vad",
        "ggml-silero-v6.2.0.bin",
        new Uri("https://huggingface.co/ggml-org/whisper-vad/resolve/9ffd54a1e1ee413ddf265af9913beaf518d1639b/ggml-silero-v6.2.0.bin"),
        885_098,
        "2aa269b785eeb53a82983a20501ddf7c1d9c48e33ab63a41391ac6c9f7fb6987");

    /// <summary>
    /// Gets the model that finds where and how many people speak, for telling the speakers apart: pyannote segmentation
    /// 3.0 (MIT) in ONNX, from a fixed revision of <c>csukuangfj/sherpa-onnx-pyannote-segmentation-3-0</c>.
    /// </summary>
    public static SpeechDetectorModel SpeakerSegmentation { get; } = new(
        "pyannote segmentation 3.0",
        "speakers",
        "pyannote-segmentation-3.0.onnx",
        new Uri("https://huggingface.co/csukuangfj/sherpa-onnx-pyannote-segmentation-3-0/resolve/9403a6902bb58e3d5ae8c7e77c3422de279db2e0/model.onnx"),
        5_992_913,
        "220ad67ca923bef2fa91f2390c786097bf305bceb5e261d4af67b38e938e1079");

    /// <summary>
    /// Gets the model of voice prints that tells the voices apart: ERes2Net of 3D-Speaker (Apache-2.0), trained on
    /// VoxCeleb (speakers of many languages), in ONNX from the release of the models of sherpa-onnx.
    /// </summary>
    public static SpeechDetectorModel SpeakerEmbedding { get; } = new(
        "3D-Speaker ERes2Net VoxCeleb",
        "speakers",
        "3dspeaker-eres2net-voxceleb-16k.onnx",
        new Uri("https://github.com/k2-fsa/sherpa-onnx/releases/download/speaker-recongition-models/3dspeaker_speech_eres2net_sv_en_voxceleb_16k.onnx"),
        26_485_264,
        "c4947caf150b8502fdd75bbe4089b971ab1ec42e90ee3ba547faca2cde44d9ee");
}
