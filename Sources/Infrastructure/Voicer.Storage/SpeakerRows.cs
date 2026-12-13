using Microsoft.Data.Sqlite;

namespace Voicer.Storage;

/// <summary>
/// Reads and writes the names of the voices of a record, the rows of <c>speakers</c>.
/// </summary>
internal static class SpeakerRows
{
    /// <summary>
    /// Reads the names of the voices of a record.
    /// </summary>
    /// <param name="connection">An open connection.</param>
    /// <param name="transaction">The transaction the reading belongs to, or <see langword="null"/>.</param>
    /// <param name="recordId">The identifier of the record.</param>
    /// <returns>The names, at the number of each voice; empty for a record without voices.</returns>
    internal static List<string> Read(SqliteConnection connection, SqliteTransaction? transaction, long recordId)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT name FROM speakers WHERE record_id = $id ORDER BY number;";
        command.Parameters.AddWithValue("$id", recordId);

        var names = new List<string>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            // The numbers are written from zero without gaps, so the order of the rows is the number of the voice.
            names.Add(reader.GetString(0));
        }

        return names;
    }

    /// <summary>
    /// Writes the names of the voices of a new record.
    /// </summary>
    /// <param name="connection">An open connection.</param>
    /// <param name="transaction">The transaction of the addition.</param>
    /// <param name="recordId">The identifier of the record.</param>
    /// <param name="names">The names, at the number of each voice.</param>
    internal static void Insert(SqliteConnection connection, SqliteTransaction transaction, long recordId, IReadOnlyList<string> names)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "INSERT INTO speakers (record_id, number, name) VALUES ($id, $number, $name);";
        command.Parameters.AddWithValue("$id", recordId);
        var number = command.Parameters.Add("$number", SqliteType.Integer);
        var name = command.Parameters.Add("$name", SqliteType.Text);

        for (var i = 0; i < names.Count; i++)
        {
            number.Value = i;
            name.Value = names[i];
            command.ExecuteNonQuery();
        }
    }

    /// <summary>
    /// Gives a voice of a record a new name.
    /// </summary>
    /// <param name="connection">An open connection.</param>
    /// <param name="transaction">The transaction of the change.</param>
    /// <param name="recordId">The identifier of the record.</param>
    /// <param name="speaker">The number of the voice.</param>
    /// <param name="name">The new name, already clean.</param>
    /// <returns><see langword="true"/> when the record has that voice.</returns>
    internal static bool Rename(SqliteConnection connection, SqliteTransaction transaction, long recordId, int speaker, string name)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "UPDATE speakers SET name = $name WHERE record_id = $id AND number = $number;";
        command.Parameters.AddWithValue("$id", recordId);
        command.Parameters.AddWithValue("$number", speaker);
        command.Parameters.AddWithValue("$name", name);

        return command.ExecuteNonQuery() > 0;
    }
}
