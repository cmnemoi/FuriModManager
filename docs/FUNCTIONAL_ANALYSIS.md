# Furi Mod Manager — initial analysis

## Objective

Create a simple desktop application that lets the community discover, install, update, and uninstall cmnemoi's Furi mods.

Minimum platforms:

- Windows;
- Linux, with Furi running through Steam/Proton.

## Recommended technical choice

**C#/.NET with Avalonia UI.**

This choice makes it possible to:

- use the same language as the mods;
- maintain a single Windows/Linux codebase;
- avoid an Electron stack or a Rust/Node/Web mix;
- produce standalone executables with `dotnet publish --self-contained`.

Planned deliverables:

- a standalone Windows x64 executable;
- a standalone Linux x64 executable.

A Windows installer or AppImage will be added only if standalone executables are insufficient.

## User journey

1. The application searches for Furi.
2. If Furi cannot be found, it offers manual directory selection or opens its Steam page.
3. It checks the BepInEx 5 installation.
4. If BepInEx is missing, it offers to install it. If declined, mod installation remains unavailable.
5. It displays available mods and their state.
6. The user can install, update, or uninstall a mod with one click.

## Furi detection

Furi's correct Steam identifier is **423230**.

The application must look for:

```text
steamapps/appmanifest_423230.acf
```

then check for:

```text
Furi.exe
```

Sources to inspect:

- the main Steam installation on Windows;
- additional libraries declared in `libraryfolders.vdf`;
- standard Steam installations on Linux;
- Steam Flatpak, when its files are accessible.

A manual directory selector will provide a fallback.

## BepInEx detection and installation

Detection will check at least:

```text
winhttp.dll
doorstop_config.ini
BepInEx/core/BepInEx.dll
```

Because Furi ships as a Windows x64 executable, including when run with Proton, the planned package is **BepInEx 5 win_x64**.

It is better to pin a known compatible version than blindly download the latest version. Installation must not overwrite a recognized existing BepInEx installation.

## Initial mod catalog

Mods known at the start of the project:

| id | Mod | Description | GitHub repository | Asset | installFolder |
|---|---|---|---|---|---|
| `promenade-speedrun` | Promenade Speedrun Mode | Adds Promenade to Furi's speedrun and practice menus. | `cmnemoi/FuriPromenadeSpeedrunMode` | `PromenadeSpeedrunMode.dll` | `PromenadeSpeedrunMode` |
| `no-star-skip` | No Star Skip | Attempts to fix the “Star Skip.” | `cmnemoi/FuriNoStarSkip` | `NoStarSkip.dll` | `NoStarSkip` |
| `custom-boss-order` | Custom Boss Order | Adds reverse-order and random-order speedrun modes. | `cmnemoi/FuriCustomBossOrder` | `FuriReverseBossOrder.dll` | `CustomBossOrder` |

The asset names above match the published releases: `FuriReverseBossOrder.dll` is indeed the asset for “Custom Boss Order,” despite the naming difference.

The catalog is a small JSON file, published in a gist and loaded from that published source. There is no embedded or offline copy. Each entry contains only the required information:

```json
{
  "id": "promenade-speedrun",
  "name": "Promenade Speedrun Mode",
  "repository": "cmnemoi/FuriPromenadeSpeedrunMode",
  "asset": "PromenadeSpeedrunMode.dll",
  "installFolder": "PromenadeSpeedrunMode"
}
```

The list is read online at startup and whenever the player refreshes it, so a new mod reaches players without releasing a new manager version. If it cannot be loaded, the manager reports a localized error and does not display a catalog (`docs/specs/05-fetch-the-catalog-online.md`, `docs/specs/07-refresh-the-mod-list.md`, `docs/specs/08-remove-embedded-mod-catalog.md`).

## Looking up latest versions

For each mod, the application will query the GitHub API:

```text
GET https://api.github.com/repos/{owner}/{repository}/releases/latest
```

It will search the release for the asset whose name exactly matches the catalog declaration. The release tag becomes the version offered to the user.

Versioned download URLs will therefore not be hard-coded.

## Tracking installations

The presence of the DLL in its dedicated directory indicates whether the mod is installed:

```text
Furi/BepInEx/plugins/<installFolder>/<asset>
```

The manager will also keep a small local state in user data containing:

- the installed GitHub tag;
- optionally, the installed file's SHA-256 hash.

This allows update detection without relying on the DLL's internal version, which may differ from the GitHub tag.

If a DLL was installed manually, it will appear as **installed, unknown version** and can be reinstalled with the latest release.

## Installation, update, and uninstallation

### Installation

1. Download the asset to a temporary file.
2. Create the mod's dedicated directory.
3. Move the DLL into that directory.
4. Record the installed tag only after success.

### Update

Replace only the DLL managed by the manager, then update the local state.

### Uninstallation

Delete only the dedicated directory declared for the mod. Configuration files and data in `BepInEx/config` will not be deleted.

The application must refuse these operations while Furi is running.

## Minimal interface

A single window is sufficient:

- Furi state and detected path;
- BepInEx state;
- `All`, `Installed`, and `Updates` filters;
- one card per mod with name, description, version, and primary action;
- a button to refresh the catalog and update availability;
- buttons to open the mods directory and the mod's GitHub page.

Possible mod states:

- not installed;
- installed;
- update available;
- unknown installed version;
- network error or incomplete installation.

## Distribution

A GitHub Action may publish two standalone artifacts:

```text
FuriModManager-win-x64.exe
FuriModManager-linux-x64
```

The end user must not need to install .NET.

## Initially out of scope

- automatic manager updates;
- management of mods from arbitrary authors;
- support for other games;
- automatic rollback to older versions;
- accounts, statistics, or telemetry;
- sophisticated installer.

## Ideas for a later version

- button to launch Furi;
- release notes display;
- quick access to `BepInEx/LogOutput.log`;
- diagnostic export to simplify support;
- BepInEx integrity checking and repair;
- caching the published catalog between runs.

## Decisions made

- **BepInEx: 5.4.23.5**, asset `BepInEx_win_x64_5.4.23.5.zip`.
- **Initial catalog: only the three already published mods.** Nothing still in development.

## Points to confirm before implementation

1. Final public application name.
2. Manager license.
