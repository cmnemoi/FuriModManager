using System.IO.Compression;
using System.Text;
using FuriModManager.Core;
using FuriModManager.Desktop;
using FuriModManager.Infrastructure;
using Xunit;

namespace FuriModManager.Tests;

public sealed class FeatureTests
{
    // @spec catalog::rejects-unsafe-install-paths
    [Theory]
    [InlineData("../escape")]
    [InlineData("folder/name")]
    [InlineData("C:\\escape")]
    [InlineData("..")]
    public void Catalog_rejects_unsafe_install_folders(string folder)
    {
        Assert.Equal(FailureReason.CatalogEntryUnsafe,
            Assert.Throws<ModManagerException>(() => TestMod(installFolder: folder)).Failure.Reason);
    }

    // @spec catalog::rejects-unsafe-install-paths
    [Theory]
    [InlineData("../mod.dll")]
    [InlineData("folder/mod.dll")]
    [InlineData("/mod.dll")]
    public void Catalog_rejects_unsafe_asset_names(string asset)
    {
        Assert.Equal(FailureReason.CatalogEntryUnsafe,
            Assert.Throws<ModManagerException>(() => TestMod(assetName: asset)).Failure.Reason);
    }

    // @spec catalog::rejects-unsafe-install-paths
    [Fact]
    public async Task Catalog_loading_fails_on_an_unsafe_entry()
    {
        const string json = """
            [ { "id": "mod", "name": "Mod", "description": "", "repository": "owner/repository",
                "asset": "mod.dll", "installFolder": "../escape" } ]
            """;

        var error = await Assert.ThrowsAsync<ModManagerException>(() =>
            ModCatalogJson.ReadAsync(new MemoryStream(Encoding.UTF8.GetBytes(json))));

        Assert.Equal(FailureReason.CatalogEntryUnsafe, error.Failure.Reason);
    }

    // @spec game::reports-missing-game
    [Fact]
    public async Task Missing_game_is_reported_without_loading_mods()
    {
        var catalog = new FakeCatalog(TestMod());
        FindFuriGame findGame = _ => Task.FromResult<GameInstallation?>(null);
        var useCase = new LoadApplication(findGame,
            new LoadCatalog(catalog, catalog),
            new LoadModList(new FakeReleases(), new FakeInstalledMods()));

        var state = await useCase.ExecuteAsync();

        Assert.False(state.IsGameFound);
        Assert.Empty(state.Mods);
        Assert.Equal(FailureReason.GameNotFound, state.Failure?.Reason);
        Assert.Equal(0, catalog.LoadCount);
    }

    // @spec mod::lists-catalog-with-latest-version
    [Fact]
    public async Task Mod_list_reports_the_latest_version_and_the_installation_status()
    {
        var notInstalled = new LoadModList(new FakeReleases(), new FakeInstalledMods());
        var installed = new LoadModList(new FakeReleases(),
            new FakeInstalledMods { Existing = new ModInstallation("v0.9") });

        var fresh = Assert.Single(await notInstalled.ExecuteAsync(Game(), [TestMod()]));
        var restored = Assert.Single(await installed.ExecuteAsync(Game(), [TestMod()]));

        Assert.Equal(ModStatus.NotInstalled, fresh.Mod.Status);
        Assert.Equal("v1.0", fresh.Mod.LatestRelease?.Tag);
        Assert.Equal(ModStatus.Installed, restored.Mod.Status);
        Assert.Equal("v0.9", restored.Mod.Installation?.InstalledTag);
    }

    // @spec mod::keeps-listing-when-release-lookup-fails
    [Fact]
    public async Task Failed_release_does_not_hide_other_mods()
    {
        var good = TestMod("good");
        var bad = TestMod("bad");
        var releases = new FakeReleases { FailingModId = "bad" };
        var useCase = new LoadModList(releases, new FakeInstalledMods());

        var result = await useCase.ExecuteAsync(Game(), [good, bad]);

        Assert.Collection(result,
            item => Assert.Null(item.Failure),
            item => Assert.Equal(FailureReason.Unexpected, item.Failure?.Reason));
        Assert.Equal("v1.0", good.LatestRelease?.Tag);
    }

