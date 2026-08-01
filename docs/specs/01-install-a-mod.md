# Install a mod

First vertical slice (walking skeleton). It crosses the entire architecture: Steam → BepInEx → catalog → GitHub → file system → Avalonia.

## Why

Today, playing with a Furi mod requires finding the game directory, understanding what BepInEx is, installing it manually, then downloading the right DLL to the right place. The manager's value is concentrated in one action: **a player who has never heard of BepInEx launches the application, clicks once, and their mod works the next time Furi starts.**

Until this action works end to end, no other feature provides value.

## Scope

A single screen listing mods from the embedded catalog, with an “Install” action for each mod.

## Rules

### Furi is detected through Steam

`{#game::detects-furi-via-steam}`

At startup, the application locates the Furi installation (AppID 423230) by inspecting the main Steam library and those declared in `libraryfolders.vdf`, on both Windows and Linux. A directory is accepted only if it contains `Furi.exe`.

### A missing Furi installation is reported, not endured

`{#game::reports-missing-game}`

If no installation is found, the application reports that Furi cannot be found and offers no installation action. It does not crash or show an empty list without explanation.

### The catalog rejects unsafe installation paths

`{#catalog::rejects-unsafe-install-paths}`

A catalog entry whose asset name or installation directory is not a simple name (path separator, `..`, absolute path) is rejected when loaded. No write can escape `BepInEx/plugins`.

### The mod list shows the latest published version

`{#mod::lists-catalog-with-latest-version}`

Each catalog mod is shown with its name, description, latest version published on GitHub, and state: not installed or installed.

### An unreachable mod does not prevent other mods from being shown

`{#mod::keeps-listing-when-release-lookup-fails}`

If looking up the latest release for one mod fails, that mod is shown in error and the others remain usable.

### Installing a mod installs BepInEx when absent

`{#framework::installs-bepinex-when-absent}`

Installing a mod first installs BepInEx **5.4.23.5** (`win_x64` package, including on Linux/Proton) when it is absent. The player does not need to know about BepInEx.

### An existing BepInEx installation is never overwritten

`{#framework::preserves-existing-bepinex}`

When a BepInEx installation is recognized, it is preserved unchanged, regardless of its version.

### An unrecognized BepInEx installation blocks installation

`{#framework::refuses-unrecognized-bepinex}`

When the game contains partial traces of BepInEx without a recognized complete installation, installation is refused with an explicit message. The application neither completes nor overwrites an installation it does not understand.

### The BepInEx package overwrites nothing and cannot escape the game directory

`{#framework::never-overwrites-game-files}`

No entry from the downloaded package is written outside the game directory or over an existing file. If even one entry is suspicious, nothing is extracted.

### Installing a mod places its latest release

`{#mod::installs-latest-release}`

Installation downloads the asset from the latest release whose name exactly matches the catalog declaration and places it in the mod's dedicated directory under the game's plugins. No download URL is hard-coded. A release with no asset bearing that name is an error; another file is never installed in its place.

### The installed version is recorded only after success

`{#mod::records-installed-tag-after-success}`

The installed tag is recorded only once the file is in place. An interrupted installation never leaves a mod marked as installed when it is not.

### Nothing is changed while Furi is running

`{#mod::refuses-while-game-is-running}`

Any installation is refused while Furi is running, with an explicit message.

## Acceptance criteria

- Given Furi is installed through Steam and not running, when the player opens the application, then the three catalog mods are shown as “not installed” with their latest versions.
- Given a mod is not installed and BepInEx is absent, when the player clicks “Install,” then BepInEx followed by the latest mod version are installed, and the mod becomes “installed” with its version.
- Given a mod is not installed and BepInEx is already installed, when the player clicks “Install,” then BepInEx is left untouched and only the mod is installed.
- Given Furi is running, when the player clicks “Install,” then nothing is changed on disk and the application asks them to close the game.
- Given a download fails, when installation stops, then the mod remains “not installed” and the player can retry.
- Given a mod's latest release cannot be found, when the list is shown, then that mod is in error and the others remain installable.
- Given a release has no asset matching the catalog declaration, when the version is looked up, then the mod is in error.
- Given a catalog entry whose installation directory contains `..`, when the catalog is loaded, then loading fails and no file is written.
- Given a mod was installed by the application, when the player restarts the application, then the mod is shown as “installed” with the recorded version.
- Given a partial BepInEx installation, when the player clicks “Install,” then installation is refused and nothing is changed.
- Given a BepInEx package containing an entry outside the game directory or colliding with an existing file, when installation runs, then nothing is extracted and the error is explicit.

## Out of scope

Deferred to subsequent slices, in the expected order:

1. uninstallation;
2. updates, meaning the “update available” state;
3. manual Furi directory selection and a link to its Steam page;
4. `All` / `Installed` / `Updates` filters, “open mods directory” and “GitHub page” buttons;
5. Steam Flatpak detection.

Delivered since then in their own slices: French and English (`docs/specs/02-speak-the-player-language.md`), manually installed mod detection and reinstallation (`docs/specs/03-tell-the-truth-about-installed-state.md`, which removes the `mod::already-installed-is-not-reinstalled` rule).

Out of project scope at this stage: automatic manager updates, a remote catalog, telemetry, other games, and mods from arbitrary authors.
