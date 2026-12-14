# Arquitetura do Voicer

[English](../En/Architecture.md) · [Deutsch](../De/Architecture.md) · [Español](../Es/Architecture.md) · [Français](../Fr/Architecture.md) · **Português** · [Русский](../Ru/Architecture.md)

O Voicer transforma em texto a fala de ficheiros de áudio e vídeo, e um texto em fala, no computador do utilizador. Os
separadores são Transcrição, Geração, Histórico e Definições.

## Projetos

| Projeto | Responsável por |
|---|---|
| `Sources/Core/Voicer.Localization` | os pacotes de idioma (`Languages/<code>.json`), `ILocalizer`, `LocalizedError` |
| `Sources/Core/Voicer.Core` | as pastas de dados (`AppPaths`), o catálogo de modelos e o seu armazenamento, os dispositivos de cálculo, as transcrições e a sua exportação para Markdown, o histórico dos reconhecimentos (`ITranscriptHistory`), os formatos multimédia, o protocolo do processo de trabalho |
| `Sources/Infrastructure/Voicer.Downloads` | transferências por HTTPS que continuam após uma interrupção e são verificadas por tamanho e SHA-256; o instalador dos modelos; a leitura da versão mais recente na página do projeto (`ReleaseFeed`) |
| `Sources/Infrastructure/Voicer.Media` | FFmpeg: encontrá-lo, instalar a build fixada no Windows, extrair o som de qualquer ficheiro como WAV de 16 kHz mono, comprimi-lo em Opus para o histórico, descodificar um som guardado para o leitor |
| `Sources/Infrastructure/Voicer.Storage` | a base de dados da pasta de dados (SQLite, `Data/voicer.db`): o histórico dos reconhecimentos e o seu som, a biblioteca de vozes |
| `Sources/Infrastructure/Voicer.LanguageModels` | o cliente de servidores de modelos de linguagem com a API compatível com OpenAI (LM Studio, Ollama, llama.cpp, Jan): a lista de modelos, as respostas em streaming |
| `Sources/Infrastructure/Voicer.Audio` | o leitor de um som guardado: `AudioPlayer` sobre o descodificador do FFmpeg e o dispositivo de som (OpenAL Soft); a gravação: `CaptureHost`, `CaptureSession`, `OpenAlMicrophones` |
| `Sources/Infrastructure/Voicer.Diagnostics` | o que um processo tira ao computador além do que o .NET diz: a memória da placa gráfica, lida dos contadores do Windows (pdh.dll) e das estatísticas DRM do Linux |
| `Sources/Speech/Voicer.Speech.Whisper` | Whisper através do Whisper.net: a lista de dispositivos, o reconhecimento, o anfitrião do processo de trabalho |
| `Sources/Speech/Voicer.Speech.Speakers` | a distinção dos oradores com o sherpa-onnx (`SherpaSpeakerDetector`), no processador, no processo de trabalho |
| `Sources/Speech/Voicer.Speech.Llama` | texto para fala com o llama.cpp: a sua build fixada e a sua instalação, os argumentos do llama-tts e o sintetizador que o executa para cada parte do texto; os llama-server dos modelos do Voicer (`LlamaModelServer`): da pesquisa por significado (`LlamaEmbeddingServer`) e dos resumos (`LlamaChatServer`), o seu estado e a sua paragem |
| `Sources/Apps/Voicer.UI` | a aplicação Avalonia (MVVM com CommunityToolkit.Mvvm); o mesmo programa é o processo de trabalho |
| `Sources/Apps/Voicer.Pages` | a página do projeto: ficheiros estáticos publicados pelo GitHub Pages |

As dependências apontam para dentro: o núcleo não conhece a interface, a rede nem o motor.

## Um reconhecimento

```
ficheiro (mp3, mp4, mkv, …)
  └─ FfmpegAudioExtractor ── ffmpeg ──► Data/Temp/<guid>.wav (16 kHz, mono, 16 bits)
       └─ ProcessWorkerClient ── Voicer.UI --worker --parent <pid> transcribe --model … --audio … --device <n>
            │                       [--vad …] [--segmentation … --embedding … --speakers <n>]
            └─ WorkerHost ─ WhisperSpeechEngine (Whisper.net, whisper.cpp; SherpaSpeakerDetector)
                 stdout: um objeto JSON por linha: FindingSpeakers…, ModelLoaded, Progress, Segment…, Done | Error
       ◄─ Transcript (segmentos, idioma detetado) ── o WAV é eliminado
```

`TranscriptionRunner` conduz os passos; `TranscriptionViewModel` mostra a etapa e o seu progresso, guarda o texto no
histórico e abre-o na janela do registo, que o volta a ler da base de dados e o exporta para Markdown
(`MarkdownTranscriptWriter`).

`WhisperSpeechEngine` descodifica cada janela de 30 segundos do som por si só (`n_max_text_ctx = 0`). Por omissão, o
whisper.cpp dá a cada janela o texto das anteriores como prompt, e `no_context` apaga esse texto apenas antes da
primeira janela: uma frase que o modelo repetiu uma vez, ou inventou sobre silêncio, volta então em cada janela
seguinte até ao fim de um ficheiro longo e afasta a fala real. As janelas são descodificadas por pesquisa em feixe de
largura 5, como faz o `whisper-cli`, com o recurso a uma temperatura mais alta (passo 0,2) para uma janela que sai
repetitiva (entropia abaixo de 2,4) ou insegura (log-probabilidade média abaixo de -1). `RepetitionGuard` deixa de
fora uma parte de três palavras ou mais que repete palavra a palavra uma das três últimas.

