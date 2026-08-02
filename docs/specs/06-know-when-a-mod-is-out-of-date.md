# Know when a mod is out of date

Vertical slice: a player sees which of their installed mods are behind the latest release, and updates one in a single action.

## Why

The manager already knows both the installed version and the latest published version, but it shows them side by side and lets the player compare tags by eye. Every installed mod offers the same “Update” action, whether it is already at the latest release or three versions behind.

A player who opens the manager wants one answer: is something out of date, and what do I click. Today they have to read every line and compare two strings themselves. Worse, a mod that is already up to date still invites an “Update”, which downloads and rewrites a file that did not need to change—so the label carries no information at all.

## Scope

Comparing the installed version with the latest release when the list is shown, telling the player what that comparison means, and naming the action accordingly.

## Rules

### An update exists when the known versions differ

`{#update::detects-a-differing-tag}`

A mod is out of date when the manager knows both its installed version and the latest published version, and the two differ. Tags are compared as opaque strings: the manager never interprets them as numbers, dates, or an ordering. Two identical tags mean the mod is up to date.

### An unknown installed version is never claimed to be out of date

`{#update::stays-silent-on-an-unknown-version}`

A mod whose file is present but whose version the manager does not know is neither up to date nor out of date: it stays “installed, version unknown”. The manager does not guess and does not claim an update is available on the basis of a version it never recorded.

Reinstalling such a mod is how the player leaves that state, exactly as before.

### An unreachable release makes no claim either

`{#update::stays-silent-when-the-release-is-unknown}`

When the latest release cannot be retrieved for a mod, that mod keeps the state and version it has on disk and is not reported as out of date. The failure is reported for that mod alone, and the other mods are still compared normally.

### The out-of-date state is visible in the list

`{#update::shows-the-out-of-date-state}`

An out-of-date mod is announced in the player's language, showing both the installed version and the version it would be updated to. An up-to-date mod says so, and does not repeat a version comparison the player does not need to make.

### An up-to-date mod is offered no installation action

`{#update::offers-no-action-when-up-to-date}`

A mod already at the latest release has nothing to install: no “Update” and no “Reinstall” is offered. Downloading and rewriting a file that is identical to the one on disk changes nothing and only invites the player to break something.

The action stays available in every case where it does something:

- not installed: “Install”;
- out of date, or installed with an unknown version: “Update”.

This refines `install-state::action-is-named-after-the-state`, which named every installed mod's action “Update” while updates were out of scope. A player who wants to force a fresh copy uninstalls the mod and installs it again, which the manager already allows.

### The state follows the installation without reloading the list

`{#update::refreshes-state-after-updating}`

After a successful update, the mod is up to date, its installed version is the one just recorded, and its installation action disappears—without reloading the list. A failed update leaves the mod exactly as it was: its recorded version is unchanged, the failure is reported in the mod's own line, and “Update” is still offered so the player can retry.

## Acceptance criteria

- Given an installed mod whose recorded tag differs from the latest release, when the list is shown, then the mod is announced as out of date with both versions, and its action is the localized “Update”.
- Given an installed mod whose recorded tag equals the latest release, when the list is shown, then the mod is announced as up to date and no installation action is offered.
- Given an installed mod with an unknown version and a reachable latest release, when the list is shown, then the mod is not announced as out of date and its action is the localized “Update”.
- Given an installed mod whose latest release cannot be retrieved, when the list is shown, then the mod is not announced as out of date, the failure is reported for that mod, the other mods are still compared, and its action is the localized “Update”.
- Given a mod that is not installed, when the list is shown, then it is not announced as out of date and its action stays the localized “Install”.
- Given an out-of-date mod, when the player updates it and the installation succeeds, then the mod is announced as up to date with the new version and its installation action disappears, without reloading the list.
- Given an out-of-date mod, when the update fails, then its recorded version is unchanged, the failure is reported in its place, and the localized “Update” action is still offered.
- Given an up-to-date mod whose uninstall action is available, when the player uninstalls it and installs it again, then the mod is up to date with the newly recorded version.
- Given two installed mods, one out of date and one up to date, when the list is shown, then each carries its own state and only the out-of-date one offers an installation action.
- Given the French and English translation sets, when their keys are compared after adding the out-of-date and up-to-date states, then they still contain exactly the same keys.

Every message added here is user-facing and follows `i18n::translates-every-visible-message`.

## Out of scope

- An “update all” action, or updating several mods in one click.
- Ordering, filtering, or grouping the list by state.
- A count or badge of pending updates outside the list itself.
- Release notes, changelogs, or the publication date of a release.
- Any notification when the application is not open, and any automatic update.
- Interpreting tags as an ordering, so detecting a downgrade or an installed version newer than the published one.
- Updating BepInEx itself, whose version stays pinned.

The next slice is expected to be removing the empty directories left under `BepInEx/plugins` after a duplicate copy is deleted, which is the last item deferred by slice 03.
