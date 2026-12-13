namespace Voicer.Core.Updates;

/// <summary>
/// The addresses of the project page (<c>Sources/Apps/Voicer.Pages</c>, published with GitHub Pages): the page with the
/// downloads and the file that names the latest release.
/// </summary>
public static class ProjectSite
{
    /// <summary>
    /// The address of the page, ending with a slash.
    /// </summary>
    public const string BASE_URL = "https://depthrel.github.io/Voicer/";

    /// <summary>
    /// The address of the file that describes the latest release; the download buttons of the page read it too.
    /// </summary>
    public const string UPDATES_URL = BASE_URL + "updates.json";

    /// <summary>
    /// The parameter of the address of the page that names the package to download as soon as the page opens.
    /// </summary>
    public const string DOWNLOAD_PARAMETER = "download";

    /// <summary>
    /// The part of the page with the downloads.
    /// </summary>
    private const string DOWNLOAD_ANCHOR = "#download";

    /// <summary>
    /// Gives the address of the page that opens at its downloads and downloads a package at once.
    /// </summary>
    /// <param name="package">The package.</param>
    /// <returns>The address, for the browser.</returns>
    public static Uri DownloadPage(ReleasePackage package)
    {
        ArgumentNullException.ThrowIfNull(package);

        return new Uri($"{BASE_URL}?{DOWNLOAD_PARAMETER}={package.Key}{DOWNLOAD_ANCHOR}");
    }
}