    // @spec framework::installs-bepinex-when-absent
    // @spec mod::installs-latest-release
    [Fact]
    public async Task Installing_a_mod_installs_missing_framework_then_the_mod()
    {
        var scenario = new InstallScenario(ModFrameworkState.Missing);

        await scenario.InstallAsync();

        Assert.Equal(1, scenario.Framework.InstallCount);
        Assert.Equal("v1.0", scenario.Mod.Installation?.InstalledTag);
        Assert.Equal("v1.0", scenario.Installed.LastInstalledTag);
    }

    // @spec framework::preserves-existing-bepinex
    [Fact]
    public async Task Existing_framework_is_not_reinstalled()
    {
        var scenario = new InstallScenario(ModFrameworkState.Installed);

        await scenario.InstallAsync();

        Assert.Equal(0, scenario.Framework.InstallCount);
        Assert.Equal("v1.0", scenario.Installed.LastInstalledTag);
    }

    // @spec framework::refuses-unrecognized-bepinex
    [Fact]
    public async Task Unrecognized_framework_stops_the_installation()
    {
        var scenario = new InstallScenario(ModFrameworkState.Unrecognized);

        var error = await Assert.ThrowsAsync<ModManagerException>(scenario.InstallAsync);

        Assert.Equal(FailureReason.FrameworkUnrecognized, error.Failure.Reason);
        Assert.Equal(0, scenario.Framework.InstallCount);
        Assert.Null(scenario.Installed.LastInstalledTag);
    }

    // @spec mod::reinstalls-over-an-existing-file
    [Fact]
    public async Task An_already_installed_mod_can_be_installed_again()
    {
        var scenario = new InstallScenario(ModFrameworkState.Installed);
        scenario.Installed.Existing = new ModInstallation("v0.9");

        await scenario.InstallAsync();

        Assert.Equal("v1.0", scenario.Installed.LastInstalledTag);
        Assert.Equal("v1.0", scenario.Mod.Installation?.InstalledTag);
    }

    // @spec install-state::version-comes-from-the-recorded-tag
    [Fact]
    public void A_mod_of_unknown_version_says_so_in_both_languages()
    {
        var scenario = new InstallScenario(ModFrameworkState.Installed);
        scenario.Mod.Install(new ModInstallation(null));
        var loaded = new LoadedMod(scenario.Mod);

        Assert.Equal("Installed (unknown version)",
            Culture.In(Localization.English, () => new ModViewModel(Game(), loaded, scenario.Subject, scenario.UninstallSubject)).Status);
        Assert.Equal("Installé (version inconnue)",
            Culture.In(Localization.French, () => new ModViewModel(Game(), loaded, scenario.Subject, scenario.UninstallSubject)).Status);
    }

    // @spec mod::records-installed-tag-after-success
    [Fact]
    public async Task Failed_download_leaves_the_mod_not_installed()
    {
        var scenario = new InstallScenario(ModFrameworkState.Installed);
        scenario.Releases.FailDownload = true;

        await Assert.ThrowsAsync<HttpRequestException>(scenario.InstallAsync);

        Assert.Null(scenario.Mod.Installation);
        Assert.Null(scenario.Installed.LastInstalledTag);
    }

    // @spec mod::refuses-while-game-is-running
    [Fact]
    public async Task Running_game_prevents_every_disk_change()
    {
        var scenario = new InstallScenario(ModFrameworkState.Missing, gameRunning: true);

        var error = await Assert.ThrowsAsync<ModManagerException>(scenario.InstallAsync);

        Assert.Equal(FailureReason.GameIsRunning, error.Failure.Reason);
        Assert.Equal(0, scenario.Framework.InstallCount);
        Assert.Null(scenario.Installed.LastInstalledTag);
    }

    // @spec uninstall::refuses-while-game-is-running
    [Fact]
    public async Task Running_game_prevents_uninstallation()
    {
        var scenario = new InstallScenario(ModFrameworkState.Installed, gameRunning: true);
        scenario.Mod.Install(new ModInstallation("v1.0"));
        scenario.Installed.Existing = scenario.Mod.Installation;

        var error = await Assert.ThrowsAsync<ModManagerException>(scenario.UninstallAsync);

        Assert.Equal(FailureReason.GameIsRunning, error.Failure.Reason);
        Assert.Equal(0, scenario.Installed.UninstallCount);
        Assert.NotNull(scenario.Mod.Installation);
    }

