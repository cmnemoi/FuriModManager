using System.Globalization;
using FuriModManager.Core;
using FuriModManager.Desktop;
using Xunit;

namespace FuriModManager.Tests;

public sealed class RefreshTests
{
    // @spec refresh::reloads-the-mod-list
    [Fact]
    public async Task Refresh_replaces_the_list_with_the_latest_catalog()
    {
        var catalog = new MutableCatalog("old");
        var view = View(catalog);
        await view.LoadAsync();
        catalog.Ids = ["kept", "new"];

        await view.LoadAsync();

        Assert.Equal(["Mod kept", "Mod new"], view.Mods.Select(mod => mod.Name));
    }

    // @spec refresh::recalculates-update-availability
    [Fact]
    public async Task Refresh_reveals_a_new_release_for_an_installed_mod()
    {
        var releases = new MutableReleases("v1.0");
        var view = View(new MutableCatalog("mod"), releases, new ModInstallation("v1.0"));
        await Culture.In(Localization.English, view.LoadAsync);
        releases.LatestTag = "v2.0";

        await Culture.In(Localization.English, view.LoadAsync);

        var mod = Assert.Single(view.Mods);
        Assert.Equal("Update available (v1.0 → v2.0)", mod.Status);
        Assert.Equal("Update", mod.InstallLabel);
        Assert.True(mod.IsInstallVisible);
    }

    // @spec catalog::keeps-current-list-on-refresh-failure
    [Fact]
    public async Task Refresh_keeps_the_current_list_when_the_published_catalog_fails()
    {
        var published = new MutableCatalog("published");
        var view = View(published);
        await Culture.In(Localization.English, view.LoadAsync);
        published.Fail = true;

        await Culture.In(Localization.English, view.LoadAsync);

        Assert.Equal("Mod published", Assert.Single(view.Mods).Name);
        Assert.Equal("The published mod catalogue could not be loaded.", view.Error);
        published.Fail = false;

        await Culture.In(Localization.English, view.LoadAsync);

        Assert.Equal("Mod published", Assert.Single(view.Mods).Name);
        Assert.Null(view.Error);
    }

    // @spec refresh::prevents-concurrent-refreshes
    [Fact]
    public async Task The_refresh_action_does_not_run_twice_concurrently()
    {
        var published = new BlockingCatalog();
        var view = View(published);

        view.RefreshCommand.Execute(null);
        view.RefreshCommand.Execute(null);

        Assert.Equal(1, published.LoadCount);
        Assert.False(view.RefreshCommand.CanExecute(null));
        published.Complete();
        while (!view.RefreshCommand.CanExecute(null))
            await Task.Yield();
    }

    // @spec refresh::reloads-the-mod-list
    // @spec i18n::translates-every-visible-message
    [Fact]
    public void The_refresh_action_is_localized()
    {
        var view = View(new MutableCatalog("mod"));

        Assert.Equal("Refresh mod list", Culture.In(Localization.English, () => view.RefreshLabel));
        Assert.Equal("Actualiser la liste des mods", Culture.In(Localization.French, () => view.RefreshLabel));
    }

    private static MainWindowViewModel View(
        ModCatalog published,
        MutableReleases? releases = null,
        ModInstallation? installation = null)
    {
        releases ??= new MutableReleases("v1.0");
        var installed = new FakeInstalledMods(installation);
        var load = new LoadApplication(
            _ => Task.FromResult<GameInstallation?>(new GameInstallation("/games/Furi")),
            new LoadCatalog(published),
            new LoadModList(releases, installed));
        return new MainWindowViewModel(
            load,
            new InstallMod(new InstallModFramework(_ => false, new FakeFramework()), releases, installed),
            new UninstallMod(_ => false, installed));
    }

    private sealed class MutableCatalog(params string[] ids) : ModCatalog
    {
        public string[] Ids { get; set; } = ids;
        public bool Fail { get; set; }

        public Task<IReadOnlyList<Mod>> GetModsAsync(CancellationToken cancellationToken = default)
        {
            if (Fail)
                throw new HttpRequestException("Unavailable");
            return Task.FromResult<IReadOnlyList<Mod>>(Ids
                .Select(id => new Mod(id, $"Mod {id}", "Description", "owner/repository", $"{id}.dll", id))
                .ToArray());
        }
    }

    private sealed class BlockingCatalog : ModCatalog
    {
        private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int LoadCount { get; private set; }

        public async Task<IReadOnlyList<Mod>> GetModsAsync(CancellationToken cancellationToken = default)
        {
            LoadCount++;
            await _completion.Task.WaitAsync(cancellationToken);
            return [new Mod("mod", "Mod mod", "Description", "owner/repository", "mod.dll", "mod")];
        }

        public void Complete() => _completion.SetResult();
    }

    private sealed class MutableReleases(string latestTag) : ModReleaseSource
    {
        public string LatestTag { get; set; } = latestTag;
        public Task<ModRelease> FindLatestAsync(Mod mod, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ModRelease(LatestTag, new Uri("https://example.test/mod.dll")));
        public Task<Stream> DownloadAsync(ModRelease release, CancellationToken cancellationToken = default) =>
            Task.FromResult<Stream>(new MemoryStream([1]));
    }

    private sealed class FakeInstalledMods(ModInstallation? installation) : InstalledMods
    {
        public Task<ModInstallation?> FindAsync(GameInstallation game, Mod mod, CancellationToken cancellationToken = default) =>
            Task.FromResult(installation);
        public Task InstallAsync(GameInstallation game, Mod mod, ModRelease release, Stream content, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
        public Task UninstallAsync(GameInstallation game, Mod mod, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class FakeFramework : ModFramework
    {
        public ModFrameworkState Inspect(GameInstallation game) => ModFrameworkState.Installed;
        public Task InstallAsync(GameInstallation game, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
