using System.Net.Http.Json;
using System.Text.Json.Serialization;
using FuriModManager.Core;

namespace FuriModManager.Infrastructure;

public sealed class GitHubModReleaseSource(HttpClient httpClient) : ModReleaseSource
{
    // @spec mod::lists-catalog-with-latest-version
    // @spec mod::installs-latest-release
    public async Task<ModRelease> FindLatestAsync(Mod mod, CancellationToken cancellationToken = default)
    {
        var repository = mod.Repository.Split('/');
        if (repository.Length != 2 || repository.Any(string.IsNullOrWhiteSpace))
            throw new ModManagerException(FailureReason.RepositoryInvalid, mod.Repository);

        var uri = $"https://api.github.com/repos/{Uri.EscapeDataString(repository[0])}/{Uri.EscapeDataString(repository[1])}/releases/latest";
        var release = await httpClient.GetFromJsonAsync<Release>(uri, cancellationToken)
            ?? throw new ModManagerException(FailureReason.ReleaseNotFound, mod.Name);
        var asset = release.Assets.SingleOrDefault(asset => asset.Name == mod.AssetName)
            ?? throw new ModManagerException(FailureReason.AssetNotFound, mod.AssetName);

        return new ModRelease(release.Tag, new Uri(asset.DownloadUrl));
    }

    // @spec mod::installs-latest-release
    public Task<Stream> DownloadAsync(ModRelease release, CancellationToken cancellationToken = default) =>
        httpClient.GetStreamAsync(release.DownloadUri, cancellationToken);

    private sealed record Release(
        [property: JsonPropertyName("tag_name")] string Tag,
        [property: JsonPropertyName("assets")] IReadOnlyList<Asset> Assets);

    private sealed record Asset(
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("browser_download_url")] string DownloadUrl);
}
