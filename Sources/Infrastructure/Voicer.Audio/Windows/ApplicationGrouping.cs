namespace Voicer.Audio.Windows;

/// <summary>
/// Finds the application a process belongs to: a helper process (the WebView2 of Teams, a sound process of a browser)
/// counts as the application that started it, so the user chooses applications, not their pieces.
/// </summary>
internal static class ApplicationGrouping
{
    /// <summary>
    /// How many parents are climbed at most.
    /// </summary>
    private const int MAX_DEPTH = 32;

    /// <summary>
    /// The programs of Windows that start applications without being them: the climb stops below them.
    /// </summary>
    private static readonly HashSet<string> _launchers = new(StringComparer.OrdinalIgnoreCase)
    {
        "explorer.exe", "svchost.exe", "services.exe", "wininit.exe", "winlogon.exe", "sihost.exe", "runtimebroker.exe",
        "applicationframehost.exe", "smss.exe", "csrss.exe", "cmd.exe", "powershell.exe", "pwsh.exe", "conhost.exe",
        "windowsterminal.exe", "openconsole.exe", "taskmgr.exe", "dllhost.exe", "userinit.exe",
    };

    /// <summary>
    /// Finds the process that stands for the application of a process: the highest ancestor that is not a launcher.
    /// </summary>
    /// <param name="processId">The process.</param>
    /// <param name="table">The processes of the system by id.</param>
    /// <returns>The id of the application process; the process itself when it is not in the table.</returns>
    internal static int TopLevel(int processId, IReadOnlyDictionary<int, ProcessNode> table)
    {
        ArgumentNullException.ThrowIfNull(table);

        var current = processId;
        for (var depth = 0; depth < MAX_DEPTH; depth++)
        {
            if (!table.TryGetValue(current, out var node) ||
                node.ParentId == current ||
                !table.TryGetValue(node.ParentId, out var parent) ||
                _launchers.Contains(parent.Exe))
            {
                return current;
            }

            current = node.ParentId;
        }

        return current;
    }
}
