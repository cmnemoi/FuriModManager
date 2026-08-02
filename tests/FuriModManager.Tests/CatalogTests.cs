using System.Diagnostics;
using System.Globalization;
using System.Text;
using FuriModManager.Core;
using FuriModManager.Desktop;
using FuriModManager.Infrastructure;
using Xunit;

namespace FuriModManager.Tests;

public sealed class CatalogTests
{
    private const string PublishedList = """
        [ { "id": "published", "name": "Published mod", "description": "Only online.",
            "repository": "owner/repository", "asset": "published.dll", "installFolder": "Published" } ]
        """;

    // @spec catalog::loads-published-list
    [Fact]
    public async Task The_published_list_replaces_the_embedded_one()
    {
        var listing = await new LoadCatalog(Catalog("published"), Catalog("embedded")).ExecuteAsync();

        Assert.True(listing.IsPublished);
        Assert.Equal("published", Assert.Single(listing.Mods).Id);
    }

    // @spec catalog::loads-published-list
    [Fact]
    public async Task A_mod_removed_from_the_published_list_is_no_longer_listed()
    {
        var listing = await new LoadCatalog(Catalog("kept"), Catalog("kept", "dropped")).ExecuteAsync();

        Assert.Equal(["kept"], listing.Mods.Select(mod => mod.Id));
    }

    // @spec catalog::loads-published-list
    [Fact]
    public async Task The_published_list_is_read_from_the_gist_without_a_hard_coded_revision()
    {
        var requested = new List<Uri?>();
        var catalog = new GistModCatalog(Stub(request =>
        {
            requested.Add(request.RequestUri);
            return new StringContent(PublishedList, Encoding.UTF8, "application/json");
        }));

        var mods = await catalog.GetModsAsync();

        Assert.Equal("published.dll", Assert.Single(mods).AssetName);
        var uri = Assert.Single(requested)!.ToString();
        Assert.Contains("5d459f84484dce93df2caf99eef3b052", uri);
        Assert.EndsWith("/raw/furi-mods.json", uri);
    }

    // @spec catalog::validates-published-list
    // @spec catalog::falls-back-to-embedded-list
    [Fact]
    public async Task An_unsafe_published_entry_discards_the_whole_published_list()
    {
        const string unsafeList = """
            [ { "id": "safe", "name": "Safe", "description": "", "repository": "owner/repository",
                "asset": "safe.dll", "installFolder": "Safe" },
              { "id": "escape", "name": "Escape", "description": "", "repository": "owner/repository",
                "asset": "escape.dll", "installFolder": "../escape" } ]
            """;

        var listing = await new LoadCatalog(Gist(unsafeList), Catalog("embedded")).ExecuteAsync();

        Assert.False(listing.IsPublished);
        Assert.Equal(["embedded"], listing.Mods.Select(mod => mod.Id));
    }

    // @spec catalog::falls-back-to-embedded-list
    [Theory]
    [InlineData("not json at all")]
    [InlineData("[]")]
    [InlineData("null")]
    public async Task An_unusable_published_list_falls_back_to_the_embedded_one(string body)
    {
        var listing = await new LoadCatalog(Gist(body), Catalog("embedded")).ExecuteAsync();

        Assert.False(listing.IsPublished);
        Assert.Equal(["embedded"], listing.Mods.Select(mod => mod.Id));
    }

    // @spec catalog::falls-back-to-embedded-list
    [Fact]
    public async Task An_unreachable_published_list_falls_back_to_the_embedded_one()
    {
        var unreachable = new GistModCatalog(new HttpClient(
            new StubHandler(_ => throw new HttpRequestException("No network"))));

        var listing = await new LoadCatalog(unreachable, Catalog("embedded")).ExecuteAsync();

        Assert.False(listing.IsPublished);
        Assert.Equal(["embedded"], listing.Mods.Select(mod => mod.Id));
    }

