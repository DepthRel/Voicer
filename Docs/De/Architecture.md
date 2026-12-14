# Architektur von Voicer

[English](../En/Architecture.md) · **Deutsch** · [Español](../Es/Architecture.md) · [Français](../Fr/Architecture.md) · [Português](../Pt/Architecture.md) · [Русский](../Ru/Architecture.md)

Voicer verwandelt die Sprache von Audio- und Videodateien in Text und einen Text in Sprache, auf dem Computer des
Benutzers. Die Tabs sind Transkription, Sprachausgabe, Verlauf und Einstellungen.

## Projekte

| Projekt | Zuständig für |
|---|---|
| `Sources/Core/Voicer.Localization` | Sprachpakete (`Languages/<code>.json`), `ILocalizer`, `LocalizedError` |
| `Sources/Core/Voicer.Core` | die Datenordner (`AppPaths`), den Modellkatalog und seinen Speicher, Rechengeräte, Transkripte und ihren Markdown-Export, den Verlauf der Erkennungen (`ITranscriptHistory`), Medienformate, das Protokoll des Workers |
| `Sources/Infrastructure/Voicer.Downloads` | Downloads über HTTPS, die nach einer Unterbrechung fortgesetzt und nach Größe und SHA-256 geprüft werden; der Installer der Modelle; das Lesen der neuesten Version von der Projektseite (`ReleaseFeed`) |
| `Sources/Infrastructure/Voicer.Media` | FFmpeg: finden, den festgelegten Build unter Windows installieren, den Ton jeder Datei als WAV 16 kHz mono extrahieren, ihn für den Verlauf nach Opus komprimieren, einen gespeicherten Ton für den Player dekodieren |
| `Sources/Infrastructure/Voicer.Storage` | die Datenbank des Datenordners (SQLite, `Data/voicer.db`): der Verlauf der Erkennungen und ihr Ton, die Stimmenbibliothek |
| `Sources/Infrastructure/Voicer.LanguageModels` | der Client für Server von Sprachmodellen mit OpenAI-kompatibler API (LM Studio, Ollama, llama.cpp, Jan): die Liste der Modelle, gestreamte Antworten |
| `Sources/Infrastructure/Voicer.Audio` | der Player eines gespeicherten Tons: `AudioPlayer` über dem FFmpeg-Decoder und dem Tongerät (OpenAL Soft); die Aufnahme: `CaptureHost`, `CaptureSession`, `OpenAlMicrophones` |
| `Sources/Infrastructure/Voicer.Diagnostics` | was ein Prozess dem Computer abverlangt, über das hinaus, was .NET sagt: den Speicher der Grafikkarte aus den Leistungsindikatoren von Windows (pdh.dll) und den DRM-Statistiken von Linux |
| `Sources/Speech/Voicer.Speech.Whisper` | Whisper über Whisper.net: die Liste der Geräte, die Erkennung, der Host des Workers |
| `Sources/Speech/Voicer.Speech.Speakers` | die Unterscheidung der Sprecher mit sherpa-onnx (`SherpaSpeakerDetector`), auf dem Prozessor, im Worker-Prozess |
| `Sources/Speech/Voicer.Speech.Llama` | Text zu Sprache mit llama.cpp: sein festgelegter Build und dessen Installation, die Argumente von llama-tts und der Synthesizer, der es für jedes Textstück startet; die llama-server der Modelle von Voicer (`LlamaModelServer`): der Suche nach Bedeutung (`LlamaEmbeddingServer`) und der Zusammenfassungen (`LlamaChatServer`), ihr Zustand und ihr Beenden |
| `Sources/Apps/Voicer.UI` | die Avalonia-Anwendung (MVVM mit CommunityToolkit.Mvvm); dasselbe Programm ist der Worker |
| `Sources/Apps/Voicer.Pages` | die Projektseite: statische Dateien, die GitHub Pages veröffentlicht |

Abhängigkeiten zeigen nach innen: Der Kern kennt weder UI noch Netzwerk noch Engine.

## Eine Erkennung

```
Datei (mp3, mp4, mkv, …)
  └─ FfmpegAudioExtractor ── ffmpeg ──► Data/Temp/<guid>.wav (16 kHz, mono, 16 Bit)
       └─ ProcessWorkerClient ── Voicer.UI --worker --parent <pid> transcribe --model … --audio … --device <n>
            │                       [--vad …] [--segmentation … --embedding … --speakers <n>]
            └─ WorkerHost ─ WhisperSpeechEngine (Whisper.net, whisper.cpp; SherpaSpeakerDetector)
                 stdout: ein JSON-Objekt pro Zeile: FindingSpeakers…, ModelLoaded, Progress, Segment…, Done | Error
       ◄─ Transcript (Segmente, erkannte Sprache) ── das WAV wird gelöscht
```

`TranscriptionRunner` steuert die Schritte; `TranscriptionViewModel` zeigt die Phase und ihren Fortschritt, legt den
Text im Verlauf ab und öffnet ihn im Fenster des Eintrags, das ihn aus der Datenbank zurückliest und nach Markdown
exportiert (`MarkdownTranscriptWriter`).

`WhisperSpeechEngine` dekodiert jedes 30-Sekunden-Fenster des Tons für sich (`n_max_text_ctx = 0`). Standardmäßig gibt
whisper.cpp jedem Fenster den Text der vorigen als Prompt, und `no_context` leert diesen Text nur vor dem ersten
Fenster: Ein Satz, den das Modell einmal wiederholt oder über Stille erfunden hat, kehrt dann in jedem folgenden
Fenster bis zum Ende einer langen Datei zurück und verdrängt die echte Sprache. Die Fenster werden mit Beam Search der
Breite 5 dekodiert, wie es `whisper-cli` tut, mit dem Rückfall auf eine höhere Temperatur (Schritt 0,2) für ein
Fenster, das repetitiv (Entropie unter 2,4) oder unsicher (mittlere Log-Wahrscheinlichkeit unter -1) ausfällt.
`RepetitionGuard` lässt ein Stück aus drei oder mehr Wörtern weg, das eines der letzten drei Stücke Wort für Wort
wiederholt.

