using System.Reflection;
using FuriModManager.Core;

namespace FuriModManager.Infrastructure;

/// The manager's own copy of the catalog, used only when the published list cannot be read.
// @spec catalog::falls-back-to-embedded-list
public sealed class EmbeddedModCatalog : ModCatalog
{
    public async Task<IReadOnlyList<Mod>> GetModsAsync(CancellationToken cancellationToken = default)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resource = assembly.GetManifestResourceNames().Single(name => name.EndsWith("mods.json", StringComparison.Ordinal));
        await using var stream = assembly.GetManifestResourceStream(resource)!;
        return await ModCatalogJson.ReadAsync(stream, cancellationToken);
    }
}
