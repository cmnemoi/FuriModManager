namespace FuriModManager.Core;

public sealed class LoadCatalog(ModCatalog published, ModCatalog embedded)
{
    // @spec catalog::loads-published-list
    // @spec catalog::validates-published-list
    // @spec catalog::falls-back-to-embedded-list
    public async Task<CatalogListing> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var mods = await published.GetModsAsync(cancellationToken);
            if (mods.Count > 0)
                return new CatalogListing(mods, true);
        }
        // An unreachable, invalid, empty or unsafe published list is never fatal: the manager keeps its own copy.
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
        }

        return new CatalogListing(await embedded.GetModsAsync(cancellationToken), false);
    }
}

public sealed class LoadModList(ModReleaseSource releases, InstalledMods installedMods)
{
    // @spec mod::lists-catalog-with-latest-version
    // @spec mod::keeps-listing-when-release-lookup-fails
    public async Task<IReadOnlyList<LoadedMod>> ExecuteAsync(
        GameInstallation game,
        IReadOnlyList<Mod> mods,
        CancellationToken cancellationToken = default)
    {
        var result = new List<LoadedMod>(mods.Count);

        foreach (var mod in mods)
        {
            try
            {
                var installation = await installedMods.FindAsync(game, mod, cancellationToken);
                if (installation is not null)
                    mod.Install(installation);

                mod.Update(await releases.FindLatestAsync(mod, cancellationToken));
                result.Add(new LoadedMod(mod));
            }
            // @spec i18n::wraps-unexpected-failures
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                result.Add(new LoadedMod(mod, Failure.From(exception)));
            }
        }

        return result;
    }
}

public sealed class LoadApplication(FindFuriGame findGame, LoadCatalog loadCatalog, LoadModList loadMods)
{
    // @spec game::detects-furi-via-steam
    // @spec game::reports-missing-game
    public async Task<ApplicationState> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var game = await findGame(cancellationToken);
        if (game is null)
            return new ApplicationState(null, [], new Failure(FailureReason.GameNotFound));

        // @spec catalog::reports-fallback-to-player
        var catalog = await loadCatalog.ExecuteAsync(cancellationToken);
        return new ApplicationState(
            game,
            await loadMods.ExecuteAsync(game, catalog.Mods, cancellationToken),
            null,
            catalog.IsPublished);
    }
}

public sealed class InstallModFramework(IsFuriRunning isGameRunning, ModFramework framework)
{
    // @spec framework::installs-bepinex-when-absent
    // @spec framework::preserves-existing-bepinex
    // @spec framework::refuses-unrecognized-bepinex
    // @spec mod::refuses-while-game-is-running
    public async Task ExecuteAsync(GameInstallation game, CancellationToken cancellationToken = default)
    {
        if (isGameRunning(game))
            throw new ModManagerException(FailureReason.GameIsRunning);

        switch (framework.Inspect(game))
        {
            case ModFrameworkState.Missing:
                await framework.InstallAsync(game, cancellationToken);
                break;
            case ModFrameworkState.Unrecognized:
                throw new ModManagerException(FailureReason.FrameworkUnrecognized);
        }
    }
}

public sealed class UninstallMod(IsFuriRunning isGameRunning, InstalledMods installedMods)
{
    // @spec uninstall::refuses-while-game-is-running
    // @spec uninstall::removes-only-dedicated-directory
    // @spec uninstall::refreshes-state-from-remaining-files
    public async Task ExecuteAsync(GameInstallation game, Mod mod, CancellationToken cancellationToken = default)
    {
        if (isGameRunning(game))
            throw new ModManagerException(FailureReason.GameIsRunning);

        if ((await installedMods.FindAsync(game, mod, cancellationToken))?.HasDedicatedCopy != true)
            return;

        await installedMods.UninstallAsync(game, mod, cancellationToken);
        mod.RefreshInstallation(await installedMods.FindAsync(game, mod, cancellationToken));
    }
}

public sealed class InstallMod(
    InstallModFramework installFramework,
    ModReleaseSource releases,
    InstalledMods installedMods)
{
    // @spec mod::installs-latest-release
    // @spec mod::records-installed-tag-after-success
    // @spec mod::reinstalls-over-an-existing-file
    public async Task ExecuteAsync(GameInstallation game, Mod mod, CancellationToken cancellationToken = default)
    {
        await installFramework.ExecuteAsync(game, cancellationToken);
        var release = await releases.FindLatestAsync(mod, cancellationToken);
        await using var content = await releases.DownloadAsync(release, cancellationToken);
        await installedMods.InstallAsync(game, mod, release, content, cancellationToken);
        mod.Update(release);
        mod.Install(new ModInstallation(release.Tag));
    }
}