    // @spec uninstall::refreshes-state-from-remaining-files
    [Fact]
    public async Task Uninstallation_refreshes_the_mod_from_what_remains()
    {
        var scenario = new InstallScenario(ModFrameworkState.Installed);
        scenario.Mod.Install(new ModInstallation("v1.0"));
        scenario.Installed.Existing = scenario.Mod.Installation;
        scenario.Installed.RemainingAfterUninstall = new ModInstallation(null, false);

        await scenario.UninstallAsync();

        Assert.Null(scenario.Mod.Installation?.InstalledTag);
        Assert.False(scenario.Mod.Installation?.HasDedicatedCopy);
    }

    // @spec uninstall::reports-failure
    [Fact]
    public async Task Failed_uninstallation_keeps_the_mod_installed()
    {
        var scenario = new InstallScenario(ModFrameworkState.Installed);
        scenario.Mod.Install(new ModInstallation("v1.0"));
        scenario.Installed.Existing = scenario.Mod.Installation;
        scenario.Installed.FailUninstall = true;

        await Assert.ThrowsAsync<IOException>(scenario.UninstallAsync);

        Assert.Equal("v1.0", scenario.Mod.Installation?.InstalledTag);

        var view = new ModViewModel(Game(), new LoadedMod(scenario.Mod), scenario.Subject, scenario.UninstallSubject);
        Culture.In(Localization.French, () =>
        {
            view.UninstallCommand.Execute(null);
            return 0;
        });

        Assert.True(view.IsUninstallVisible);
        Assert.Equal("Erreur : Une erreur inattendue s’est produite. Vous pouvez réessayer.", view.Status);
    }

    // @spec mod::records-installed-tag-after-success
    [Fact]
    public async Task Failed_mod_write_does_not_record_the_installed_tag()
    {
        var scenario = new InstallScenario(ModFrameworkState.Installed);
        scenario.Installed.FailInstall = true;

        await Assert.ThrowsAsync<IOException>(scenario.InstallAsync);

        Assert.Null(scenario.Mod.Installation);
        Assert.Null(scenario.Installed.LastInstalledTag);
    }

    // @spec mod::lists-catalog-with-latest-version
    [Fact]
    public async Task Embedded_catalog_contains_the_three_published_mods()
    {
        var mods = await new EmbeddedModCatalog().GetModsAsync();

        Assert.Equal(3, mods.Count);
        Assert.Contains(mods, mod => mod.AssetName == "FuriReverseBossOrder.dll");
    }