Antes do modelo, um detetor de fala encontra onde alguém fala: Silero VAD 6.2.0 no formato ggml (`SpeechDetectorModel`,
0,9 MB, fixado como todas as transferências, guardado em `Data/Models/silero-vad`), executado pelo whisper.cpp no
processador. `SpeechMap` junta os trechos de fala com pausas de 0,3 s, o modelo reconhece só esses trechos, e os tempos
de cada parte são convertidos de volta nos do ficheiro. O silêncio, a música e o ruído nunca chegam ao modelo, por isso
ele não inventa nada para eles (o Whisper escreve «Thank you.» sobre silêncio), e uma pausa longa não custa tempo. Um
ficheiro sem fala dá um texto vazio. O detetor vem com o primeiro modelo Whisper e também pode ser transferido sozinho
nas definições; o reconhecimento nunca o transfere por si. Sem ele é reconhecido todo o som, e a página indica-o antes,
com um acesso às definições (`SpeechDetectorSource`).

## Oradores

Com **Distinguir os oradores** no separador Transcrição, o texto é escrito por orador: `[Voz 1]: Tem a certeza?`, `[Voz
2]: Absolutamente!`. O processo de trabalho encontra os turnos das vozes em todo o som original antes de o modelo ser
carregado (`SherpaSpeakerDetector`, sherpa-onnx 2.0.4 com o seu ONNX Runtime, no processador, para que a placa gráfica
fique para o Whisper): o pyannote segmentation 3.0 do sherpa-onnx encontra os turnos, onde se fala e onde a voz muda (a
sua janela avança metade do seu comprimento, `WindowShiftRatio`, cinco vezes menos trabalho do que por omissão); o
modelo ERes2Net do 3D-Speaker (treinado no VoxCeleb, oradores de muitas línguas) dá a cada turno, a um longo em janelas
de 10 s, uma impressão da sua voz; e o `SpeakerClustering` (Core) agrupa as impressões. O agrupamento do sherpa-onnx não
é usado: junta dois grupos só quando todas as suas impressões estão próximas (ligação completa), por isso numa gravação
longa com ruído uma voz desfazia-se em dezenas (139 vozes numa defesa de tese de uma hora com cerca de seis pessoas). O
`SpeakerClustering` parte das impressões de trechos de 2 s ou mais e junta os grupos mais próximos enquanto as suas
impressões tiverem, em média e par a par, um cosseno de pelo menos 0,4 (ligação média; nos exemplos as impressões de uma
voz ficavam em 0,7 de mediana e as de duas vozes em 0,1; o cosseno das médias não serve, porque a média de um grupo
grande de várias vozes desliza para o som da sala, comum a todas as vozes); depois cada impressão vai para a média mais
próxima, as médias são recalculadas sobre todas as impressões e as vozes próximas juntam-se, até nada mudar; uma
impressão curta que não está perto de nenhuma voz toma a voz das vizinhas no tempo. Sem um número escolhido pelo
utilizador encontram-se no máximo 10 vozes, e uma voz com menos de 1 % da fala (pelo menos 2 s) junta-se à mais próxima;
um número escolhido (de 2 a 10) mantém-se tal como está. Ambos os modelos estão fixados
(`SpeechDetectorModel.SpeakerSegmentation`, `SpeakerEmbedding`; 6 e 26 MB, `Data/Models/speakers`) e são transferidos
apenas nas definições (`SpeakerModelSource`): ligar as vozes sem eles abre as definições no seu lugar, e um
reconhecimento que pede as vozes sem eles é interrompido e leva lá. O sherpa-onnx recebe os caminhos como cadeias
estreitas, por isso no Windows um caminho fora do ASCII segue na sua forma curta 8.3 (`NativePaths`). A pesquisa indica
o seu progresso (`FindingSpeakers`); no processador da máquina de desenvolvimento uma hora de som demora cerca de três
minutos.

Depois o Whisper dá os momentos de cada token, e `SpeakerAssigner` (Core) dá a cada frase a sua voz: a que fala no meio
de cada token, a mais próxima numa pausa; uma frase em que a voz muda é cortada onde começa uma palavra, e um pedaço com
menos de 0,3 s junta-se ao vizinho. Uma frase sem momentos dos tokens recebe a voz que fala mais tempo sobre ela. As
vozes são numeradas pela ordem em que falam pela primeira vez, e a página chama-lhes «Voz 1», «Voz 2» na língua da
interface (`Speaker.Default`). `TranscriptLayout` escreve um parágrafo por turno sob o nome, `[Nome]: frase`, e as
frases seguintes do turno em linhas próprias; o nome não faz parte de nenhuma frase, por isso as marcas do leitor, as
correções e a pesquisa nunca lhe tocam, e duas vozes com o mesmo nome são um só orador. A exportação para Markdown
escreve `**Nome:** texto`.

## Porquê um processo de trabalho

