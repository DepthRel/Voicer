# Voicer architecture

**English** · [Deutsch](../De/Architecture.md) · [Español](../Es/Architecture.md) · [Français](../Fr/Architecture.md) · [Português](../Pt/Architecture.md) · [Русский](../Ru/Architecture.md)

Voicer turns the speech of audio and video files into text, and a text into speech, on the computer of the user. The
tabs are Transcription, Generation, History and Settings.

## Projects

| Project | Owns |
|---|---|
| `Sources/Core/Voicer.Localization` | language packs (`Languages/<code>.json`), `ILocalizer`, `LocalizedError` |
| `Sources/Core/Voicer.Core` | the data folders (`AppPaths`), the catalog of models and their store, compute devices, transcripts and their Markdown export, the history of the recognitions (`ITranscriptHistory`), media formats, the protocol of the worker |
| `Sources/Infrastructure/Voicer.Downloads` | downloads over HTTPS that resume after a break and are checked by size and SHA-256; the installer of models; the reading of the latest release from the project page (`ReleaseFeed`) |
| `Sources/Infrastructure/Voicer.Media` | FFmpeg: finding it, installing the pinned build on Windows, extracting the sound of any file as 16 kHz mono WAV, compressing it to Opus for the history, decoding a kept sound for the player |
| `Sources/Infrastructure/Voicer.Storage` | the database of the data folder (SQLite, `Data/voicer.db`): the history of the recognitions and their sound, the voice library |
| `Sources/Infrastructure/Voicer.LanguageModels` | the client of servers of language models with the OpenAI-compatible API (LM Studio, Ollama, llama.cpp, Jan): the list of models, streamed answers |
| `Sources/Infrastructure/Voicer.Audio` | the player of a kept sound: `AudioPlayer` over the FFmpeg decoder and the sound device (OpenAL Soft); the recording: `CaptureHost`, `CaptureSession`, `OpenAlMicrophones` |
| `Sources/Infrastructure/Voicer.Diagnostics` | what a process takes from the computer beyond what .NET tells: the memory of the video card, from the counters of Windows (pdh.dll) and the DRM statistics of Linux |
| `Sources/Speech/Voicer.Speech.Whisper` | Whisper through Whisper.net: the list of devices, the recognition, the worker host |
| `Sources/Speech/Voicer.Speech.Speakers` | telling the speakers apart with sherpa-onnx (`SherpaSpeakerDetector`), on the processor, in the worker process |
| `Sources/Speech/Voicer.Speech.Llama` | text to speech with llama.cpp: its pinned build and installation, the arguments of llama-tts and the synthesizer that runs it per piece of text; the llama-servers of the models of Voicer (`LlamaModelServer`): of the search by meaning (`LlamaEmbeddingServer`) and of the summaries (`LlamaChatServer`), their state and their stop |
| `Sources/Apps/Voicer.UI` | the Avalonia application (MVVM with CommunityToolkit.Mvvm); the same program is the worker |
| `Sources/Apps/Voicer.Pages` | the project page: static files published by GitHub Pages |

Dependencies point inwards: Core knows no UI, network or engine.

## A recognition

```
file (mp3, mp4, mkv, …)
  └─ FfmpegAudioExtractor ── ffmpeg ──► Data/Temp/<guid>.wav (16 kHz, mono, 16-bit)
       └─ ProcessWorkerClient ── Voicer.UI --worker --parent <pid> transcribe --model … --audio … --device <n>
            │                       [--vad …] [--segmentation … --embedding … --speakers <n>]
            └─ WorkerHost ─ WhisperSpeechEngine (Whisper.net, whisper.cpp; SherpaSpeakerDetector)
                 stdout: one JSON object per line: FindingSpeakers…, ModelLoaded, Progress, Segment…, Done | Error
       ◄─ Transcript (segments, detected language) ── the WAV is removed
```

`TranscriptionRunner` drives the steps; `TranscriptionViewModel` shows the stage and its progress, keeps the text in
the history and opens it in the window of the record, which reads it back from the database and exports it to Markdown
(`MarkdownTranscriptWriter`).

