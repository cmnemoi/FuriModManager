namespace FuriModManager.Core;

public delegate Task<GameInstallation?> FindFuriGame(CancellationToken cancellationToken = default);

public delegate bool IsFuriRunning(GameInstallation installation);

public interface ModCatalog
{
    Task<IReadOnlyList<Mod>> GetModsAsync(CancellationToken cancellationToken = default);
}

public interface ModReleaseSource
{
    Task<ModRelease> FindLatestAsync(Mod mod, CancellationToken cancellationToken = default);
    Task<Stream> DownloadAsync(ModRelease release, CancellationToken cancellationToken = default);
}

public interface ModFramework
{
    ModFrameworkState Inspect(GameInstallation game);
    Task InstallAsync(GameInstallation game, CancellationToken cancellationToken = default);
}

public interface InstalledMods
{
    Task<ModInstallation?> FindAsync(GameInstallation game, Mod mod, CancellationToken cancellationToken = default);
    Task InstallAsync(GameInstallation game, Mod mod, ModRelease release, Stream content, CancellationToken cancellationToken = default);
    Task UninstallAsync(GameInstallation game, Mod mod, CancellationToken cancellationToken = default);
}
