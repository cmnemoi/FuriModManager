using FuriModManager.Core;

namespace FuriModManager.Infrastructure;

/// The list published outside the manager, so a new mod does not require a new release.
public sealed class GistModCatalog(HttpClient httpClient, TimeSpan? wait = null) : ModCatalog
{
    /// Address of the published list only: this raw URL always serves its latest revision.
    // @spec catalog::loads-published-list
    private const string PublishedList =
        "https://gist.githubusercontent.com/cmnemoi/5d459f84484dce93df2caf99eef3b052/raw/furi-mods.json";

    private readonly TimeSpan _wait = wait ?? TimeSpan.FromSeconds(5);

    // @spec catalog::loads-published-list
    // @spec catalog::bounds-the-wait-for-the-published-list
    public async Task<IReadOnlyList<Mod>> GetModsAsync(CancellationToken cancellationToken = default)
    {
        using var bounded = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        bounded.CancelAfter(_wait);
        await using var stream = await httpClient.GetStreamAsync(PublishedList, bounded.Token);
        return await ModCatalogJson.ReadAsync(stream, bounded.Token);
    }
}
