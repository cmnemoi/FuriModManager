# AGENTS.md

Furi mod manager (desktop, Windows + Linux/Proton): detect the game, install BepInEx 5, and install/update/uninstall mods from the catalog.

Full specifications: `docs/FUNCTIONAL_ANALYSIS.md` (functional) and `docs/ARCHITECTURE.md` (structure, ports, use cases). Read them before making any design decision; do not duplicate them here.

## Method

Extreme Programming, **WIP of 1**: only one vertical slice in progress, split by user value, never by technical layers. Do not start the next slice until the current one is delivered.

Work order: **spec → tests → code**.

- The current slice is a file in `docs/specs/`. Read it before writing anything. Slices `01` through `05` are delivered; none is in progress.
- Every spec rule has a stable identifier (`{#mod::installs-latest-release}`).
- Every corresponding test and implementation point carries `// @spec mod::installs-latest-release`. A rule without a linked test is not implemented.
- Do not implement anything the spec places out of scope, even if it is easy. Propose it as the next slice.
- If implementation reveals a missing rule, update the spec in the same change.

## Stack and commands

Toolchain via `mise` (`.NET 10`, `act`). Run `mise install`, then:

```bash
dotnet build
dotnet test
dotnet publish src/FuriModManager.Desktop -c Release -r linux-x64 --self-contained
```

Publish output always goes to `dist/<rid>/`, never `bin/`. The executable to run is therefore `dist/linux-x64/FuriModManager.Desktop`: no other potentially stale artifact exists.

C# / .NET 10 / Avalonia UI. No runtime dependency is expected on the end user's system.

## Architecture rules

Non-negotiable (details in `docs/ARCHITECTURE.md`):

- `Core` references neither Avalonia, Steam, GitHub, BepInEx, nor business-related `System.IO`. Dependencies: `Desktop → Core`, `Desktop → Infrastructure → Core`.
- A capability with a single operation = a named `delegate`, not an interface.
- Interfaces do **not** use the `I` prefix (`ModCatalog`, not `IModCatalog`).
- Abstractions use application vocabulary, never technology vocabulary.
- Business rules (game running, missing framework, paths) live in use cases, never only in ViewModels.
- Boundaries = projects. Do not multiply subdirectories.
- Manual composition in `Program.cs`. No DI container.

## Do not add without a concrete need

DI container, MediatR/CQRS, generic repository, Unit of Work, domain events, an abstraction for every `System.IO` call, catalog cache, or additional project splitting. Automatic manager updates, telemetry, support for other games, and mods from arbitrary authors are out of scope.

Ask before adding a NuGet dependency.

## Useful facts

- Furi Steam AppID: **423230**. Detection: `steamapps/appmanifest_423230.acf`, then check for `Furi.exe`.
- Catalog: published as `furi-mods.json` in gist `5d459f84484dce93df2caf99eef3b052`, read from its revisionless raw URL. `mods.json` stays embedded as the offline copy; keep both in the same format. Adding a mod means editing the gist, not releasing the manager.
- BepInEx: **5.4.23.5**, asset `BepInEx_win_x64_5.4.23.5.zip`, including on Linux/Proton (Furi is a Windows x64 executable). The version is hard-coded and pinned, never “latest.” Never overwrite a recognized existing installation.
- Mod versions: GitHub release tag (`/releases/latest`), with the asset found by the exact catalog name. No hard-coded download URL.
- Installation: temporary file → dedicated directory → tag recorded **only after** success.
- Uninstallation: only `BepInEx/plugins/<installFolder>`. Never touch `BepInEx/config`.
- A mod is installed if its file exists **anywhere** under `BepInEx/plugins`: players install DLLs manually. The recorded tag applies only to the file placed by the manager; otherwise, the version is unknown.
- Installation overwrites the target, then removes duplicate copies of that mod's file elsewhere under plugins—**only after** success, never before.

## Tests

A single assembly: `tests/FuriModManager.Tests`. Test use cases through Core delegates/interfaces, without real Steam, GitHub, or BepInEx. Coverage comes from the current spec's acceptance criteria, not from a list maintained here.

Test `Infrastructure` adapters as close to reality as possible: a disposable temporary directory for disk-writing adapters, and a fake `HttpMessageHandler` for HTTP adapters. No test touches a real Steam installation or the network.

## Style

Code, identifiers, and documentation are in English.

User-facing messages: never hard-code sentences in code. `Core` and `Infrastructure` report a `FailureReason`; text lives in `Strings.resx` (English, neutral language) and `Strings.fr.resx`, and is resolved in `Desktop` through `Localization`. Add every new key to **both** files, or the language tests will fail.
