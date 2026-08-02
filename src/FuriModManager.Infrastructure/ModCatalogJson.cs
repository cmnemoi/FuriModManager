using System.Text.Json;
using FuriModManager.Core;

namespace FuriModManager.Infrastructure;

/// The catalog format, shared by the published list and the manager's own copy.
public static class ModCatalogJson
{
    // @spec catalog::rejects-unsafe-install-paths
    // @spec catalog::validates-published-list
    public static async Task<IReadOnlyList<Mod>> ReadAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        var entries = await JsonSerializer.DeserializeAsync<List<Entry>>(
            stream,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
            cancellationToken)
            ?? throw new ModManagerException(FailureReason.CatalogEmpty);

        return entries.Select(entry => new Mod(
            entry.Id, entry.Name, entry.Description, entry.Repository, entry.Asset, entry.InstallFolder)).ToArray();
    }

    private sealed record Entry(
        string Id,
        string Name,
        string Description,
        string Repository,
        string Asset,
        string InstallFolder);
}
