using System.Text.RegularExpressions;
using FuriModManager.Core;
using Microsoft.Win32;

namespace FuriModManager.Infrastructure;

public static partial class SteamAdapters
{
    // @spec game::detects-furi-via-steam
    public static Task<GameInstallation?> FindFuriSteamGame(
        CancellationToken cancellationToken = default) =>
        FindFuriSteamGame(FindSteamRoots(), cancellationToken);

    public static Task<GameInstallation?> FindFuriSteamGame(
        IEnumerable<string> steamRoots,
        CancellationToken cancellationToken = default)
    {
        foreach (var steamRoot in steamRoots.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var library in FindLibraries(steamRoot).Prepend(steamRoot).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var manifest = Path.Combine(library, "steamapps", "appmanifest_423230.acf");
                if (!File.Exists(manifest))
                    continue;

                var match = InstallDirectoryRegex().Match(File.ReadAllText(manifest));
                if (!match.Success)
                    continue;

                var gameRoot = Path.Combine(library, "steamapps", "common", match.Groups[1].Value);
                if (File.Exists(Path.Combine(gameRoot, "Furi.exe")))
                    return Task.FromResult<GameInstallation?>(new(gameRoot));
            }
        }

        return Task.FromResult<GameInstallation?>(null);
    }

    private static IEnumerable<string> FindSteamRoots()
    {
        if (OperatingSystem.IsWindows())
        {
            var registryPath = Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            if (!string.IsNullOrWhiteSpace(registryPath))
                yield return registryPath;

            yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");
            yield break;
        }

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        yield return Path.Combine(home, ".local", "share", "Steam");
        yield return Path.Combine(home, ".steam", "steam");
    }

    private static IEnumerable<string> FindLibraries(string steamRoot)
    {
        var file = Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf");
        if (!File.Exists(file))
            yield break;

        foreach (Match match in LibraryPathRegex().Matches(File.ReadAllText(file)))
            yield return match.Groups[1].Value.Replace("\\\\", "\\");
    }

    [GeneratedRegex("\\\"installdir\\\"\\s+\\\"([^\\\"]+)\\\"", RegexOptions.IgnoreCase)]
    private static partial Regex InstallDirectoryRegex();

    [GeneratedRegex("\\\"path\\\"\\s+\\\"([^\\\"]+)\\\"", RegexOptions.IgnoreCase)]
    private static partial Regex LibraryPathRegex();
}

public static class ProcessAdapters
{
    public static bool IsFuriProcessRunning(GameInstallation installation)
    {
        var processes = System.Diagnostics.Process.GetProcessesByName("Furi");
        try
        {
            return processes.Length > 0;
        }
        finally
        {
            foreach (var process in processes)
                process.Dispose();
        }
    }
}