O whisper.cpp corre em código nativo, sobre os controladores da placa gráfica. Um controlador que falha (na máquina de
desenvolvimento, uma GPU AMD integrada falha dentro do Vulkan ao carregar um modelo) termina todo o processo. Por isso
o motor nunca corre na janela: o programa inicia-se a si próprio com `--worker` para cada comando, lê as suas linhas
JSON e transforma uma falha numa mensagem (`WorkerSession`). O processo de trabalho segue o id de processo dado com
`--parent` e para quando a aplicação termina. Cancelar um reconhecimento termina o processo de trabalho de imediato.

## Dispositivos

`GgmlDeviceProbe` pergunta à biblioteca ggml do runtime que o Whisper.net carregou (`ggml_backend_dev_*`) pelos seus
dispositivos, com a sua memória livre e total. O whisper.cpp numera as placas gráficas (dedicadas e integradas) pela
ordem deste registo, por isso o índice mostrado é exatamente o `GpuDevice` que o motor usa; o processador é `-1`. Os
runtimes são o de CPU (com Metal no Apple silicon) e o Vulkan (Windows e Linux, qualquer placa gráfica). É
pré-selecionada uma placa dedicada, depois uma integrada, depois o processador. Se o processo de trabalho não conseguir
listar os dispositivos, é oferecido só o processador.

## Modelos e ferramentas

O catálogo (`SpeechModelCatalog`) contém os modelos Whisper multilingues comprovados nos ficheiros ggml do whisper.cpp,
do mais pesado ao mais leve: large-v3, large-v3-turbo, medium e small (tiny e base perdem demasiada precisão). Cada
modelo vem nas quantizações que o whisper.cpp publica para ele (`ModelQuantization`): F16 (precisão total), Q8 e Q5; o
large-v3 não tem Q8. Cada ficheiro é fixado por tamanho e SHA-256. As definições mostram um cartão por modelo com uma
escolha de quantização; um ficheiro é transferido para a pasta da sua família, `Data/Models/<family>`, por isso várias
quantizações de um modelo convivem lado a lado, e o reconhecimento lista cada ficheiro transferido como
`<nome> <quantização>`. A parte recebida espera em `<file>.part`, por isso uma transferência interrompida continua, e
o ficheiro só é usado depois de a sua soma de verificação coincidir. O FFmpeg é instalado da mesma forma no Windows (a
build essentials 9.0.2 da Gyan em `Data/Tools/FFmpeg`); sem ela, e no Linux e no macOS, é usado o FFmpeg do sistema,
encontrado no `PATH` e nos locais habituais dos gestores de pacotes.

