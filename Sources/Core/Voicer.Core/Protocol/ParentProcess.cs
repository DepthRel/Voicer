using System.Diagnostics;

namespace Voicer.Core.Protocol;

/// <summary>
/// Ties a helper process (the worker, the capture process) to the application that started it: the helper never
/// outlives it.
/// </summary>
public static class ParentProcess
{
    /// <summary>
    /// Cancels the work of the helper when the application ends, or at once when it is already gone.
    /// </summary>
    /// <param name="parentId">The process id of the application.</param>
    /// <param name="cancellation">The cancellation of the work.</param>
    public static void CancelWhenEnded(int parentId, CancellationTokenSource cancellation)
    {
        ArgumentNullException.ThrowIfNull(cancellation);

        Process parent;
        try
        {
            parent = Process.GetProcessById(parentId);
        }
        catch (ArgumentException)
        {
            // The application is already gone.
            cancellation.Cancel();

            return;
        }

        _ = Task.Run(
            async () =>
            {
                using (parent)
                {
                    await parent.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
                }

                await cancellation.CancelAsync().ConfigureAwait(false);
            },
            CancellationToken.None);
    }
}
