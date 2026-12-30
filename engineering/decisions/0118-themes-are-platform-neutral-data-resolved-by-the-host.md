# ADR 0118: Themes are platform-neutral data that the host resolves

Status: Accepted

## Context

The colors behind light and dark were fixed in `ui/runtime/styles/tokens.css`. The Companion app cannot
read CSS and carries a copy by hand, and the host reads that stylesheet to draw device keys. Users want
to change more than the accent color, and Macro Deck 2 users want its look back. A stylesheet as theme
format would only work in the web UIs and would tie every theme to our DOM.

The Macro Deck 2 look was the test for the format: if it had needed CSS of its own, the abstraction
would have been missing something.

## Decision

- A theme is a versioned JSON file with metadata, semantic tokens, dark and light variants and a small,
  closed set of layout traits. It never contains CSS, selectors or scripts. The host's schema and token
  registry define the format ([theme engine](../development/theme-engine.md)).
- The host is the only place that reads, validates and resolves themes. Clients receive complete,
  resolved values and map them: the web UIs to CSS custom properties, the key renderer to its render
  theme. A client never needs the base theme or a fallback rule.
- Every theme extends a built-in one. A value that is missing, unknown or invalid comes from the base,
  one value at a time. Only a file that cannot be identified (no valid id, name or schema version) is
  refused. A theme with a newer schema version is refused, not guessed at.
- The user's own accent and font win over the theme. A value equal to the theme's default counts as no
  choice, so it changes with the theme.
- The theme is global. Light or dark and the accent stay a choice per web client.
- A theme with one variant is shown in that variant. The user's stored mode is kept and applies again
  with the next theme.
- There are nine layout traits. Five describe the layout (navigation, its selection mark, the list selection
  mark, the side of the folders, empty tiles) and are there because the Macro Deck 2 look needs them. Four pick
  the look of switches, fields, buttons and option bars, so that a theme can follow the style of an operating
  system. A new trait needs an implementation in every client, so it needs a real theme that asks for it.
- A theme can bring its own interface icons and two background images. They are pictures, never markup:
  the editor turns every file, SVG included, into a new PNG or JPEG, and an import refuses anything else.
- A theme is shared as a `.macroDeckTheme` package that follows the other portable packages, with a digest of
  every file. A single JSON file without pictures stays importable.
- Roles that used to share one value stay linked: a theme that sets only the parent color also moves the
  roles split off from it. The host resolves that, so no client knows about it.
- The desktop UI has a theme editor. It works on the same file, and the host resolves its preview with the
  same reader, so the editor has no rules of its own. The preview stays in one window until it is saved.
- Plugins read the theme set in the host through `IIntegrationContext.Theme`, resolved and with the user's own accent
  and font. It is a push without permission. It carries colors, metrics and layout options, not icons, images or
  shadows. Roles stay the way to color text, because every client resolves them in its own mode.
- The appearance messages only grow. Clients that do not know themes keep reading mode, accent and font.

All built-in themes work without a theme-specific rule or branch in any client, and the device keys
follow the same data without CSS.

## Consequences

- A color written into a stylesheet does not follow a theme. A test in the desktop UI refuses new ones;
  the few that stay fixed are on its allowlist, with the reasons in the theme engine document.
- Token names, their meaning and the units are a contract for plugins as soon as the SDK that carries them
  ships. Renaming one needs a new schema version.
- Browsers without custom properties only follow mode, accent, font and the look of empty tiles.
- The windows of the bootstrapper, the web app manifest and the browser's `theme-color` keep their own
  colors.
- Nothing checks the contrast of a custom theme.
- The names of the interface icons are a contract as well. An icon that goes away in the UI keeps its name in
  the format.
- The package is ready for the Store, distributing it is not built. That needs a theme kind in the signing tool
  with a digest over id, name, author, version and files, verification on installation, the kind in the registry
  and in the Creator Portal, and a Store page. Themes run no code, but a listing still needs a review of its
  pictures and names.
- An imported theme is part of a backup's app settings. An older host refuses to restore a backup that
  contains one, because it does not know the folder.
- The Companion can take over the deck colors one to one, but needs more roles first (see the mapping).
  Its iOS shell uses system colors on purpose, so a theme only reaches the deck there.
