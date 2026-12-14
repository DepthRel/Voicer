using System.Text.Json;

namespace Voicer.Audio.Linux;

/// <summary>
/// Reads the streams applications play from the JSON <c>pactl -f json list sink-inputs</c> writes.
/// </summary>
internal static class PulseStreams
{
    /// <summary>
    /// Reads the streams with a known program.
    /// </summary>
    /// <param name="json">The output of <c>pactl</c>.</param>
    /// <returns>The streams.</returns>
    /// <exception cref="JsonException">The output is not JSON.</exception>
    internal static IReadOnlyList<SinkInput> Parse(string json)
    {
        var inputs = new List<SinkInput>();
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Array)
        {
            return inputs;
        }

        foreach (var item in document.RootElement.EnumerateArray())
        {
            if (!item.TryGetProperty("index", out var index) || !index.TryGetInt32(out var number) ||
                !item.TryGetProperty("properties", out var properties) || properties.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var binary = Text(properties, "application.process.binary") ?? Text(properties, "application.name");
            if (string.IsNullOrWhiteSpace(binary))
            {
                continue;
            }

            inputs.Add(new SinkInput(number, binary, Text(properties, "application.name") ?? binary));
        }

        return inputs;
    }

    /// <summary>
    /// Reads a text property.
    /// </summary>
    /// <param name="properties">The properties of a stream.</param>
    /// <param name="name">The name of the property.</param>
    /// <returns>The value, or <see langword="null"/>.</returns>
    private static string? Text(JsonElement properties, string name)
    {
        return properties.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }
}
