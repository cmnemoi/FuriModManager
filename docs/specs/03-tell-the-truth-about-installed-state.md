# Tell the truth about what is installed

Vertical slice: a mod's displayed state comes from the file actually present in the game, and the player can always reinstall over it.

## Why

Today, a mod is recognized as installed only if the manager installed it itself: both the **file** and the recorded tag must exist. However, almost all Furi players have already installed their DLLs manually because that is what the mods' GitHub pages have always instructed them to do.

For them, the manager shows “not installed” even though the mod is running. This has two consequences, the second serious:

- it lies about the state of their game, and this is the first thing they see;
- it offers “Install,” which places a second copy of the same mod elsewhere under `BepInEx/plugins`. BepInEx loads both, and the player ends up with a mod applied twice for a reason they cannot guess.

A mod manager that cannot see existing mods is unusable by its target players. Seeing a mod must not prevent reinstalling it: this is the only action through which the manager can finally know which version the player is running.

## Scope

Determining the state of every catalog mod when loading the list, and installation behavior when a file is already present.

## Rules

### Presence comes from the file, not the log

`{#install-state::presence-comes-from-the-file}`

A mod is considered installed as soon as the file declared in the catalog exists anywhere under `BepInEx/plugins`, whether in the mod's dedicated directory or elsewhere. The manager's log no longer determines presence; it is used only to identify the version.

### The version comes from the recorded tag, or is reported as unknown

`{#install-state::version-comes-from-the-recorded-tag}`

The displayed installed version is the one recorded by the manager when it installed the mod. When the file is present but the manager does not know its version, the application reports an unknown installed version. It neither guesses nor invents a version.

### A recorded tag without a file does not count

`{#install-state::ignores-a-recorded-tag-without-file}`

When the player manually deletes a mod's file, the mod is “not installed” even if the manager still has a record of it, and no version is displayed. The manager does not try to repair its own stale record.

A tag is valid only for the file placed by the manager itself. If that file has disappeared while another copy of the mod remains elsewhere under `BepInEx/plugins`, the mod is installed and its version is reported as unknown: the tag does not describe the file the player is running.

### Reinstalling an existing mod is always possible

`{#mod::reinstalls-over-an-existing-file}`

An installation requested for a mod that is already present is never refused: the latest release is downloaded and replaces the existing file, then the tag is recorded. This is how a manually installed mod with an unknown version becomes a mod whose version the manager knows.

The `mod::records-installed-tag-after-success` rule continues to apply: an interrupted reinstallation never leaves a tag that does not match the present file.

### The action is named after what it will do

`{#install-state::action-is-named-after-the-state}`

For a mod that is not installed, the proposed action is named “Install.” For a detected mod, whether its version is known or not, it is named “Update.” The action is the same—place the latest release and record its version—but a player who sees their mod recognized should not wonder why the manager offers to install it.

The name follows the state: as soon as an installation succeeds, that mod's action becomes “Update” without requiring the player to reload the list.

### Keep a single copy of the mod under plugins

`{#mod::keeps-a-single-copy-under-plugins}`

After a successful installation, the mod file exists in only one location: the mod's dedicated directory. Every other copy of the same file found under `BepInEx/plugins`, including one manually placed by the player, is removed so BepInEx never loads the mod twice.

This removal happens **only after** the new file is correctly in place and affects only the file declared for that mod in the catalog. A failed installation removes nothing: the player finds their mod exactly as it was before.

## Acceptance criteria

- Given a mod installed by the application, when the list is shown, then it is “installed” with the recorded version.
- Given a mod file manually placed in the mod's dedicated directory with no manager record, when the list is shown, then the mod is installed and its version is reported as unknown.
- Given a mod file manually placed directly in `BepInEx/plugins`, when the list is shown, then the mod is installed and its version is reported as unknown.
- Given a mod file manually placed in any subdirectory of `BepInEx/plugins`, when the list is shown, then the mod is installed and its version is reported as unknown.
- Given a mod whose file the player deleted while the manager retained its record, when the list is shown, then the mod is “not installed” and no version is displayed.
- Given a game without a `BepInEx/plugins` directory, when the list is shown, then all mods are “not installed” and nothing fails.
- Given a mod manually placed directly in `BepInEx/plugins`, when the player clicks “Install,” then the latest version is in the mod's dedicated directory, its version is displayed, and the manually placed copy no longer exists.
- Given a manually installed mod and a failed download, when installation stops, then the manually placed copy is intact and the mod's version remains unknown.
- Given a mod installed by the application, when the player installs it again, then the file is replaced and the recorded tag matches the installed version.
- Given a mod is not installed, when the list is shown, then its action is the French translation of “Install” in French and “Install” in English.
- Given a detected mod with a known or unknown version, when the list is shown, then its action is the French translation of “Update” in French and “Update” in English.
- Given a mod is not installed, when its installation succeeds, then its action becomes the localized “Update” action without reloading the list.

Reporting an unknown installed version is a user-facing message: it follows `i18n::translates-every-visible-message` and therefore exists in both languages.

## What this slice removes from spec 01

The `mod::already-installed-is-not-reinstalled` rule is removed and replaced by `mod::reinstalls-over-an-existing-file`. It was written when updates were out of scope; refusing to overwrite an existing mod would now trap players who installed their DLLs manually. Its acceptance criterion, test, and check in the installation use case are removed in the same change.

## Out of scope

Deferred to subsequent slices, in the expected order:

1. uninstallation, which must also locate the file rather than assume its directory;
2. updates, meaning the “update available” state when the recorded tag differs from the latest release. A mod with an unknown version cannot offer this: only reinstallation moves it out of that state. That slice will distinguish “Reinstall” (the mod is already at the latest version) from “Update” (a newer version exists); until then both cases use the same name;
3. removing empty directories left under `BepInEx/plugins` after deleting a duplicate copy.

Out of project scope at this stage: guessing the version of a manually installed file by reading its assembly metadata, cleaning up a stale record, detecting a mod installed outside `BepInEx/plugins`, and distinguishing two mods that declare the same file name.
