namespace Jellyfin.Plugin.SubtitleExtract.Configuration;

/// <summary>
/// Defines whether extraction waits for completion during a library scan.
/// </summary>
public enum LibraryScanBehavior
{
    /// <summary>
    /// Waits for extraction to complete before continuing the scan.
    /// </summary>
    Blocking,

    /// <summary>
    /// Starts extraction and continues the scan immediately.
    /// </summary>
    NonBlocking
}
