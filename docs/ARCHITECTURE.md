# Furi Mod Manager architecture

## Principles

Furi Mod Manager follows a lightweight Clean/DDD/hexagonal architecture:

- the core describes application needs without depending on the technologies used;
- infrastructure adapts Steam, GitHub, BepInEx, and the file system to those needs;
- Avalonia is the driving adapter;
- a capability consisting of a single operation is represented by a delegate function;
- an interface is reserved for a coherent set of multiple operations and does not use an `I` prefix;
- projects are the main architectural boundaries, without multiplying subdirectories.

Abstractions use application vocabulary. The core wants to find Furi, install a mod framework, and query mod releases; it does not need to know about Steam, BepInEx, or GitHub.

## Solution structure

```text
src/
├── FuriModManager.Core/
│   ├── Domain/
│   │   ├── Mod.cs
│   │   ├── ModStatus.cs
│   │   └── ValueObjects/
│   │       ├── GameInstallation.cs
│   │       ├── ModId.cs
│   │       ├── ModRelease.cs
│   │       ├── ModInstallation.cs
│   │       └── ModFrameworkState.cs
│   │
│   ├── Ports/
│   │   ├── FindFuriGame.cs
│   │   ├── IsFuriRunning.cs
│   │   ├── ModCatalog.cs
│   │   ├── ModReleaseSource.cs
│   │   ├── ModFramework.cs
│   │   └── InstalledMods.cs
│   │
│   ├── LoadApplication.cs
│   ├── LoadCatalog.cs
│   ├── LoadModList.cs
│   ├── InstallModFramework.cs
│   ├── InstallMod.cs
│   └── UninstallMod.cs
│
├── FuriModManager.Infrastructure/
│   ├── FindFuriSteamGame.cs
│   ├── FindFuriGameInDirectory.cs
│   ├── IsFuriProcessRunning.cs
│   ├── ModCatalogJson.cs
│   ├── EmbeddedModCatalog.cs
│   ├── GistModCatalog.cs
│   ├── GitHubModReleaseSource.cs
│   ├── BepInExModFramework.cs
│   └── FileSystemInstalledMods.cs
│
└── FuriModManager.Desktop/
    ├── App.axaml
    ├── MainWindow.axaml
    ├── MainWindow.axaml.cs
    ├── MainWindowViewModel.cs
    ├── ModViewModel.cs
    └── Program.cs
```

Dependencies point toward the core:

```text
Desktop ───────────────→ Core
   │
   └──→ Infrastructure ─→ Core
```

`Core` references neither Avalonia, Steam, GitHub, nor BepInEx.

## Domain

Domain types represent only the concepts manipulated by the manager. `Mod` is the central entity: it combines catalog information, the latest known release, and its local installation.

```csharp
public sealed record GameInstallation(string RootDirectory);

public sealed class Mod(
    ModId id,
    string name,
    string description,
    string repository,
    string assetName,
    string installFolder)
{
    private ModRelease? _latestRelease;
    private ModInstallation? _installation;

    public ModId Id { get; } = id;
    public string Name { get; } = name;
    public string Description { get; } = description;
    public string Repository { get; } = repository;
    public string AssetName { get; } = assetName;
    public string InstallFolder { get; } = installFolder;
    public ModRelease? LatestRelease => _latestRelease;
    public ModInstallation? Installation => _installation;

    public ModStatus Status =>
        Installation switch
        {
            null                          => ModStatus.NotInstalled,
            { IsComplete: false }         => ModStatus.Incomplete,
            { InstalledTag: null }        => ModStatus.UnknownVersion,
            _ when LatestRelease is not null
                && Installation.InstalledTag != LatestRelease.Tag
                                          => ModStatus.UpdateAvailable,
            _                             => ModStatus.Installed
        };

    public void Update(ModRelease release) =>
        _latestRelease = release;

    public void Install(ModInstallation installation) =>
        _installation = installation;

    public void Uninstall() =>
        _installation = null;
}

public sealed record ModRelease(string Tag, Uri DownloadUri);

public sealed record ModInstallation(
    string? InstalledTag,
    bool IsComplete);

public enum ModStatus
{
    NotInstalled,
    Installed,
    UpdateAvailable,
    UnknownVersion,
    Incomplete
}
```

`Mod` notably validates that `AssetName` and `InstallFolder` are simple names that cannot escape the plugins directory. Tags remain opaque strings: an update exists when the remote tag differs from the installed tag.

Network errors are not part of the entity and remain in the use-case result or ViewModel. A simple `IReadOnlyList<Mod>` is sufficient while the list has no rules of its own; a `ModList` entity will be introduced only if real collective behavior appears.

## Functional ports

A dependency consisting of a single operation is a named delegate rather than a one-method interface.

```csharp
public delegate Task<GameInstallation?> FindFuriGame(
    string? directory = null,
    CancellationToken cancellationToken = default);

public delegate bool IsFuriRunning(
    GameInstallation installation);
```

`FindFuriGame` uses Steam discovery when `directory` is absent and validates the supplied directory during manual selection. The port therefore expresses a single intent despite the two user journeys.

```text
FindFuriGame  ← FindFuriSteamGame or FindFuriGameInDirectory
IsFuriRunning ← IsFuriProcessRunning
```

`IsFuriRunning` keeps the rule forbidding changes while the game is running in the core, while process inspection remains in infrastructure.

Because C# does not support free functions, the static classes containing them remain an infrastructure detail:

