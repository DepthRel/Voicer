using FluentAssertions;
using Voicer.Core.Speakers;

namespace Voicer.Core.Tests;

/// <summary>
/// Tests of how the voices of a sound are told apart from the prints of its stretches.
/// </summary>
public sealed class SpeakerClusteringTests
{
    /// <summary>
    /// The length of the made-up prints.
    /// </summary>
    private const int DIMENSION = 16;

    /// <summary>
    /// Makes the noise of the prints the same in every run.
    /// </summary>
    private readonly Random _random = new(7);

    /// <summary>
    /// Two voices that take turns are told apart and numbered in the order they first speak.
    /// </summary>
    [Fact]
    public void Assign_TellsTwoVoicesApart()
    {
        var stretches = Enumerable.Range(0, 20).Select(i => Stretch(i * 5, 4, voice: i % 2 == 0 ? 3 : 1)).ToList();

        var turns = SpeakerClustering.Assign(stretches, 0);

        turns.Select(t => t.Speaker).Should().Equal(Enumerable.Range(0, 20).Select(i => i % 2));
    }

    /// <summary>
    /// One voice whose prints wander (a lecture with noise, a microphone moved) stays one voice: groups are joined by how
    /// close they are on average, not by their farthest prints.
    /// </summary>
    [Fact]
    public void Assign_KeepsAWanderingVoiceWhole()
    {
        var stretches = Enumerable.Range(0, 300).Select(i => Stretch(i * 6, 5, voice: 0, noise: 0.7)).ToList();

        var turns = SpeakerClustering.Assign(stretches, 0);

        turns.Select(t => t.Speaker).Distinct().Should().Equal(0);
    }

    /// <summary>
    /// A long talk of one voice and the questions of six others, all heard through one room and microphone, keep their
    /// voices apart: the sound every voice shares does not make the large groups look alike.
    /// </summary>
    [Fact]
    public void Assign_KeepsVoicesOfOneRoomApart()
    {
        var stretches = Enumerable.Range(0, 200).Select(i => Stretch(i * 6, 5, voice: 1, room: 0.8)).ToList();
        stretches.AddRange(Enumerable.Range(0, 80).Select(i => Stretch(1200 + (i * 6), 5, voice: 2 + (i % 6), room: 0.8)));

        var turns = SpeakerClustering.Assign(stretches, 0);

        turns.Take(200).Select(t => t.Speaker).Distinct().Should().Equal(0);
        turns.Skip(200).Select(t => t.Speaker).Should().Equal(Enumerable.Range(0, 80).Select(i => 1 + (i % 6)));
    }

    /// <summary>
    /// Without a chosen count at most ten voices are found, however many the prints suggest.
    /// </summary>
    [Fact]
    public void Assign_FindsAtMostTenVoices()
    {
        var stretches = Enumerable.Range(0, 15 * 6).Select(i => Stretch(i * 5, 4, voice: i % 15)).ToList();

        var turns = SpeakerClustering.Assign(stretches, 0);

        turns.Select(t => t.Speaker).Distinct().Should().HaveCount(SpeakerClustering.MAX_AUTO_SPEAKERS);
    }

    /// <summary>
    /// A voice that speaks less than a hundredth of a long recording is taken for a part of the voice it is closest to; with a
    /// chosen count it keeps its own place.
    /// </summary>
    [Fact]
    public void Assign_TakesAVoiceThatBarelySpeaksIntoAnother()
    {
        var stretches = Enumerable.Range(0, 100).Select(i => Stretch(i * 6, 5, voice: i < 50 ? 0 : 1)).ToList();
        stretches.Add(Stretch(700, 2.2, voice: 2));
        stretches.Add(Stretch(703, 2.2, voice: 2));

        SpeakerClustering.Assign(stretches, 0).Select(t => t.Speaker).Distinct().Should().HaveCount(2);
        SpeakerClustering.Assign(stretches, 3).Select(t => t.Speaker).Distinct().Should().HaveCount(3);
    }

    /// <summary>
    /// A chosen count is kept: the closest voices are joined until that many are left.
    /// </summary>
    [Fact]
    public void Assign_KeepsTheChosenCount()
    {
        var stretches = Enumerable.Range(0, 40).Select(i => Stretch(i * 5, 4, voice: i % 4)).ToList();

        SpeakerClustering.Assign(stretches, 2).Select(t => t.Speaker).Distinct().Should().HaveCount(2);
        SpeakerClustering.Assign(stretches, 4).Select(t => t.Speaker).Distinct().Should().HaveCount(4);
    }

    /// <summary>
    /// A stretch too short for a print, or with a short noisy one, takes a voice of its neighbours instead of starting
    /// one; without any print the whole sound is one voice.
    /// </summary>
    [Fact]
    public void Assign_GivesShortStretchesTheVoiceOfTheirNeighbours()
    {
        List<VoicePrint> stretches =
        [
            Stretch(0, 5, voice: 0),
            Stretch(5, 5, voice: 0),
            new VoicePrint(TimeSpan.FromSeconds(10.2), TimeSpan.FromSeconds(10.7), null),
            Stretch(11, 0.8, voice: 5),
            Stretch(20, 5, voice: 1),
            Stretch(25, 5, voice: 1),
        ];

        var turns = SpeakerClustering.Assign(stretches, 0);

        turns.Select(t => t.Speaker).Should().Equal(0, 0, 0, 0, 1, 1);
        SpeakerClustering.Assign([new VoicePrint(TimeSpan.Zero, TimeSpan.FromSeconds(1), null)], 0)
            .Should().Equal(new SpeakerTurn(TimeSpan.Zero, TimeSpan.FromSeconds(1), 0));
    }

    /// <summary>
    /// Makes a stretch with a print near the direction of a voice.
    /// </summary>
    /// <param name="start">Where it begins, in seconds.</param>
    /// <param name="seconds">How long it lasts.</param>
    /// <param name="voice">The voice; each voice has a direction of its own.</param>
    /// <param name="noise">How far the print strays from its direction.</param>
    /// <param name="room">How much of the sound every voice shares (the room, the microphone) is in the print.</param>
    /// <returns>The stretch.</returns>
    private VoicePrint Stretch(double start, double seconds, int voice, double noise = 0.3, double room = 0)
    {
        var vector = new float[DIMENSION];
        for (var i = 0; i < DIMENSION; i++)
        {
            vector[i] = (float)(noise * (_random.NextDouble() - 0.5));
        }

        vector[voice % DIMENSION] += 1;
        vector[DIMENSION - 1] += (float)room;

        return new VoicePrint(TimeSpan.FromSeconds(start), TimeSpan.FromSeconds(start + seconds), vector);
    }
}
