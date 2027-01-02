# Theme engine

[ADR 0118](../decisions/0118-themes-are-platform-neutral-data-resolved-by-the-host.md) has the decision.
The [user guide](../../docs/src/content/docs/guide/themes.md) explains themes to users. This document covers the file format, how the clients map a theme, and what does not follow one yet.

## Files

- Format: [`theme-v1.schema.json`](../../host/src/MacroDeckHost.Application/Themes/Schemas/theme-v1.schema.json).
- Tokens, units and ranges: [`ThemeTokens.cs`](../../host/src/MacroDeckHost.Application/Themes/ThemeTokens.cs).
- Built-in themes: [`Themes/BuiltIn/`](../../host/src/MacroDeckHost.Application/Themes/BuiltIn/). `macro-deck-3.json`
  has to match `ui/runtime/styles/tokens.css`; a unit test compares the two.
- Imported themes: `data/themes/<id>.json` in the data folder, their icons and images in
  `data/themes/assets/`, named by content hash and shared between themes.
- Package: [`ThemePackage.cs`](../../host/src/MacroDeckHost.Application/Themes/ThemePackage.cs), limits in
  [`ThemePackageLimits.cs`](../../host/src/MacroDeckHost.Application/Themes/ThemePackageLimits.cs).
- Web mapping: [`ui/runtime/src/theme/`](../../ui/runtime/src/theme/). Device keys:
  [`ThemeRenderTokens.cs`](../../host/src/MacroDeckHost.Infrastructure/Rendering/ThemeRenderTokens.cs).

A custom theme names only what it changes:

```json
{
  "schemaVersion": 1,
  "id": "sunset",
  "name": "Sunset",
  "extends": "macro-deck-3",
  "accent": { "default": "#ff7a18" },
  "metrics": { "radius.medium": 12 },
  "variants": {
    "dark": { "colors": { "background.primary": "#1b1014" } }
  }
}
```

Colors are `#rrggbb`, `#rrggbbaa` or `{ "color": "#rrggbb", "opacity": 0.5 }`. Metrics are pixels at the
default text size; weights and line heights have no unit. A shadow is a list of layers. `extends` names a
built-in theme and defaults to Macro Deck 3.

## Derived values

A theme that sets only `accent.default` gets a hover and a muted accent derived from it. Some color roles
follow another one (`ThemeTokens.Derived`): when a layer sets the parent and not the child, the child takes
the parent's value in that layer. A theme with two background colors therefore reaches the bars, panels and
tiles too, also on top of Macro Deck 2, which sets those roles itself.

## Package

A `.macroDeckTheme` file is a ZIP with the split the other portable packages use. `theme.json` is the theme
document, `manifest.json` repeats id, name, author, version and description and lists every other entry with
size and SHA-256 digest, `theme.json` included. An entry that is missing, not listed or different refuses the
package. The document references its pictures by path inside the package.

A picture chosen in the editor is decoded and written again, so no metadata, animation or unknown data gets into
an export. On import a picture has to decode as PNG or JPEG within the limits. It is stored unchanged, and the
reference becomes the stored file name. One that does not is reported and left out.

`preview` is the picture the library shows instead of the drawn preview. A `preview.png`, `preview.jpg` or
`preview.jpeg` at the root of the package is used when the document does not name one. It is not part of the
resolved theme, so only the library sees it. Importing a file accepts a `signature` and the certificate files but
does not check them, the same as for icon packs. An export is packed again and carries no signature.

## Store themes

A theme from the Store is installed only after `PackageVerifier` accepted its signature
([`ThemeDigest`](../../sdk/src/MacroDeck.Signing/Packages/ThemeDigest.cs)) and its certificate is not revoked.
It is kept apart from the themes of the user, so neither can replace the other:

- The document is `data/themes/store/packages/store.<package id>.json`, and the theme's id is `store.<package id>`
  whatever id its author gave it. Ids of the user have no dot. Its version is the version of the release.
- The record of the installation is in `data/themes/store/installations.json` and not with those of the other kinds.
  A host that does not know themes can then still read the others, and a backup holds themes and records together.
- Nothing edits, exports or deletes it except the Store. Editing opens a copy.

The registry lists them under `themes` in `index.json`, with `themes/<package id>/manifest.json` and its versions laid
out like those of an icon pack. The manifest has `kind` `theme` and `themeModes`, a subset of `dark` and `light`, which
the Store page shows. A host that does not know the kind ignores the list. A package id is unique across all kinds
without regard to case. Publishing has to refuse what installing would: the limits in `ThemePackageLimits.cs` and
everything `ThemePackage` and `ThemeDocumentReader` check.

## Icons and images

`ThemeIcons` lists the names a theme may replace: the mask icons of the interface. The names are part of the
format, so one can be added but not removed or given another meaning. `ui.icon` names in plugin trees are a
separate vocabulary and keep their shipped picture. A theme icon only supplies a shape, the color comes from
the place that shows it.

`ThemeImages` lists the slots, `navigation` and `deck`, and the fits. Clients load both from
`GET /api/theme-assets/{name}`. `ThemeAssets` in the runtime swaps one in only after it has loaded, so a
missing file leaves the shipped icon.

## Plugins

`HostThemeApi` describes the active theme as the SDK's `ThemeInfo`. Built-in integrations read it directly,
plugins through the `theme` push of `HostStatePusher`. `ThemeColorNames`, `ThemeMetricNames` and
`ThemeLayoutNames` in the SDK repeat the registries of the host, and `HostThemeApiTests` fails when one of
them is missing a name. Usage is in the published theming guide.

