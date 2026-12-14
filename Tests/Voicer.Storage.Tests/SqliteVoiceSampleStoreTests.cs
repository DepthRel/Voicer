using FluentAssertions;
using Microsoft.Data.Sqlite;
using Voicer.Core.Enums;
using Voicer.Core.Synthesis;
using Voicer.Core.Transcripts;

namespace Voicer.Storage.Tests;

/// <summary>
/// Tests of the voice library in the database: a sample comes back byte for byte, the newest first, its name and
/// description change, a deleted one is erased from the file, and a database of the previous version gets the table.
/// </summary>
public sealed class SqliteVoiceSampleStoreTests : IDisposable
{
    /// <summary>
    /// The moment the first sample of a test is added, three hours east of UTC.
    /// </summary>
    private static readonly DateTimeOffset _moment = new(2026, 12, 14, 15, 30, 0, TimeSpan.FromHours(3));

    /// <summary>
    /// A temporary data folder.
    /// </summary>
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "voicer-voices-" + Guid.NewGuid().ToString("N"));

    /// <summary>
    /// Initializes a new instance of the <see cref="SqliteVoiceSampleStoreTests"/> class.
    /// </summary>
    public SqliteVoiceSampleStoreTests()
    {
        Directory.CreateDirectory(_folder);
    }

    /// <summary>
    /// Gets the database file of the test.
    /// </summary>
    private string Database => Path.Combine(_folder, "voicer.db");

    /// <summary>
    /// Removes the temporary folder.
    /// </summary>
    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, recursive: true);
    }

    /// <summary>
    /// The sound of an added sample is written back exactly as it was, and the sample keeps what it was given.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Add_ThenExport_GivesTheBytesBack()
    {
        var bytes = Enumerable.Range(0, 200_000).Select(i => (byte)(i * 13)).ToArray();
        var store = new SqliteVoiceSampleStore(Database);

        var sample = await store.AddAsync(Sample("Anna", "calm", VoiceSampleOrigin.Microphone, _moment, bytes), CancellationToken.None);
        var copy = Path.Combine(_folder, "copy.flac");
        var exported = await store.ExportAsync(sample.Id, copy, CancellationToken.None);

        exported.Should().BeTrue();
        File.ReadAllBytes(copy).Should().Equal(bytes);
        sample.Should().BeEquivalentTo(new VoiceSample(sample.Id, "Anna", "calm", VoiceSampleOrigin.Microphone, TimeSpan.FromSeconds(18), _moment));
        sample.CreatedAt.Offset.Should().Be(TimeSpan.FromHours(3));
    }

    /// <summary>
    /// The samples are listed from the newest to the oldest.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task List_IsNewestFirst()
    {
        var store = new SqliteVoiceSampleStore(Database);
        for (var i = 0; i < 3; i++)
        {
            await store.AddAsync(Sample($"Sample {i}", string.Empty, VoiceSampleOrigin.File, _moment.AddMinutes(i), [1]), CancellationToken.None);
        }

        var samples = await store.ListAsync(CancellationToken.None);

        samples.Select(s => s.Name).Should().Equal("Sample 2", "Sample 1", "Sample 0");
    }

    /// <summary>
    /// A sample gets its new name and description; a sample that is not there is reported as gone.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Update_ChangesNameAndDescription_UnknownIdIsFalse()
    {
        var store = new SqliteVoiceSampleStore(Database);
        var sample = await store.AddAsync(Sample("Anna", string.Empty, VoiceSampleOrigin.File, _moment, [1]), CancellationToken.None);

        var updated = await store.UpdateAsync(sample.Id, "Anna, evening", "expressive", CancellationToken.None);
        var unknown = await store.UpdateAsync(sample.Id + 100, "Nobody", string.Empty, CancellationToken.None);

        updated.Should().BeTrue();
        unknown.Should().BeFalse();
        (await store.ListAsync(CancellationToken.None)).Single().Should().Match<VoiceSample>(s => s.Name == "Anna, evening" && s.Description == "expressive");
    }

    /// <summary>
    /// The sound of a deleted sample is no longer anywhere in the file, and it cannot be written out any more.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task Delete_ErasesTheBytes()
    {
        var marker = "sound-marker-of-a-deleted-sample"u8.ToArray();
        var bytes = Enumerable.Repeat(marker, 2000).SelectMany(b => b).ToArray();
        var store = new SqliteVoiceSampleStore(Database);
        var sample = await store.AddAsync(Sample("Anna", string.Empty, VoiceSampleOrigin.File, _moment, bytes), CancellationToken.None);

        var deleted = await store.DeleteAsync(sample.Id, CancellationToken.None);

        deleted.Should().BeTrue();
        File.ReadAllBytes(Database).AsSpan().IndexOf(marker).Should().Be(-1);
        (await store.ExportAsync(sample.Id, Path.Combine(_folder, "gone.flac"), CancellationToken.None)).Should().BeFalse();
        File.Exists(Path.Combine(_folder, "gone.flac")).Should().BeFalse();
        (await store.DeleteAsync(sample.Id, CancellationToken.None)).Should().BeFalse();
    }

    /// <summary>
    /// A database of version 8 gets the table of the library and keeps its records.
    /// </summary>
    /// <returns>A task that completes with the test.</returns>
    [Fact]
    public async Task OldDatabase_GetsTheTable_AndKeepsItsRecords()
    {
        var history = new SqliteTranscriptHistory(Database);
        var record = await history.AddAsync(
            new Transcript("talk.mp4", "Whisper Small Q5", "CPU", "en", DateTimeOffset.UnixEpoch, [new TranscriptSegment(TimeSpan.Zero, TimeSpan.FromSeconds(2), "Hello.")]),
            null,
            CancellationToken.None);
        using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Database, Pooling = false }.ToString()))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "DROP TABLE voice_samples; PRAGMA user_version = 8;";
            command.ExecuteNonQuery();
        }

        var store = new SqliteVoiceSampleStore(Database);
        await store.AddAsync(Sample("Anna", string.Empty, VoiceSampleOrigin.File, _moment, [1]), CancellationToken.None);

        (await store.ListAsync(CancellationToken.None)).Should().ContainSingle();
        (await new SqliteTranscriptHistory(Database).FindAsync(record, CancellationToken.None))!.Text.Should().Be("Hello.");
    }

    /// <summary>
    /// Writes the sound of a sample and describes it, 18 seconds long.
    /// </summary>
    /// <param name="name">The name of the sample.</param>
    /// <param name="description">The description of the sample.</param>
    /// <param name="origin">Where the sample came from.</param>
    /// <param name="createdAt">When it is added.</param>
    /// <param name="bytes">The content of its file.</param>
    /// <returns>The sample to add.</returns>
    private NewVoiceSample Sample(string name, string description, VoiceSampleOrigin origin, DateTimeOffset createdAt, byte[] bytes)
    {
        var file = Path.Combine(_folder, Guid.NewGuid().ToString("N") + ".flac");
        File.WriteAllBytes(file, bytes);

        return new NewVoiceSample(name, description, origin, TimeSpan.FromSeconds(18), createdAt, file);
    }
}