As definições mantêm os modelos fora do caminho: uma linha por catálogo diz quantos modelos estão transferidos, e o
seu botão abre uma janela com um cartão por modelo (`ModelCatalogViewModel`, `ModelsWindow`). Um modelo transferido
tem um cartão iluminado marcado como recebido; um modelo que funciona bem só no processador (Whisper Small, Kokoro)
mostra isso como vantagem. Os modelos de voz e o llama.cpp estão descritos em [Geração de voz](#geração-de-voz).

Nada é transferido nas costas do utilizador: cada modelo e cada ferramenta são transferidos nas definições quando o
utilizador o pede. As definições assinalam o que ainda não está transferido (cor e sinal de aviso), e uma página a que
falta algo di-lo antes de o utilizador tentar, com um botão que abre as definições nesse lugar e o realça por um momento
(`SettingsSection`, `MainViewModel.ShowSettings`). Do mesmo modo levam lá os erros do reconhecimento e da geração e uma
pergunta ao histórico sem modelo de resumos.

## Histórico

Cada texto reconhecido vai para a base de dados SQLite da pasta de dados, `Data/voicer.db`
(`SqliteTranscriptHistory` através do Microsoft.Data.Sqlite): uma linha de `records` por reconhecimento (ficheiro,
modelo, dispositivo, idioma, hora com o seu desvio UTC, duração, o início do texto) e os seus fragmentos em
`segments`. A versão do esquema é guardada em `PRAGMA user_version`; um ficheiro de uma versão mais recente é
recusado. Os registos são numerados sem reutilizar números (`AUTOINCREMENT`, versão de esquema 7), por isso uma página
que ainda guarda o número de um registo apagado nunca abre nem altera outro. Um registo sabe como foi feito (`kind`, versão de esquema 5): um reconhecimento ou uma fala gerada; o
separador Histórico marca assim cada registo e lista-os do mais recente para o mais antigo; um registo abre-se na sua
janela, lido da base de dados, e pode ser eliminado após uma confirmação. A eliminação é física: `secure_delete`
sobrescreve as linhas eliminadas e `auto_vacuum = INCREMENTAL` devolve as páginas libertadas ao sistema de ficheiros,
por isso o texto já não está no ficheiro. O armazenamento descreve as suas falhas como `IOException` com um texto
localizado; as páginas mostram-nas.

Um fragmento guarda a sua voz (`segments.speaker`, vazio sem vozes) e um registo os nomes das suas vozes (`speakers`,
versão 8 do esquema). A janela de um registo mostra as vozes com um campo cada: um nome novo, reduzido a uma linha de
60 caracteres no máximo (`SpeakerNames`), é guardado com Enter ou ao sair do campo, e o texto, a exportação, o resumo e
o início do texto na lista mostram-no de imediato; Escape repõe o nome guardado (`InlineEdit`).

Após um reconhecimento, `RecordKeeper` comprime a primeira faixa de som do ficheiro com o FFmpeg em Opus (mono,
48 kHz, 32 kbit/s, cerca de 14 MB por hora, `Data/Temp/Audio`) e guarda-a com o texto numa só transação: a tabela
`audio` (versão de esquema 2), lida e escrita em streaming com `SqliteBlob`, nunca inteira em memória. Um som que não
pode ser comprimido (sem `libopus` no FFmpeg do sistema, por exemplo) deixa o texto guardado sem ele e uma nota na
página. A duração de um registo com som é a duração do som.

A janela de um registo tem o leitor em cima e o texto em baixo. `RecordViewer` escreve o som num ficheiro temporário
enquanto a janela está aberta. `AudioPlayer` executa o FFmpeg (`FfmpegPcmDecoder`) a partir do momento escolhido à
velocidade escolhida (o filtro `atempo` mantém o tom da voz; de metade a dobro da velocidade) e passa as suas amostras
em bruto (16 bits mono 48 kHz) ao OpenAL Soft (`OpenAlOutput`: uma fonte com quatro buffers de 100 ms); as suas
poucas funções são ligadas por `OpenAlNative`, e a biblioteca nativa vem do pacote `Silk.NET.OpenAL.Soft.Native`. Um
salto ou uma velocidade nova inicia uma nova execução do descodificador; a posição é o início da execução mais o que
o dispositivo reproduziu vezes a velocidade. Os botões saltam dez segundos para trás e para a frente; o cursor é
aplicado na atualização seguinte da janela (cinco vezes por segundo), por isso arrastá-lo não inicia o FFmpeg para
cada píxel.

Enquanto o som toca, a frase que está a ser dita fica marcada no texto como num teleponto: texto escuro sobre um marcador
quente, diferente do azul de uma seleção, com o texto já dito um pouco esbatido e a espessura da letra igual, para que as linhas nunca voltem a quebrar
(`TextMarks`); fica à vista (`TranscriptLayout`; a janela segue o leitor cinco vezes por segundo e só desloca o texto
quando a frase sai da vista). **Sincronizar** no leitor marca a frase do seu momento, mesmo antes de o som tocar, e
coloca-a no meio do texto (`PrompterScroll.Center`); a partir daí o texto volta a seguir o som. O menu do texto também começa
com **Sincronizar**: leva o som à palavra clicada, ou ao início de uma seleção, e leva o texto até lá; um registo guarda
os tempos das suas frases, não das suas palavras, por isso o momento de uma palavra sai da sua parte na frase
(`TranscriptLayout.MomentAt`).
Na janela de um registo, a barra de espaço reproduz ou pausa o som e as setas saltam dez segundos para trás e para a
frente (`PlayerKeys`); enquanto se escreve ou corrige um texto, ou há uma lista aberta, as teclas fazem o habitual.
As vozes de um registo
são um cartão de pílulas sob o leitor, no máximo duas filas com deslocamento, para que o texto mantenha o seu lugar seja
qual for o número de vozes. O texto de um reconhecimento pode ser corrigido a partir do menu do texto: uma palavra ou
uma seleção, escrita de novo ou eliminada, com o som em pausa entretanto. Os fragmentos reconhecidos em `segments` nunca
mudam: uma correção é uma linha de `corrections` (versão 6 do esquema: a frase, a posição e o comprimento no seu texto
aparado, o pedaço reconhecido, a substituição, a hora) que se sobrepõe a eles (`TranscriptCorrections`, Core). Uma
correção sobre outra junta-se a ela, de modo que o pedaço reconhecido continua a ser o texto do Whisper; repô-lo retira
a correção, e uma linha que já não encaixa no texto é ignorada. Um local corrigido aparece sublinhado e indica o que ali
foi reconhecido; o menu repõe-no. Guardar as correções volta a escrever as passagens do registo e o início do seu texto
na lista na mesma transação; os vetores das novas passagens são calculados pela pesquisa seguinte. A exportação, um novo
resumo e as perguntas usam o texto corrigido; uma fala gerada é o que foi dito e não é corrigida.

## Resumos

Um resumo é escrito por um modelo de linguagem num servidor que é do utilizador: LM Studio, Ollama, llama.cpp
(`llama-server`), Jan ou outro com a API compatível com OpenAI. As definições guardam o seu endereço, uma chave
opcional, o modelo e o contexto com que está carregado (`summary.*` em `Data/settings.json`); os modelos são listados
por `GET models`. Nessa altura o motor de fala já não está em memória: o seu processo de trabalho terminou com o
reconhecimento.

`Summarizer` (Core) ajusta o texto ao contexto: um texto que cabe é resumido num pedido; um mais longo é cortado por
`TextChunker` (linhas, depois frases, também após os sinais finais do chinês, do japonês, das escritas da Índia e do
árabe, depois palavras, depois carateres inteiros) em partes que cabem segundo a estimativa de `TokenBudget` (uma letra
de uma escrita com palavras conta como 0,4 de token; um sinal do chinês, do japonês, do coreano, do tailandês ou de
uma escrita da Índia, como um token inteiro, por isso esse texto recebe partes mais pequenas), cada parte dá notas, e as notas são juntas no resumo (primeiro por grupos quando juntas são demasiado longas, no máximo três
rondas). As instruções vêm do pacote de idioma (`Summary.Prompt.*`), por isso o resumo está no idioma da interface.
`ReasoningFilter` retira o `<think>…</think>` dos modelos que raciocinam. `OpenAiCompatibleClient` recebe a resposta
em streaming (`stream: true`, server-sent events; um servidor que responde de uma vez também é compreendido) e descreve
as suas falhas: um servidor que não responde, uma recusa com o seu código e mensagem, uma resposta que não se consegue
ler.

O resumo é guardado com o seu registo (`summaries`, versão de esquema 3: texto, modelo, hora) e substituído por um
novo; vai com o registo. A página Transcrição oferece «Resumir o texto» após um reconhecimento e abre a janela do
registo quando termina; a janela mostra o resumo sob o texto, escreve-o (de novo) e mostra-o à medida que chega. A
exportação para Markdown põe o resumo antes do texto.

As definições guardam uma única escolha do que escreve os resumos e as respostas (`ModelSource`, guardada como
`summary.source`): desligado, um modelo leve do Voicer ou um modelo do servidor. A ligação ao servidor (o seu endereço,
a sua chave e os seus modelos) é uma secção própria, partilhada pelos resumos e pela pesquisa. Os modelos do Voicer são
o Qwen3-4B-Instruct-2507 e o Qwen3-1.7B (Apache-2.0, GGUF Q4_K_M, cerca de cem línguas); são mais fracos do que um
modelo completo de um servidor, e as definições dizem-no. O primeiro instalado corre no `llama-server` da build fixada
(`LlamaChatServer`), como o modelo da pesquisa: só em 127.0.0.1, numa porta livre, com uma chave aleatória, um slot com
um contexto de 8192 tokens; `--reasoning-budget 0` impede o Qwen3-1.7B de raciocinar em voz alta. `ChatModelSource`
abre uma sessão para um resumo ou uma pergunta e mantém o servidor até ela terminar. Cada modelo do Voicer em memória é
mostrado na barra de separadores de todas as páginas, com a memória que ocupa e um botão que o retira da memória de
imediato, mesmo enquanto trabalha: esse trabalho falha com uma mensagem de que o modelo foi retirado da memória, e o
pedido seguinte volta a iniciá-lo. Um modelo do Voicer cuja fonte deixou de estar escolhida também é retirado da
memória.

## Pesquisa e perguntas

O separador Histórico pesquisa nos registos e responde a perguntas sobre eles (`Core/Search`). Quando um registo é
guardado, os seus fragmentos são agrupados em excertos de cerca de 600 caracteres com os seus momentos
(`PassageBuilder`): a unidade que a pesquisa encontra, que o modelo lê e para a qual o leitor salta (versão de esquema
4: `passages`; os registos guardados antes são indexados na atualização).

- **Por palavras**: o índice FTS5 `passages_fts` (`unicode61`, sem diacríticos, ordenado por BM25). Uma palavra é
  feita de letras, números e dos sinais unidos às letras (`categories 'L* N* Co M*'`, versão de esquema 7), por isso
  uma palavra em hindi, bengali ou tailandês fica inteira. `FullTextQuery` transforma o que o utilizador escreveu numa
  consulta segura: as palavras entre aspas formam uma frase; as outras são procuradas pelo seu início sem a última ou
  as duas últimas letras, por isso outras formas coincidem (*contracts* encontra *contract* e *contracted*); uma
  palavra com um dígito é procurada inteira; qualquer palavra basta, e mais palavras sobem na ordenação. Só os
  carateres das palavras chegam ao índice. O chinês e o japonês escrevem-se sem espaços, por isso o índice toma uma
  sequência inteira dos seus sinais como uma palavra: esse texto só é encontrado pelo seu início, e melhor pelo
  significado.
- **Por significado**: um modelo de embeddings no mesmo servidor (`POST embeddings`), escolhido nas definições ao lado
  do modelo dos resumos; um multilingue (bge-m3, multilingual-e5) para fala que não seja em inglês. Antes de uma
  pesquisa, cada excerto sem vetor desse modelo recebe um, dezasseis por pedido (a indexação é mostrada); os vetores
  são normalizados e guardados por modelo em `embeddings`, por isso mudar de modelo indexa de novo sem perder os
  antigos. Os mais próximos são encontrados por cosseno em memória: milhares de excertos levam milissegundos e não é
  precisa nenhuma extensão nativa. `EmbeddingText` acrescenta os prefixos que algumas famílias esperam
  (`query:`/`passage:` do e5, `search_query:`/`search_document:` do nomic).
  O modelo pode ser um do Voicer: bge-m3 (MIT), transferido nas definições e executado pelo `llama-server` da mesma
  build fixada (`LlamaEmbeddingServer`): só em 127.0.0.1, numa porta livre, com uma chave aleatória; iniciado pela
  primeira pesquisa, retido por cada pedido, parado após cinco minutos sem pedidos, ao pará-lo nas definições e com a
  aplicação. As definições mostram o seu estado, a memória e a parte do processador do seu processo.
  A chave de um servidor do Voicer é dada no seu ambiente (`LLAMA_API_KEY`), nunca entre os seus argumentos, que
  qualquer utilizador do computador pode ler. No Windows cada processo do llama.cpp entra num objeto de tarefa (job
  object) que o sistema termina com a aplicação, seja como for que ela termine; cada servidor é também anotado em
  `Data/Temp/Servers` (`ServerProcessRegistry`), por isso o arranque seguinte termina no Linux e no macOS um servidor
  deixado por uma execução que falhou.
  A secção «Modelos da pesquisa no histórico» das definições guarda uma única escolha da fonte (`ModelSource`, guardada como
  `search.source`): desligada, um modelo do Voicer ou um modelo de embeddings do servidor; uma escolha que ainda não
  está pronta (modelo não transferido, falta o llama.cpp, nenhum modelo do servidor escolhido) pesquisa por palavras e
  diz porquê. Antes da primeira escolha a fonte segue o que está instalado. Quando a fonte é o servidor, a sua
  verificação nas definições pede um vetor ao modelo escolhido, por isso um modelo de chat escolhido por engano é
  assinalado aí (o LM Studio responde com um enganador «No models loaded»).
- **Fusão**: as duas listas são combinadas por Reciprocal Rank Fusion (k = 60), como a pesquisa híbrida do
  Elasticsearch. Sem modelo de embeddings, a pesquisa é só por palavras.
- **Marcas**: um excerto encontrado mostra as palavras da consulta a negrito sobre fundo de destaque, reconhecidas pelos
  mesmos inícios que o índice procurou (`SearchMarks`), e começa perto da primeira quando ela está longe. Aberta a
  partir da pesquisa, a gravação desloca-se até ao excerto, mostra-o sobre fundo de destaque e toca desde o seu início.
- **Perguntas** (geração aumentada por recuperação, `RecordQuestions`): os melhores excertos que cabem no contexto são
  dados ao modelo dos resumos, numerados com o seu ficheiro, data e hora; as instruções do pacote de idioma dizem-lhe
  que responda só a partir deles e os cite como [1], [2]. A resposta chega em streaming; as suas fontes aparecem por
  baixo. Nada encontrado significa nenhum pedido.

Um excerto encontrado abre o seu registo com o leitor no início do excerto. Os excertos, o seu índice (FTS5
`secure-delete`) e os seus vetores vão com o registo e não ficam no ficheiro.

Alguns servidores põem toda a resposta de um modelo em `reasoning_content` quando o modelo nunca fecha o seu
raciocínio; `OpenAiCompatibleClient` usa-a então em vez de não devolver nada.

## Geração de voz

O separador Geração lê um texto com um modelo de voz livre neste computador, para uma narração de até dezenas de
minutos. Os modelos (`VoiceModelCatalog`) são os ficheiros GGUF que o próprio projeto llama.cpp converte e publica
(ggml-org no Hugging Face), cada um fixado por tamanho e SHA-256 numa revisão fixa do seu repositório: Qwen3-TTS 1.7B
Base (Apache-2.0, dez idiomas, a voz de uma amostra), Chatterbox Turbo (MIT, inglês, uma voz incorporada ou uma
amostra), Kokoro 82M (Apache-2.0, inglês, 28 vozes incluídas, rápido no processador) e Chatterbox Multilingual (MIT,
23 idiomas). Um modelo são dois ficheiros, os seus pesos e o seu projetor (`mmproj`: o codec de áudio, as vozes, o
codificador do orador), transferidos para `Data/Models/<id>`.

Correm no llama.cpp (MIT). A aplicação instala uma versão fixada dele (`LlamaCppPackage`) em
`Data/Tools/LlamaCpp/<release>`: a build Vulkan em Windows e Linux x64, a build Metal em macOS arm64; o arquivo é
descompactado à parte, cada entrada é verificada para ficar dentro da pasta, e é posto no lugar inteiro. Um llama.cpp
do sistema não é usado: os modelos precisam da versão com que foram verificados.

```
texto
  └─ SpeechScript: uma linha é um parágrafo, um parágrafo é cortado entre frases em partes de até 250 caracteres
       ├─ amostra (opcional): a biblioteca de vozes ── FfmpegVoiceSampleExtractor ── primeiros 30 s, mono, WAV de 24 kHz
       └─ para cada parte: LlamaTtsSynthesizer ── llama-tts -m … -mm … -p <parte> --output part-N.wav
                     [--tts-lang] [--tts-voice] [--tts-speaker-file] [--device VulkanN | none]
  └─ WaveJoiner: as amostras copiadas tal como estão, 250 ms de silêncio entre frases, 650 ms entre parágrafos
       ◄─ Data/Temp/Generation/<guid>/<primeiras palavras>.wav + um fragmento por parte com os seus momentos
```

Cada parte é lida por um processo próprio, iniciado sem shell: o modelo é carregado, fala e sai da memória com o
processo, por isso nada dele fica após a geração, e uma falha nativa de um controlador de vídeo termina só esse
processo; as suas últimas linhas de registo descrevem a falha. Cancelar termina o processo de imediato e elimina a
pasta da geração. O dispositivo é o do reconhecimento: o índice de uma placa gráfica entre as GPU do ggml é o
`VulkanN` do llama.cpp; o processador recebe `--device none -ngl 0`; no macOS, o Metal escolhe o seu dispositivo
sozinho.

O resultado é reproduzido na página (o leitor do histórico) e guardado como WAV onde o utilizador escolher; vai para o
histórico como um reconhecimento, com o seu som comprimido em Opus, marcado como geração. O modelo, o idioma, a voz e
a amostra da última geração são lembrados (`generation.*` em `Data/settings.json`; a amostra pelo seu número na
biblioteca, `generation.sample-id`), por isso uma série de gravações mantém uma mesma voz.

As amostras vivem na biblioteca de vozes, uma tabela da mesma base de dados (`voice_samples`, versão 9 do esquema,
`SqliteVoiceSampleStore`): um nome e uma descrição de uma linha cada (60 e 120 caracteres no máximo,
`VoiceSampleText`), de onde veio a amostra, a sua duração e hora, e o seu som em FLAC (os primeiros 30 segundos de um
ficheiro, mono, 48 kHz, `FfmpegVoiceSampleEncoder`), que entra e sai com `SqliteBlob` e é sobrescrito ao ser eliminado.
A janela da biblioteca adiciona uma amostra a partir de qualquer ficheiro de áudio ou vídeo, reprodu-la
(`SamplePreview`), edita o nome e a descrição na própria linha (Enter ou sair do campo guarda, Escape repõe) e elimina-a
após confirmação; a biblioteca guarda a sua própria cópia, por isso um ficheiro movido ou apagado não leva a amostra
consigo. Para uma geração, `VoiceLibrary` escreve a amostra escolhida em `Data/Temp/Audio`, `FfmpegVoiceSampleExtractor`
prepara-a como antes e o ficheiro é removido depois. O caminho de uma amostra lembrado por uma versão anterior à
biblioteca (`generation.sample`) é trazido para a biblioteca uma vez; um caminho cujo ficheiro já não existe é
esquecido.

Uma amostra também pode ser gravada com um microfone na janela da biblioteca. O som é captado pelo processo de
gravação: o mesmo programa iniciado com `--capture --parent <pid>` (`CaptureHost`), sem shell, como o worker, de modo
que uma falha nativa de uma interface de áudio termina esse processo, não a janela. A janela escreve comandos na sua
entrada padrão e lê eventos da sua saída padrão, um objeto JSON por linha (`CaptureProtocol`): listar as fontes, abrir
ou fechar uma (o seu nível é comunicado dez vezes por segundo), começar uma gravação numa pasta, pausar, retomar, parar.
Durante a gravação, `CaptureSession` escreve cada fonte aberta numa faixa WAV própria (mono, 48 kHz, 16 bits,
`WaveTrackWriter`) com o momento da gravação em que começou, sem contar as pausas (`RecordingTimeline`); o cabeçalho de
uma faixa é atualizado após cada pedaço, por isso uma faixa continua legível quando o processo termina de repente. Os
microfones vêm dos dispositivos de captura do OpenAL Soft (`OpenAlMicrophones`), o predefinido primeiro. O processo
termina, fechando as suas faixas, quando a sua entrada é fechada ou a aplicação termina. O painel da biblioteca grava
até 30 segundos em `Data/Temp/Recordings`, avisa quando o microfone fica em silêncio (um microfone que o sistema
operativo não deixa as aplicações usar dá silêncio), lembra o microfone (`capture.microphone`) e guarda a gravação com
`FfmpegVoiceSampleEncoder` como um ficheiro.

O separador Transcrição grava som pelo mesmo processo. O seu painel lista os microfones e as aplicações que reproduzem
som, cada um com uma caixa de verificação e o seu nível; a lista é pedida de novo a cada dois segundos, por isso uma
aplicação que começa a tocar aparece e uma marcada que volta é aberta de novo. Durante a gravação, marcar uma fonte
acrescenta uma faixa a partir desse momento e desmarcá-la fecha a sua faixa. Uma faixa que deixa de receber amostras
durante algum tempo (uma aplicação em silêncio) é preenchida com silêncio, mantendo o tempo da gravação. As faixas e o
seu manifesto (`manifest.json`, `RecordingStore`) ficam em `Data/Recordings/<hora>-<id>`; depois de Parar, o FFmpeg
nivela cada faixa (`dynaudnorm`), coloca-a no seu momento (`adelay`) e soma-as (`amix … normalize=0`) num ficheiro FLAC com
o nome da hora de início (`FfmpegRecordingMixer`, `RecordingMixdown`), que passa a ser a fonte do separador. A gravação
fica até o seu registo entrar no histórico com o som (o manifesto é então marcado); uma fonte que é uma gravação ainda
fora do histórico pergunta antes de outra fonte a substituir. A primeira janela sobre a pasta de dados oferece restaurar
uma gravação por terminar (mistura as faixas que uma falha deixou; uma faixa cortada recebe a duração que o seu ficheiro
WAV contém). Na janela corre uma gravação de cada vez (`RecordingGate`); uma gravação com mais de um minuto só é
descartada depois de uma pergunta.

O som de uma única aplicação é captado no Windows 10 2004 e posteriores pelo loopback de um processo (WASAPI,
`ActivateAudioInterfaceAsync` com `PROCESS_LOOPBACK_MODE_INCLUDE_TARGET_PROCESS_TREE`, `WasapiApplications`): as
aplicações são os processos com uma sessão de áudio de um dispositivo de saída ativo, cada um atribuído à aplicação que o
iniciou (`ApplicationGrouping`: o WebView2 do Teams conta como Teams), e identificadas pelo nome do seu programa, que é
lembrado (`capture.sources`). No Linux, `pactl -f json list sink-inputs` lista os fluxos que as aplicações reproduzem e
`parec --monitor-stream` grava o fluxo da escolhida, ambos iniciados sem shell (`PulseApplications`); quando o seu fluxo
termina, é seguido o fluxo seguinte da mesma aplicação. No macOS e em Windows mais antigos só são oferecidos os
microfones. Uma aplicação dentro de um navegador não pode ser separada do resto do navegador.

Uma voz de um registo com som guardado torna-se uma amostra da biblioteca de vozes a partir da janela do registo: os seus
fragmentos são escolhidos dos mais longos para os mais curtos, nenhum com menos de um segundo, até 30 segundos
(`SampleSegments`), cortados do som guardado e unidos pelo FFmpeg (`FfmpegVoiceSampleCutter`), ouvidos, nomeados (é
oferecido o nome da voz) e guardados como amostra do histórico.

## Pasta de dados

`AppPaths` escolhe a pasta de dados: `--data <folder>`; senão, `Data` ao lado do marcador `voicer.portable` de um
pacote; senão, `Data` ao lado do programa; e quando essa pasta não permite escrita (Program Files, `/opt`), o perfil do
utilizador (`%LOCALAPPDATA%\Voicer\Data`, `~/.local/share/Voicer/Data`).

A primeira janela sobre uma pasta de dados retém o seu ficheiro de bloqueio, `Data/voicer.lock` (`DataFolderLock`); só
essa janela limpa o que execuções anteriores deixaram em `Data/Temp`, por isso uma segunda janela não apaga os
ficheiros de som com que a primeira trabalha. O ficheiro das definições é substituído de forma atómica a cada
alteração; um ficheiro que não pode ser lido nesse momento (outro programa retém-no) não é escrito por cima, por isso
uma alteração nunca apaga as outras definições.

Uma falha da janela que nada previa não termina a aplicação: `App` apanha-a no dispatcher, escreve-a em
`Data/errors.log` (`ErrorLog`: o momento, o tipo, a mensagem e a pilha; o ficheiro recomeça depois de 1 MB) e mostra
um aviso com o caminho do registo, um de cada vez.

## Recursos

Enquanto um reconhecimento ou uma geração corre, o seu cartão de progresso mostra discretamente, à direita da etapa, o
que tira ao computador: a parte de todos os núcleos do processador, a memória (conjunto de trabalho) e a memória da
placa gráfica; no fim, o aviso do resultado guarda a memória máxima e o processador em média. Quem lança os processos do
trabalho regista-os (`ProcessTracker`: o processo de trabalho de um reconhecimento, cada llama-tts de uma geração), e a
janela lê-os a cada segundo fora da thread da interface (`ResourceMeter`). A memória da placa gráfica vem do sistema
(`Voicer.Diagnostics`): os contadores «GPU Process Memory» do Windows (a memória própria da placa, ou a partilhada de
uma placa integrada no processador) e as estatísticas DRM em `/proc/<pid>/fdinfo` no Linux (AMD, Intel; o controlador
proprietário da NVIDIA não as dá); o macOS partilha uma só memória. Menos de 16 MB não é mostrado: são buffers do
controlador, não um modelo. Os números são aproximados. Os modelos dos resumos e da pesquisa continuam a mostrar a sua
na barra de separadores.

## Atualizações

O Voicer pergunta à página do projeto se saiu uma versão nova: ao abrir a janela, depois uma vez por dia enquanto
funciona, uma hora após uma verificação falhada, ou de imediato com **Procurar atualizações** nas definições
(`UpdateViewModel`; a janela principal pergunta-lhe a cada tique do seu temporizador se já é altura). `ReleaseFeed`
(Downloads) lê `updates.json` da página por HTTPS e recusa outro endereço e um ficheiro com mais de 64 KB;
`ReleaseVersions` (Core) compara a versão da publicação para este sistema com a do programa, três números no máximo. Uma
versão nova é uma ligação na barra dos separadores, **Atualização disponível 1.2.3**, cujo texto flui nas cores do
logótipo, e as definições indicam-na a vermelho com um botão **Transferir** das mesmas cores; a versão mais recente é
indicada a verde. A aplicação não transfere nem instala nada por si: a ligação abre a página com
`?download=<sistema>.<campo>` (`ProjectSite.DownloadPage`), e a página transfere de imediato esse ficheiro da última
publicação. O pacote é aquele com que o programa foi instalado (`ReleasePackage`): o instalador do Windows quando o seu
desinstalador está junto ao programa, senão o `.zip` portátil; o `.deb` para um programa em `/opt/voicer`, senão o
arquivo; a versão de um Mac para o seu processador.

A procura automática pode ser desligada nas definições (**Procurar automaticamente**, guardada como `updates.auto` em
`Data/settings.json`); a procura pelo botão das definições funciona sempre.

## Interface

Um único tema escuro: a paleta do RCynQ com mais luz: o acento brilha à volta dos botões principais, do separador
escolhido, das barras de progresso e de um ficheiro arrastado sobre a área de largar. O idioma é escolhido no primeiro
início a partir do idioma do sistema e lembrado; mudá-lo volta a redigir cada ecrã de imediato (`LocalizationSource`,
`LocalizedViewModel`). Os menus dos campos de texto e dos textos selecionáveis são os do Voicer, no idioma escolhido: os
menus do tema só existem em inglês.
Um clique fora de um campo de texto tira-lhe o foco (`FocusRelease`): o cursor não fica lá e o campo guarda o que foi
escrito, como ao sair dele.