    // @spec catalog::falls-back-to-embedded-list
    [Fact]
    public async Task A_cancelled_load_is_not_mistaken_for_an_unusable_published_list()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new LoadCatalog(Catalog("published"), Catalog("embedded")).ExecuteAsync(cancellation.Token));
    }

    // @spec catalog::bounds-the-wait-for-the-published-list
    [Fact]
    public async Task A_published_list_that_never_answers_does_not_hold_up_the_start()
    {
        var silent = new GistModCatalog(
            new HttpClient(new StubHandler(async (_, cancellationToken) =>
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                return new StringContent(PublishedList);
            })),
            TimeSpan.FromMilliseconds(50));
        var stopwatch = Stopwatch.StartNew();

        var listing = await new LoadCatalog(silent, Catalog("embedded")).ExecuteAsync();

        Assert.False(listing.IsPublished);
        Assert.Equal(["embedded"], listing.Mods.Select(mod => mod.Id));
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(5), $"Waited {stopwatch.Elapsed}.");
    }

    // @spec catalog::reports-fallback-to-player
    [Fact]
    public async Task The_published_list_shows_the_mods_without_any_notice()
    {
        var view = await LoadedViewModel(Catalog("published"), Localization.English);

        Assert.False(view.HasNotice);
        Assert.Null(view.Notice);
        Assert.Equal("Mod published", Assert.Single(view.Mods).Name);
    }

    // @spec catalog::reports-fallback-to-player
    // @spec catalog::falls-back-to-embedded-list
    [Theory]
    [InlineData("en", "The mod list could not be refreshed online: it may be out of date.")]
    [InlineData("fr", "La liste des mods n’a pas pu être actualisée en ligne : elle est peut-être obsolète.")]
    public async Task The_player_is_told_when_the_shown_list_is_the_embedded_one(string language, string expected)
    {
        var view = await LoadedViewModel(Gist("not json at all"), Localization.Choose(new CultureInfo(language)));

        Assert.True(view.HasNotice);
        Assert.Equal(expected, view.Notice);
        // The mods stay fully usable offline: they are listed, with their actions.
        var mod = Assert.Single(view.Mods);
        Assert.Equal("Mod embedded", mod.Name);
        Assert.True(mod.InstallCommand.CanExecute(null));
    }

    private static async Task<MainWindowViewModel> LoadedViewModel(ModCatalog published, CultureInfo language)
    {
        var installed = new FakeInstalledMods();
        var releases = new FakeReleases();
        var load = new LoadApplication(
            _ => Task.FromResult<GameInstallation?>(new GameInstallation("/games/Furi")),
            new LoadCatalog(published, Catalog("embedded")),
            new LoadModList(releases, installed));
        var view = Culture.In(language, () => new MainWindowViewModel(
            load,
            new InstallMod(new InstallModFramework(_ => false, new FakeFramework()), releases, installed),
            new UninstallMod(_ => false, installed)));

        await Culture.In(language, view.LoadAsync);
        return view;
    }

    private static ModCatalog Catalog(params string[] ids) => new FakeCatalog(ids
        .Select(id => new Mod(id, $"Mod {id}", "Description", "owner/repository", $"{id}.dll", id))
        .ToArray());

    private static GistModCatalog Gist(string body) =>
        new(Stub(_ => new StringContent(body, Encoding.UTF8, "application/json")));

    private static HttpClient Stub(Func<HttpRequestMessage, HttpContent> respond) =>
        new(new StubHandler(request => new HttpResponseMessage { Content = respond(request) }));

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _respond;

        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond)
            : this((request, _) => Task.FromResult(respond(request))) { }

        public StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpContent>> respond)
            : this(async (request, cancellationToken) =>
                new HttpResponseMessage { Content = await respond(request, cancellationToken) }) { }

        private StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) =>
            _respond = respond;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            _respond(request, cancellationToken);
    }

    private sealed class FakeCatalog(params Mod[] mods) : ModCatalog
    {
        public Task<IReadOnlyList<Mod>> GetModsAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult<IReadOnlyList<Mod>>(mods);
        }
    }

    private sealed class FakeReleases : ModReleaseSource
    {
        public Task<ModRelease> FindLatestAsync(Mod mod, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ModRelease("v1.0", new Uri("https://example.test/mod.dll")));

        public Task<Stream> DownloadAsync(ModRelease release, CancellationToken cancellationToken = default) =>
            Task.FromResult<Stream>(new MemoryStream([1, 2, 3]));
    }

    private sealed class FakeFramework : ModFramework
    {
        public ModFrameworkState Inspect(GameInstallation game) => ModFrameworkState.Installed;
        public Task InstallAsync(GameInstallation game, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeInstalledMods : InstalledMods
    {
        public Task<ModInstallation?> FindAsync(GameInstallation game, Mod mod, CancellationToken cancellationToken = default) =>
            Task.FromResult<ModInstallation?>(null);

        public Task InstallAsync(GameInstallation game, Mod mod, ModRelease release, Stream content, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task UninstallAsync(GameInstallation game, Mod mod, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
