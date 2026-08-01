# Furi Mod Manager

[![Continuous Integration](https://github.com/cmnemoi/FuriModManager/actions/workflows/ci.yml/badge.svg)](https://github.com/cmnemoi/FuriModManager/actions/workflows/ci.yml)
[![Continuous Delivery](https://github.com/cmnemoi/FuriModManager/actions/workflows/cd.yml/badge.svg)](https://github.com/cmnemoi/FuriModManager/actions/workflows/cd.yml)

A desktop application to install, update and uninstall [Furi](https://www.thegamebakers.com/furi/) mods in one click, on Windows and on Linux through Steam/Proton.

It finds your Furi installation, installs [BepInEx 5](https://github.com/BepInEx/BepInEx) if needed, and keeps the mods from the catalog up to date with their latest GitHub release (WIP).

![mod demo](docs/images/mod_demo.png)

# Installation

Download the executable for your platform from the [latest release](https://github.com/cmnemoi/FuriModManager/releases/latest).

- **Windows**: run `FuriModManager-win-x64.exe`.
- **Linux**: extract `FuriModManager-linux-x64.tar.gz` and run `./FuriModManager-linux-x64`.

# Usage

1. Launch the application. It looks for Furi in your Steam libraries.
2. Install, update or uninstall a mod from its card. BepInEx is installed automatically when needed.

Close Furi before any of these operations: the manager refuses to touch a running game.

Mods currently in the catalog:

| Mod | Description |
|---|---|
| [Promenade Speedrun Mode](https://github.com/cmnemoi/FuriPromenadeSpeedrunMode) | Adds Promenade to Furi's speedrun and practice menus. |
| [No Star Skip](https://github.com/cmnemoi/FuriNoStarSkip) | Fixes the "Star Skip". |
| [Custom Boss Order](https://github.com/cmnemoi/FuriCustomBossOrder) | Adds reverse-order and random-order speedrun modes. |

If you already installed some of these mods by hand, the manager sees them and lets you reinstall over them to know which version you are running.

# Contributing

Stack:
- [C# / .NET 10](https://dotnet.microsoft.com/) and [Avalonia UI](https://avaloniaui.net/) ;
- [GitHub Actions](https://github.com/features/actions) and [release-please](https://github.com/googleapis/release-please) for automated releases of self-contained executables ;
- [mise](https://mise.jdx.dev/) to pin the toolchain.

## Prerequisites

- [mise](https://mise.jdx.dev/getting-started.html)

## Installation

```bash
git clone https://github.com/cmnemoi/FuriModManager.git
cd FuriModManager
mise install
```

## Development

- Build with `dotnet build`.
- Run tests with `dotnet test`.
- Run the application with `dotnet publish src/FuriModManager.Desktop -c Release -r linux-x64 --self-contained && ./dist/linux-x64/FuriModManager.Desktop`.

Work goes **spec → tests → code**, one vertical slice at a time. Read [`AGENTS.md`](AGENTS.md) first, then [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md) and the current slice in [`docs/specs/`](docs/specs). Every spec rule has an identifier, and every test and implementation point carrying it is linked with a `// @spec` comment.

# License

The source code of this repository is licensed under the [GNU General Public License v3.0](LICENSE).