```csharp
public static class SteamAdapters
{
    public static Task<GameInstallation?> FindFuriSteamGame(
        CancellationToken cancellationToken = default);
}
```

## Multi-operation ports

### Mod catalog

```csharp
public interface ModCatalog
{
    Task<IReadOnlyList<Mod>> GetModsAsync(
        CancellationToken cancellationToken = default);
}
```

Two implementations read the same JSON format, one from the published gist and one from the embedded copy:

```text
ModCatalog ← GistModCatalog
ModCatalog ← EmbeddedModCatalog
```

Choosing between them is a business rule, so it lives in the `LoadCatalog` use case, not in an adapter: the published list wins, the embedded copy is used only when the published one is unreachable, invalid, empty, or unsafe. No cache or merge mechanism is planned before that need actually exists.

### Releases

```csharp
public interface ModReleaseSource
{
    Task<ModRelease> FindLatestAsync(
        Mod mod,
        CancellationToken cancellationToken = default);

    Task<Stream> DownloadAsync(
        ModRelease release,
        CancellationToken cancellationToken = default);
}
```

```text
ModReleaseSource ← GitHubModReleaseSource
```

The core interacts with releases without knowing they are hosted on GitHub. The adapter searches for the asset whose name exactly matches the catalog declaration.

### Mod framework

```csharp
public interface ModFramework
{
    ModFrameworkState Inspect(GameInstallation game);

    Task InstallAsync(
        GameInstallation game,
        CancellationToken cancellationToken = default);
}
```

```text
ModFramework ← BepInExModFramework
```

The adapter handles:

- the pinned BepInEx version;
- its download and extraction;
- recognition of an existing installation;
- protection against overwriting a recognized installation.

### Installed mods

```csharp
public interface InstalledMods
{
    Task<ModInstallation?> FindAsync(
        GameInstallation game,
        Mod mod,
        CancellationToken cancellationToken = default);

    Task InstallAsync(
        GameInstallation game,
        Mod mod,
        ModRelease release,
        Stream content,
        CancellationToken cancellationToken = default);

    Task UninstallAsync(
        GameInstallation game,
        Mod mod,
        CancellationToken cancellationToken = default);
}
```

```text
InstalledMods ← FileSystemInstalledMods
```

This adapter manages the DLL and small local JSON state together. Installation first writes to a temporary file and records the tag only after the final move succeeds. Uninstallation deletes only the mod's dedicated directory.

## Use cases

### `LoadApplication`

Application startup:

1. finds Furi;
2. inspects the mod framework;
3. loads the catalog through `LoadCatalog`, and reports when the embedded copy was used;
4. builds the initial list.

### `LoadModList`

For each mod:

1. finds its local installation;
2. finds its latest release;
3. updates the entity, which derives its status;
4. produces the model intended for display.

A network error affecting one mod must not prevent the others from being displayed.

### `InstallModFramework`

1. refuses the operation if Furi is running;
2. inspects the existing installation;
3. installs the framework only when safe.

### `InstallMod`

The same use case covers installation and updates:

```text
IsFuriRunning
    → ModFramework.Inspect
    → ModReleaseSource.FindLatest
    → ModReleaseSource.Download
    → InstalledMods.Install
```

### `UninstallMod`

```text
IsFuriRunning
    → InstalledMods.Uninstall
```

Checks belong in use cases and must not exist only in ViewModels.

## Avalonia interface

`FuriModManager.Desktop` is the driving adapter. ViewModels:

- call use cases;
- expose loading, states, and errors to the view;
- do not directly manipulate `HttpClient`, `File`, `Directory`, Steam, or BepInEx;
- contain no installation rules.

Manual selection calls `FindFuriGame` with the selected directory. Without a directory, the same port starts automatic Steam discovery. In both cases, the adapter notably checks for `Furi.exe` before producing a `GameInstallation`.

## Composition

`Program.cs` is the composition root:

```csharp
FindFuriGame findFuriGame = (directory, cancellationToken) =>
    directory is null
        ? SteamAdapters.FindFuriSteamGame(cancellationToken)
        : FileSystemAdapters.FindFuriGameInDirectory(
            directory,
            cancellationToken);

IsFuriRunning isFuriRunning =
    ProcessAdapters.IsFuriProcessRunning;

LoadCatalog catalog =
    new LoadCatalog(
        new GistModCatalog(httpClient),
        new EmbeddedModCatalog());

ModReleaseSource releases =
    new GitHubModReleaseSource(httpClient);

ModFramework modFramework =
    new BepInExModFramework(httpClient);

InstalledMods installedMods =
    new FileSystemInstalledMods();
```

Manual composition is sufficient initially.

## Tests

A single test assembly is sufficient at first:

```text
tests/
└── FuriModManager.Tests/
    ├── ModTests.cs
    ├── InstallModTests.cs
    └── EmbeddedModCatalogTests.cs
```

Priority checks are:

- update detection;
- handling an unknown installed version;
- refusing installation while Furi is running;
- refusing installation without a mod framework;
- recording the tag only after a successful installation;
- rejecting an `InstallFolder` that permits path traversal.

Core delegates and interfaces allow use cases to be tested without real Steam, GitHub, BepInEx, or file system access.

## Deliberately deferred choices

The architecture currently does not introduce:

- a dependency injection container;
- MediatR or CQRS;
- a generic repository;
- a Unit of Work;
- domain events;
- an abstraction around every `System.IO` call;
- a cache of the published catalog, or a merge between the published and embedded lists;
- further splitting into projects or subdirectories.

These elements will be added only if justified by a concrete need.