Vor dem Modell findet ein Sprachdetektor, wo jemand spricht: Silero VAD 6.2.0 im ggml-Format (`SpeechDetectorModel`, 0,9
MB, festgelegt wie jeder Download, abgelegt in `Data/Models/silero-vad`), von whisper.cpp auf dem Prozessor ausgeführt.
`SpeechMap` verbindet die Sprachabschnitte mit Pausen von 0,3 s, das Modell erkennt nur sie, und die Zeiten jedes Stücks
werden in die der Datei zurückgerechnet. Stille, Musik und Geräusche erreichen das Modell nie, sodass es für sie nichts
erfindet (Whisper schreibt „Thank you.“ über Stille), und eine lange Pause kostet keine Zeit. Eine Datei ohne Sprache
ergibt einen leeren Text. Der Detektor kommt mit dem ersten Whisper-Modell und kann in den Einstellungen auch einzeln
heruntergeladen werden; die Erkennung selbst lädt ihn nie herunter. Ohne ihn wird der ganze Ton erkannt, und die Seite
sagt das vorher, mit einem Weg in die Einstellungen (`SpeechDetectorSource`).

## Sprecher

Mit **Sprecher unterscheiden** auf dem Tab Transkription wird der Text nach Sprechern geschrieben: `[Stimme 1]: Sind Sie
sicher?`, `[Stimme 2]: Absolut!`. Der Worker findet die Redebeiträge der Stimmen im ganzen ursprünglichen Ton, bevor das
Modell geladen wird (`SherpaSpeakerDetector`, sherpa-onnx 2.0.4 mit seiner ONNX Runtime, auf dem Prozessor, damit die
Grafikkarte für Whisper bleibt): pyannote segmentation 3.0 von sherpa-onnx findet die Redebeiträge, wo gesprochen wird
und wo die Stimme wechselt (sein Fenster rückt um die Hälfte seiner Länge vor, `WindowShiftRatio`, ein Fünftel der
Arbeit seines Standards); das ERes2Net-Modell von 3D-Speaker (trainiert auf VoxCeleb, Sprecher vieler Sprachen) gibt
jedem Beitrag, einem langen in Fenstern von 10 s, einen Abdruck seiner Stimme; und `SpeakerClustering` (Core) gruppiert
die Abdrücke. Die Gruppierung von sherpa-onnx wird nicht verwendet: Sie vereint zwei Gruppen nur, wenn alle ihre
Abdrücke nah sind (vollständige Verknüpfung), daher zerfiel auf einer langen Aufnahme mit Rauschen eine Stimme in
Dutzende (139 Stimmen in einer einstündigen Verteidigung einer Dissertation mit etwa sechs Sprechern).
`SpeakerClustering` beginnt mit den Abdrücken von Abschnitten ab 2 s und vereint die nächsten Gruppen, solange ihre
Abdrücke im Mittel, Paar für Paar, einen Kosinus von mindestens 0,4 haben (mittlere Verknüpfung; in den Beispielen lagen
Abdrücke einer Stimme in der Mitte bei 0,7, zweier Stimmen bei 0,1; der Kosinus der Mittel taugt nicht, denn das Mittel
einer großen Gruppe mehrerer Stimmen rückt zum Klang des Raums, den alle Stimmen teilen); dann geht jeder Abdruck zum
nächsten Mittel, die Mittel werden über alle Abdrücke neu gebildet und nahe Stimmen vereint, bis sich nichts mehr
ändert; ein kurzer Abdruck, der keiner Stimme nah ist, nimmt die Stimme seiner zeitlichen Nachbarn. Ohne vom Nutzer
gewählte Anzahl werden höchstens 10 Stimmen gefunden, und eine Stimme mit weniger als 1 % der Sprache (mindestens 2 s)
geht in der nächsten auf; eine gewählte Anzahl (2 bis 10) bleibt, wie sie ist. Beide Modelle sind festgelegt
(`SpeechDetectorModel.SpeakerSegmentation`, `SpeakerEmbedding`; 6 und 26 MB, `Data/Models/speakers`) und werden nur in
den Einstellungen heruntergeladen (`SpeakerModelSource`): Wer die Stimmen ohne sie einschaltet, kommt in die
Einstellungen an ihre Stelle, und eine Erkennung, die ohne sie nach den Stimmen fragt, hält an und führt dorthin.
sherpa-onnx nimmt Pfade als schmale Zeichenketten, daher geht unter Windows ein Pfad außerhalb von ASCII in seiner
kurzen 8.3-Form (`NativePaths`). Die Suche meldet ihren Fortschritt (`FindingSpeakers`); auf dem Prozessor des
Entwicklungsrechners braucht eine Stunde Ton etwa drei Minuten.

Danach gibt Whisper die Zeitpunkte jedes Tokens, und `SpeakerAssigner` (Core) gibt jedem Satz seine Stimme: die Stimme,
die in der Mitte jedes Tokens spricht, in einer Pause die nächstgelegene; ein Satz, in dem die Stimme wechselt, wird
dort geteilt, wo ein Wort beginnt, und ein Stück kürzer als 0,3 s schließt sich seinem Nachbarn an. Ein Satz ohne
Zeitpunkte der Tokens bekommt die Stimme, die am längsten über ihm spricht. Die Stimmen werden in der Reihenfolge
nummeriert, in der sie zuerst sprechen, und die Seite nennt sie „Stimme 1“, „Stimme 2“ in der Sprache der Oberfläche
(`Speaker.Default`). `TranscriptLayout` schreibt einen Absatz pro Redebeitrag unter dem Namen, `[Name]: Satz`, die
weiteren Sätze des Beitrags in eigenen Zeilen; der Name gehört zu keinem Satz, daher berühren ihn weder die Markierungen
des Players noch die Korrekturen noch die Suche, und zwei gleich benannte Stimmen werden ein Sprecher. Der
Markdown-Export schreibt `**Name:** Text`.

## Warum ein Worker-Prozess

whisper.cpp läuft in nativem Code, auf den Treibern der Grafikkarte. Ein Treiber, der versagt (auf dem
Entwicklungsrechner stürzt eine integrierte AMD-GPU beim Laden eines Modells in Vulkan ab), beendet den ganzen Prozess.
Darum läuft die Engine nie im Fenster: Das Programm startet sich für jeden Befehl selbst mit `--worker`, liest dessen
JSON-Zeilen und macht aus einem Versagen eine Meldung (`WorkerSession`). Der Worker folgt der mit `--parent`
übergebenen Prozess-Id und endet, wenn die Anwendung endet. Das Abbrechen einer Erkennung beendet den Worker sofort.