`WhisperSpeechEngine` decodes every 30-second window of the sound on its own (`n_max_text_ctx = 0`). By default
whisper.cpp gives each window the text of the previous ones as a prompt, and `no_context` clears that text only before
the first window: a sentence the model once repeated, or made up over silence, then comes back in every following
window to the end of a long file and pushes out the real speech. The windows are decoded by beam search of width 5,
as `whisper-cli` does, with the fallback to a higher temperature (step 0.2) for a window that comes out repetitive
(entropy below 2.4) or unsure (average log probability below -1). `RepetitionGuard` leaves out a piece of three words
or more that repeats one of the last three pieces word for word.

Before the model, a detector of speech finds where someone speaks: Silero VAD 6.2.0 in the ggml format
(`SpeechDetectorModel`, 0.9 MB, pinned like every download, kept in `Data/Models/silero-vad`), run by whisper.cpp on the
processor. `SpeechMap` joins the stretches of speech with pauses of 0.3 s, the model recognizes only them, and the times
of every piece are turned back into those of the file. Silence, music and noise never reach the model, so it makes up
nothing for them (Whisper writes "Thank you." over silence), and a long pause costs no time. A file without speech gives
an empty text. The detector comes with the first Whisper model and can be downloaded in the settings by itself; the
recognition never downloads it. Without it the whole sound is recognized, and the page says so beforehand, with the way
to the settings (`SpeechDetectorSource`).

## Speakers

With **Tell the speakers apart** on the Transcription tab, the text is written by speaker: `[Voice 1]: Are you sure?`,
`[Voice 2]: Absolutely!`. The worker finds the turns of the voices in the whole original sound before the model is
loaded (`SherpaSpeakerDetector`, sherpa-onnx 2.0.4 with its ONNX Runtime, on the processor, so the video card stays for
Whisper): pyannote segmentation 3.0 of sherpa-onnx finds the turns, where someone speaks and where the voice changes
(its window moves by half its length, `WindowShiftRatio`, five times less work than its default); the ERes2Net model of
3D-Speaker (trained on VoxCeleb, speakers of many languages) gives every turn, a long one in windows of 10 s, a print of
its voice; and `SpeakerClustering` (Core) groups the prints. The clustering of sherpa-onnx is not used: it joins two
groups only when all their prints are close (complete linkage), so on a long recording with noise one voice fell apart
into dozens (139 voices on an hour-long thesis defence of about six speakers). `SpeakerClustering` starts from the
prints of stretches of 2 s and more and joins the closest groups while their prints are, on average pair by pair, at a
cosine of at least 0.4 (average linkage; on the samples prints of one voice lay at 0.7 in the middle, of two voices at
0.1; the cosine of the means would not do, as the mean of a large group of several voices drifts to the sound of the
room, which every voice shares); then every print goes to the closest mean, the means are taken again over all prints
and close voices are joined, until nothing changes; a short print close to no voice takes the voice of its neighbours in
time. Without a count chosen by the user at most 10 voices are found, and a voice with less than 1 % of the speech (at
least 2 s) joins the voice closest to it; a chosen count (2 to 10) is kept as it is. Both models are pinned
(`SpeechDetectorModel.SpeakerSegmentation`, `SpeakerEmbedding`; 6 and 26 MB, `Data/Models/speakers`) and downloaded in
the settings only (`SpeakerModelSource`): turning the voices on without them opens the settings at their place, and a
recognition that asks for the voices without them stops and leads there. sherpa-onnx takes paths as narrow strings, so
on Windows a path outside ASCII goes as its short 8.3 form (`NativePaths`). The search reports its progress
(`FindingSpeakers`); on the processor of the development machine an hour of sound takes about three minutes.

Whisper then gives the moments of every token, and `SpeakerAssigner` (Core) gives every phrase its voice: the voice that
speaks at the middle of each token, the nearest one in a pause; a phrase whose voice changes is cut where a word begins,
and a piece shorter than 0.3 s joins its neighbour. A phrase without token moments gets the voice that speaks longest
over it. The voices are numbered in the order they first speak, and the page names them "Voice 1", "Voice 2" in the
language of the interface (`Speaker.Default`). `TranscriptLayout` writes a paragraph per turn under the name, `[Name]:
phrase`, the next phrases of the turn on lines of their own; the name is not part of any phrase, so the marks of the
player, the corrections and the search never touch it, and two voices named alike make one speaker. The Markdown export
writes `**Name:** text`.

