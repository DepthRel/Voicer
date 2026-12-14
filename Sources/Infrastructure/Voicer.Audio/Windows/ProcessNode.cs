namespace Voicer.Audio.Windows;

/// <summary>
/// A process as the grouping of applications sees it: who started it and its program.
/// </summary>
/// <param name="ParentId">The id of the process that started it.</param>
/// <param name="Exe">The name of its program file, such as <c>ms-teams.exe</c>.</param>
internal sealed record ProcessNode(int ParentId, string Exe);
