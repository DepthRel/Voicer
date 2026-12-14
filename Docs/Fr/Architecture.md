# Architecture de Voicer

[English](../En/Architecture.md) · [Deutsch](../De/Architecture.md) · [Español](../Es/Architecture.md) · **Français** · [Português](../Pt/Architecture.md) · [Русский](../Ru/Architecture.md)

Voicer transforme en texte la parole des fichiers audio et vidéo, et un texte en parole, sur l'ordinateur de
l'utilisateur. Les onglets sont Transcription, Synthèse vocale, Historique et Réglages.

## Projets

| Projet | Responsable de |
|---|---|
| `Sources/Core/Voicer.Localization` | les packs de langue (`Languages/<code>.json`), `ILocalizer`, `LocalizedError` |
| `Sources/Core/Voicer.Core` | les dossiers de données (`AppPaths`), le catalogue des modèles et leur stockage, les périphériques de calcul, les transcriptions et leur export en Markdown, l'historique des reconnaissances (`ITranscriptHistory`), les formats multimédias, le protocole du processus de travail |
| `Sources/Infrastructure/Voicer.Downloads` | les téléchargements en HTTPS qui reprennent après une coupure et sont vérifiés par taille et SHA-256 ; l'installateur des modèles ; la lecture de la dernière version sur la page du projet (`ReleaseFeed`) |
| `Sources/Infrastructure/Voicer.Media` | FFmpeg : le trouver, installer le build figé sous Windows, extraire le son de n'importe quel fichier en WAV 16 kHz mono, le compresser en Opus pour l'historique, décoder un son conservé pour le lecteur |
| `Sources/Infrastructure/Voicer.Storage` | la base de données du dossier de données (SQLite, `Data/voicer.db`) : l'historique des reconnaissances et leur son, la bibliothèque de voix |
| `Sources/Infrastructure/Voicer.LanguageModels` | le client des serveurs de modèles de langage dotés de l'API compatible OpenAI (LM Studio, Ollama, llama.cpp, Jan) : la liste des modèles, les réponses en streaming |
| `Sources/Infrastructure/Voicer.Audio` | le lecteur d'un son conservé : `AudioPlayer` au-dessus du décodeur FFmpeg et du périphérique audio (OpenAL Soft) ; l'enregistrement : `CaptureHost`, `CaptureSession`, `OpenAlMicrophones` |
| `Sources/Infrastructure/Voicer.Diagnostics` | ce qu'un processus prend à l'ordinateur au-delà de ce que dit .NET : la mémoire de la carte graphique, lue dans les compteurs de Windows (pdh.dll) et les statistiques DRM de Linux |
| `Sources/Speech/Voicer.Speech.Whisper` | Whisper via Whisper.net : la liste des périphériques, la reconnaissance, l'hôte du processus de travail |
| `Sources/Speech/Voicer.Speech.Speakers` | la distinction des locuteurs avec sherpa-onnx (`SherpaSpeakerDetector`), sur le processeur, dans le processus de travail |
| `Sources/Speech/Voicer.Speech.Llama` | la synthèse vocale avec llama.cpp : son build figé et son installation, les arguments de llama-tts et le synthétiseur qui le lance pour chaque morceau de texte; les llama-server des modèles de Voicer (`LlamaModelServer`) : de la recherche par le sens (`LlamaEmbeddingServer`) et des résumés (`LlamaChatServer`), leur état et leur arrêt |
| `Sources/Apps/Voicer.UI` | l'application Avalonia (MVVM avec CommunityToolkit.Mvvm) ; le même programme est le processus de travail |
| `Sources/Apps/Voicer.Pages` | la page du projet : des fichiers statiques publiés par GitHub Pages |

Les dépendances pointent vers l'intérieur : le noyau ne connaît ni l'interface, ni le réseau, ni le moteur.

## Une reconnaissance

```
fichier (mp3, mp4, mkv, …)
  └─ FfmpegAudioExtractor ── ffmpeg ──► Data/Temp/<guid>.wav (16 kHz, mono, 16 bits)
       └─ ProcessWorkerClient ── Voicer.UI --worker --parent <pid> transcribe --model … --audio … --device <n>
            │                       [--vad …] [--segmentation … --embedding … --speakers <n>]
            └─ WorkerHost ─ WhisperSpeechEngine (Whisper.net, whisper.cpp; SherpaSpeakerDetector)
                 stdout : un objet JSON par ligne : FindingSpeakers…, ModelLoaded, Progress, Segment…, Done | Error
       ◄─ Transcript (segments, langue détectée) ── le WAV est supprimé
```

`TranscriptionRunner` conduit les étapes ; `TranscriptionViewModel` affiche l'étape et sa progression, conserve le
texte dans l'historique et l'ouvre dans la fenêtre de l'entrée, qui le relit depuis la base de données et l'exporte en
Markdown (`MarkdownTranscriptWriter`).

`WhisperSpeechEngine` décode chaque fenêtre de 30 secondes du son séparément (`n_max_text_ctx = 0`). Par défaut,
whisper.cpp donne à chaque fenêtre le texte des précédentes comme prompt, et `no_context` n'efface ce texte qu'avant la
première fenêtre : une phrase que le modèle a répétée une fois, ou inventée sur un silence, revient alors dans chaque
fenêtre suivante jusqu'à la fin d'un long fichier et chasse la vraie parole. Les fenêtres sont décodées par recherche
en faisceau de largeur 5, comme le fait `whisper-cli`, avec le repli sur une température plus élevée (pas de 0,2) pour
une fenêtre qui sort répétitive (entropie inférieure à 2,4) ou incertaine (log-probabilité moyenne inférieure à -1).
`RepetitionGuard` écarte un morceau de trois mots ou plus qui répète mot pour mot l'un des trois derniers morceaux.