## Why a worker process

whisper.cpp runs in native code, on the drivers of the video card. A driver that fails (on the development machine an
integrated AMD GPU crashes inside Vulkan while loading a model) ends the whole process. So the engine never runs in
the window: the program starts itself with `--worker` for every command, reads its JSON lines and turns a failure into
a message (`WorkerSession`). The worker follows the process id given with `--parent` and stops when the application
ends. Cancelling a recognition ends the worker at once.

## Devices

`GgmlDeviceProbe` asks the ggml library of the runtime Whisper.net loaded (`ggml_backend_dev_*`) for its devices, with
their free and total memory. whisper.cpp numbers the video cards (discrete and integrated) in the order of this
registry, so the index shown is exactly the `GpuDevice` the engine takes; the processor is `-1`. The runtimes are the
CPU one (with Metal on Apple silicon) and Vulkan (Windows and Linux, any video card). A discrete card is preselected,
then an integrated one, then the processor. When the worker cannot list the devices, the processor is offered alone.

## Models and tools

The catalog (`SpeechModelCatalog`) holds the proven multilingual Whisper models in the ggml files of whisper.cpp, from
the heaviest to the lightest: large-v3, large-v3-turbo, medium and small (tiny and base lose too much accuracy). Every
model comes in the quantizations whisper.cpp publishes for it (`ModelQuantization`): F16 (full precision), Q8 and Q5;
large-v3 has no Q8. Every file is pinned by size and SHA-256. The settings show one card per model with a choice of the
quantization; a file is downloaded into the folder of its family, `Data/Models/<family>`, so several quantizations of
one model live side by side, and the recognition lists every downloaded file as `<name> <quantization>`. The received
part waits in `<file>.part`, so an interrupted download continues, and the file is used only after its checksum
matches. FFmpeg is installed the same way on Windows (the Gyan 9.0.2 essentials build into `Data/Tools/FFmpeg`);
without it, and on Linux and macOS, the FFmpeg of the system is used, found on `PATH` and in the usual places of the
package managers.

