using System;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.SubtitleExtract.Configuration;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.MediaEncoding;
using MediaBrowser.Controller.Providers;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.SubtitleExtract.Providers;

/// <summary>
/// Extracts embedded subtitles while library scanning for immediate access in web player.
/// </summary>
public class SubtitleExtractionProvider : ICustomMetadataProvider<Episode>,
    ICustomMetadataProvider<Movie>,
    ICustomMetadataProvider<Video>,
    IHasItemChangeMonitor,
    IHasOrder,
    IForcedProvider
{
    private readonly ILogger<SubtitleExtractionProvider> _logger;

    private readonly ISubtitleEncoder _encoder;

    /// <summary>
    /// Initializes a new instance of the <see cref="SubtitleExtractionProvider"/> class.
    /// </summary>
    /// <param name="subtitleEncoder"><see cref="ISubtitleEncoder"/> instance.</param>
    /// <param name="logger">Instance of the <see cref="ILogger"/> interface.</param>
    public SubtitleExtractionProvider(
        ISubtitleEncoder subtitleEncoder,
        ILogger<SubtitleExtractionProvider> logger)
    {
        _logger = logger;
        _encoder = subtitleEncoder;
    }

    /// <inheritdoc />
    public string Name => "Subtitle Extraction";

    /// <summary>
    /// Gets the order in which the provider should be called. (Core provider is = 100).
    /// </summary>
    public int Order => 1000;

    /// <inheritdoc/>
    public bool HasChanged(BaseItem item, IDirectoryService directoryService)
    {
        if (item.IsFileProtocol)
        {
            var file = directoryService.GetFile(item.Path);
            if (file is not null && item.HasChanged(file.LastWriteTimeUtc))
            {
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc/>
    public Task<ItemUpdateType> FetchAsync(Episode item, MetadataRefreshOptions options, CancellationToken cancellationToken)
    {
        return FetchSubtitles(item, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<ItemUpdateType> FetchAsync(Movie item, MetadataRefreshOptions options, CancellationToken cancellationToken)
    {
        return FetchSubtitles(item, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<ItemUpdateType> FetchAsync(Video item, MetadataRefreshOptions options, CancellationToken cancellationToken)
    {
        return FetchSubtitles(item, cancellationToken);
    }

    private async Task<ItemUpdateType> FetchSubtitles(BaseItem item, CancellationToken cancellationToken)
    {
        var config = SubtitleExtractPlugin.Current!.Configuration;
        if (config.ExtractionDuringLibraryScan)
        {
            if (config.ScanBehavior == LibraryScanBehavior.Blocking)
            {
                await ExtractSubtitles(item, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                var extractionTask = ExtractionQueue.RunAsync(
                    token => ExtractSubtitles(item, token),
                    cancellationToken);
                _ = ObserveBackgroundExtraction(extractionTask, item.Path, cancellationToken);
            }
        }

        return ItemUpdateType.None;
    }

    private async Task ExtractSubtitles(BaseItem item, CancellationToken cancellationToken)
    {
        _logger.LogDebug("Extracting subtitles for: {Video}", item.Path);

        foreach (var mediaSource in item.GetMediaSources(false))
        {
            await _encoder.ExtractAllExtractableSubtitles(mediaSource, cancellationToken).ConfigureAwait(false);
        }

        _logger.LogDebug("Finished subtitle extraction for: {Video}", item.Path);
    }

    private async Task ObserveBackgroundExtraction(Task extractionTask, string itemPath, CancellationToken cancellationToken)
    {
        try
        {
            await extractionTask.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogDebug("Subtitle extraction was cancelled for: {Video}", itemPath);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to extract subtitles for: {Video}", itemPath);
        }
    }
}
