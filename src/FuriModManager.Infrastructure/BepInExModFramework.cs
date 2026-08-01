using System.IO.Compression;
using FuriModManager.Core;

namespace FuriModManager.Infrastructure;

public sealed class BepInExModFramework(HttpClient httpClient) : ModFramework
{
    private static readonly Uri PackageUri = new(
        "https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.5/BepInEx_win_x64_5.4.23.5.zip");

    private static readonly string[] Markers =
    [
        "winhttp.dll",
        "doorstop_config.ini",
        Path.Combine("BepInEx", "core", "BepInEx.dll")
    ];

    public ModFrameworkState Inspect(GameInstallation game)
    {
        var present = Markers.Count(marker => File.Exists(Path.Combine(game.RootDirectory, marker)));
        return present switch
        {
            0 => ModFrameworkState.Missing,
            _ when present == Markers.Length => ModFrameworkState.Installed,
            _ => ModFrameworkState.Unrecognized
        };
    }

    // @spec framework::installs-bepinex-when-absent
    // @spec framework::preserves-existing-bepinex
    // @spec framework::refuses-unrecognized-bepinex
    public async Task InstallAsync(GameInstallation game, CancellationToken cancellationToken = default)
    {
        if (Inspect(game) != ModFrameworkState.Missing)
            throw new ModManagerException(FailureReason.FrameworkAlreadyInstalled);

        var archivePath = Path.Combine(Path.GetTempPath(), $"fmm-bepinex-{Guid.NewGuid():N}.zip");
        try
        {
            await using (var source = await httpClient.GetStreamAsync(PackageUri, cancellationToken))
            await using (var destination = File.Create(archivePath))
                await source.CopyToAsync(destination, cancellationToken);

            using var archive = ZipFile.OpenRead(archivePath);
            var root = Path.GetFullPath(game.RootDirectory) + Path.DirectorySeparatorChar;
            var files = archive.Entries.Where(entry => !string.IsNullOrEmpty(entry.Name)).ToArray();

            // @spec framework::never-overwrites-game-files
            foreach (var entry in files)
            {
                var destination = Path.GetFullPath(Path.Combine(game.RootDirectory, entry.FullName));
                if (!destination.StartsWith(root, PathComparison) || File.Exists(destination))
                    throw new ModManagerException(FailureReason.PackageUnsafe, entry.FullName);
            }

            foreach (var entry in files)
            {
                var destination = Path.GetFullPath(Path.Combine(game.RootDirectory, entry.FullName));
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                entry.ExtractToFile(destination);
            }
        }
        finally
        {
            File.Delete(archivePath);
        }
    }

    private static StringComparison PathComparison =>
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
}
