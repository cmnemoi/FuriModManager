# Refresh the mod list

Vertical slice: a player can refresh the catalog and release information without restarting the manager.

## Why

The published catalog is read only at startup. A player must currently restart the manager to discover a newly published mod or learn that an installed mod has an update. The list should be refreshable from the screen where those changes matter.

## Scope

A localized refresh action reloads the published catalog, every mod's latest release, and its installation state.

## Rules

### The player can refresh the list without restarting

`{#refresh::reloads-the-mod-list}`

When the player requests a refresh, the manager reads the catalog again and rebuilds the displayed list from that result. Mods added to the published catalog appear, and mods removed from it disappear. The refreshed list replaces the previous one; entries are never duplicated.

### Refreshing recalculates update availability

`{#refresh::recalculates-update-availability}`

Refreshing retrieves every displayed mod's latest release and reads its current installation state again. An installed mod whose newly retrieved tag differs from its recorded tag is immediately shown as out of date and offers the localized “Update” action.

### Refresh reports a catalog failure without losing the current list

`{#catalog::keeps-current-list-on-refresh-failure}`

A refresh follows the same catalog rules as startup. If the published catalog is unusable, the current displayed list remains unchanged and the localized catalog error is shown. A later successful refresh replaces the list and clears the error. When no list was displayed yet, no mod entries are shown.

### Only one refresh runs at a time

`{#refresh::prevents-concurrent-refreshes}`

While a refresh is running, its action cannot start another refresh. The existing loading indicator shows that work is in progress.

## Acceptance criteria

- Given the displayed published catalog gains a new mod, when the player refreshes, then the new mod appears without restarting the manager and no existing entry is duplicated.
- Given a displayed mod is removed from the published catalog, when the player refreshes, then it disappears and nothing is removed from disk.
- Given an installed mod is up to date and a newer release becomes latest, when the player refreshes, then it is shown as out of date with both versions and offers the localized “Update” action.
- Given the published catalog is unusable during refresh, when refresh completes, then the current displayed mods remain unchanged and the localized catalog error appears.
- Given no catalog was displayed before a failed refresh, when refresh completes, then no mod entries are shown and the localized catalog error appears.
- Given a failed refresh, when the published catalog becomes usable and the player refreshes again, then the published mods are shown and the error disappears.
- Given a refresh is already running, when the player tries to start another one, then only the first refresh runs.
- Given French and English translation sets, when the refresh label is added, then both still contain exactly the same keys.

## Out of scope

- Automatic or periodic refresh.
- Refreshing or updating several mods automatically.
- Notifications while the manager is closed.
- Catalog caching or conditional HTTP requests.
- A separate success notification or “last refreshed” timestamp.
