using System;
using System.Threading;
using System.Threading.Tasks;

namespace Jellyfin.Plugin.SubtitleExtract;

internal static class ExtractionQueue
{
    private static readonly SemaphoreSlim _semaphore = new(1, 1);

    public static async Task RunAsync(
        Func<CancellationToken, Task> extraction,
        CancellationToken cancellationToken)
    {
        await _semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await extraction(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _semaphore.Release();
        }
    }
}