Avant le modèle, un détecteur de parole trouve où quelqu'un parle : Silero VAD 6.2.0 au format ggml
(`SpeechDetectorModel`, 0,9 Mo, figé comme tout téléchargement, conservé dans `Data/Models/silero-vad`), exécuté par
whisper.cpp sur le processeur. `SpeechMap` relie les plages de parole avec des pauses de 0,3 s, le modèle ne reconnaît
qu'elles, et les temps de chaque morceau sont ramenés à ceux du fichier. Le silence, la musique et le bruit n'atteignent
jamais le modèle, qui n'invente donc rien pour eux (Whisper écrit « Thank you. » sur un silence), et une longue pause ne
coûte pas de temps. Un fichier sans parole donne un texte vide. Le détecteur arrive avec le premier modèle Whisper et
peut aussi être téléchargé seul dans les paramètres ; la reconnaissance ne le télécharge jamais d'elle-même. Sans lui,
tout le son est reconnu, et la page le signale à l'avance, avec un accès aux paramètres (`SpeechDetectorSource`).

## Locuteurs

Avec **Distinguer les locuteurs** dans l'onglet Transcription, le texte est écrit par locuteur : `[Voix 1]: Vous êtes
sûr ?`, `[Voix 2]: Absolument !`. Le processus de travail trouve les tours de parole des voix dans tout le son d'origine
avant que le modèle soit chargé (`SherpaSpeakerDetector`, sherpa-onnx 2.0.4 avec son ONNX Runtime, sur le processeur,
pour que la carte graphique reste à Whisper) : pyannote segmentation 3.0 de sherpa-onnx trouve les tours de parole, où
l'on parle et où la voix change (sa fenêtre avance de la moitié de sa longueur, `WindowShiftRatio`, cinq fois moins de
travail que par défaut) ; le modèle ERes2Net de 3D-Speaker (entraîné sur VoxCeleb, des locuteurs de nombreuses langues)
donne à chaque tour, à un long par fenêtres de 10 s, une empreinte de sa voix ; et `SpeakerClustering` (Core) regroupe
les empreintes. Le regroupement de sherpa-onnx n'est pas utilisé : il ne réunit deux groupes que si toutes leurs
empreintes sont proches (lien complet), si bien que sur un long enregistrement bruité une voix se brisait en dizaines
(139 voix sur une soutenance de thèse d'une heure avec environ six personnes). `SpeakerClustering` part des empreintes
des tronçons de 2 s et plus et réunit les groupes les plus proches tant que leurs empreintes ont, en moyenne et paire
par paire, un cosinus d'au moins 0,4 (lien moyen ; sur les exemples, les empreintes d'une voix étaient à 0,7 en médiane,
celles de deux voix à 0,1 ; le cosinus des moyennes ne convient pas, car la moyenne d'un grand groupe de plusieurs voix
glisse vers le son de la salle, commun à toutes les voix) ; puis chaque empreinte va à la moyenne la plus proche, les
moyennes sont recalculées sur toutes les empreintes et les voix proches réunies, jusqu'à ce que rien ne change ; une
empreinte courte proche d'aucune voix prend la voix de ses voisines dans le temps. Sans nombre choisi par l'utilisateur,
10 voix au plus sont trouvées, et une voix de moins de 1 % de la parole (au moins 2 s) rejoint la plus proche ; un
nombre choisi (de 2 à 10) est gardé tel quel. Les deux modèles sont figés (`SpeechDetectorModel.SpeakerSegmentation`,
`SpeakerEmbedding` ; 6 et 26 Mo, `Data/Models/speakers`) et téléchargés uniquement dans les paramètres
(`SpeakerModelSource`) : activer les voix sans eux ouvre les paramètres à leur place, et une reconnaissance qui demande
les voix sans eux s'arrête et y mène. sherpa-onnx prend les chemins comme des chaînes étroites : sous Windows, un chemin
hors ASCII passe sous sa forme courte 8.3 (`NativePaths`). La recherche indique sa progression (`FindingSpeakers`) ; sur
le processeur de la machine de développement, une heure de son prend environ trois minutes.

Whisper donne ensuite les instants de chaque jeton, et `SpeakerAssigner` (Core) donne à chaque phrase sa voix : celle
qui parle au milieu de chaque jeton, la plus proche dans une pause ; une phrase dont la voix change est coupée là où
commence un mot, et un morceau de moins de 0,3 s rejoint son voisin. Une phrase sans instants des jetons reçoit la voix
qui parle le plus longtemps sur elle. Les voix sont numérotées dans l'ordre où elles parlent pour la première fois, et
la page les nomme « Voix 1 », « Voix 2 » dans la langue de l'interface (`Speaker.Default`). `TranscriptLayout` écrit un
paragraphe par tour de parole sous le nom, `[Nom]: phrase`, les phrases suivantes du tour sur des lignes à elles ; le
nom ne fait partie d'aucune phrase, donc les marques du lecteur, les corrections et la recherche ne le touchent jamais,
et deux voix de même nom font un seul locuteur. L'export Markdown écrit `**Nom:** texte`.

## Pourquoi un processus de travail

whisper.cpp tourne en code natif, sur les pilotes de la carte graphique. Un pilote qui échoue (sur la machine de
développement, un GPU AMD intégré plante dans Vulkan pendant le chargement d'un modèle) met fin à tout le processus.
Le moteur ne tourne donc jamais dans la fenêtre : le programme se relance lui-même avec `--worker` pour chaque commande,
lit ses lignes JSON et transforme un échec en message (`WorkerSession`). Le processus de travail suit l'identifiant de
processus donné avec `--parent` et s'arrête quand l'application se termine. Annuler une reconnaissance met fin au
processus de travail immédiatement.

## Périphériques

`GgmlDeviceProbe` demande à la bibliothèque ggml du runtime chargé par Whisper.net (`ggml_backend_dev_*`) ses
périphériques, avec leur mémoire libre et totale. whisper.cpp numérote les cartes graphiques (dédiées et intégrées)
dans l'ordre de ce registre, de sorte que l'index affiché est exactement le `GpuDevice` que prend le moteur ; le
processeur est `-1`. Les runtimes sont celui du CPU (avec Metal sur Apple silicon) et Vulkan (Windows et Linux,
n'importe quelle carte graphique). Une carte dédiée est présélectionnée, puis une intégrée, puis le processeur. Si le
processus de travail ne peut pas lister les périphériques, le processeur est proposé seul.

## Modèles et outils

Le catalogue (`SpeechModelCatalog`) contient les modèles Whisper multilingues éprouvés dans les fichiers ggml de
whisper.cpp, du plus lourd au plus léger : large-v3, large-v3-turbo, medium et small (tiny et base perdent trop de
précision). Chaque modèle existe dans les quantifications que whisper.cpp publie pour lui (`ModelQuantization`) : F16
(pleine précision), Q8 et Q5 ; large-v3 n'a pas de Q8. Chaque fichier est figé par taille et SHA-256. Les réglages
montrent une carte par modèle avec un choix de quantification ; un fichier est téléchargé dans le dossier de sa
famille, `Data/Models/<family>`, si bien que plusieurs quantifications d'un même modèle cohabitent, et la
reconnaissance liste chaque fichier téléchargé sous la forme `<nom> <quantification>`. La partie reçue attend dans
`<file>.part`, de sorte qu'un téléchargement interrompu reprend, et le fichier n'est utilisé qu'une fois sa somme de
contrôle vérifiée. FFmpeg s'installe de la même façon sous Windows (le build essentials 9.0.2 de Gyan dans
`Data/Tools/FFmpeg`) ; sans lui, et sous Linux et macOS, le FFmpeg du système est utilisé, trouvé dans `PATH` et aux
emplacements habituels des gestionnaires de paquets.

Les réglages gardent les modèles à l'écart : une ligne par catalogue indique combien de modèles sont téléchargés, et
son bouton ouvre une fenêtre avec une carte par modèle (`ModelCatalogViewModel`, `ModelsWindow`). Un modèle téléchargé
a une carte éclairée marquée comme reçue ; un modèle qui tourne bien sur le seul processeur (Whisper Small, Kokoro)
l'affiche comme un avantage. Les modèles de voix et llama.cpp sont décrits dans [Synthèse vocale](#synthèse-vocale).

Rien n'est téléchargé à l'insu de l'utilisateur : chaque modèle et chaque outil est téléchargé dans les paramètres quand
l'utilisateur le demande. Les paramètres signalent ce qui n'est pas encore téléchargé (couleur et signe
d'avertissement), et une page à laquelle il manque quelque chose le dit avant que l'utilisateur n'essaie, avec un bouton
qui ouvre les paramètres à cet endroit et le met un instant en lumière (`SettingsSection`,
`MainViewModel.ShowSettings`). Les erreurs de la reconnaissance et de la synthèse, et une question à l'historique sans
modèle de résumés, y mènent de même.

## Historique

Chaque texte reconnu va dans la base SQLite du dossier de données, `Data/voicer.db` (`SqliteTranscriptHistory` via
Microsoft.Data.Sqlite) : une ligne de `records` par reconnaissance (fichier, modèle, périphérique, langue, heure avec
son décalage UTC, durée, le début du texte) et ses fragments dans `segments`. La version du schéma est conservée dans
`PRAGMA user_version` ; un fichier d'une version plus récente est refusé. Les entrées sont numérotées sans réemploi
(`AUTOINCREMENT`, version de schéma 7), de sorte qu'une page qui garde encore le numéro d'une entrée supprimée n'ouvre
ni ne modifie jamais une autre. Une entrée sait comment elle a été faite
(`kind`, version de schéma 5) : une reconnaissance ou une voix générée ; l'onglet Historique marque ainsi chaque entrée
et les liste de la plus récente à la plus ancienne ; une entrée s'ouvre dans sa fenêtre, lue depuis la base, et peut
être supprimée après confirmation. La suppression est physique : `secure_delete` écrase les lignes supprimées et
`auto_vacuum = INCREMENTAL` rend les pages libérées au système de fichiers, de sorte que le texte n'est plus dans le
fichier. Le stockage formule ses échecs comme des `IOException` avec un texte localisé ; les pages les affichent.

Un fragment garde sa voix (`segments.speaker`, vide sans voix) et un enregistrement les noms de ses voix (`speakers`,
version 8 du schéma). La fenêtre d'un enregistrement liste les voix avec un champ chacune : un nouveau nom, ramené à une
ligne de 60 caractères au plus (`SpeakerNames`), est gardé avec Entrée ou en quittant le champ, et le texte, l'export,
le résumé et le début du texte dans la liste le montrent aussitôt ; Échap remet le nom gardé (`InlineEdit`).

Après une reconnaissance, `RecordKeeper` compresse la première piste son du fichier avec FFmpeg en Opus (mono, 48 kHz,
32 kbit/s, environ 14 Mo par heure, `Data/Temp/Audio`) et la conserve avec le texte dans une seule transaction : la
table `audio` (version de schéma 2), lue et écrite en flux avec `SqliteBlob`, jamais entière en mémoire. Un son qui ne
peut pas être compressé (sans `libopus` dans le FFmpeg du système, par exemple) laisse le texte conservé sans lui et une
note sur la page. La durée d'une entrée avec son est la durée du son.

La fenêtre d'une entrée a le lecteur en haut et le texte en dessous. `RecordViewer` écrit le son dans un fichier
temporaire tant que la fenêtre est ouverte. `AudioPlayer` lance FFmpeg (`FfmpegPcmDecoder`) à partir du moment choisi
à la vitesse choisie (le filtre `atempo` garde la hauteur de la voix ; de deux fois plus lent à deux fois plus rapide)
et passe ses échantillons bruts (16 bits mono 48 kHz) à OpenAL Soft (`OpenAlOutput` : une source avec quatre tampons
de 100 ms) ; ses quelques fonctions sont liées par `OpenAlNative`, la bibliothèque native vient du paquet
`Silk.NET.OpenAL.Soft.Native`. Un saut ou une nouvelle vitesse lance une nouvelle exécution du décodeur ; la position
est le début de l'exécution plus ce que le périphérique a joué, multiplié par la vitesse. Les boutons sautent de dix
secondes en arrière et en avant ; le curseur est appliqué au rafraîchissement suivant de la fenêtre (cinq fois par
seconde), de sorte que le faire glisser ne lance pas FFmpeg pour chaque pixel.

Pendant la lecture du son, la phrase prononcée est marquée dans le texte comme sur un prompteur : texte sombre sur un
surligneur chaud, distinct du bleu d'une sélection, le texte déjà dit un peu atténué, la graisse inchangée pour que les lignes ne se recoupent jamais (`TextMarks`) ;
elle reste visible (`TranscriptLayout` ; la fenêtre suit le lecteur cinq fois par seconde et ne fait défiler le texte
que lorsque la phrase sort de la vue). **Synchroniser** dans le lecteur marque la phrase de son moment, même avant la
lecture, et la place au milieu du texte (`PrompterScroll.Center`) ; à partir de là, le texte suit de nouveau le son. Le
menu du texte commence lui aussi par **Synchroniser** : il amène le son au mot cliqué, ou au début d'une sélection, et y
amène le texte ; un enregistrement garde les temps de ses phrases, non de ses mots, si bien que le moment d'un mot se
déduit de sa part dans la phrase (`TranscriptLayout.MomentAt`).
Dans la fenêtre d'un enregistrement, la barre d'espace lance ou met en pause le son et les flèches sautent de dix
secondes en arrière et en avant (`PlayerKeys`) ; pendant qu'un texte est saisi ou corrigé, ou qu'une liste est ouverte,
les touches font ce qu'elles font d'habitude.
Les
voix d'un enregistrement sont une carte de pastilles sous le lecteur, deux rangées au plus qui défilent, si bien que le
texte garde sa place quel que soit le nombre de voix. Le texte d'une reconnaissance se corrige depuis le menu du texte :
un mot ou une sélection, réécrit ou supprimé, le son mis en pause entre-temps. Les fragments reconnus dans `segments` ne
changent jamais : une correction est une ligne de `corrections` (version 6 du schéma : la phrase, la position et la
longueur dans son texte rogné, le morceau reconnu, le remplacement, l'heure) qui se pose sur eux
(`TranscriptCorrections`, Core). Une correction posée sur une autre se fond avec elle, si bien que le morceau reconnu
reste le texte de Whisper ; le remettre retire la correction, et une ligne qui ne correspond plus au texte est ignorée.
Un endroit corrigé est souligné et indique ce qui y avait été reconnu ; le menu le rétablit. L'enregistrement des
corrections réécrit les passages de l'enregistrement et le début de son texte dans la liste dans la même transaction ;
les vecteurs des nouveaux passages sont calculés par la recherche suivante. L'export, un nouveau résumé et les questions
utilisent le texte corrigé ; une parole générée est ce qui a été dit et ne se corrige pas.

## Résumés

Un résumé est écrit par un modèle de langage sur un serveur que fait tourner l'utilisateur : LM Studio, Ollama,
llama.cpp (`llama-server`), Jan ou tout autre doté de l'API compatible OpenAI. Les réglages conservent son adresse, une
clé facultative, le modèle et le contexte avec lequel il est chargé (`summary.*` dans `Data/settings.json`) ; les
modèles sont listés par `GET models`. Le moteur vocal n'est alors plus en mémoire : son processus de travail s'est
terminé avec la reconnaissance.

`Summarizer` (Core) adapte le texte au contexte : un texte qui tient est résumé en une requête ; un texte plus long est
découpé par `TextChunker` (lignes, puis phrases, aussi après les points du chinois, du japonais, des écritures de l'Inde
et de l'arabe, puis mots, puis caractères entiers) en parties qui tiennent selon l'estimation de `TokenBudget` (une
lettre d'une écriture faite de mots compte pour 0,4 jeton ; un signe du chinois, du japonais, du coréen, du thaï ou
d'une écriture de l'Inde pour un jeton entier, de sorte qu'un tel texte reçoit des parties plus petites), chaque partie
donne des notes, et les notes sont réunies en résumé (d'abord par groupes quand elles sont trop longues ensemble, trois
tours au plus). Les instructions viennent du pack de langue (`Summary.Prompt.*`), de sorte que le résumé est dans la
langue de l'interface. `ReasoningFilter` retire le `<think>…</think>` des modèles qui raisonnent.
`OpenAiCompatibleClient` reçoit la réponse en flux (`stream: true`, server-sent events ; un serveur qui répond d'un
bloc est compris aussi) et formule ses échecs : un serveur qui ne répond pas, un refus avec son code et son message,
une réponse illisible.

Le résumé est conservé avec son entrée (`summaries`, version de schéma 3 : texte, modèle, heure) et remplacé par un
nouveau ; il part avec l'entrée. La page Transcription propose « Résumer le texte » après une reconnaissance et ouvre la
fenêtre de l'entrée quand il est prêt ; la fenêtre affiche le résumé sous le texte, l'écrit (à nouveau) et l'affiche au
fur et à mesure qu'il arrive. L'export en Markdown place le résumé avant le texte.

Les réglages gardent un seul choix de ce qui écrit les résumés et les réponses (`ModelSource`, gardé sous
`summary.source`) : désactivé, un modèle léger de Voicer ou un modèle du serveur. La connexion au serveur (son adresse,
sa clé et ses modèles) est une section à part, que partagent les résumés et la recherche. Les modèles de Voicer sont
Qwen3-4B-Instruct-2507 et Qwen3-1.7B (Apache-2.0, GGUF Q4_K_M, une centaine de langues) ; ils sont plus faibles qu'un
modèle complet d'un serveur, et les réglages le disent. Le premier installé tourne dans `llama-server` du build figé
(`LlamaChatServer`), comme le modèle de la recherche : sur 127.0.0.1 seulement, sur un port libre, avec une clé
aléatoire, un slot avec un contexte de 8192 jetons ; `--reasoning-budget 0` empêche Qwen3-1.7B de raisonner à voix
haute. `ChatModelSource` ouvre une session pour un résumé ou une question et garde le serveur jusqu'à sa fin. Chaque
modèle de Voicer en mémoire est montré dans la barre des onglets de toutes les pages, avec la mémoire qu'il occupe et
un bouton qui le décharge aussitôt, même pendant qu'il travaille : ce travail échoue avec un message disant que le
modèle a été déchargé, et la requête suivante le relance. Un modèle de Voicer dont la source n'est plus choisie est
déchargé lui aussi.

## Recherche et questions

L'onglet Historique cherche dans les entrées et répond à des questions à leur sujet (`Core/Search`). Quand une entrée
est conservée, ses fragments sont regroupés en passages d'environ 600 caractères avec leurs moments
(`PassageBuilder`) : l'unité que trouve la recherche, que lit le modèle et vers laquelle saute le lecteur (version de
schéma 4 : `passages` ; les entrées conservées avant sont indexées lors de la mise à niveau).

- **Par mots** : l'index FTS5 `passages_fts` (`unicode61`, diacritiques supprimés, classé par BM25). Un mot se
  compose de lettres, de nombres et des signes joints aux lettres (`categories 'L* N* Co M*'`, version de schéma 7),
  de sorte qu'un mot en hindi, en bengali ou en thaï reste entier. `FullTextQuery` transforme ce que l'utilisateur a
  tapé en requête sûre : les mots entre guillemets forment une expression ; les autres mots sont cherchés par leur
  début sans la ou les deux dernières lettres, de sorte que d'autres formes correspondent (*contracts* trouve
  *contract* et *contracted*) ; un mot avec un chiffre est cherché entier ; n'importe quel mot suffit, et davantage de
  mots classent plus haut. Seuls les caractères des mots atteignent l'index. Le chinois et le japonais s'écrivent sans
  espaces, donc l'index prend toute une suite de leurs signes pour un seul mot : un tel texte n'est trouvé que par son
  début, et mieux par le sens.
- **Par le sens** : un modèle d'embeddings sur le même serveur (`POST embeddings`), choisi dans les réglages à côté du
  modèle des résumés ; un modèle multilingue (bge-m3, multilingual-e5) pour une parole qui n'est pas en anglais. Avant
  une recherche, chaque passage sans vecteur de ce modèle en reçoit un, seize par requête (l'indexation est affichée) ;
  les vecteurs sont normalisés et conservés par modèle dans `embeddings`, de sorte que changer de modèle réindexe sans
  perdre les anciens. Les plus proches sont trouvés par cosinus en mémoire : des milliers de passages prennent des
  millisecondes et aucune extension native n'est nécessaire. `EmbeddingText` ajoute les préfixes qu'attendent
  certaines familles (`query:`/`passage:` de e5, `search_query:`/`search_document:` de nomic).
  Le modèle peut être celui de Voicer : bge-m3 (MIT), téléchargé dans les réglages et lancé par `llama-server` du même
  build figé (`LlamaEmbeddingServer`) : sur 127.0.0.1 seulement, sur un port libre, avec une clé aléatoire ; lancé par
  la première recherche, retenu par chaque requête, arrêté après cinq minutes sans requête, par l'arrêt dans les
  réglages et avec l'application. Les réglages montrent son état, la mémoire et la part du processeur de son processus.
  La clé d'un serveur de Voicer est donnée dans son environnement (`LLAMA_API_KEY`), jamais parmi ses arguments, que
  tout utilisateur de l'ordinateur peut lire. Sous Windows, chaque processus de llama.cpp est placé dans un objet de
  tâche (job object) que le système termine avec l'application, quelle que soit sa fin ; chaque serveur est aussi noté
  dans `Data/Temp/Servers` (`ServerProcessRegistry`), de sorte que le lancement suivant termine sous Linux et macOS un
  serveur laissé par une exécution qui a échoué.
  La section « Modèles de la recherche dans l'historique » des réglages garde un seul choix de la source (`ModelSource`, gardé sous
  `search.source`) : désactivée, un modèle de Voicer ou un modèle d'embeddings du serveur ; un choix qui n'est pas
  encore prêt (modèle non téléchargé, llama.cpp absent, aucun modèle du serveur choisi) cherche par mots et dit
  pourquoi. Avant le premier choix, la source suit ce qui est installé. Quand le serveur est la source, sa
  vérification dans les réglages demande un vecteur au modèle choisi, si bien qu'un modèle de chat choisi par erreur
  y est signalé (LM Studio y répond par un trompeur « No models loaded »).
- **Fusion** : les deux listes sont fusionnées par Reciprocal Rank Fusion (k = 60), comme la recherche hybride
  d'Elasticsearch. Sans modèle d'embeddings, la recherche se fait par mots seulement.
- **Marques** : un passage trouvé montre les mots de la requête en gras sur fond d'accent, reconnus par les mêmes
  débuts que l'index a cherchés (`SearchMarks`), et commence près du premier quand il est loin. Ouvert depuis la
  recherche, l'enregistrement défile jusqu'au passage, le montre sur fond d'accent et joue à partir de son début.
- **Questions** (génération augmentée par récupération, `RecordQuestions`) : les meilleurs passages qui tiennent dans le
  contexte sont donnés au modèle des résumés, numérotés avec leur fichier, leur date et leur heure ; les instructions du
  pack de langue lui disent de répondre uniquement à partir d'eux et de les citer comme [1], [2]. La réponse arrive en
  flux ; ses sources sont affichées en dessous. Rien de trouvé, pas de requête.

Un passage trouvé ouvre son entrée avec le lecteur au début du passage. Les passages, leur index (FTS5
`secure-delete`) et leurs vecteurs partent avec l'entrée et ne restent pas dans le fichier.

Certains serveurs placent toute la réponse d'un modèle dans `reasoning_content` quand le modèle ne ferme jamais son
raisonnement ; `OpenAiCompatibleClient` la prend alors plutôt que de ne rien renvoyer.

## Synthèse vocale

L'onglet Synthèse vocale lit un texte avec un modèle de voix libre sur cet ordinateur, pour une narration allant
jusqu'à plusieurs dizaines de minutes. Les modèles (`VoiceModelCatalog`) sont les fichiers GGUF que le projet llama.cpp
convertit et publie lui-même (ggml-org sur Hugging Face), chacun figé par taille et SHA-256 à une révision fixe de son
dépôt : Qwen3-TTS 1.7B Base (Apache-2.0, dix langues, la voix d'un échantillon), Chatterbox Turbo (MIT, anglais, une
voix intégrée ou un échantillon), Kokoro 82M (Apache-2.0, anglais, 28 voix fournies, rapide sur le processeur) et
Chatterbox Multilingual (MIT, 23 langues). Un modèle, ce sont deux fichiers, ses poids et son projecteur (`mmproj` : le
codec audio, les voix, l'encodeur du locuteur), téléchargés dans `Data/Models/<id>`.

Ils tournent dans llama.cpp (MIT). L'application en installe une version figée (`LlamaCppPackage`) dans
`Data/Tools/LlamaCpp/<release>` : le build Vulkan sous Windows et Linux x64, le build Metal sous macOS arm64 ; l'archive
est décompressée à côté, chaque entrée est vérifiée pour rester dans le dossier, et le tout est mis en place d'un bloc.
Un llama.cpp du système n'est pas pris : les modèles ont besoin de la version avec laquelle ils ont été vérifiés.

```
texte
  └─ SpeechScript : une ligne est un paragraphe, un paragraphe est coupé entre les phrases en morceaux de 250 caractères au plus
       ├─ échantillon (facultatif) : la bibliothèque de voix ── FfmpegVoiceSampleExtractor ── 30 premières s, mono, WAV 24 kHz
       └─ pour chaque morceau : LlamaTtsSynthesizer ── llama-tts -m … -mm … -p <morceau> --output part-N.wav
                     [--tts-lang] [--tts-voice] [--tts-speaker-file] [--device VulkanN | none]
  └─ WaveJoiner : les échantillons copiés tels quels, 250 ms de silence entre les phrases, 650 ms entre les paragraphes
       ◄─ Data/Temp/Generation/<guid>/<premiers mots>.wav + un fragment par morceau avec ses moments
