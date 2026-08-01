using System.Reflection;
using System.Text.Json;
using FuriModManager.Core;

namespace FuriModManager.Infrastructure;

public sealed class EmbeddedModCatalog : ModCatalog
{
    public async Task<IReadOnlyList<Mod>> GetModsAsync(CancellationToken cancellationToken = default)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resource = assembly.GetManifestResourceNames().Single(name => name.EndsWith("mods.json", StringComparison.Ordinal));
        await using var stream = assembly.GetManifestResourceStream(resource)!;
        return await ReadAsync(stream, cancellationToken);
    }

    // @spec catalog::rejects-unsafe-install-paths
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
