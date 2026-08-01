using FuriModManager.Core;
using FuriModManager.Infrastructure;
using Xunit;

namespace FuriModManager.Tests;

/// A mod's state is read from disk, so these tests use a real disposable directory.
public sealed class InstallStateTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"fmm-state-{Guid.NewGuid():N}");
    private readonly FileSystemInstalledMods _installed = new();
    private readonly Mod _mod = new("mod", "Mod", "Description", "owner/repository", "mod.dll", "ModFolder");

    public void Dispose() => Directory.Delete(_root, true);

    private GameInstallation Game => new(_root);
    private string Plugins => Path.Combine(_root, "BepInEx", "plugins");

    // @spec install-state::presence-comes-from-the-file
    // @spec install-state::version-comes-from-the-recorded-tag
    [Theory]
    [InlineData("ModFolder")]
    [InlineData("")]
    [InlineData("SomeoneElsesFolder")]
    [InlineData("Deep/Nested/Folder")]
    public async Task A_hand_placed_file_counts_as_installed_with_an_unknown_version(string folder)
    {
        PlaceByHand(folder);

        var installation = await _installed.FindAsync(Game, _mod);

        Assert.NotNull(installation);
        Assert.Null(installation.InstalledTag);
    }

    // @spec install-state::presence-comes-from-the-file
    [Fact]
    public async Task A_game_without_a_plugins_folder_reports_nothing_installed()
    {
        Directory.CreateDirectory(_root);

        Assert.Null(await _installed.FindAsync(Game, _mod));
    }

    // @spec install-state::ignores-a-recorded-tag-without-file
    [Fact]
    public async Task A_recorded_tag_without_any_file_does_not_count_as_installed()
    {
        await InstallAsync("v1.0");
        File.Delete(Path.Combine(Plugins, _mod.InstallFolder, _mod.AssetName));

        Assert.Null(await _installed.FindAsync(Game, _mod));
    }

    // @spec install-state::ignores-a-recorded-tag-without-file
    [Fact]
    public async Task A_recorded_tag_does_not_describe_a_file_the_manager_did_not_place()
    {
        await InstallAsync("v1.0");
        File.Delete(Path.Combine(Plugins, _mod.InstallFolder, _mod.AssetName));
        PlaceByHand("SomeoneElsesFolder");

        var installation = await _installed.FindAsync(Game, _mod);

        Assert.NotNull(installation);
        Assert.Null(installation.InstalledTag);
    }

    // @spec install-state::version-comes-from-the-recorded-tag
    [Fact]
    public async Task A_mod_installed_by_the_manager_reports_its_recorded_version()
    {
        await InstallAsync("v1.0");

        Assert.Equal("v1.0", (await _installed.FindAsync(Game, _mod))?.InstalledTag);
    }

    // @spec uninstall::offers-action-for-dedicated-copy
    [Fact]
    public async Task Only_a_copy_in_the_dedicated_directory_can_be_uninstalled()
    {
        PlaceByHand("SomeoneElsesFolder");

        Assert.False((await _installed.FindAsync(Game, _mod))?.HasDedicatedCopy);

        PlaceByHand(_mod.InstallFolder);

        Assert.True((await _installed.FindAsync(Game, _mod))?.HasDedicatedCopy);
    }

    // @spec uninstall::removes-only-dedicated-directory
    [Fact]
    public async Task Uninstalling_preserves_manual_copies_and_configuration()
    {
        await InstallAsync("v1.0");
        var manualCopy = PlaceByHand("SomeoneElsesFolder");
        var config = Path.Combine(_root, "BepInEx", "config", "mod.cfg");
        Directory.CreateDirectory(Path.GetDirectoryName(config)!);
        await File.WriteAllTextAsync(config, "player settings");

        await _installed.UninstallAsync(Game, _mod);

        Assert.False(Directory.Exists(Path.Combine(Plugins, _mod.InstallFolder)));
        Assert.True(File.Exists(manualCopy));
        Assert.Equal("player settings", await File.ReadAllTextAsync(config));
    }

    // @spec mod::reinstalls-over-an-existing-file
    [Fact]
    public async Task Reinstalling_replaces_the_file_and_the_recorded_version()
    {
        await InstallAsync("v1.0");
        await InstallAsync("v2.0", content: [9, 9]);

        Assert.Equal("v2.0", (await _installed.FindAsync(Game, _mod))?.InstalledTag);
        Assert.Equal([9, 9], await File.ReadAllBytesAsync(Path.Combine(Plugins, _mod.InstallFolder, _mod.AssetName)));
    }

    // @spec mod::keeps-a-single-copy-under-plugins
    [Fact]
    public async Task Installing_leaves_a_single_copy_under_the_plugins_folder()
    {
        PlaceByHand("");
        PlaceByHand("SomeoneElsesFolder");

        await InstallAsync("v1.0");

        var copy = Assert.Single(Directory.GetFiles(Plugins, _mod.AssetName, SearchOption.AllDirectories));
        Assert.Equal(Path.Combine(Plugins, _mod.InstallFolder, _mod.AssetName), copy);
        Assert.Equal("v1.0", (await _installed.FindAsync(Game, _mod))?.InstalledTag);
    }

    // @spec mod::keeps-a-single-copy-under-plugins
    [Fact]
    public async Task A_failed_installation_deletes_nothing()
    {
        var byHand = PlaceByHand("");
        var unreadable = new MemoryStream([1, 2, 3]);
        unreadable.Dispose();

        await Assert.ThrowsAnyAsync<Exception>(() =>
            _installed.InstallAsync(Game, _mod, new ModRelease("v1.0", Download), unreadable));

        Assert.Equal([7], await File.ReadAllBytesAsync(byHand));
        Assert.Null((await _installed.FindAsync(Game, _mod))?.InstalledTag);
    }

    private static Uri Download => new("https://example.test/mod.dll");

    private string PlaceByHand(string folder)
    {
        var directory = Path.Combine(Plugins, folder);
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, _mod.AssetName);
        File.WriteAllBytes(path, [7]);
        return path;
    }

    private Task InstallAsync(string tag, byte[]? content = null) =>
        _installed.InstallAsync(Game, _mod, new ModRelease(tag, Download), new MemoryStream(content ?? [1, 2, 3]));
}