## Geräte

`GgmlDeviceProbe` fragt die ggml-Bibliothek der Laufzeit, die Whisper.net geladen hat (`ggml_backend_dev_*`), nach
ihren Geräten mit deren freiem und gesamtem Speicher. whisper.cpp nummeriert die Grafikkarten (diskrete und
integrierte) in der Reihenfolge dieses Registers, sodass der gezeigte Index genau das `GpuDevice` ist, das die Engine
nimmt; der Prozessor ist `-1`. Die Laufzeiten sind die CPU-Laufzeit (mit Metal auf Apple Silicon) und Vulkan (Windows
und Linux, jede Grafikkarte). Vorausgewählt wird eine diskrete Karte, dann eine integrierte, dann der Prozessor. Kann
der Worker die Geräte nicht auflisten, wird der Prozessor allein angeboten.

## Modelle und Werkzeuge

Der Katalog (`SpeechModelCatalog`) enthält die bewährten mehrsprachigen Whisper-Modelle in den ggml-Dateien von
whisper.cpp, vom schwersten zum leichtesten: large-v3, large-v3-turbo, medium und small (tiny und base verlieren zu
viel Genauigkeit). Jedes Modell kommt in den Quantisierungen, die whisper.cpp dafür veröffentlicht
(`ModelQuantization`): F16 (volle Genauigkeit), Q8 und Q5; large-v3 hat kein Q8. Jede Datei ist nach Größe und
SHA-256 festgelegt. Die Einstellungen zeigen eine Karte pro Modell mit einer Auswahl der Quantisierung; eine Datei wird
in den Ordner ihrer Familie heruntergeladen, `Data/Models/<family>`, sodass mehrere Quantisierungen eines Modells
nebeneinander liegen, und die Erkennung listet jede heruntergeladene Datei als `<Name> <Quantisierung>`. Der
empfangene Teil wartet in `<file>.part`, sodass ein unterbrochener Download fortgesetzt wird, und die Datei wird erst
verwendet, wenn ihre Prüfsumme stimmt. FFmpeg wird unter Windows genauso installiert (der Gyan-Build 9.0.2 essentials
nach `Data/Tools/FFmpeg`); ohne ihn, und unter Linux und macOS, wird das FFmpeg des Systems verwendet, gefunden über
`PATH` und an den üblichen Orten der Paketverwaltungen.

