# Fetch the catalog online

Vertical slice: the mod list comes from a published list maintained outside the manager, so a new mod reaches players without releasing a new manager version.

This slice supersedes the "remote catalog" deferral recorded in `docs/FUNCTIONAL_ANALYSIS.md` and `docs/ARCHITECTURE.md`: the need is now concrete. The embedded-list fallback is later removed by `docs/specs/08-remove-embedded-mod-catalog.md`.

## Why

Today the catalog is compiled into the application. Publishing a fourth mod, renaming an asset, or fixing a description requires building, releasing, and asking every player to update the manager. The catalog changes far more often than the manager does, and players who never update would keep an obsolete list forever.

The published list is the JSON file `furi-mods.json` in the gist `https://gist.github.com/cmnemoi/5d459f84484dce93df2caf99eef3b052`, in the exact format already used by the embedded list (`id`, `name`, `description`, `repository`, `asset`, `installFolder`).

## Scope

Loading the mod list from the published gist when the application starts. The embedded-list fallback is superseded by `docs/specs/08-remove-embedded-mod-catalog.md`.

## Rules

### The mod list comes from the published list

`{#catalog::loads-published-list}`

At startup the application loads the catalog from the published gist, always its latest revision. No revision, commit, or per-mod download URL is hard-coded: only the address of the published list. A mod added to, changed in, or removed from the published list appears, changes, or disappears in the mod list on the next start, without updating the manager.

### The published list is validated exactly like the embedded one

`{#catalog::validates-published-list}`

The published list goes through the same loading rules as the embedded one, including `catalog::rejects-unsafe-install-paths`. An entry whose asset name or installation directory is not a simple name makes the published list unusable as a whole; the published list is never partially applied. Editing the gist can never cause a write outside `BepInEx/plugins`.

### Startup is not held hostage by the network

`{#catalog::bounds-the-wait-for-the-published-list}`

The wait for the published list is bounded. Past that bound the application falls back to the embedded list and continues starting. An unresponsive network delays the mod list by the bound at most, never indefinitely.

The behavior when the published list cannot be loaded is defined by `docs/specs/08-remove-embedded-mod-catalog.md`.

## Acceptance criteria

- Given a reachable published list containing a mod absent from the embedded list, when the player opens the application, then that mod is shown, with its latest version and installation state.
- Given a reachable published list from which a mod was removed, when the player opens the application, then that mod is no longer listed, and nothing is removed from disk.
- Given a reachable published list, when the list is shown, then no localized out-of-date message is shown.
- Given the published list is unreachable, not valid JSON, empty, unsafe, or never responds, the behavior is defined by `docs/specs/08-remove-embedded-mod-catalog.md`.
- Given the French and English translation sets, when their keys are compared, then they still contain exactly the same keys.

## Out of scope

- Caching the published list on disk between runs, and conditional requests (ETag, `If-Modified-Since`).
- Refreshing the list without restarting the application.
- Signing or verifying the authorship of the published list.
- Editing the published list from the manager.
- Merging the published list with the embedded one, or letting a player point the manager at another list.
- Mods from arbitrary authors: the published list stays maintained by the project.

The next slice remains update detection: distinguishing an available update from a reinstall of the current version.
