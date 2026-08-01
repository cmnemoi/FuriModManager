# Uninstall a mod

Vertical slice: a player can remove a mod installed in its catalog-declared directory without touching manually managed files or configuration.

## Why

The manager can install and replace mods, but removing one still requires finding the correct directory by hand. A player should be able to remove a manager-installed mod in one action, while files outside that mod's dedicated directory remain under the player's control.

## Scope

An “Uninstall” action for a detected mod whose declared asset exists in its dedicated directory under `BepInEx/plugins`.

## Rules

### Uninstallation is offered only for the dedicated copy

`{#uninstall::offers-action-for-dedicated-copy}`

The application offers “Uninstall” when the mod's declared asset exists in its catalog-declared installation directory. A mod detected only elsewhere under `BepInEx/plugins` remains installed with an unknown version, but is not offered an uninstall action because that copy is manually managed.

### Uninstallation removes only the dedicated mod directory

`{#uninstall::removes-only-dedicated-directory}`

Uninstalling a mod deletes only `BepInEx/plugins/<installFolder>` for that catalog entry. It never deletes another plugins directory, another copy of the asset elsewhere under plugins, or anything under `BepInEx/config`.

The catalog path-safety rule continues to apply: no uninstallation path can escape `BepInEx/plugins`.

### Nothing is removed while Furi is running

`{#uninstall::refuses-while-game-is-running}`

Uninstallation is refused while Furi is running. No file or directory is removed, and the player is asked in their language to close the game.

### The displayed state follows what remains on disk

`{#uninstall::refreshes-state-from-remaining-files}`

After a successful uninstallation, the mod's state and actions are refreshed without reloading the whole list. If no copy remains anywhere under `BepInEx/plugins`, the mod becomes “not installed” and offers “Install.” If another copy remains, the mod stays installed with an unknown version and offers “Update,” but no longer offers “Uninstall.”

### An uninstallation failure is reported without hiding the mod

`{#uninstall::reports-failure}`

If the dedicated directory cannot be removed, the application reports the failure in the player's language and keeps the mod visible so the player can retry. No manually managed copy or configuration is removed.

## Acceptance criteria

- Given a mod whose asset exists in its dedicated directory, when the list is shown, then a localized “Uninstall” action is available.
- Given a mod installed by the manager and Furi is not running, when the player clicks “Uninstall,” then only the mod's dedicated directory is deleted, the mod becomes “not installed,” and its action becomes the localized “Install” without reloading the list.
- Given Furi is running, when the player clicks “Uninstall,” then nothing is removed and the application asks them in their language to close Furi.
- Given a mod file exists only directly in `BepInEx/plugins` or in another subdirectory, when the list is shown, then the mod remains installed with an unknown version and no uninstall action is offered.
- Given both a dedicated copy and a manually placed copy elsewhere under plugins, when the player uninstalls the mod, then only the dedicated directory is deleted; the manual copy remains, and the mod is still shown as installed with an unknown version.
- Given a mod is uninstalled, when the operation completes, then nothing under `BepInEx/config` has changed.
- Given removal of the dedicated directory fails, when uninstallation stops, then the mod remains visible, the player sees a localized retryable failure, and no file outside the dedicated directory has changed.
- Given the French and English translation sets, when their keys are compared after adding the uninstall action and failure, then they still contain exactly the same keys.

## Out of scope

- Deleting mod copies installed manually outside the catalog-declared directory.
- Deleting configuration or data under `BepInEx/config`.
- Removing empty directories left by manually managed copies.
- Uninstalling BepInEx itself.
- Batch uninstallation or an “uninstall all” action.

The next slice remains update detection: distinguishing an available update from a reinstall of the current version.
