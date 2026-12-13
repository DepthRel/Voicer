namespace Voicer.UI.Enums;

/// <summary>
/// What is known about a newer version of Voicer.
/// </summary>
public enum UpdateStatus
{
    /// <summary>
    /// The project page has not been asked yet.
    /// </summary>
    Unknown = 0,

    /// <summary>
    /// The project page is being asked now.
    /// </summary>
    Checking = 1,

    /// <summary>
    /// This is the latest version.
    /// </summary>
    Latest = 2,

    /// <summary>
    /// A newer version is out.
    /// </summary>
    Available = 3,

    /// <summary>
    /// The project page could not be asked.
    /// </summary>
    Failed = 4,
}
