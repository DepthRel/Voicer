using Microsoft.Data.Sqlite;
using Voicer.Core.Enums;
using Voicer.Core.Synthesis;

namespace Voicer.Storage;

/// <summary>
/// <see cref="IVoiceSampleStore"/> in the SQLite file of the data folder, next to the history: the sound of a sample is
/// streamed in and out in pieces, and a deleted one is overwritten in the file.
/// </summary>
public sealed class SqliteVoiceSampleStore : IVoiceSampleStore
{
    /// <summary>
    /// The format of the kept sound.
    /// </summary>
    private const string FORMAT = "flac";

    /// <summary>
    /// The columns a sample is read from, in the order <see cref="Read"/> takes them.
    /// </summary>
    private const string COLUMNS = "id, name, description, origin, duration_ms, created_at_ms, utc_offset_min";

    /// <summary>
    /// The database file.
    /// </summary>
    private readonly HistoryDatabase _database;

    /// <summary>
    /// Initializes a new instance of the <see cref="SqliteVoiceSampleStore"/> class.
    /// </summary>
    /// <param name="databaseFile">The database file (<c>Data/voicer.db</c>); it is created on the first use.</param>
    public SqliteVoiceSampleStore(string databaseFile)
    {
        _database = new HistoryDatabase(databaseFile);
    }

    /// <inheritdoc />
    public Task<VoiceSample> AddAsync(NewVoiceSample sample, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sample);

        return _database.RunAsync(
            connection =>
            {
                using var file = new FileStream(sample.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                using var transaction = connection.BeginTransaction();

                long id;
                using (var command = connection.CreateCommand())
                {
                    command.Transaction = transaction;
                    command.CommandText = """
                        INSERT INTO voice_samples (name, description, origin, format, duration_ms, created_at_ms, utc_offset_min, data)
                        VALUES ($name, $description, $origin, $format, $duration, $created, $offset, zeroblob($length))
                        RETURNING id;
                        """;
                    command.Parameters.AddWithValue("$name", sample.Name);
                    command.Parameters.AddWithValue("$description", sample.Description);
                    command.Parameters.AddWithValue("$origin", (int)sample.Origin);
                    command.Parameters.AddWithValue("$format", FORMAT);
                    command.Parameters.AddWithValue("$duration", (long)sample.Duration.TotalMilliseconds);
                    command.Parameters.AddWithValue("$created", sample.CreatedAt.ToUnixTimeMilliseconds());
                    command.Parameters.AddWithValue("$offset", (int)sample.CreatedAt.Offset.TotalMinutes);
                    command.Parameters.AddWithValue("$length", file.Length);
                    id = (long)command.ExecuteScalar()!;
                }

                // The blob is filled in pieces, never whole in memory.
                using (var blob = new SqliteBlob(connection, "voice_samples", "data", id))
                {
                    file.CopyTo(blob);
                }

                transaction.Commit();

                return new VoiceSample(id, sample.Name, sample.Description, sample.Origin, sample.Duration, sample.CreatedAt);
            },
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<VoiceSample>> ListAsync(CancellationToken cancellationToken)
    {
        return _database.RunAsync<IReadOnlyList<VoiceSample>>(
            connection =>
            {
                using var command = connection.CreateCommand();
                command.CommandText = $"SELECT {COLUMNS} FROM voice_samples ORDER BY created_at_ms DESC, id DESC;";

                var samples = new List<VoiceSample>();
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    samples.Add(Read(reader));
                }

                return samples;
            },
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<bool> UpdateAsync(long id, string name, string description, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(description);

        return _database.RunAsync(
            connection =>
            {
                using var command = connection.CreateCommand();
                command.CommandText = "UPDATE voice_samples SET name = $name, description = $description WHERE id = $id;";
                command.Parameters.AddWithValue("$id", id);
                command.Parameters.AddWithValue("$name", name);
                command.Parameters.AddWithValue("$description", description);

                return command.ExecuteNonQuery() > 0;
            },
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<bool> DeleteAsync(long id, CancellationToken cancellationToken)
    {
        return _database.RunAsync(
            connection =>
            {
                bool deleted;
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = "DELETE FROM voice_samples WHERE id = $id;";
                    command.Parameters.AddWithValue("$id", id);
                    deleted = command.ExecuteNonQuery() > 0;
                }

                if (deleted)
                {
                    HistoryDatabase.ReleaseFreePages(connection);
                }

                return deleted;
            },
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<bool> ExportAsync(long id, string destination, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destination);

        return _database.RunAsync(
            connection =>
            {
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = "SELECT 1 FROM voice_samples WHERE id = $id;";
                    command.Parameters.AddWithValue("$id", id);
                    if (command.ExecuteScalar() is null)
                    {
                        return false;
                    }
                }

                // The sound goes from the database to the file in pieces, never whole in memory.
                using var blob = new SqliteBlob(connection, "voice_samples", "data", id, readOnly: true);
                using var file = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None);
                blob.CopyTo(file);

                return true;
            },
            cancellationToken);
    }

    /// <summary>
    /// Reads a sample from a row of <see cref="COLUMNS"/>; an origin this build does not know is taken for a file.
    /// </summary>
    /// <param name="reader">The reader on the row.</param>
    /// <returns>The sample.</returns>
    private static VoiceSample Read(SqliteDataReader reader)
    {
        var origin = reader.GetInt32(3);

        return new VoiceSample(
            reader.GetInt64(0),
            reader.GetString(1),
            reader.GetString(2),
            Enum.IsDefined((VoiceSampleOrigin)origin) ? (VoiceSampleOrigin)origin : VoiceSampleOrigin.File,
            TimeSpan.FromMilliseconds(reader.GetInt64(4)),
            HistoryDatabase.Moment(reader.GetInt64(5), reader.GetInt32(6)));
    }
}
