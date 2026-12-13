using System.Text.Json.Serialization;

namespace Voicer.Core.Updates;

/// <summary>
/// The latest release for one system, as <c>updates.json</c> of the project page describes it. The application reads only
/// its version: the files are downloaded by the browser from the page.
/// </summary>
/// <param name="Version">The version, for example <c>0.2.0</c>, or <see langword="null"/> when the file gives none.</param>
public sealed record ReleaseEntry([property: JsonPropertyName("version")] string? Version);
