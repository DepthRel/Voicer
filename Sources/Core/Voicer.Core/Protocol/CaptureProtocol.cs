using System.Text.Json;
using System.Text.Json.Serialization;

namespace Voicer.Core.Protocol;

/// <summary>
/// The protocol between the application and its capture process: one JSON object per line, commands on the standard
/// input of the process, events on its standard output. The process records sound away from the window, so a failure
/// of a native audio interface ends the process, not the application.
/// </summary>
public static class CaptureProtocol
{
    /// <summary>
    /// The first argument that starts the program as the capture process instead of the window.
    /// </summary>
    public const string CAPTURE_SWITCH = "--capture";

    /// <summary>
    /// The option that comes right after <see cref="CAPTURE_SWITCH"/> with the process id of the application: the
    /// process stops when that process ends.
    /// </summary>
    public const string PARENT_OPTION = "--parent";

    /// <summary>
    /// The options of the JSON lines: compact, names in camel case, enumerations by name.
    /// </summary>
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>
    /// Writes a command as one line of JSON.
    /// </summary>
    /// <param name="command">The command.</param>
    /// <returns>The line, without the line end.</returns>
    public static string Serialize(CaptureCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        return JsonSerializer.Serialize(command, _json);
    }

    /// <summary>
    /// Writes an event as one line of JSON.
    /// </summary>
    /// <param name="captureEvent">The event.</param>
    /// <returns>The line, without the line end.</returns>
    public static string Serialize(CaptureEvent captureEvent)
    {
        ArgumentNullException.ThrowIfNull(captureEvent);

        return JsonSerializer.Serialize(captureEvent, _json);
    }

    /// <summary>
    /// Reads a command from a line of the input of the process.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="command">The command, when the line is one.</param>
    /// <returns><see langword="true"/> when the line is a command.</returns>
    public static bool TryParseCommand(string? line, out CaptureCommand? command)
    {
        return TryParse(line, out command);
    }

    /// <summary>
    /// Reads an event from a line of the output of the process.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="captureEvent">The event, when the line is one.</param>
    /// <returns>
    /// <see langword="true"/> when the line is an event; anything else (a message a native library printed by itself) is
    /// not.
    /// </returns>
    public static bool TryParseEvent(string? line, out CaptureEvent? captureEvent)
    {
        return TryParse(line, out captureEvent);
    }

    /// <summary>
    /// Reads an object from a line of JSON.
    /// </summary>
    /// <typeparam name="T">The type of the object.</typeparam>
    /// <param name="line">The line.</param>
    /// <param name="value">The object, when the line is one.</param>
    /// <returns><see langword="true"/> when the line is the object.</returns>
    private static bool TryParse<T>(string? line, out T? value)
        where T : class
    {
        value = null;
        if (string.IsNullOrWhiteSpace(line) || !line.TrimStart().StartsWith('{'))
        {
            return false;
        }

        try
        {
            value = JsonSerializer.Deserialize<T>(line, _json);

            return value is not null;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