```

Chaque morceau est lu par un processus à part, lancé sans shell : le modèle est chargé, parle et quitte la mémoire avec
le processus, de sorte qu'il n'en reste rien après la synthèse, et un échec natif d'un pilote vidéo ne met fin qu'à ce
processus ; ses dernières lignes de journal formulent l'échec. Annuler met fin au processus immédiatement et supprime
le dossier de la synthèse. Le périphérique est celui de la reconnaissance : l'index d'une carte graphique parmi les GPU
de ggml est le `VulkanN` de llama.cpp ; le processeur reçoit `--device none -ngl 0` ; sous macOS, Metal prend son
périphérique lui-même.

Le résultat se joue sur la page (le lecteur de l'historique) et s'enregistre en WAV là où l'utilisateur le choisit ; il
va dans l'historique comme une reconnaissance, son son compressé en Opus, marqué comme synthèse. Le modèle, la langue,
la voix et l'échantillon de la dernière synthèse sont mémorisés (`generation.*` dans `Data/settings.json` ;
l'échantillon par son numéro dans la bibliothèque, `generation.sample-id`), de sorte qu'une série d'enregistrements
garde une même voix.

Les échantillons vivent dans la bibliothèque de voix, une table de la même base (`voice_samples`, version 9 du schéma,
`SqliteVoiceSampleStore`) : un nom et une description d'une ligne chacun (60 et 120 caractères au plus,
`VoiceSampleText`), l'origine de l'échantillon, sa durée et son heure, et son son en FLAC (les 30 premières secondes
d'un fichier, mono, 48 kHz, `FfmpegVoiceSampleEncoder`), qui entre et sort par `SqliteBlob` et est écrasé à la
suppression. La fenêtre de la bibliothèque ajoute un échantillon depuis n'importe quel fichier audio ou vidéo, le fait
écouter (`SamplePreview`), modifie son nom et sa description sur place (Entrée ou quitter le champ garde, Échap remet)
et le supprime après confirmation ; la bibliothèque garde sa propre copie, si bien qu'un fichier déplacé ou supprimé
n'emporte pas l'échantillon. Pour une synthèse, `VoiceLibrary` écrit l'échantillon choisi dans `Data/Temp/Audio`,
`FfmpegVoiceSampleExtractor` le prépare comme avant et le fichier est supprimé ensuite. Le chemin d'un échantillon
mémorisé par une version antérieure à la bibliothèque (`generation.sample`) est repris dans la bibliothèque une fois ;
un chemin dont le fichier a disparu est oublié.

Un échantillon peut aussi s'enregistrer au microphone dans la fenêtre de la bibliothèque. Le son est pris par le
processus d'enregistrement : le même programme lancé avec `--capture --parent <pid>` (`CaptureHost`), sans shell, comme
le worker, si bien qu'une défaillance native d'une interface audio termine ce processus, pas la fenêtre. La fenêtre
écrit des commandes sur son entrée standard et lit des événements sur sa sortie standard, un objet JSON par ligne
(`CaptureProtocol`) : lister les sources, en ouvrir ou en fermer une (son niveau est signalé dix fois par seconde),
commencer un enregistrement dans un dossier, mettre en pause, reprendre, arrêter. Pendant l'enregistrement,
`CaptureSession` écrit chaque source ouverte dans une piste WAV à elle (mono, 48 kHz, 16 bits, `WaveTrackWriter`) avec
le moment de l'enregistrement où elle a commencé, pauses non comptées (`RecordingTimeline`) ; l'en-tête d'une piste est
mis à jour après chaque morceau, si bien qu'une piste reste lisible quand le processus s'arrête brutalement. Les
microphones viennent des périphériques de capture d'OpenAL Soft (`OpenAlMicrophones`), celui par défaut en premier. Le
processus se termine, en fermant ses pistes, quand son entrée se ferme ou que l'application s'arrête. Le panneau de la
bibliothèque enregistre jusqu'à 30 secondes dans `Data/Temp/Recordings`, signale un microphone qui reste muet (un
microphone que le système d'exploitation ne laisse pas utiliser aux applications donne du silence), mémorise le
microphone (`capture.microphone`) et enregistre la prise avec `FfmpegVoiceSampleEncoder` comme un fichier.

L'onglet Transcription enregistre le son par le même processus. Son panneau liste les microphones et les applications
qui jouent du son, chacun avec une case et son niveau ; la liste est redemandée toutes les deux secondes, si bien qu'une
application qui se met à jouer apparaît et qu'une application cochée qui revient est rouverte. Pendant l'enregistrement,
cocher une source ajoute une piste à partir de ce moment et la décocher ferme sa piste. Une piste qui ne reçoit plus
d'échantillons pendant un moment (une application muette) est complétée par du silence et garde ainsi le temps de
l'enregistrement. Les pistes et leur manifeste (`manifest.json`, `RecordingStore`) vivent dans
`Data/Recordings/<heure>-<id>` ; après Arrêter, FFmpeg nivelle chaque piste (`dynaudnorm`), la place à son moment
(`adelay`) et les additionne (`amix … normalize=0`) dans un fichier FLAC nommé d'après l'heure du début
(`FfmpegRecordingMixer`, `RecordingMixdown`), qui devient la source de l'onglet. L'enregistrement reste jusqu'à ce que son
enregistrement d'historique y entre avec son son (le manifeste est alors marqué) ; une source qui est un enregistrement pas
encore dans l'historique demande avant qu'une autre source la remplace. La première fenêtre sur le dossier de données
propose de restaurer un enregistrement inachevé (elle mixe les pistes qu'une défaillance a laissées ; une piste coupée
prend la durée que contient son fichier WAV). Un seul enregistrement tourne à la fois dans la fenêtre (`RecordingGate`) ;
un enregistrement de plus d'une minute n'est abandonné qu'après une question.

Le son d'une seule application est pris sous Windows 10 2004 et plus récent par le loopback d'un processus (WASAPI,
`ActivateAudioInterfaceAsync` avec `PROCESS_LOOPBACK_MODE_INCLUDE_TARGET_PROCESS_TREE`, `WasapiApplications`) : les
applications sont les processus ayant une session audio d'un périphérique de sortie actif, chacun rattaché à
l'application qui l'a lancé (`ApplicationGrouping` : le WebView2 de Teams compte comme Teams), et reconnues au nom de leur
programme, qui est mémorisé (`capture.sources`). Sous Linux, `pactl -f json list sink-inputs` liste les flux que jouent
les applications et `parec --monitor-stream` enregistre le flux de celle choisie, tous deux lancés sans shell
(`PulseApplications`) ; quand son flux se termine, le flux suivant de la même application est suivi. Sous macOS et les
Windows plus anciens, seuls les microphones sont proposés. Une application dans un navigateur ne peut pas être séparée du
reste du navigateur.

Une voix d'un enregistrement d'historique au son conservé devient un échantillon de la bibliothèque de voix depuis la
fenêtre de cet enregistrement : ses fragments sont pris du plus long au plus court, aucun de moins d'une seconde, jusqu'à
30 secondes (`SampleSegments`), découpés dans le son conservé et joints par FFmpeg (`FfmpegVoiceSampleCutter`), écoutés,
nommés (le nom de la voix est proposé) et enregistrés comme échantillon de l'historique.

## Dossier des données

`AppPaths` choisit le dossier des données : `--data <folder>` ; sinon `Data` à côté du marqueur `voicer.portable` d'un
paquet ; sinon `Data` à côté du programme ; et quand ce dossier n'est pas accessible en écriture (Program Files,
`/opt`), le profil de l'utilisateur (`%LOCALAPPDATA%\Voicer\Data`, `~/.local/share/Voicer/Data`).

La première fenêtre sur un dossier des données garde son fichier de verrou, `Data/voicer.lock` (`DataFolderLock`) ;
seule cette fenêtre nettoie ce que les exécutions précédentes ont laissé dans `Data/Temp`, de sorte qu'une deuxième
fenêtre ne supprime pas les fichiers de son avec lesquels travaille la première. Le fichier des réglages est remplacé
de façon atomique à chaque changement ; un fichier illisible sur le moment (un autre programme le garde) n'est pas
écrasé, de sorte qu'un changement n'efface jamais les autres réglages.

Un échec de la fenêtre que rien ne prévoyait ne met pas fin à l'application : `App` l'intercepte sur le dispatcher,
l'écrit dans `Data/errors.log` (`ErrorLog` : le moment, le type, le message et la pile ; le fichier recommence au-delà
de 1 Mo) et affiche un avis avec le chemin du journal, un seul à la fois.

## Ressources

Pendant qu'une reconnaissance ou une synthèse tourne, sa carte de progression montre discrètement, à droite de l'étape,
ce qu'elle prend à l'ordinateur : la part de tous les cœurs du processeur, la mémoire (ensemble de travail) et la
mémoire de la carte graphique ; une fois terminée, l'avis du résultat garde la mémoire maximale et le processeur en
moyenne. Ceux qui lancent les processus du travail les enregistrent (`ProcessTracker` : le processus de travail d'une
reconnaissance, chaque llama-tts d'une synthèse), et la fenêtre les lit chaque seconde hors du fil de l'interface
(`ResourceMeter`). La mémoire de la carte graphique vient du système (`Voicer.Diagnostics`) : les compteurs « GPU
Process Memory » de Windows (la mémoire propre de la carte, ou la mémoire partagée d'une carte intégrée au processeur)
et les statistiques DRM de `/proc/<pid>/fdinfo` sous Linux (AMD, Intel ; le pilote propriétaire de NVIDIA n'en donne
pas) ; macOS partage une seule mémoire. Moins de 16 Mo n'est pas affiché : ce sont des tampons du pilote, pas un modèle.
Les chiffres sont approximatifs. Les modèles des résumés et de la recherche continuent d'afficher la leur dans la barre
des onglets.

## Mises à jour

Voicer demande à sa page de projet si une nouvelle version est sortie : à l'ouverture de la fenêtre, puis une fois par
jour tant qu'il tourne, une heure après une vérification échouée, ou aussitôt avec **Rechercher des mises à jour** dans
les réglages (`UpdateViewModel` ; la fenêtre principale lui demande à chaque battement de son minuteur s'il est temps).
`ReleaseFeed` (Downloads) lit `updates.json` de la page en HTTPS et refuse une autre adresse et un fichier de plus de
64 Ko ; `ReleaseVersions` (Core) compare la version de la publication pour ce système avec celle du programme, trois
nombres au plus. Une version plus récente est un lien dans la barre des onglets, **Mise à jour disponible 1.2.3**, dont
le texte coule dans les couleurs du logo, et les réglages l'annoncent en rouge avec un bouton **Télécharger** des mêmes
couleurs ; la dernière version est annoncée en vert. L'application ne télécharge et n'installe rien elle-même : le lien
ouvre la page avec `?download=<système>.<champ>` (`ProjectSite.DownloadPage`), et la page télécharge aussitôt ce fichier
de la dernière publication. Le paquet est celui avec lequel le programme a été installé (`ReleasePackage`) :
l'installateur de Windows quand son programme de désinstallation se trouve à côté du programme, sinon le `.zip`
portable ; le `.deb` pour un programme dans `/opt/voicer`, sinon l'archive ; la version d'un Mac pour son processeur.

La recherche automatique peut être désactivée dans les réglages (**Rechercher automatiquement**, gardé sous
`updates.auto` dans `Data/settings.json`) ; la recherche par le bouton des réglages fonctionne dans tous les cas.

## Interface

Un seul thème sombre : la palette de RCynQ avec plus de lumière : l'accent luit autour des boutons principaux, de
l'onglet choisi, des barres de progression et d'un fichier glissé au-dessus de la zone de dépôt. La langue est choisie
au premier lancement d'après la langue du système et mémorisée ; en changer reformule chaque écran aussitôt
(`LocalizationSource`, `LocalizedViewModel`). Les menus des champs de texte et des textes sélectionnables sont ceux de
Voicer, dans la langue choisie : les menus du thème n'existent qu'en anglais.
Un clic hors d'un champ de texte lui retire le focus (`FocusRelease`) : le curseur n'y reste pas et le champ garde ce
qui a été saisi, comme lorsqu'on le quitte.
