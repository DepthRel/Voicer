using Voicer.Core.Enums;
using Voicer.Core.Playback;
using Voicer.Core.Synthesis;

namespace Voicer.UI.Services.Voices;

/// <summary>
/// <see cref="ISamplePreview"/> over the player of the history: the sample is written to a temporary file, played, and
/// the file given back when it stops; a timer notices that the sample has played to its end.
/// </summary>
public sealed class SamplePreview : ISamplePreview
{
    /// <summary>
    /// How often the end of the sample is looked for.
    /// </summary>
    private static readonly TimeSpan _checkInterval = TimeSpan.FromMilliseconds(250);

    /// <summary>
    /// The library that hands the samples out.
    /// </summary>
    private readonly IVoiceLibrary _library;

    /// <summary>
    /// Creates the player of a sound file of a known length.
    /// </summary>
    private readonly Func<string, TimeSpan, IAudioPlayer> _createPlayer;

    /// <summary>
    /// The clock of the timer.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// The thread the preview was created on, where the end of a sample is handled; <see langword="null"/> runs it on
    /// the timer.
    /// </summary>
    private readonly SynchronizationContext? _context;

    /// <summary>
    /// Guards what plays.
    /// </summary>
    private readonly Lock _gate = new();

    /// <summary>
    /// The player of the sample that plays, or <see langword="null"/>.
    /// </summary>
    private IAudioPlayer? _player;

    /// <summary>
    /// The temporary file of the sample that plays, or <see langword="null"/>.
    /// </summary>
    private string? _file;

    /// <summary>
    /// The timer that looks for the end of the sample, or <see langword="null"/>.
    /// </summary>
    private ITimer? _timer;

    /// <summary>
    /// The identifier of the sample that plays, or <see langword="null"/>.
    /// </summary>
    private long? _playingId;

    /// <summary>
    /// Initializes a new instance of the <see cref="SamplePreview"/> class.
    /// </summary>
    /// <param name="library">The library that hands the samples out.</param>
    /// <param name="createPlayer">Creates the player of a sound file of a known length.</param>
    /// <param name="time">The clock of the timer; the system clock by default.</param>
    public SamplePreview(IVoiceLibrary library, Func<string, TimeSpan, IAudioPlayer> createPlayer, TimeProvider? time = null)
    {
        _library = library ?? throw new ArgumentNullException(nameof(library));
        _createPlayer = createPlayer ?? throw new ArgumentNullException(nameof(createPlayer));
        _time = time ?? TimeProvider.System;
        _context = SynchronizationContext.Current;
    }

    /// <inheritdoc />
    public event EventHandler? Changed;

    /// <inheritdoc />
    public long? PlayingId
    {
        get
        {
            lock (_gate)
            {
                return _playingId;
            }
        }
    }

    /// <inheritdoc />
    public async Task ToggleAsync(VoiceSample sample, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sample);

        var playing = PlayingId;
        Stop();
        if (playing == sample.Id)
        {
            return;
        }

        var file = await _library.ExportAsync(sample.Id, cancellationToken);
        if (file is null)
        {
            return;
        }

        IAudioPlayer? player = null;
        try
        {
            player = _createPlayer(file, sample.Duration);
            player.Play();
        }
        catch
        {
            player?.Dispose();
            _library.Release(file);

            throw;
        }

        // A click on another sample while this one was prepared already started it: only the last one plays.
        Stop();
        lock (_gate)
        {
            _player = player;
            _file = file;
            _playingId = sample.Id;
            _timer = _time.CreateTimer(OnCheck, player, _checkInterval, _checkInterval);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <inheritdoc />
    public void Stop()
    {
        IAudioPlayer? player;
        string? file;
        ITimer? timer;
        lock (_gate)
        {
            player = _player;
            file = _file;
            timer = _timer;
            _player = null;
            _file = null;
            _timer = null;
            _playingId = null;
        }

        if (player is null)
        {
            return;
        }

        timer?.Dispose();
        player.Dispose();
        if (file is not null)
        {
            _library.Release(file);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Stop();
    }

    /// <summary>
    /// Stops the preview when its sample has played to its end.
    /// </summary>
    /// <param name="state">The player the timer was started for.</param>
    private void OnCheck(object? state)
    {
        if (state is not IAudioPlayer player || player.State == PlaybackState.Playing)
        {
            return;
        }

        if (_context is null)
        {
            StopIfStill(player);
        }
        else
        {
            _context.Post(_ => StopIfStill(player), null);
        }
    }

    /// <summary>
    /// Stops the preview when it still plays the given player, not a sample started since.
    /// </summary>
    /// <param name="player">The player that has ended.</param>
    private void StopIfStill(IAudioPlayer player)
    {
        lock (_gate)
        {
            if (!ReferenceEquals(_player, player))
            {
                return;
            }
        }

        Stop();
    }
}