The settings keep the models out of the way: a line per catalog tells how many models are downloaded, and its button
opens a window with a card per model (`ModelCatalogViewModel`, `ModelsWindow`). A downloaded model has a lit card
marked as received; a model that runs well on the processor alone (Whisper Small, Kokoro) carries that as an
advantage. The voice models and llama.cpp are described in [Voice generation](#voice-generation).

Nothing is downloaded behind the back of the user: every model and tool is downloaded in the settings when the user
asks. The settings mark what is not downloaded yet (a warning colour and sign), and a page that misses something says so
before the user tries, with a button that opens the settings at that place and lights it up for a moment
(`SettingsSection`, `MainViewModel.ShowSettings`). The failures of a recognition and of a generation, and a question to
the history without a model of the summaries, lead there the same way.

## History

Every recognized text goes into the SQLite database of the data folder, `Data/voicer.db` (`SqliteTranscriptHistory`
through Microsoft.Data.Sqlite): a row of `records` per recognition (file, model, device, language, time with its UTC
offset, duration, the beginning of the text) and its fragments in `segments`. The schema version is kept in
`PRAGMA user_version`; a file of a newer version is refused. The records are numbered without reuse (`AUTOINCREMENT`,
schema version 7), so a page that still holds the number of a deleted record never opens or changes another one. A
record knows how it was made (`kind`, schema version
5): a recognition or a generated speech; the History tab marks every record so and lists them the newest first; a
record opens in its window, read from the database, and can be deleted after a confirmation. A deletion is physical:
`secure_delete` overwrites the deleted rows and `auto_vacuum = INCREMENTAL` gives the freed pages back to the file
system, so the text is no longer in the file. The storage words its failures as `IOException` with a localized
text; the pages show them.

A fragment keeps its voice (`segments.speaker`, empty without voices) and a record the names of its voices
(`speakers`, schema version 8). The window of a record lists the voices with a field each: a new name, cleaned to one
line of at most 60 characters (`SpeakerNames`), is kept on Enter or when the field is left, and the text, the export,
the summary and the beginning of the text in the list show it at once; Escape puts the kept name back (`InlineEdit`).

After a recognition `RecordKeeper` compresses the first sound track of the file with FFmpeg into Opus (mono, 48 kHz,
32 kbit/s, about 14 MB an hour, `Data/Temp/Audio`) and keeps it with the text in one transaction: the `audio` table
(schema version 2), streamed in and out with `SqliteBlob`, never whole in memory. A sound that cannot be compressed (no
`libopus` in the FFmpeg of the system, say) leaves the text kept without it and a note on the page. The length of a
record with a sound is the length of the sound.

The window of a record has the player at the top, the text below. `RecordViewer` writes the sound into a temporary
file for as long as the window is open. `AudioPlayer` runs FFmpeg (`FfmpegPcmDecoder`) from the chosen moment at the
chosen speed (the `atempo` filter keeps the pitch of the voice; from twice as slow to twice as fast) and feeds its raw
samples (16-bit mono 48 kHz) to OpenAL Soft (`OpenAlOutput`: a source with four buffers of 100 ms); its few
functions are bound by `OpenAlNative`, the native library comes from the package `Silk.NET.OpenAL.Soft.Native`. A
jump or a new speed starts a new run of the decoder; the position is the start of the run plus what the device has
played times the speed. The buttons jump ten seconds back and forward; the slider is applied on the next refresh of
the window (five times a second), so dragging it does not start FFmpeg for every pixel.

As the sound plays, the phrase being said is marked in the text like a prompter: dark text on a warm marker, unlike the
blue of a selection, with the text already said a little dimmed, its weight kept so the lines never wrap anew (`TextMarks`); it is kept in view
(`TranscriptLayout`, the window follows the player five times a second and scrolls only when the phrase leaves the
view). **Sync** in the player marks the phrase of its moment, even before the sound played, and places it in the middle
of the text (`PrompterScroll.Center`); from there the text follows the sound again. The menu of the text starts with
**Sync** too: it moves the sound to the clicked word, or to the beginning of a selection, and brings the text there; a
record keeps the times of its phrases, not of its words, so the moment of a word is its share of the phrase
(`TranscriptLayout.MomentAt`).
In the window of a record Space plays or pauses the sound and the arrows jump ten seconds back and forward
(`PlayerKeys`); while a text is typed or corrected, or a list is open, the keys do what they always do there.
The voices of a record are a card of
pills under the player, at most two rows that scroll, so the text keeps its place however many voices there are. The
text of a recognition can be corrected from the menu of the text: a word or a selection, written anew or deleted, the
sound paused meanwhile. The recognized fragments in `segments` never change: a correction is a row of `corrections`
(schema version 6: the phrase, the place and the length in its trimmed text, the recognized piece, the replacement, the
time) that lies over them (`TranscriptCorrections`, Core). A correction over another one joins it, so the recognized
piece stays the text of Whisper; putting it back takes the correction away, and a row that no longer fits the text is
left out. A corrected place is underlined and tells what was recognized there; the menu takes it back. Saving the
corrections writes the passages of the record and the beginning of its text in the list anew in the same transaction;
the vectors of the new passages are computed by the next search. The export, a new summary and the questions take the
corrected text; a generated speech is what was said and is not corrected.

## Summaries

A summary is written by a language model on a server the user runs: LM Studio, Ollama, llama.cpp (`llama-server`),
Jan or any other with the OpenAI-compatible API. The settings keep its address, an optional key, the model and the
context it is loaded with (`summary.*` in `Data/settings.json`); the models are listed by `GET models`. The speech
engine is not in memory by then: its worker ended with the recognition.

`Summarizer` (Core) fits the text to the context: a text that fits is summarized in one request; a longer one is cut by
`TextChunker` (lines, then sentences, also after the stops of Chinese, Japanese, the scripts of India and Arabic, then
words, then whole characters) into parts that fit by the estimate of `TokenBudget` (a letter of a script written in
words counts as 0.4 of a token; a sign of Chinese, Japanese, Korean, Thai or a script of India as a whole token, so
such a text gets smaller parts), every part gives notes,
and the notes are joined into the summary (joined by groups first when they are too long together, at most three
rounds). The instructions come from the language pack (`Summary.Prompt.*`), so the summary is in the language of the
interface. `ReasoningFilter` removes the `<think>…</think>` of thinking models. `OpenAiCompatibleClient` streams the
answer (`stream: true`, server-sent events; a server that answers whole is understood too) and words its failures: a
server that does not answer, a refusal with its code and message, an answer that cannot be read.

The summary is kept with its record (`summaries`, schema version 3: text, model, time) and replaced by a new one; it
goes with the record. The Transcription page offers "Summarize the text" after a recognition and opens the window of
the record when it is done; the window shows the summary under the text, writes it (again) and streams it as it
arrives. The export to Markdown puts the summary before the text.

The settings hold one choice of what writes the summaries and the answers (`ModelSource`, kept as `summary.source`):
off, a light model of Voicer, or a model of the server. The connection to the server (its address, key and models) is a
section of its own that the summaries and the search share. The models of Voicer are Qwen3-4B-Instruct-2507 and
Qwen3-1.7B (Apache-2.0, GGUF Q4_K_M, about a hundred languages); they are weaker than a full model of a server, and the
settings say so. The first one installed runs in `llama-server` of the pinned build (`LlamaChatServer`), like the model
of the search: on 127.0.0.1 only, on a free port, with a random key, one slot with a context of 8192 tokens;
`--reasoning-budget 0` keeps Qwen3-1.7B from reasoning aloud. `ChatModelSource` opens a session for a summary or a
question and holds the server until it ends. Every model of Voicer held in memory is shown in the tab strip on every
page, with the memory it takes and a button that unloads it at once, even while it works: that work fails with a
message that the model was unloaded, and the next request starts it again. A model of Voicer whose source is no longer
chosen is unloaded too.

## Search and questions

The History tab searches the records and answers questions about them (`Core/Search`). When a record is kept, its
fragments are put together into passages of about 600 characters with their moments (`PassageBuilder`): the unit the
search finds, the model reads and the player jumps to (schema version 4: `passages`, records kept before are
indexed by the upgrade).

- **By words**: the FTS5 index `passages_fts` (`unicode61`, diacritics folded, ranked by BM25). A word is made of
  letters, numbers and the marks joined to letters (`categories 'L* N* Co M*'`, schema version 7), so a word of Hindi,
  Bengali or Thai stays whole. `FullTextQuery` turns what the user typed into a safe query: words in quotes form a
  phrase; the other words are looked up by their beginning without the last one or two letters, so other forms match
  (*contracts* finds *contract* and *contracted*); a word with a digit is looked up whole; any word is enough, more of
  them rank higher. Only the characters of words reach the index. Chinese and Japanese are written without spaces, so
  the index takes a whole run of their signs as one word: such a text is found by its beginning only, and better by
  meaning.
- **By meaning**: a model of embeddings on the same server (`POST embeddings`), chosen in the settings next to the
  model of summaries; a multilingual one (bge-m3, multilingual-e5) for speech that is not English. Before a search,
  every passage without a vector of that model gets one, sixteen per request (the indexing is shown); the vectors are
  normalized and kept per model in `embeddings`, so changing the model indexes again without losing the old ones. The
  closest are found by cosine in memory: thousands of passages take milliseconds and no native extension is needed.
  `EmbeddingText` adds the prefixes some families expect (`query:`/`passage:` of e5, `search_query:`/
  `search_document:` of nomic).
  The model can be one of Voicer: bge-m3 (MIT), downloaded in the settings and run by `llama-server` of the same
  pinned build (`LlamaEmbeddingServer`): on 127.0.0.1 only, on a free port, with a random key; started by the first
  search, held by a lease for every request, ended after five minutes without requests, on a stop in the settings and
  with the application. The settings show its state, the memory and the share of the processor of its process.
  The key of a server of Voicer is given in its environment (`LLAMA_API_KEY`), never among its arguments, which every
  user of the computer can read. On Windows every process of llama.cpp is put into a job object that the system ends
  with the application, however it ends; every server is also noted in `Data/Temp/Servers` (`ServerProcessRegistry`),
  so the next start ends a server that a failed run left behind on Linux and macOS.
  The section "Models of the history search" of the settings holds one choice of the source (`ModelSource`, kept as
  `search.source`): off, a model of Voicer, or a model of embeddings of the server; a choice that is not ready (the
  model is not downloaded, llama.cpp is missing, no model of the server is chosen) searches by words and says why.
  Before the first choice the source follows what is installed. When the server is the source, its check in the
  settings asks the chosen model for one vector, so a chat model chosen by mistake is reported there (LM Studio
  answers it with a misleading "No models loaded").
- **Fusion**: both lists are merged by Reciprocal Rank Fusion (k = 60), like the hybrid search of Elasticsearch.
  Without a model of embeddings the search goes by words only.
- **Marks**: a found passage shows the words of the query bold on an accent ground, matched by the same beginnings the
  index looked up (`SearchMarks`), and starts near the first of them when it is far in. Opened from the search, the
  record scrolls to the passage, shows it on the accent ground and plays from its start.
- **Questions** (retrieval-augmented generation, `RecordQuestions`): the best passages that fit into the context are
  given to the model of summaries, numbered with their file, date and time; the instructions of the language pack
  tell it to answer from them only and to cite them as [1], [2]. The answer streams in; its sources are shown below
  it. Nothing found means no request.

A found passage opens its record with the player at the start of the passage. The passages, their index (FTS5
`secure-delete`) and their vectors go with the record and are not left in the file.

Some servers put the whole answer of a model into `reasoning_content` when the model never closes its reasoning;
`OpenAiCompatibleClient` takes it then rather than return nothing.

## Voice generation

The Generation tab speaks a text with a free voice model on this computer, for a narration up to tens of minutes long.
The models (`VoiceModelCatalog`) are the GGUF files the llama.cpp project converts and publishes itself (ggml-org on
Hugging Face), each pinned by size and SHA-256 at a fixed revision of its repository: Qwen3-TTS 1.7B Base (Apache-2.0,
ten languages, the voice of a sample), Chatterbox Turbo (MIT, English, a built-in voice or a sample), Kokoro 82M
(Apache-2.0, English, 28 shipped voices, fast on the processor) and Chatterbox Multilingual (MIT, 23 languages). A model
is two files, its weights and its projector (`mmproj`: the audio codec, the voices, the speaker encoder), downloaded
into `Data/Models/<id>`.

They run in llama.cpp (MIT). The application installs one pinned release of it (`LlamaCppPackage`) into
`Data/Tools/LlamaCpp/<release>`: the Vulkan build on Windows and Linux x64, the Metal build on macOS arm64; the archive
is unpacked aside, every entry checked to stay inside the folder, and put in place whole. A llama.cpp of the system is
not taken: the models need the release they were checked with.

```
text
  └─ SpeechScript: a line is a paragraph, a paragraph is cut between sentences into pieces of up to 250 characters
       ├─ sample (optional): the voice library ── FfmpegVoiceSampleExtractor ── first 30 s, mono, 24 kHz WAV
       └─ for every piece: LlamaTtsSynthesizer ── llama-tts -m … -mm … -p <piece> --output part-N.wav
                     [--tts-lang] [--tts-voice] [--tts-speaker-file] [--device VulkanN | none]
  └─ WaveJoiner: the samples copied as they are, 250 ms of silence between sentences, 650 ms between paragraphs
       ◄─ Data/Temp/Generation/<guid>/<first words>.wav + a fragment per piece with its moments
```

Every piece is spoken by a process of its own, started without a shell: the model is loaded, speaks and leaves memory
with the process, so nothing of it stays after the generation, and a native failure of a video driver ends only that
process; its last log lines word the failure. Cancelling ends the process at once and removes the folder of the
generation. The device is the one of the recognition: the index of a video card among the GPUs of ggml is the
`VulkanN` of llama.cpp; the processor gets `--device none -ngl 0`; on macOS Metal takes its device by itself.

The result plays on the page (the player of the history) and is saved as WAV where the user chooses; it goes into the
history like a recognition, its sound compressed to Opus, marked as a generation. The model, language, voice and
sample of the last generation are remembered (`generation.*` in `Data/settings.json`; the sample by its number in the
library, `generation.sample-id`), so a series of recordings keeps one voice.

The samples live in the voice library, a table of the same database (`voice_samples`, schema version 9,
`SqliteVoiceSampleStore`): a name and a description of one line each (at most 60 and 120 characters,
`VoiceSampleText`), where the sample came from, its length and time, and its sound as FLAC (the first 30 seconds of a
file, mono, 48 kHz, `FfmpegVoiceSampleEncoder`), streamed in and out with `SqliteBlob` and overwritten when deleted.
The window of the library adds a sample from any audio or video file, plays it (`SamplePreview`), edits its name and
description in place (Enter or leaving the field keeps, Escape puts back) and deletes it after a confirmation; the
library keeps its own copy, so a moved or deleted file does not take the sample with it. For a generation
`VoiceLibrary` writes the chosen sample into `Data/Temp/Audio`, `FfmpegVoiceSampleExtractor` prepares it as before, and
the file is removed afterwards. A sample path remembered by a version before the library (`generation.sample`) is
brought into the library once; a path whose file is gone is forgotten.

A sample can also be recorded with a microphone in the window of the library. The sound is taken by the capture
process: the same program started with `--capture --parent <pid>` (`CaptureHost`), without a shell, as the worker is, so
a native failure of an audio interface ends that process, not the window. The window writes commands to its standard
input and reads events from its standard output, one JSON object per line (`CaptureProtocol`): list the sources, open
or close one (its level is reported ten times a second), start a recording in a folder, pause, resume, stop. While
recording, `CaptureSession` writes every open source to a WAV track of its own (mono, 48 kHz, 16-bit,
`WaveTrackWriter`) with the moment of the recording it began at, pauses left out (`RecordingTimeline`); the header of a
track is brought up to date after every piece, so a track stays readable when the process ends abruptly. Microphones
come from the capture devices of OpenAL Soft (`OpenAlMicrophones`), the default one first. The process ends, closing
its tracks, when its input closes or the application ends. The panel of the library records up to 30 seconds into
`Data/Temp/Recordings`, says when the microphone stays silent (a microphone the operating system does not let
applications use gives silence), remembers the microphone (`capture.microphone`), and saves the recording through
`FfmpegVoiceSampleEncoder` like a file.

The Transcription tab records sound through the same process. Its panel lists the microphones and the applications
that play sound, each with a check box and its level; the list is asked for again every two seconds, so an application
that starts playing appears, and a checked one that comes back is opened again. While recording, checking a source adds
a track from that moment and unchecking it closes its track. A track that gets no samples for a while (an application
that is silent) is filled with silence, so it keeps to the time of the recording. The tracks and their manifest
(`manifest.json`, `RecordingStore`) live in `Data/Recordings/<time>-<id>`; after Stop, FFmpeg levels every track
(`dynaudnorm`), places it at its moment (`adelay`) and sums them (`amix … normalize=0`) into a FLAC file named after the
time the recording began (`FfmpegRecordingMixer`, `RecordingMixdown`), which becomes the source of the tab. The recording
stays until its record enters the history with its sound (the manifest is marked then); a source that is a recording not
in the history yet asks before another source replaces it. The first window over the data folder offers to restore a
recording left unfinished (mixing the tracks a failure left; a track cut short gets the length its WAV file holds). One
recording runs at a time in the window (`RecordingGate`); a recording longer than a minute is dropped only after a
question.

The sound of an application alone is taken on Windows 10 2004 and later by the loopback of a process (WASAPI,
`ActivateAudioInterfaceAsync` with `PROCESS_LOOPBACK_MODE_INCLUDE_TARGET_PROCESS_TREE`, `WasapiApplications`): the
applications are the processes with an audio session of an active output device, each counted as the application that
started it (`ApplicationGrouping`: the WebView2 of Teams counts as Teams), and identified by the name of its program,
which is remembered (`capture.sources`). On Linux, `pactl -f json list sink-inputs` lists the streams applications play
and `parec --monitor-stream` records the stream of the chosen one, both started without a shell (`PulseApplications`);
when its stream ends, the next stream of the same application is followed. On macOS and older Windows only the
microphones are offered. An application inside a browser cannot be told apart from the rest of the browser.

A voice of a record with kept sound becomes a sample of the voice library from the window of the record: its fragments
are taken longest first, none shorter than a second, up to 30 seconds (`SampleSegments`), cut out of the kept sound and
joined by FFmpeg (`FfmpegVoiceSampleCutter`), listened to, named (the name of the voice is offered) and saved as a sample
from the history.

## Data folder

`AppPaths` chooses the data folder: `--data <folder>`; otherwise `Data` next to the `voicer.portable` marker of a
package; otherwise `Data` next to the program; and when that folder is not writable (Program Files, `/opt`), the
profile of the user (`%LOCALAPPDATA%\Voicer\Data`, `~/.local/share/Voicer/Data`).

The first window over a data folder holds its lock file, `Data/voicer.lock` (`DataFolderLock`); only that window clears
what earlier runs left in `Data/Temp`, so a second window does not delete the sound files the first one works with.
The settings file is replaced atomically on every change; a file that cannot be read at the moment (another program
holds it) is not written over, so one change never wipes the other settings.

A failure of the window that nothing expected does not end the application: `App` catches it on the dispatcher, writes
it to `Data/errors.log` (`ErrorLog`: the moment, the type, the message and the stack; the file starts again past
1 MB) and shows a notice with the path of the log, one at a time.

## Resources

While a recognition or a generation runs, its progress card shows quietly, to the right of the stage, what it takes from
the computer: the share of all cores of the processor, the memory (working set) and the memory of the video card; once
it ended, the notice of the result keeps the most memory it held and the processor on average. The launchers register
the processes of the work (`ProcessTracker`: the worker of a recognition, every llama-tts of a generation), and the
window reads them every second away from the interface thread (`ResourceMeter`). The memory of the video card comes from
the system (`Voicer.Diagnostics`): the "GPU Process Memory" counters of Windows (the dedicated memory, or the shared one
of a card built into the processor) and the DRM statistics in `/proc/<pid>/fdinfo` on Linux (AMD, Intel; the proprietary
driver of NVIDIA gives none); macOS shares one memory. Less than 16 MB is not shown: that is the buffers of the driver,
not a model. The figures are approximate. The models of the summaries and of the search keep showing theirs in the tab
strip.

## Updates

Voicer asks its project page whether a newer version is out: when the window opens, then once a day while it runs, an
hour after a failed check, or at once with **Check for updates** in the settings (`UpdateViewModel`; the main window
asks it on every tick of its timer whether it is time). `ReleaseFeed` (Downloads) reads `updates.json` of the page over
HTTPS, refusing another address and a file over 64 KB; `ReleaseVersions` (Core) compares the version of the release of
this system with the version of the program, three numbers at most. A newer version is a link in the tab strip,
**Update available 1.2.3**, its text flowing in the colours of the logo, and the settings say it in red with a
**Download** button in the same colours; the latest version is said in green. Nothing is downloaded or installed by the
application: the link opens the page with `?download=<system>.<field>` (`ProjectSite.DownloadPage`), and the page
downloads that file of the latest release at once. The package is the one the program was installed from
(`ReleasePackage`): the installer of Windows when its uninstaller lies next to the program, otherwise the portable
`.zip`; the `.deb` for a program in `/opt/voicer`, otherwise the archive; the build of a Mac for its processor.

The automatic check can be turned off in the settings (**Check automatically**, kept as `updates.auto` in
`Data/settings.json`); the check from the settings works either way.

## Interface

One dark theme: the palette of RCynQ with more light: the accent glows around the primary buttons, the selected tab,
progress bars and a file dragged over the drop area. The language is chosen on the first start from the language of
the system and remembered; switching it re-words every screen at once (`LocalizationSource`, `LocalizedViewModel`).
The menus of the text fields and of the selectable texts are those of Voicer, worded in the chosen language: the menus
of the theme are written in English only.
A click outside a text field takes the focus away from it (`FocusRelease`), so the caret does not stay there and the
field keeps what was typed, as when it is left.