    // @spec game::detects-furi-via-steam
    [Fact]
    public async Task Steam_detection_reads_additional_libraries_and_requires_Furi_exe()
    {
        var root = TempRoot();
        var library = Path.Combine(root, "library");
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "steamapps"));
            var vdfPath = library.Replace("\\", "\\\\");
            await File.WriteAllTextAsync(Path.Combine(root, "steamapps", "libraryfolders.vdf"),
                $"\"libraryfolders\" {{ \"1\" {{ \"path\" \"{vdfPath}\" }} }}");
            Directory.CreateDirectory(Path.Combine(library, "steamapps"));
            await File.WriteAllTextAsync(Path.Combine(library, "steamapps", "appmanifest_423230.acf"),
                "\"AppState\" { \"installdir\" \"Furi\" }");
            var gameDirectory = Path.Combine(library, "steamapps", "common", "Furi");
            Directory.CreateDirectory(gameDirectory);

            Assert.Null(await SteamAdapters.FindFuriSteamGame([root]));
            await File.WriteAllBytesAsync(Path.Combine(gameDirectory, "Furi.exe"), []);

            Assert.Equal(gameDirectory, (await SteamAdapters.FindFuriSteamGame([root]))?.RootDirectory);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    // @spec mod::records-installed-tag-after-success
    [Fact]
    public async Task Installed_tag_is_loaded_again_after_restart()
    {
        var root = TempRoot();
        try
        {
            var game = new GameInstallation(root);
            var mod = TestMod();
            var release = new ModRelease("v1.0", new Uri("https://example.test/mod.dll"));
            var installed = new FileSystemInstalledMods();

            await installed.InstallAsync(game, mod, release, new MemoryStream([1, 2, 3]));

            Assert.Equal("v1.0", (await new FileSystemInstalledMods().FindAsync(game, mod))?.InstalledTag);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    // @spec framework::never-overwrites-game-files
    [Theory]
    [InlineData("../escape.txt")]
    [InlineData("existing.txt")]
    public async Task Dangerous_bepinex_package_extracts_nothing(string entryName)
    {
        var root = TempRoot();
        try
        {
            Directory.CreateDirectory(root);
            await File.WriteAllTextAsync(Path.Combine(root, "existing.txt"), "original");
            var framework = new BepInExModFramework(
                StubHttp(_ => new ByteArrayContent(Zip((entryName, "charge"), ("BepInEx/core/BepInEx.dll", "core")))));

            var error = await Assert.ThrowsAsync<ModManagerException>(() => framework.InstallAsync(new GameInstallation(root)));

            Assert.Equal(FailureReason.PackageUnsafe, error.Failure.Reason);
            var remaining = Directory.GetFiles(root, "*", SearchOption.AllDirectories);
            Assert.Equal(Path.Combine(root, "existing.txt"), Assert.Single(remaining));
            Assert.Equal("original", await File.ReadAllTextAsync(Path.Combine(root, "existing.txt")));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    // @spec framework::installs-bepinex-when-absent
    [Fact]
    public async Task Sound_bepinex_package_is_extracted_into_the_game()
    {
        var root = TempRoot();
        try
        {
            Directory.CreateDirectory(root);
            var framework = new BepInExModFramework(
                StubHttp(_ => new ByteArrayContent(Zip(("winhttp.dll", "shim"), ("BepInEx/core/BepInEx.dll", "core")))));

            await framework.InstallAsync(new GameInstallation(root));

            Assert.Equal("core", await File.ReadAllTextAsync(Path.Combine(root, "BepInEx", "core", "BepInEx.dll")));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    // @spec mod::installs-latest-release
    [Fact]
    public async Task Latest_release_uses_the_asset_named_exactly_as_the_catalog()
    {
        var found = new GitHubModReleaseSource(StubJson("""
            { "tag_name": "v2.0", "assets": [
                { "name": "other.dll", "browser_download_url": "https://example.test/other.dll" },
                { "name": "mod.dll", "browser_download_url": "https://example.test/mod.dll" } ] }
            """));
        var missing = new GitHubModReleaseSource(StubJson("""
            { "tag_name": "v2.0", "assets": [
                { "name": "other.dll", "browser_download_url": "https://example.test/other.dll" } ] }
            """));

        var release = await found.FindLatestAsync(TestMod());

        Assert.Equal("v2.0", release.Tag);
        Assert.Equal("https://example.test/mod.dll", release.DownloadUri.ToString());
        Assert.Equal(FailureReason.AssetNotFound,
            (await Assert.ThrowsAsync<ModManagerException>(() => missing.FindLatestAsync(TestMod()))).Failure.Reason);
    }

    // @spec i18n::keeps-catalog-text-as-published
    [Fact]
    public void Catalog_text_stays_identical_while_the_rest_is_translated()
    {
        var scenario = new InstallScenario(ModFrameworkState.Installed);
        var loaded = new LoadedMod(scenario.Mod);

        var english = Culture.In(Localization.English, () => new ModViewModel(Game(), loaded, scenario.Subject, scenario.UninstallSubject));
        var french = Culture.In(Localization.French, () => new ModViewModel(Game(), loaded, scenario.Subject, scenario.UninstallSubject));

        Assert.Equal(english.Name, french.Name);
        Assert.Equal(english.Description, french.Description);
        Assert.Equal("Not installed", english.Status);
        Assert.Equal("Non installé", french.Status);
    }

    // @spec install-state::action-is-named-after-the-state
    [Fact]
    public void The_action_is_named_after_the_state_in_both_languages()
    {
        var scenario = new InstallScenario(ModFrameworkState.Installed);
        var view = new ModViewModel(Game(), new LoadedMod(scenario.Mod), scenario.Subject, scenario.UninstallSubject);

        Assert.Equal("Install", Culture.In(Localization.English, () => view.InstallLabel));
        Assert.Equal("Installer", Culture.In(Localization.French, () => view.InstallLabel));

        scenario.Mod.Install(new ModInstallation(null));

        Assert.Equal("Update", Culture.In(Localization.English, () => view.InstallLabel));
        Assert.Equal("Mettre à jour", Culture.In(Localization.French, () => view.InstallLabel));
    }

    // @spec install-state::action-is-named-after-the-state
    [Fact]
    public void The_action_is_renamed_as_soon_as_an_installation_succeeds()
    {
        var scenario = new InstallScenario(ModFrameworkState.Installed);
        var view = new ModViewModel(Game(), new LoadedMod(scenario.Mod), scenario.Subject, scenario.UninstallSubject);
        var notified = new List<string?>();
        view.PropertyChanged += (_, arguments) => notified.Add(arguments.PropertyName);

        view.InstallCommand.Execute(null);

        Assert.Equal("Mettre à jour", Culture.In(Localization.French, () => view.InstallLabel));
        Assert.Contains(nameof(view.InstallLabel), notified);
    }

    // @spec uninstall::offers-action-for-dedicated-copy
    // @spec uninstall::refreshes-state-from-remaining-files
    [Fact]
    public void Uninstall_action_is_localized_and_disappears_after_success()
    {
        var scenario = new InstallScenario(ModFrameworkState.Installed);
        scenario.Mod.Install(new ModInstallation("v1.0"));
        scenario.Installed.Existing = scenario.Mod.Installation;
        var releaseFailure = new Failure(FailureReason.Unexpected);
        var view = new ModViewModel(Game(), new LoadedMod(scenario.Mod, releaseFailure), scenario.Subject, scenario.UninstallSubject);

        Assert.True(view.IsUninstallVisible);
        Assert.Equal("Uninstall", Culture.In(Localization.English, () => view.UninstallLabel));
        Assert.Equal("Désinstaller", Culture.In(Localization.French, () => view.UninstallLabel));

        Culture.In(Localization.French, () =>
        {
            view.UninstallCommand.Execute(null);
            return 0;
        });

        Assert.False(view.IsUninstallVisible);
        Assert.Equal("Non installé", view.Status);
        Assert.Equal("Installer", Culture.In(Localization.French, () => view.InstallLabel));
    }

    // @spec update::detects-a-differing-tag
    // @spec update::stays-silent-on-an-unknown-version
    // @spec update::stays-silent-when-the-release-is-unknown
    [Theory]
    [InlineData("v0.9", "v1.0", true, false)]
    [InlineData("v1.0", "v1.0", false, true)]
    [InlineData(null, "v1.0", false, false)]
    [InlineData("v0.9", null, false, false)]
    public void An_update_exists_only_when_both_versions_are_known_and_differ(
        string? installedTag, string? latestTag, bool outOfDate, bool upToDate)
    {
        var mod = TestMod();
        mod.Install(new ModInstallation(installedTag));
        if (latestTag is not null)
            mod.Update(new ModRelease(latestTag, new Uri("https://example.test/mod.dll")));

        Assert.Equal(outOfDate, mod.IsOutOfDate);
        Assert.Equal(upToDate, mod.IsUpToDate);
    }

    // @spec update::detects-a-differing-tag
    [Fact]
    public void A_mod_that_is_not_installed_is_never_out_of_date()
    {
        var mod = TestMod();
        mod.Update(new ModRelease("v1.0", new Uri("https://example.test/mod.dll")));

        Assert.False(mod.IsOutOfDate);
        Assert.False(mod.IsUpToDate);
    }

    // @spec update::detects-a-differing-tag
    [Fact]
    public async Task Each_listed_mod_carries_its_own_up_to_date_state()
    {
        var behind = TestMod("behind");
        var current = TestMod("current");
        var useCase = new LoadModList(new FakeReleases(),
            new FakeInstalledMods { Existing = new ModInstallation("v0.9") });
        var upToDate = new LoadModList(new FakeReleases(),
            new FakeInstalledMods { Existing = new ModInstallation("v1.0") });

        await useCase.ExecuteAsync(Game(), [behind]);
        await upToDate.ExecuteAsync(Game(), [current]);

        Assert.True(behind.IsOutOfDate);
        Assert.True(current.IsUpToDate);
    }

    // @spec update::stays-silent-when-the-release-is-unknown
    [Fact]
    public async Task A_mod_whose_release_is_unreachable_is_not_reported_out_of_date()
    {
        var mod = TestMod("bad");
        var useCase = new LoadModList(
            new FakeReleases { FailingModId = "bad" },
            new FakeInstalledMods { Existing = new ModInstallation("v0.9") });

        var loaded = Assert.Single(await useCase.ExecuteAsync(Game(), [mod]));

        Assert.NotNull(loaded.Failure);
        Assert.False(mod.IsOutOfDate);
        var view = new ModViewModel(Game(), loaded, Install(), Uninstall());
        Assert.True(view.IsInstallVisible);
        Assert.Equal("Update", Culture.In(Localization.English, () => view.InstallLabel));
    }

    // @spec update::shows-the-out-of-date-state
    [Fact]
    public void An_out_of_date_mod_says_so_with_both_versions_in_both_languages()
    {
        var view = Culture.In(Localization.English, () => Listed("v0.9"));

        Assert.Equal("Update available (v0.9 → v1.0)", view.Status);
        Assert.Equal("Mise à jour disponible (v0.9 → v1.0)", Culture.In(Localization.French, () => Listed("v0.9")).Status);
    }

    // @spec update::shows-the-out-of-date-state
    // @spec update::offers-no-action-when-up-to-date
    [Fact]
    public void An_up_to_date_mod_says_so_and_is_offered_no_installation()
    {
        var english = Culture.In(Localization.English, () => Listed("v1.0"));
        var french = Culture.In(Localization.French, () => Listed("v1.0"));

        Assert.Equal("Up to date", english.Status);
        Assert.Equal("À jour", french.Status);
        Assert.False(english.IsInstallVisible);
        Assert.False(english.InstallCommand.CanExecute(null));
    }

    // @spec update::offers-no-action-when-up-to-date
    [Fact]
    public void An_out_of_date_or_unknown_mod_is_offered_the_update_action()
    {
        Assert.True(Listed("v0.9").IsInstallVisible);
        Assert.True(Listed(null).IsInstallVisible);
        Assert.Equal("Update", Culture.In(Localization.English, () => Listed(null).InstallLabel));
    }

    // @spec update::refreshes-state-after-updating
    [Fact]
    public void A_successful_update_makes_the_mod_up_to_date_without_reloading_the_list()
    {
        var view = Culture.In(Localization.English, () => Listed("v0.9"));
        var notified = new List<string?>();
        view.PropertyChanged += (_, arguments) => notified.Add(arguments.PropertyName);

        Culture.In(Localization.English, () =>
        {
            view.InstallCommand.Execute(null);
            return 0;
        });

        Assert.Equal("Up to date", view.Status);
        Assert.False(view.IsInstallVisible);
        Assert.Contains(nameof(view.IsInstallVisible), notified);
    }

    // @spec update::refreshes-state-after-updating
    [Fact]
    public void A_failed_update_keeps_the_mod_out_of_date_and_retryable()
    {
        var scenario = new InstallScenario(ModFrameworkState.Installed);
        scenario.Installed.FailInstall = true;
        var view = Culture.In(Localization.English, () => Listed("v0.9", scenario));

        Culture.In(Localization.English, () =>
        {
            view.InstallCommand.Execute(null);
            return 0;
        });

        Assert.Equal("v0.9", scenario.Mod.Installation?.InstalledTag);
        Assert.True(scenario.Mod.IsOutOfDate);
        Assert.StartsWith("Error:", view.Status);
        Assert.True(view.IsInstallVisible);
        Assert.Equal("Update", Culture.In(Localization.English, () => view.InstallLabel));
    }

    // @spec update::offers-no-action-when-up-to-date
    [Fact]
    public async Task Uninstalling_an_up_to_date_mod_lets_the_player_install_it_again()
    {
        var scenario = new InstallScenario(ModFrameworkState.Installed);
        scenario.Mod.Install(new ModInstallation("v1.0"));
        scenario.Mod.Update(new ModRelease("v1.0", new Uri("https://example.test/mod.dll")));
        scenario.Installed.Existing = scenario.Mod.Installation;

        await scenario.UninstallAsync();
        await scenario.InstallAsync();

        Assert.True(scenario.Mod.IsUpToDate);
        Assert.Equal("v1.0", scenario.Mod.Installation?.InstalledTag);
    }

    private static ModViewModel Listed(string? installedTag, InstallScenario? scenario = null)
    {
        scenario ??= new InstallScenario(ModFrameworkState.Installed);
        scenario.Mod.Install(new ModInstallation(installedTag));
        scenario.Installed.Existing = scenario.Mod.Installation;
        scenario.Mod.Update(new ModRelease("v1.0", new Uri("https://example.test/mod.dll")));
        return new ModViewModel(Game(), new LoadedMod(scenario.Mod), scenario.Subject, scenario.UninstallSubject);
    }

    private static InstallMod Install() => new InstallScenario(ModFrameworkState.Installed).Subject;

    private static UninstallMod Uninstall() => new InstallScenario(ModFrameworkState.Installed).UninstallSubject;

    private static GameInstallation Game() => new("/games/Furi");

    private static string TempRoot() => Path.Combine(Path.GetTempPath(), $"fmm-test-{Guid.NewGuid():N}");

    private static byte[] Zip(params (string Name, string Content)[] entries)
    {
        var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, true))
            foreach (var (name, content) in entries)
            {
                using var writer = new StreamWriter(archive.CreateEntry(name).Open());
                writer.Write(content);
            }

        return buffer.ToArray();
    }

    private static HttpClient StubJson(string json) =>
        StubHttp(_ => new StringContent(json, Encoding.UTF8, "application/json"));

    private static HttpClient StubHttp(Func<HttpRequestMessage, HttpContent> respond) => new(new StubHandler(respond));

    private sealed class StubHandler(Func<HttpRequestMessage, HttpContent> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage { Content = respond(request) });
    }

    private static Mod TestMod(string id = "mod", string assetName = "mod.dll", string installFolder = "Mod") =>
        new(id, $"Mod {id}", "Description", "owner/repository", assetName, installFolder);

    private sealed class InstallScenario
    {
        public InstallScenario(ModFrameworkState frameworkState, bool gameRunning = false)
        {
            Framework = new FakeFramework(frameworkState);
            Installed = new FakeInstalledMods();
            Releases = new FakeReleases();
            Mod = TestMod();
            IsFuriRunning running = _ => gameRunning;
            var useCase = new InstallModFramework(running, Framework);
            Subject = new InstallMod(useCase, Releases, Installed);
            UninstallSubject = new UninstallMod(running, Installed);
        }

        public Mod Mod { get; }
        public FakeFramework Framework { get; }
        public FakeInstalledMods Installed { get; }
        public FakeReleases Releases { get; }
        public InstallMod Subject { get; }
        public UninstallMod UninstallSubject { get; }
        public Task InstallAsync() => Subject.ExecuteAsync(Game(), Mod);
        public Task UninstallAsync() => UninstallSubject.ExecuteAsync(Game(), Mod);
    }

    private sealed class FakeCatalog(params Mod[] mods) : ModCatalog
    {
        public int LoadCount { get; private set; }
        public Task<IReadOnlyList<Mod>> GetModsAsync(CancellationToken cancellationToken = default)
        {
            LoadCount++;
            return Task.FromResult<IReadOnlyList<Mod>>(mods);
        }
    }

    private sealed class FakeReleases : ModReleaseSource
    {
        public string? FailingModId { get; init; }
        public bool FailDownload { get; set; }
        public Task<ModRelease> FindLatestAsync(Mod mod, CancellationToken cancellationToken = default) =>
            mod.Id == FailingModId
                ? Task.FromException<ModRelease>(new HttpRequestException("GitHub indisponible"))
                : Task.FromResult(new ModRelease("v1.0", new Uri("https://example.test/mod.dll")));
        public Task<Stream> DownloadAsync(ModRelease release, CancellationToken cancellationToken = default) =>
            FailDownload
                ? Task.FromException<Stream>(new HttpRequestException("Download interrupted"))
                : Task.FromResult<Stream>(new MemoryStream([1, 2, 3]));
    }

    private sealed class FakeFramework(ModFrameworkState state) : ModFramework
    {
        public int InstallCount { get; private set; }
        public ModFrameworkState Inspect(GameInstallation game) => state;
        public Task InstallAsync(GameInstallation game, CancellationToken cancellationToken = default)
        {
            InstallCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeInstalledMods : InstalledMods
    {
        public bool FailInstall { get; set; }
        public bool FailUninstall { get; set; }
        public int UninstallCount { get; private set; }
        public ModInstallation? Existing { get; set; }
        public ModInstallation? RemainingAfterUninstall { get; set; }
        public string? LastInstalledTag { get; private set; }
        public Task<ModInstallation?> FindAsync(GameInstallation game, Mod mod, CancellationToken cancellationToken = default) =>
            Task.FromResult(Existing);
        public Task InstallAsync(GameInstallation game, Mod mod, ModRelease release, Stream content, CancellationToken cancellationToken = default)
        {
            if (FailInstall)
                throw new IOException("Disque plein");
            LastInstalledTag = release.Tag;
            return Task.CompletedTask;
        }
        public Task UninstallAsync(GameInstallation game, Mod mod, CancellationToken cancellationToken = default)
        {
            UninstallCount++;
            if (FailUninstall)
                throw new IOException("Access denied");
            Existing = RemainingAfterUninstall;
            return Task.CompletedTask;
        }
    }
}
