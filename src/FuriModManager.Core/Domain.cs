using System.Text.RegularExpressions;

namespace FuriModManager.Core;

public sealed record GameInstallation(string RootDirectory);
public sealed record ModRelease(string Tag, Uri DownloadUri);
/// A missing tag means the file is present but its version is unknown to the manager.
// @spec install-state::version-comes-from-the-recorded-tag
public sealed record ModInstallation(string? InstalledTag, bool HasDedicatedCopy = true);

public enum FailureReason
{
    Unexpected,
    GameNotFound,
    GameIsRunning,
    FrameworkAlreadyInstalled,
    FrameworkUnrecognized,
    PackageUnsafe,
    CatalogEmpty,
    CatalogEntryUnsafe,
    RepositoryInvalid,
    ReleaseNotFound,
    AssetNotFound
}

// @spec i18n::core-reports-reasons-not-sentences
public sealed record Failure(FailureReason Reason, string? Detail = null)
{
    public static Failure From(Exception exception) =>
        exception is ModManagerException known ? known.Failure : new Failure(FailureReason.Unexpected, exception.Message);
}

// @spec i18n::core-reports-reasons-not-sentences
public sealed class ModManagerException(Failure failure) : Exception($"{failure.Reason}: {failure.Detail}")
{
    public ModManagerException(FailureReason reason, string? detail = null) : this(new Failure(reason, detail)) { }

    public Failure Failure { get; } = failure;
}

public enum ModStatus
{
    NotInstalled,
    Installed
}

public sealed class Mod
{
    private static readonly Regex SimpleName = new(
        "^[A-Za-z0-9][A-Za-z0-9._-]*$",
        RegexOptions.CultureInvariant);

    public Mod(string id, string name, string description, string repository, string assetName, string installFolder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(repository);

        // @spec catalog::rejects-unsafe-install-paths
        if (!IsSimpleName(assetName) || !IsSimpleName(installFolder))
            throw new ModManagerException(FailureReason.CatalogEntryUnsafe, $"{id}: {assetName} / {installFolder}");

        Id = id;
        Name = name;
        Description = description;
        Repository = repository;
        AssetName = assetName;
        InstallFolder = installFolder;
    }

    public string Id { get; }
    public string Name { get; }
    public string Description { get; }
    public string Repository { get; }
    public string AssetName { get; }
    public string InstallFolder { get; }
    public ModRelease? LatestRelease { get; private set; }
    public ModInstallation? Installation { get; private set; }
    public ModStatus Status => Installation is null ? ModStatus.NotInstalled : ModStatus.Installed;

    /// Tags are opaque: two known tags that differ mean an update, nothing more.
    // @spec update::detects-a-differing-tag
    // @spec update::stays-silent-on-an-unknown-version
    // @spec update::stays-silent-when-the-release-is-unknown
    public bool IsOutOfDate =>
        Installation?.InstalledTag is { } installed && LatestRelease is { } latest && installed != latest.Tag;

    // @spec update::detects-a-differing-tag
    public bool IsUpToDate =>
        Installation?.InstalledTag is { } installed && LatestRelease?.Tag == installed;

    public void Update(ModRelease release) => LatestRelease = release;
    public void Install(ModInstallation installation) => Installation = installation;

    // @spec uninstall::refreshes-state-from-remaining-files
    public void RefreshInstallation(ModInstallation? installation) => Installation = installation;

    private static bool IsSimpleName(string value) =>
        !string.IsNullOrWhiteSpace(value)
        && value is not "." and not ".."
        && SimpleName.IsMatch(value);
}

public enum ModFrameworkState
{
    Missing,
    Installed,
    Unrecognized
}

public sealed record LoadedMod(Mod Mod, Failure? Failure = null);

/// A listing that is not published comes from the manager's own copy and may be out of date.
// @spec catalog::falls-back-to-embedded-list
public sealed record CatalogListing(IReadOnlyList<Mod> Mods, bool IsPublished);

public sealed record ApplicationState(
    GameInstallation? Game,
    IReadOnlyList<LoadedMod> Mods,
    Failure? Failure,
    bool IsCatalogPublished = true)
{
    public bool IsGameFound => Game is not null;
}
