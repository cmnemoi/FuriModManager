# Remove the embedded mod catalog

Vertical slice: the manager has one source of truth for the mod catalog, the published catalog.

## Why

The embedded catalog duplicates the published catalog and can become stale. It also makes a manager release necessary when the fallback copy changes. The published catalog is already the maintained source and should not be silently replaced by a local copy.

This slice supersedes the fallback rules in `docs/specs/05-fetch-the-catalog-online.md` and `docs/specs/07-refresh-the-mod-list.md`.

## Scope

Remove the embedded/offline catalog and use the published catalog for startup and refresh. Release lookup and local installation state are unchanged.

## Rules

### The published catalog is the only catalog source

`{#catalog::uses-published-source-only}`

At startup and on refresh, the manager loads the catalog from the published catalog URL. It does not read, merge, or fall back to a catalog bundled with the application.

### A catalog failure is visible and safe

`{#catalog::reports-published-catalog-failure}`

When the published catalog cannot be reached, is invalid, empty, or contains an unsafe entry, the manager reports a localized catalog error. It never silently displays a local or partial catalog and never writes anything to disk because of the failure.

### Startup remains bounded

`{#catalog::bounds-published-catalog-wait}`

The wait for the published catalog is bounded. When the bound expires, startup completes with the localized catalog error instead of waiting indefinitely.

### No catalog means no catalog actions

`{#catalog::disables-actions-without-catalog}`

When no published catalog was loaded, no mod entries or mod actions are displayed. The manager remains usable for unrelated application actions and can be refreshed to retry loading the catalog.

### Refresh does not destroy the current list on failure

`{#catalog::keeps-current-list-on-refresh-failure}`

If a refresh starts with a displayed catalog and the new published catalog cannot be loaded, the existing displayed list remains unchanged and the localized catalog error is shown. A successful later refresh replaces the list and clears the error.

## Acceptance criteria

- Given a published catalog is reachable and valid, when the manager starts, then its mod list is displayed.
- Given the published catalog is unreachable at startup, when the bounded wait expires, then no mod list is displayed, the localized catalog error is shown, and no embedded catalog is used.
- Given the published catalog is invalid, empty, or contains an unsafe entry, when the manager starts, then no entry from it is displayed, the localized catalog error is shown, and no file is written.
- Given a displayed catalog, when refresh cannot load a valid published catalog, then the displayed list and its actions remain unchanged and the localized catalog error is shown.
- Given a failed refresh, when a later refresh successfully loads the published catalog, then the new list is displayed and the error disappears.
- Given the application sources are inspected, then no embedded catalog file or embedded-catalog adapter is included in the application.
- Given the French and English translation sets, when the catalog error is added, then both contain exactly the same keys.

## Out of scope

- Caching the catalog on disk between runs.
- Keeping a previous catalog between application launches.
- Merging catalogs or allowing a player to configure another catalog URL.
- Changing release lookup, installation, update, or uninstallation behavior.
- Automatic retries or periodic refreshes.
