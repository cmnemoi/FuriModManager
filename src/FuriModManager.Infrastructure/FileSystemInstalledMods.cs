using System.Text.Json;
using FuriModManager.Core;

namespace FuriModManager.Infrastructure;

public sealed class FileSystemInstalledMods : InstalledMods
{
    private const string StateFileName = ".furi-mod-manager.json";

    // @spec install-state::presence-comes-from-the-file
    // @spec install-state::version-comes-from-the-recorded-tag
    // @spec install-state::ignores-a-recorded-tag-without-file
    public async Task<ModInstallation?> FindAsync(
        GameInstallation game,
        Mod mod,
        CancellationToken cancellationToken = default)
    {
        if (!Copies(game, mod).Any())
            return null;

        var directory = ModDirectory(game, mod);
        var dedicatedCopyExists = File.Exists(Path.Combine(directory, mod.AssetName));
        var statePath = Path.Combine(directory, StateFileName);
        if (!dedicatedCopyExists || !File.Exists(statePath))
            return new ModInstallation(null, dedicatedCopyExists);

        await using var stream = File.OpenRead(statePath);
        var state = await JsonSerializer.DeserializeAsync<State>(stream, cancellationToken: cancellationToken);
        return new ModInstallation(string.IsNullOrWhiteSpace(state?.InstalledTag) ? null : state.InstalledTag);
    }

    // @spec uninstall::removes-only-dedicated-directory
    public Task UninstallAsync(
        GameInstallation game,
        Mod mod,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var directory = ModDirectory(game, mod);
        if (Directory.Exists(directory))
            Directory.Delete(directory, true);
        return Task.CompletedTask;
    }

    // @spec mod::records-installed-tag-after-success
    // @spec mod::reinstalls-over-an-existing-file
    public async Task InstallAsync(
        GameInstallation game,
        Mod mod,
        ModRelease release,
        Stream content,
        CancellationToken cancellationToken = default)
    {
        var directory = ModDirectory(game, mod);
        Directory.CreateDirectory(directory);
        var assetPath = Path.Combine(directory, mod.AssetName);
        var assetTemp = Path.Combine(directory, $".{Guid.NewGuid():N}.tmp");
        var stateTemp = Path.Combine(directory, $".{Guid.NewGuid():N}.tmp");

        try
        {
            await using (var file = File.Create(assetTemp))
                await content.CopyToAsync(file, cancellationToken);

            File.Move(assetTemp, assetPath, true);

            await using (var file = File.Create(stateTemp))
                await JsonSerializer.SerializeAsync(file, new State(release.Tag), cancellationToken: cancellationToken);

            File.Move(stateTemp, Path.Combine(directory, StateFileName), true);

            // @spec mod::keeps-a-single-copy-under-plugins
            foreach (var duplicate in Copies(game, mod).Where(path => !IsSamePath(path, assetPath)).ToArray())
                File.Delete(duplicate);
        }
        finally
        {
            File.Delete(assetTemp);
            File.Delete(stateTemp);
        }
    }

    /// Every copy of this mod under plugins, regardless of the subdirectory where it was placed.
    private static IEnumerable<string> Copies(GameInstallation game, Mod mod)
    {
        var plugins = PluginsDirectory(game);
        return Directory.Exists(plugins)
            ? Directory.EnumerateFiles(plugins, mod.AssetName, SearchOption.AllDirectories)
                .Where(path => string.Equals(Path.GetFileName(path), mod.AssetName, PathComparison))
            : [];
    }

    private static bool IsSamePath(string left, string right) =>
        string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), PathComparison);

    private static string PluginsDirectory(GameInstallation game) =>
        Path.Combine(game.RootDirectory, "BepInEx", "plugins");

    private static string ModDirectory(GameInstallation game, Mod mod) =>
        Path.Combine(PluginsDirectory(game), mod.InstallFolder);

    private static StringComparison PathComparison =>
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private sealed record State(string InstalledTag);
}
