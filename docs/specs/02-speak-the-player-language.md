# Speak the player's language

Vertical slice: the application is displayed entirely in French or English, according to the player.

## Why

The Furi modding community is mostly English-speaking, but the application can only say “Fermez Furi avant d'installer un mod.” An English-speaking player currently sees an interface they do not understand and, more importantly, **refusals** they do not understand: text matters most precisely when something does not work.

Two languages cover almost the entire current audience. The slice 1 action must remain understandable end to end in both.

## Scope

The same single screen, fully readable in French and English: labels, mod states, refusals, and errors.

## Rules

### The application follows the system language

`{#i18n::follows-system-language}`

At startup, the application is displayed in French when the system language is French, and in English in every other case. English is the fallback language: an unsupported language never displays French or technical text.

### All visible text exists in both languages

`{#i18n::translates-every-visible-message}`

Every player-facing text is identified by a stable key and exists in both languages. Both translation sets contain exactly the same keys: the application cannot ship with a missing translation, and the player never sees a raw key or an empty string.

### The core reports reasons, not sentences

`{#i18n::core-reports-reasons-not-sentences}`

Use cases and adapters express failures through an identifiable reason and its data (the relevant mod, path, expected asset), never through a display-ready sentence. The sentence is composed for display in the player's language.

### An unexpected failure remains in the player's language

`{#i18n::wraps-unexpected-failures}`

An unexpected failure (network, disk, unexpected data) is presented to the player with a translated sentence stating what failed and that they can retry. The original technical message is not what the player reads.

### Catalog text is not translated

`{#i18n::keeps-catalog-text-as-published}`

A mod's name and description come from the catalog as published by its author and are displayed identically in both languages. The application does not translate mod authors' work.

## Acceptance criteria

- Given a system in French, when the player opens the application, then the screen, mod states, and install button are in French.
- Given a system in English, when the player opens the application, then everything is in English.
- Given a system in an unsupported language, when the player opens the application, then everything is in English.
- Given Furi is running and the system is in English, when the player requests an installation, then the refusal asks them to close Furi in English.
- Given both languages, when their translation sets are compared, then they contain exactly the same keys.
- Given any failure reason produced by the core, when it is displayed, then it maps to translated text in both languages.
- Given a download fails because of a network failure, when installation stops, then the player reads a sentence in their language without raw technical details.
- Given a catalog mod, when the list is shown first in French and then in English, then its name and description are identical in both cases.

## Out of scope

Deferred to subsequent slices:

1. manually selecting the application language and remembering the choice;
2. additional languages (the mechanism must make them possible; this slice adds none);
3. changing the language without restarting the application.

Out of project scope: translating the mod catalog, localizing dates and numbers (the screen displays none), and translating logs and diagnostic messages. Repository documentation is maintained in English rather than localized.