## Layout traits

`ThemeLayoutTraits` is the registry: a trait name and its allowed values, the first being the look of Macro
Deck 3. `navigation` is read by the desktop UI's `NavigationService`. The others become neutral classes on the
root element (`theme-folders-start` and so on), and the styles read those, never a theme id.

- `navigationSelection` marks the current page in the sidebar, `listSelection` the selected folder and
  settings category. Both take the accent the user sees, so the user's own accent stays.
- `emptyTiles` is the only trait device keys know besides colors. `folders` and the selection traits concern
  the desktop UI only.
- `switches`, `fields`, `buttons` and `segments` pick the look of a control. Both web UIs read them.
- Tile spacing and corner radius belong to the folder, not to the theme.

## Editor

The editor (`components/shell/theme-editor/` and `theme-editor.service.ts` in the desktop UI) edits the sparse
document, not the resolved theme. It gets names, ranges, trait values and derived roles from
`GET /api/theme-tokens`, and every preview from `POST /api/themes/preview`, which runs the normal reader and
resolver and stores nothing. `GET` and `PUT /api/themes/{id}` read and store one theme; the stored file is
written by `ThemeDocumentWriter`, so it only holds what the theme changes. All of them need the admin policy.

`ThemeService.preview` in the desktop UI replaces what is drawn. The cache, the shell and the picker keep
reading the stored theme. The draft is kept in `sessionStorage` because the UI reloads itself when the host
comes back after a restart.

## Nested corners

A control inside a frame (a segment, a menu row, the thumb of a switch) needs a smaller corner than the frame,
or the gap between them looks uneven. `--radius-md-inset`, `--radius-lg-inset` and `--radius-xl-inset` hold it.
The web mapping derives them from the radii and the spacing of the theme, so a theme cannot get them wrong. Use
them for anything that sits inside a frame with the matching radius.

## Adding a token

Add it to `ThemeTokens`, the schema and `macro-deck-3.json`, map it in `ui/runtime/src/theme/` and give it a
label in `theme-editor-catalog.ts`. The unit tests fail while one of them is missing. Adding a token is
compatible: an older theme gets it from its base.

## Companion mapping

On paper only, the Companion does not support themes yet. `DeckColors` is what the deck uses:

| `DeckColors` | Token |
| --- | --- |
| `backgroundPrimary` | `background.primary` |
| `backgroundSecondary` | `background.secondary`, and `background.tile` where it paints a tile |
| `backgroundTertiary` | `background.tertiary` |
| `backgroundElevated` | `background.elevated` |
| `textPrimary` | `text.primary` |
| `textSecondary` | `text.secondary` |
| `textMuted` | `text.muted` |
| `border` | `border.default` |
| `borderLight` | `border.light` |
| `accent` | the resolved accent, so the user's own accent stays |
| `onAccent` | `accent.on` |
| `isDark` | the variant that is shown |

Gaps on the Companion side:

- `DeckColors` has no role for hover, control, navigation, header, footer, panel and tile backgrounds, the
  overlay and panel border, danger, success, warning, the scrim, chips, type badges, radii, spacing, typography or elevation.
- `MacroDeckColors`, the palette of the Android shell, has some of them (hover, overlay border, scrim,
  danger, success, warning, accent variants). The shell does not receive the host's accent today.
- Its control height is 32 dp where the web UIs use 38 px, and its text sizes are 12, 13, 14, 15, 18 and
  22 where the tokens say 12, 12, 13, 14, 17 and 21.
- Literal values: the press tint, the tile shadow, the scrim while reconnecting, the fallback of the
  widget border, the text shadow, text sizes, toast radii and the Android resource colors.
- The iOS shell uses system colors with a fixed accent. A theme can reach the deck, not the shell.
- Of the layout traits only `emptyTiles` concerns the deck. The control styles would concern its shell, the
  others describe the desktop UI.
- The `deck` image can be loaded from the host the way the web client does it. The theme's icons replace shapes
  of the web interface, and the Companion has its own icon set.
- Fonts would have to exist on the device, or the host would have to send them.
- Installed versions ignore the new fields. The accent has to stay `#rrggbb` or `#rrggbbaa`.

## Colors that do not follow a theme

`ui/angular/theme-colors.test.mjs` fails on a literal color in the styles of the web UIs, and on a
custom property that is read but never set. A color that has to stay fixed gets an entry in its
allowlist. Black in a shadow is always allowed.

These stay fixed on purpose:

- **Before a host is connected:** the splash screen, the web client's `index.html` and manifest, and the
  bootstrapper's own pages and window background. There is no theme to follow yet.
- **On top of a widget or an icon:** the deck editor's overlay and resize dots and the press tint. What
  lies below can have any color.
- **Colors that are the content:** color pickers, checkerboards, widget border effects, QR codes.
- **Fixed meaning:** the color of an action category and the Store's good rating.
- **The neutral edge of a raised button**, which has to show on any fill.
- **The thumb of a switch that is off**, and the slider's fallback in `SliderWidgetView.cs` when nothing
  gives it a color.

Text on an accent, danger or success fill uses `--color-on-accent`.

**Other things to know**

- `_themes.scss` is not used. `ui/runtime/styles/tokens.css` is the live sheet.
- The Store's rendered text depends on the `.dark` class on the root element, not on a token.
- `.config-chrome-stack-accent` and `.wc-screensaver` set tokens for their own subtree on purpose.