Die Einstellungen halten die Modelle aus dem Weg: Eine Zeile pro Katalog sagt, wie viele Modelle heruntergeladen sind,
und ihr Knopf öffnet ein Fenster mit einer Karte pro Modell (`ModelCatalogViewModel`, `ModelsWindow`). Ein
heruntergeladenes Modell hat eine beleuchtete Karte mit der Markierung „heruntergeladen“; ein Modell, das allein auf
dem Prozessor gut läuft (Whisper Small, Kokoro), trägt das als Vorteil. Die Sprachmodelle und llama.cpp sind unter
[Sprachausgabe](#sprachausgabe) beschrieben.

Nichts wird hinter dem Rücken des Nutzers heruntergeladen: Jedes Modell und jedes Werkzeug wird in den Einstellungen
heruntergeladen, wenn der Nutzer es verlangt. Die Einstellungen markieren, was noch nicht heruntergeladen ist (Warnfarbe
und Zeichen), und eine Seite, der etwas fehlt, sagt es, bevor der Nutzer es versucht, mit einem Knopf, der die
Einstellungen an dieser Stelle öffnet und sie kurz hervorhebt (`SettingsSection`, `MainViewModel.ShowSettings`). Ebenso
führen die Fehler der Erkennung und der Sprachausgabe und eine Frage an den Verlauf ohne Modell der Zusammenfassungen
dorthin.

## Verlauf

Jeder erkannte Text kommt in die SQLite-Datenbank des Datenordners, `Data/voicer.db` (`SqliteTranscriptHistory` über
Microsoft.Data.Sqlite): eine Zeile von `records` pro Erkennung (Datei, Modell, Gerät, Sprache, Zeit mit ihrem
UTC-Versatz, Dauer, der Anfang des Textes) und ihre Fragmente in `segments`. Die Schema-Version steht in
`PRAGMA user_version`; eine Datei einer neueren Version wird abgelehnt. Die Einträge werden ohne Wiederverwendung
nummeriert (`AUTOINCREMENT`, Schema-Version 7), sodass eine Seite, die noch die Nummer eines gelöschten Eintrags hält,
nie einen anderen öffnet oder ändert. Ein Eintrag weiß, wie er entstand (`kind`,
Schema-Version 5): eine Erkennung oder eine erzeugte Sprache; der Tab Verlauf kennzeichnet jeden Eintrag so und listet
sie, die neuesten zuerst; ein Eintrag öffnet sich in seinem Fenster, aus der Datenbank gelesen, und kann nach einer
Bestätigung gelöscht werden. Eine Löschung ist physisch: `secure_delete` überschreibt die gelöschten Zeilen und
`auto_vacuum = INCREMENTAL` gibt die frei gewordenen Seiten an das Dateisystem zurück, sodass der Text nicht mehr in
der Datei steht. Der Speicher formuliert seine Fehler als `IOException` mit einem lokalisierten Text; die Seiten zeigen
sie.

Ein Fragment behält seine Stimme (`segments.speaker`, leer ohne Stimmen) und ein Eintrag die Namen seiner Stimmen
(`speakers`, Schemaversion 8). Das Fenster eines Eintrags listet die Stimmen mit je einem Feld: ein neuer Name, auf eine
Zeile von höchstens 60 Zeichen gebracht (`SpeakerNames`), wird mit Enter oder beim Verlassen des Feldes gespeichert,
und der Text, der Export, die Zusammenfassung und der Anfang des Textes in der Liste zeigen ihn sofort; Escape stellt
den gespeicherten Namen wieder her (`InlineEdit`).

Nach einer Erkennung komprimiert `RecordKeeper` die erste Tonspur der Datei mit FFmpeg nach Opus (mono, 48 kHz,
32 kbit/s, etwa 14 MB pro Stunde, `Data/Temp/Audio`) und legt sie in einer Transaktion mit dem Text ab: die Tabelle
`audio` (Schema-Version 2), mit `SqliteBlob` hinein- und herausgestreamt, nie ganz im Speicher. Ein Ton, der sich nicht
komprimieren lässt (etwa ohne `libopus` im FFmpeg des Systems), lässt den Text ohne ihn gespeichert und einen Hinweis
auf der Seite. Die Länge eines Eintrags mit Ton ist die Länge des Tons.

Das Fenster eines Eintrags hat oben den Player, darunter den Text. `RecordViewer` schreibt den Ton in eine temporäre
Datei, solange das Fenster offen ist. `AudioPlayer` startet FFmpeg (`FfmpegPcmDecoder`) ab dem gewählten Moment im
gewählten Tempo (der Filter `atempo` behält die Tonhöhe der Stimme; von halb so schnell bis doppelt so schnell) und
gibt seine rohen Samples (16 Bit mono 48 kHz) an OpenAL Soft (`OpenAlOutput`: eine Quelle mit vier Puffern zu
100 ms); seine wenigen Funktionen bindet `OpenAlNative`, die native Bibliothek kommt aus dem Paket
`Silk.NET.OpenAL.Soft.Native`. Ein Sprung oder ein neues Tempo startet einen neuen Lauf des Decoders; die Position ist
der Start des Laufs plus das, was das Gerät abgespielt hat, mal dem Tempo. Die Knöpfe springen zehn Sekunden zurück und
vor; der Schieberegler wird bei der nächsten Aktualisierung des Fensters angewandt (fünfmal pro Sekunde), sodass das
Ziehen nicht für jedes Pixel FFmpeg startet.

Während der Ton läuft, ist der gerade gesprochene Satz im Text wie bei einem Teleprompter markiert: dunkler Text auf einem
warmen Marker, anders als das Blau einer Auswahl, der schon gesprochene Text leicht gedämpft, die Schriftstärke bleibt, damit die Zeilen nie neu umbrechen
(`TextMarks`); er bleibt im Blick (`TranscriptLayout`; das Fenster folgt dem Player fünfmal pro Sekunde und scrollt nur,
wenn der Satz aus dem Blick gerät). **Synchronisieren** im Player markiert den Satz seiner Stelle, auch bevor der Ton
lief, und setzt ihn in die Mitte des Textes (`PrompterScroll.Center`); von dort folgt der Text dem Ton wieder. Auch das
Menü des Textes beginnt mit **Synchronisieren**: Es spult den Ton zum angeklickten Wort oder zum Anfang einer Auswahl und
bringt den Text dorthin; eine Aufnahme kennt die Zeiten ihrer Sätze, nicht ihrer Wörter, daher ergibt sich die Stelle
eines Wortes aus seinem Anteil am Satz (`TranscriptLayout.MomentAt`).
Im Fenster einer Aufnahme spielt oder pausiert die Leertaste den Ton, und die Pfeiltasten springen zehn Sekunden zurück
und vor (`PlayerKeys`); während ein Text getippt oder korrigiert wird oder eine Liste offen ist, tun die Tasten das
Übliche.
Die
Stimmen einer Aufnahme sind eine Karte mit Pillen unter dem Player, höchstens zwei Zeilen, die scrollen, sodass der Text
seinen Platz behält, wie viele Stimmen es auch gibt. Der Text einer Erkennung lässt sich über das Menü des Textes
korrigieren: ein Wort oder eine Auswahl, neu geschrieben oder gelöscht, der Ton pausiert dabei. Die erkannten Fragmente
in `segments` ändern sich nie: Eine Korrektur ist eine Zeile von `corrections` (Schemaversion 6: der Satz, Stelle und
Länge in seinem getrimmten Text, das erkannte Stück, der Ersatz, die Zeit), die über ihnen liegt
(`TranscriptCorrections`, Core). Eine Korrektur über einer anderen vereinigt sich mit ihr, sodass das erkannte Stück der
Text von Whisper bleibt; wird es zurückgesetzt, verschwindet die Korrektur, und eine Zeile, die nicht mehr zum Text
passt, wird ausgelassen. Eine korrigierte Stelle ist unterstrichen und zeigt, was dort erkannt wurde; das Menü setzt sie
zurück. Das Speichern der Korrekturen schreibt die Passagen der Aufnahme und den Textanfang in der Liste in derselben
Transaktion neu; die Vektoren der neuen Passagen berechnet die nächste Suche. Der Export, eine neue Zusammenfassung und
die Fragen verwenden den korrigierten Text; eine generierte Sprache ist das Gesprochene und wird nicht korrigiert.

## Zusammenfassungen

Eine Zusammenfassung schreibt ein Sprachmodell auf einem Server, den der Benutzer betreibt: LM Studio, Ollama,
llama.cpp (`llama-server`), Jan oder ein anderer mit der OpenAI-kompatiblen API. Die Einstellungen speichern seine
Adresse, einen optionalen Schlüssel, das Modell und den Kontext, mit dem es geladen ist (`summary.*` in
`Data/settings.json`); die Modelle werden mit `GET models` aufgelistet. Die Sprach-Engine ist dann nicht mehr im
Speicher: Ihr Worker endete mit der Erkennung.

`Summarizer` (Core) passt den Text an den Kontext an: Ein Text, der passt, wird in einer Anfrage zusammengefasst; ein
längerer wird von `TextChunker` (Zeilen, dann Sätze, auch nach den Satzzeichen des Chinesischen, Japanischen, der
Schriften Indiens und des Arabischen, dann Wörter, dann ganze Zeichen) in Teile geschnitten, die nach der Schätzung von
`TokenBudget` passen (ein Buchstabe einer in Wörtern geschriebenen Schrift zählt als 0,4 Token; ein Zeichen des
Chinesischen, Japanischen, Koreanischen, Thailändischen oder einer Schrift Indiens als ganzes Token, sodass ein solcher
Text kleinere Teile bekommt); jeder Teil liefert Notizen, und die Notizen werden zur Zusammenfassung verbunden (erst gruppenweise, wenn sie zusammen
zu lang sind, höchstens drei Runden). Die Anweisungen kommen aus dem Sprachpaket (`Summary.Prompt.*`), sodass die
Zusammenfassung in der Sprache der Oberfläche ist. `ReasoningFilter` entfernt das `<think>…</think>` denkender
Modelle. `OpenAiCompatibleClient` streamt die Antwort (`stream: true`, Server-Sent Events; ein Server, der am Stück
antwortet, wird auch verstanden) und formuliert seine Fehler: ein Server, der nicht antwortet, eine Ablehnung mit ihrem
Code und ihrer Meldung, eine Antwort, die nicht lesbar ist.

Die Zusammenfassung wird mit ihrem Eintrag gespeichert (`summaries`, Schema-Version 3: Text, Modell, Zeit) und durch
eine neue ersetzt; sie geht mit dem Eintrag. Die Seite Transkription bietet nach einer Erkennung „Text
zusammenfassen“ an und öffnet das Fenster des Eintrags, wenn sie fertig ist; das Fenster zeigt die Zusammenfassung
unter dem Text, schreibt sie (erneut) und streamt sie, während sie eintrifft. Der Export nach Markdown stellt die
Zusammenfassung vor den Text.

Die Einstellungen enthalten eine einzige Wahl dessen, was die Zusammenfassungen und die Antworten schreibt
(`ModelSource`, gespeichert als `summary.source`): aus, ein leichtes Modell von Voicer oder ein Modell des Servers. Die
Verbindung zum Server (Adresse, Schlüssel und Modelle) ist ein eigener Abschnitt, den die Zusammenfassungen und die
Suche teilen. Die Modelle von Voicer sind Qwen3-4B-Instruct-2507 und Qwen3-1.7B (Apache-2.0, GGUF Q4_K_M, etwa hundert
Sprachen); sie sind schwächer als ein vollwertiges Modell eines Servers, und die Einstellungen sagen das. Das erste
installierte läuft in `llama-server` des festgelegten Builds (`LlamaChatServer`), wie das Modell der Suche: nur auf
127.0.0.1, auf einem freien Port, mit einem zufälligen Schlüssel, ein Slot mit einem Kontext von 8192 Token;
`--reasoning-budget 0` hält Qwen3-1.7B davon ab, laut nachzudenken. `ChatModelSource` öffnet eine Sitzung für eine
Zusammenfassung oder eine Frage und hält den Server, bis sie endet. Jedes Modell von Voicer im Speicher wird auf jeder
Seite in der Tableiste gezeigt, mit dem Speicher, den es belegt, und einer Schaltfläche, die es sofort entlädt, auch
während es arbeitet: Diese Arbeit scheitert mit der Meldung, dass das Modell entladen wurde, und die nächste Anfrage
startet es wieder. Ein Modell von Voicer, dessen Quelle nicht mehr gewählt ist, wird ebenfalls entladen.

## Suche und Fragen

Der Tab Verlauf durchsucht die Einträge und beantwortet Fragen dazu (`Core/Search`). Wenn ein Eintrag gespeichert
wird, werden seine Fragmente zu Abschnitten von etwa 600 Zeichen mit ihren Momenten zusammengesetzt
(`PassageBuilder`): die Einheit, die die Suche findet, das Modell liest und zu der der Player springt (Schema-Version 4:
`passages`, vorher gespeicherte Einträge werden beim Upgrade indiziert).

- **Nach Wörtern**: der FTS5-Index `passages_fts` (`unicode61`, Diakritika gefaltet, nach BM25 sortiert). Ein Wort
  besteht aus Buchstaben, Zahlen und den mit Buchstaben verbundenen Zeichen (`categories 'L* N* Co M*'`,
  Schema-Version 7), sodass ein Wort auf Hindi, Bengalisch oder Thai ganz bleibt. `FullTextQuery` macht aus dem, was
  der Benutzer getippt hat, eine sichere Abfrage: Wörter in Anführungszeichen bilden eine Wendung; die anderen Wörter
  werden nach ihrem Anfang ohne die letzten ein oder zwei Buchstaben gesucht, sodass andere Formen passen (*contracts*
  findet *contract* und *contracted*); ein Wort mit einer Ziffer wird ganz gesucht; ein beliebiges Wort genügt, mehr
  davon stehen höher. Nur die Zeichen von Wörtern erreichen den Index. Chinesisch und Japanisch werden ohne Leerzeichen
  geschrieben, daher nimmt der Index eine ganze Folge ihrer Zeichen als ein Wort: Ein solcher Text wird nur über seinen
  Anfang gefunden, besser über die Bedeutung.
- **Nach Bedeutung**: ein Embedding-Modell auf demselben Server (`POST embeddings`), in den Einstellungen neben dem
  Modell der Zusammenfassungen gewählt; ein mehrsprachiges (bge-m3, multilingual-e5) für nicht englische Sprache. Vor
  einer Suche bekommt jeder Abschnitt ohne Vektor dieses Modells einen, sechzehn pro Anfrage (die Indizierung wird
  angezeigt); die Vektoren werden normiert und pro Modell in `embeddings` gespeichert, sodass ein Wechsel des Modells
  neu indiziert, ohne die alten zu verlieren. Die nächsten werden per Kosinus im Speicher gefunden: Tausende Abschnitte
  brauchen Millisekunden, und keine native Erweiterung ist nötig. `EmbeddingText` fügt die Präfixe hinzu, die manche
  Familien erwarten (`query:`/`passage:` von e5, `search_query:`/`search_document:` von nomic).
  Das Modell kann eines von Voicer sein: bge-m3 (MIT), in den Einstellungen heruntergeladen und von `llama-server` desselben
  festgelegten Builds ausgeführt (`LlamaEmbeddingServer`): nur auf 127.0.0.1, auf einem freien Port, mit einem
  zufälligen Schlüssel; von der ersten Suche gestartet, für jede Anfrage gehalten, nach fünf Minuten ohne Anfragen, beim
  Beenden in den Einstellungen und mit der Anwendung beendet. Die Einstellungen zeigen seinen Zustand, den Speicher und
  den Prozessoranteil seines Prozesses.
  Der Schlüssel eines Servers von Voicer wird in seiner Umgebung übergeben (`LLAMA_API_KEY`), nie unter seinen
  Argumenten, die jeder Benutzer des Computers lesen kann. Unter Windows kommt jeder Prozess von llama.cpp in ein
  Job-Objekt, das das System mit der Anwendung beendet, wie auch immer sie endet; jeder Server wird außerdem in
  `Data/Temp/Servers` notiert (`ServerProcessRegistry`), sodass der nächste Start unter Linux und macOS einen Server
  beendet, den ein abgestürzter Lauf zurückließ.
  Der Abschnitt „Modelle der Verlaufssuche“ der Einstellungen enthält eine einzige Wahl der Quelle (`ModelSource`,
  gespeichert als `search.source`): aus, ein Modell von Voicer oder ein Embedding-Modell des Servers; eine Wahl, die
  noch nicht bereit ist (Modell nicht heruntergeladen, llama.cpp fehlt, kein Modell des Servers gewählt), sucht nach
  Wörtern und sagt, warum. Vor der ersten Wahl folgt die Quelle dem Installierten. Ist der Server die Quelle, fragt
  seine Prüfung in den Einstellungen das gewählte Modell nach einem Vektor, sodass ein versehentlich gewähltes
  Chat-Modell dort gemeldet wird (LM Studio antwortet darauf mit einem irreführenden „No models loaded“).
- **Fusion**: Beide Listen werden per Reciprocal Rank Fusion (k = 60) zusammengeführt, wie bei der hybriden Suche von
  Elasticsearch. Ohne Embedding-Modell sucht die Suche nur nach Wörtern.
- **Markierungen**: Ein gefundener Abschnitt zeigt die Wörter der Anfrage fett auf Akzentgrund, erkannt an denselben
  Anfängen, die der Index gesucht hat (`SearchMarks`), und beginnt nahe dem ersten, wenn es weit hinten steht. Aus der
  Suche geöffnet, scrollt die Aufnahme zum Abschnitt, zeigt ihn auf Akzentgrund und spielt ab seinem Anfang.
- **Fragen** (Retrieval-Augmented Generation, `RecordQuestions`): Die besten Abschnitte, die in den Kontext passen,
  gehen an das Modell der Zusammenfassungen, nummeriert mit ihrer Datei, ihrem Datum und ihrer Zeit; die Anweisungen
  des Sprachpakets sagen ihm, nur daraus zu antworten und sie als [1], [2] zu zitieren. Die Antwort wird gestreamt;
  ihre Quellen stehen darunter. Nichts gefunden heißt keine Anfrage.

Ein gefundener Abschnitt öffnet seinen Eintrag mit dem Player am Anfang des Abschnitts. Die Abschnitte, ihr Index (FTS5
`secure-delete`) und ihre Vektoren gehen mit dem Eintrag und bleiben nicht in der Datei.

Manche Server legen die ganze Antwort eines Modells in `reasoning_content`, wenn das Modell sein Nachdenken nie
abschließt; `OpenAiCompatibleClient` nimmt sie dann, statt nichts zurückzugeben.

## Sprachausgabe

Der Tab Sprachausgabe spricht einen Text mit einem freien Sprachmodell auf diesem Computer, für eine Lesung von bis zu
mehreren Dutzend Minuten. Die Modelle (`VoiceModelCatalog`) sind die GGUF-Dateien, die das llama.cpp-Projekt selbst
konvertiert und veröffentlicht (ggml-org auf Hugging Face), jede nach Größe und SHA-256 bei einer festen Revision ihres
Repositorys festgelegt: Qwen3-TTS 1.7B Base (Apache-2.0, zehn Sprachen, die Stimme einer Probe), Chatterbox Turbo (MIT,
Englisch, eine eingebaute Stimme oder eine Probe), Kokoro 82M (Apache-2.0, Englisch, 28 mitgelieferte Stimmen, schnell
auf dem Prozessor) und Chatterbox Multilingual (MIT, 23 Sprachen). Ein Modell besteht aus zwei Dateien, seinen
Gewichten und seinem Projektor (`mmproj`: der Audio-Codec, die Stimmen, der Sprecher-Encoder), heruntergeladen nach
`Data/Models/<id>`.

Sie laufen in llama.cpp (MIT). Die Anwendung installiert eine festgelegte Version davon (`LlamaCppPackage`) nach
`Data/Tools/LlamaCpp/<release>`: den Vulkan-Build unter Windows und Linux x64, den Metal-Build unter macOS arm64; das
Archiv wird daneben entpackt, jeder Eintrag geprüft, dass er im Ordner bleibt, und als Ganzes an seinen Platz gelegt.
Ein llama.cpp des Systems wird nicht genommen: Die Modelle brauchen die Version, mit der sie geprüft wurden.

```
Text
  └─ SpeechScript: eine Zeile ist ein Absatz, ein Absatz wird zwischen Sätzen in Stücke bis 250 Zeichen geschnitten
       ├─ Probe (optional): die Stimmenbibliothek ── FfmpegVoiceSampleExtractor ── erste 30 s, mono, 24 kHz WAV
       └─ für jedes Stück: LlamaTtsSynthesizer ── llama-tts -m … -mm … -p <Stück> --output part-N.wav
                     [--tts-lang] [--tts-voice] [--tts-speaker-file] [--device VulkanN | none]
  └─ WaveJoiner: die Samples unverändert kopiert, 250 ms Stille zwischen Sätzen, 650 ms zwischen Absätzen
       ◄─ Data/Temp/Generation/<guid>/<erste Wörter>.wav + ein Fragment pro Stück mit seinen Momenten
```

Jedes Stück spricht ein eigener Prozess, ohne Shell gestartet: Das Modell wird geladen, spricht und verlässt mit dem
Prozess den Speicher, sodass nach der Sprachausgabe nichts davon bleibt, und ein natives Versagen eines Grafiktreibers
beendet nur diesen Prozess; seine letzten Protokollzeilen formulieren das Versagen. Abbrechen beendet den Prozess
sofort und entfernt den Ordner der Sprachausgabe. Das Gerät ist das der Erkennung: Der Index einer Grafikkarte unter
den GPUs von ggml ist das `VulkanN` von llama.cpp; der Prozessor bekommt `--device none -ngl 0`; unter macOS nimmt
Metal sein Gerät selbst.

Das Ergebnis spielt auf der Seite (der Player des Verlaufs) und wird als WAV gespeichert, wo der Benutzer will; es geht
wie eine Erkennung in den Verlauf, sein Ton nach Opus komprimiert, als Sprachausgabe gekennzeichnet. Modell, Sprache,
Stimme und Probe der letzten Sprachausgabe werden gemerkt (`generation.*` in `Data/settings.json`; die Probe mit ihrer
Nummer in der Bibliothek, `generation.sample-id`), sodass eine Reihe von Aufnahmen eine Stimme behält.

Die Proben liegen in der Stimmenbibliothek, einer Tabelle derselben Datenbank (`voice_samples`, Schemaversion 9,
`SqliteVoiceSampleStore`): ein Name und eine Beschreibung von je einer Zeile (höchstens 60 und 120 Zeichen,
`VoiceSampleText`), die Herkunft der Probe, ihre Länge und Zeit und ihr Ton als FLAC (die ersten 30 Sekunden einer
Datei, mono, 48 kHz, `FfmpegVoiceSampleEncoder`), mit `SqliteBlob` hinein- und herausgestreamt und beim Löschen
überschrieben. Das Fenster der Bibliothek fügt eine Probe aus einer beliebigen Audio- oder Videodatei hinzu, spielt sie
ab (`SamplePreview`), bearbeitet Name und Beschreibung direkt in der Zeile (Enter oder das Verlassen des Feldes
speichert, Escape stellt wieder her) und löscht sie nach einer Bestätigung; die Bibliothek bewahrt eine eigene Kopie auf,
sodass eine verschobene oder gelöschte Datei die Probe nicht mitnimmt. Für eine Sprachausgabe schreibt `VoiceLibrary`
die gewählte Probe nach `Data/Temp/Audio`, `FfmpegVoiceSampleExtractor` bereitet sie wie bisher vor, danach wird die
Datei entfernt. Ein Probenpfad, den eine Version vor der Bibliothek gemerkt hat (`generation.sample`), wird einmal in die
Bibliothek übernommen; ein Pfad, dessen Datei fehlt, wird vergessen.

Eine Probe lässt sich im Fenster der Bibliothek auch mit einem Mikrofon aufnehmen. Den Ton nimmt der Aufnahmeprozess
auf: dasselbe Programm, mit `--capture --parent <pid>` gestartet (`CaptureHost`), ohne Shell, wie der Worker, sodass ein
nativer Fehler einer Audioschnittstelle diesen Prozess beendet, nicht das Fenster. Das Fenster schreibt Befehle in seine
Standardeingabe und liest Ereignisse aus seiner Standardausgabe, ein JSON-Objekt pro Zeile (`CaptureProtocol`): die
Quellen auflisten, eine öffnen oder schließen (ihr Pegel wird zehnmal pro Sekunde gemeldet), eine Aufnahme in einem
Ordner beginnen, pausieren, fortsetzen, beenden. Während der Aufnahme schreibt `CaptureSession` jede offene Quelle in
eine eigene WAV-Spur (mono, 48 kHz, 16 Bit, `WaveTrackWriter`) mit dem Zeitpunkt der Aufnahme, an dem sie begann, Pausen
nicht mitgezählt (`RecordingTimeline`); der Kopf einer Spur wird nach jedem Stück aktualisiert, sodass eine Spur lesbar
bleibt, wenn der Prozess abrupt endet. Die Mikrofone liefern die Aufnahmegeräte von OpenAL Soft (`OpenAlMicrophones`),
das Standardmikrofon zuerst. Der Prozess endet und schließt dabei seine Spuren, wenn seine Eingabe geschlossen wird oder
die Anwendung endet. Der Bereich der Bibliothek nimmt bis zu 30 Sekunden in `Data/Temp/Recordings` auf, meldet, wenn
das Mikrofon still bleibt (ein Mikrofon, das das Betriebssystem den Anwendungen nicht freigibt, liefert Stille), merkt
sich das Mikrofon (`capture.microphone`) und speichert die Aufnahme wie eine Datei über `FfmpegVoiceSampleEncoder`.

Der Tab Transkription nimmt Ton über denselben Prozess auf. Sein Bereich listet die Mikrofone und die Anwendungen, die
Ton abspielen, jeweils mit Häkchen und Pegel; die Liste wird alle zwei Sekunden neu angefragt, sodass eine Anwendung,
die zu spielen beginnt, erscheint und eine angehakte, die zurückkommt, wieder geöffnet wird. Während der Aufnahme fügt
das Anhaken einer Quelle ab diesem Moment eine Spur hinzu, das Abhaken schließt ihre Spur. Eine Spur, die eine Weile keine
Samples bekommt (eine stille Anwendung), wird mit Stille gefüllt und hält so die Zeit der Aufnahme ein. Die Spuren und
ihr Manifest (`manifest.json`, `RecordingStore`) liegen in `Data/Recordings/<Zeit>-<ID>`; nach dem Beenden gleicht FFmpeg
jede Spur im Pegel an (`dynaudnorm`), setzt sie an ihren Zeitpunkt (`adelay`) und summiert sie (`amix … normalize=0`) zu
einer FLAC-Datei, benannt nach dem Beginn der Aufnahme (`FfmpegRecordingMixer`, `RecordingMixdown`), die zur Quelle des
Tabs wird. Die Aufnahme bleibt, bis ihr Eintrag mit Ton in den Verlauf gelangt (dann wird das Manifest markiert); eine
Quelle, die eine Aufnahme ist und noch nicht im Verlauf steht, fragt nach, bevor eine andere Quelle sie ersetzt. Das
erste Fenster über dem Datenordner bietet an, eine unvollendete Aufnahme wiederherzustellen (es mischt die Spuren, die ein
Fehler hinterließ; eine abgebrochene Spur erhält die Länge, die ihre WAV-Datei hält). Im Fenster läuft immer nur eine
Aufnahme (`RecordingGate`); eine Aufnahme über einer Minute wird nur nach einer Rückfrage verworfen.

Den Ton einer einzelnen Anwendung nimmt unter Windows 10 2004 und neuer das Loopback eines Prozesses auf (WASAPI,
`ActivateAudioInterfaceAsync` mit `PROCESS_LOOPBACK_MODE_INCLUDE_TARGET_PROCESS_TREE`, `WasapiApplications`): Anwendungen
sind die Prozesse mit einer Audiositzung eines aktiven Ausgabegeräts, jeweils der Anwendung zugerechnet, die sie startete
(`ApplicationGrouping`: das WebView2 von Teams zählt als Teams), und am Namen ihres Programms erkannt, der gemerkt wird
(`capture.sources`). Unter Linux listet `pactl -f json list sink-inputs` die Streams, die Anwendungen abspielen, und
`parec --monitor-stream` nimmt den Stream der gewählten auf, beide ohne Shell gestartet (`PulseApplications`); endet ihr
Stream, wird dem nächsten Stream derselben Anwendung gefolgt. Unter macOS und älterem Windows werden nur die Mikrofone
angeboten. Eine Anwendung in einem Browser lässt sich vom übrigen Browser nicht trennen.

Eine Stimme eines Eintrags mit gespeichertem Ton wird im Fenster des Eintrags zu einer Probe der Stimmenbibliothek: ihre
Fragmente werden, die längsten zuerst, keines unter einer Sekunde, bis zu 30 Sekunden gewählt (`SampleSegments`), aus dem
gespeicherten Ton geschnitten und von FFmpeg aneinandergefügt (`FfmpegVoiceSampleCutter`), angehört, benannt (der Name
der Stimme wird vorgeschlagen) und als Probe aus dem Verlauf gespeichert.

## Datenordner

`AppPaths` wählt den Datenordner: `--data <folder>`; sonst `Data` neben der Markierung `voicer.portable` eines
Pakets; sonst `Data` neben dem Programm; und wenn dieser Ordner nicht beschreibbar ist (Program Files, `/opt`), das
Profil des Benutzers (`%LOCALAPPDATA%\Voicer\Data`, `~/.local/share/Voicer/Data`).

Das erste Fenster über einem Datenordner hält dessen Sperrdatei, `Data/voicer.lock` (`DataFolderLock`); nur dieses
Fenster räumt auf, was frühere Läufe in `Data/Temp` zurückließen, sodass ein zweites Fenster die Tondateien des ersten
nicht löscht. Die Datei der Einstellungen wird bei jeder Änderung atomar ersetzt; eine Datei, die gerade nicht lesbar
ist (ein anderes Programm hält sie), wird nicht überschrieben, sodass eine Änderung nie die übrigen Einstellungen löscht.

Ein Versagen des Fensters, mit dem nichts gerechnet hat, beendet die Anwendung nicht: `App` fängt es am Dispatcher ab,
schreibt es in `Data/errors.log` (`ErrorLog`: der Moment, der Typ, die Meldung und der Stack; die Datei beginnt ab
1 MB neu) und zeigt einen Hinweis mit dem Pfad des Protokolls, einen nach dem anderen.

## Ressourcen

Während eine Erkennung oder eine Sprachausgabe läuft, zeigt ihre Fortschrittskarte rechts neben der Stufe
unaufdringlich, was sie dem Computer abverlangt: den Anteil aller Prozessorkerne, den Arbeitsspeicher (Working Set) und
den Speicher der Grafikkarte; nach dem Ende behält die Meldung des Ergebnisses den höchsten Speicher und den mittleren
Anteil des Prozessors. Wer die Prozesse der Arbeit startet, meldet sie an (`ProcessTracker`: der Worker einer Erkennung,
jedes llama-tts einer Sprachausgabe), und das Fenster liest sie jede Sekunde abseits des Threads der Oberfläche
(`ResourceMeter`). Den Speicher der Grafikkarte nennt das System (`Voicer.Diagnostics`): die Zähler „GPU Process Memory“
von Windows (der eigene Speicher der Karte, bei einer im Prozessor eingebauten Karte der geteilte) und die
DRM-Statistiken in `/proc/<pid>/fdinfo` unter Linux (AMD, Intel; der proprietäre Treiber von NVIDIA liefert keine);
macOS teilt einen Speicher. Unter 16 MB wird nichts gezeigt: Das sind Puffer des Treibers, kein Modell. Die Zahlen sind
ungefähr. Die Modelle der Zusammenfassungen und der Suche zeigen ihren Speicher weiter in der Tab-Leiste.

## Aktualisierungen

Voicer fragt seine Projektseite, ob eine neuere Version erschienen ist: beim Öffnen des Fensters, dann einmal täglich,
solange es läuft, eine Stunde nach einer fehlgeschlagenen Prüfung oder sofort mit **Nach Aktualisierungen suchen** in den
Einstellungen (`UpdateViewModel`; das Hauptfenster fragt es bei jedem Takt seines Timers, ob es Zeit ist).
`ReleaseFeed` (Downloads) liest `updates.json` der Seite über HTTPS und lehnt eine andere Adresse und eine Datei über
64 KB ab; `ReleaseVersions` (Core) vergleicht die Version der Ausgabe für dieses System mit der Version des Programms,
höchstens drei Zahlen. Eine neuere Version ist ein Link in der Tableiste, **Aktualisierung verfügbar 1.2.3**, dessen Text
in den Farben des Logos fließt, und die Einstellungen nennen sie in Rot mit einem Knopf **Herunterladen** in denselben
Farben; die neueste Version wird grün genannt. Die Anwendung selbst lädt nichts herunter und installiert nichts: Der Link
öffnet die Seite mit `?download=<System>.<Feld>` (`ProjectSite.DownloadPage`), und die Seite lädt diese Datei der
neuesten Ausgabe sofort herunter. Das Paket ist das, aus dem das Programm installiert wurde (`ReleasePackage`): der
Installer von Windows, wenn sein Deinstallationsprogramm neben dem Programm liegt, sonst das portable `.zip`; das `.deb`
für ein Programm in `/opt/voicer`, sonst das Archiv; der Build eines Mac für seinen Prozessor.

Die automatische Suche lässt sich in den Einstellungen ausschalten (**Automatisch suchen**, gespeichert als
`updates.auto` in `Data/settings.json`); die Suche per Knopf in den Einstellungen funktioniert in jedem Fall.

## Oberfläche

Ein dunkles Design: die Palette von RCynQ mit mehr Licht: Der Akzent leuchtet um die Hauptknöpfe, den gewählten Tab,
Fortschrittsbalken und eine Datei, die über den Ablagebereich gezogen wird. Die Sprache wird beim ersten Start aus der
Sprache des Systems gewählt und gemerkt; ein Wechsel formuliert jeden Bildschirm sofort neu (`LocalizationSource`,
`LocalizedViewModel`). Die Menüs der Textfelder und der auswählbaren Texte sind die von Voicer, in der gewählten
Sprache: Die Menüs des Designs gibt es nur auf Englisch.
Ein Klick neben ein Textfeld nimmt ihm den Fokus (`FocusRelease`), sodass der Cursor nicht dort bleibt und das Feld das
Getippte behält wie beim Verlassen.
