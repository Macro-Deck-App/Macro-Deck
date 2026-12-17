# Component profile conformance fixture

The shared fixture every Macro Deck UI renderer is checked against. It exists because a canonical-JSON
tree on its own pins the **producer** - it says nothing about whether two renderers draw the same
picture from it.

Each tree comes with the geometry a renderer resolves from it, and every tree with what a browser actually
lays out from it:

| file | pins |
|---|---|
| `conformance-tree.json` | the wire form: one `UiTree` in canonical JSON |
| `conformance-layout.json` | the **resolved geometry** at a stated basis, by node id |
| `conformance-clock-tree.json` | the wire form of the clock shapes - a reader-resolved time reference and the analogue dial |
| `conformance-clock-layout.json` | the dial's **normative geometry** resolved, plus the hand angles for one stated instant |
| `conformance-clock-formats-tree.json` | the wire form of the producer-pinned time and date formats, the run and dial colours, and a dynamic text asking for more than this profile ships |
| `conformance-clock-formats-layout.json` | those runs' sizes and colours resolved, and which node a reader draws when the version it is asked for is one it does not have |
| `conformance-slider-tree.json` | the wire form of the one interactive shape - the declared affordance, and the levels and colours around it |
| `conformance-slider-layout.json` | the slider's **normative geometry** resolved, including the interactive surface that is deliberately larger than the drawn track |
| `conformance-action-button-tree.json` | the wire form of the other interactive shape - the declared press names, the artwork framing, the ring and the fallback to `ui.stack` |
| `conformance-action-button-layout.json` | the button's **normative geometry** resolved: content box, artwork rect, ring and press feedback, plus the label |
| `conformance-picker-tree.json` | the wire form of the two dialog shapes - the line the user types into and the container that scrolls and asks for more, with the answer a row settles the dialog with |
| `conformance-music-player-tree.json` | the wire form of the two reader-resolved *progress* shapes - a position that keeps moving, the duration runs derived from it, and the artwork crossfade |
| `conformance-music-player-layout.json` | the progress geometry and runs resolved **at two instants**, plus the crossfade's own constants |
| `conformance-history-graph-tree.json` | the wire form of the layered shapes - a chart series behind two layers of content, and the reservation a live readout keeps |
| `conformance-history-graph-layout.json` | the chart's **normative geometry** resolved: the plot band, every point of a dense series, and which term of each length actually binds |
| `conformance-gauge-tree.json` | the wire form of the transformed shapes - a needle turned about a pivot below its centre, an identity transform, and two nested transforms |
| `conformance-gauge-layout.json` | the transform and pivot each `ui.transform` resolves to, and the box its children are drawn across |
| `conformance-building-blocks-tree.json` | the wire form of the building blocks - a grid placing a shape, an icon, a gauge with a `trackColor`, a toggle, a segmented control, a dial and a path, each with the fallback an older reader draws |
| `conformance-building-blocks-layout.json` | each grid cell resolved, plus the shape, glyph, arc, toggle track and segment face geometry at two bases |
| `conformance-container-length-tree.json` | the wire form of lengths relative to the containing box (`ofParent` beside the `basis` an older reader uses) and of a grid that chooses its own columns (`minCellSize` beside the `columns` an older reader draws) |
| `conformance-container-length-layout.json` | hand-derived from the rules at two tile shapes: the columns each grid chooses in a definite and in an open height, the sizes that follow from each cell, and the node whose containing box is not definite and so resolves from `basis` |
| `conformance-modifier-tree.json` | the wire form of the universal modifiers - every `modifiers` member on ordinary nodes, the `ui.modifier` wrapper with every one of its properties, and the gesture event names |
| `conformance-modifier-layout.json` | what a reader writes for each of them: backgrounds, corners, the border drawn inside the edge, the accessibility attributes, the dim of a disabled region, and the wrapper's frame, padding, clip and mask resolved |
| `conformance-responsive-tree.json` | the wire form of `ui.responsive` - the default first, four conditional layouts in order, the automatic fallback copy of the default, and a nested responsive layout inside the default |
| `conformance-responsive-layout.json` | which layout a reader draws for each tile box, including boxes a unit in the last place off a whole cell, an unknown box and an unmeasured one, and the node a tile-level press is claimed by |
| `conformance-first-fit-tree.json` | the wire form of `ui.first-fit` - the layouts in order of preference and the automatic fallback copy of the last one; which layout a reader draws depends on measured text, so only what is known without measuring is pinned: every layout is present in order, and the last is the fallback |
| `conformance-chat-tree.json` | the wire form of a chat feed - `ui.text` `spans` mixing styled text, an image with alt text and a decorative one, and a `ui.stack` whose `overflow` is `clip-start`, asking for component version 2 with a fallback |
| `conformance-chat-layout.json` | the clipping stack's box, its children at their own size, the runs a reader draws for the spans, the shrinking stacks beside it, and what a reader without `ui.stack` version 2 draws instead |
| `conformance-anchored-list-tree.json` | the wire form of a feed that follows its end - a `ui.list` whose `anchor` is `end`, asking for component version 3 with a newest-first fallback, beside lists whose anchor a reader has to ignore |
| `conformance-anchored-list-layout.json` | each list's box, which of them follow their end, and what a reader without `ui.list` version 3 draws instead |
| `conformance-segmented-vertical-tree.json` | the wire form of a vertical `ui.segmented` in a `ui.list` - `direction` `vertical`, asking for component version 2 with a one-row fallback |
| `conformance-segmented-vertical-layout.json` | the vertical segmented's natural height, its track radius and its face geometry at a wide and a narrow tile, and what a reader without `ui.segmented` version 2 draws instead |
| `conformance-video-stream-tree.json` | the wire form of `macrodeck.video-stream` - the stream reference on its own key with a provider id and a stream id holding a space, `fit`, a `size` that is a main-axis extent, a view with no stream, and the fallback an older reader draws |
| `conformance-video-stream-layout.json` | each view's box, drawn with no session: the placeholder fills the box the stack gave it |
| `conformance-text-fit-tree.json` | the wire form of the text a browser has to squeeze, cut off or clamp - see below; it has no layout table, only a measured file |
| `conformance-todo-header-tree.json` | the Todo List header before its fix: a count with no `mainSize` beside a `fill` title, where the browser shrinks the count and "128" is cut off |
| `conformance-clock-widget-tree.json` | the default Clock widget exactly as the host builds it - a fitted time with seconds and a date in the widget's own padding; it has no layout table, only a measured file |
| `conformance-github-rows-tree.json` | GitHub widget rows exactly as the host builds them - an issue row with its number, the status indicator row, the security counters and a Project status row with the widest count, "500+" - so a number or count beside a `fill` text is never cut off; it has no layout table, only a measured file |
| `conformance-action-button-labels-<case>-tree.json` | thirteen Action Buttons with freely placed or several labels exactly as the host sent them - see below; they have no layout table, only measured files |
| `conformance-github-notifications-tree.json`, `conformance-github-notifications-de-tree.json` | the GitHub Notifications widget exactly as the host builds it with its sample data, in English and in German - see below; they have no layout table, only measured files |
| `conformance-slider-typography-<case>-tree.json` | six Sliders with their own text size exactly as the host builds them - see below; they have no layout table, only measured files |
| `measured-scenes.json` | which trees are measured, at which tiles and bases, with which face |
| `<scene>-measured.json` | what headless Chrome **lays out** from each tree: every node's box, and each text's natural width, given width and whether it is cut off - generated, never hand-edited |
| this README | what the fixtures deliberately contain, so they are not trimmed by accident |

One tree per widget shape rather than one growing tree: the weather tree's proportions are themselves
part of what a renderer is checked against, and folding a second widget into it would dilute that.

`conformance-tree.json` is **hand-authored from the profile's rules**, never produced by running a
serializer and saving the output - that would only prove the implementation agrees with itself. It is
canonical JSON, so it is one line, like the wire goldens in
`ui-model/tests/MacroDeck.Ui.Model.Tests.UnitTests/Fixtures/`.

## The measured files

The layout tables pin what a renderer resolves before the browser takes over. What happens after that -
flexbox shrinking, text measurement, `text-overflow`, `min-width` in `ch` - is only visible in a browser,
and two renderers can agree on every resolved number and still draw "1…" in one and "…" in the other.
The `*-measured.json` files close that gap.

`ui/scripts/measure-conformance.mjs` renders every scene of `measured-scenes.json` with the framework-free
runtime in headless Chrome and writes, per case and per node id:

- `box`: the border box relative to the tile, as the browser paints it (axis-aligned, so a node inside a
  `ui.transform` reports its transformed bounds; no press is active);
- for every `.widget-text` element the node draws: `text` as drawn, `naturalWidth` (the max-content
  width), `givenWidth` (the computed width it was given) and `truncated` - `x` when `scrollWidth >
  clientWidth`, `y` when an unclamped copy at the same width is taller than the height it was given.

The files record what the runtime draws, so they cannot by themselves tell a wrong fit from a right one.
One rule comes from the contract instead: a text whose node states a `minSize` is cut off only once it is
fitted down to that minimum. The script checks every text against it before it writes or compares
anything, and refuses a text cut off above its minimum (`fitProblems` in `measure-conformance/compare.mjs`).
It resolves a minimum from `basis` and `maxOfCell`; a tree whose minimum has a cross or parent term is
refused rather than left unchecked.

The frame is the jsdom spec's: the tree is rendered unscaled at the case's `tile` with its `basis`, so
every number is in tile px. Cases come from the tree's layout table when it has one; a case without a
numeric basis or a positive, definite tile is skipped (the unmeasured, empty and open-height boxes of
`conformance-responsive-layout.json`), and trees without a usable table state their cases in
`measured-scenes.json` - the responsive tree at basis 120, as its spec renders it.

Text is set in the one face `measured-scenes.json` names, registered for every weight so no renderer
synthesises a bold; its SHA-256 is in every measured file. Times use a fixed clock in the `UTC` time zone
(also recorded in every file), localization references resolve through the runtime's bundled English
catalog, and transitions and animations are off.

CI's pinned Chrome on Linux is the reference. `node ui/scripts/measure-conformance.mjs --check` compares
boxes and widths within 0.1 px and `text` and `truncated` exactly; the Chrome version is informational.
It also fails when a `conformance-*-tree.json` is missing from `measured-scenes.json` or a measured file
belongs to no scene.
To regenerate, run `npm --prefix ui run measure:conformance` (Chrome from `CHROME_BIN`, `CHROME`, or
Playwright's headless shell). When a local Chrome lays out differently from CI's, take the files from the
failed run's `measured-conformance` artifact instead.

A layout table states what a renderer resolves, and the measured file what the browser then draws. For a
node that declares neither `mainSize` nor `fill` inside a vertical stack, a renderer resolves no height at
all and leaves it to the browser's content-based flex sizing, so there the table states the measured
file's height instead:

- the action-button tree's `full`, `press`, `boundary` and `silent` buttons: the root holds more than its
  height, so the browser shrinks these content-sized buttons (and grows `full`); their `height`,
  `pressSurfaceHeight`, `contentHeight`, `backdropHeight` and `backdropOffsetY` follow from that height;
- the slider tree's `header`, whose height its text gives it.

These are Chrome's layout under the conditions above (the named face, CI's Chrome), not lengths a renderer
can resolve, so another renderer reproduces them only under the same conditions, and they are stated to
0.1 px. When a measured file is regenerated, re-derive them from its boxes: `height` and
`pressSurfaceHeight` are the box height, `contentHeight` is it less twice the padding, `backdropHeight` is
it times `zoom` and `backdropOffsetY` it times `offsetY`, all rounded to 0.1; `cornerRadius` is 0.12 of
the box height, rounded to 0.1 like the height it comes from. A renderer draws that corner from the
height the button is laid out at, so it follows the browser's height too. The jsdom spec checks these keys
against the measured file and that the runtime leaves the height to the browser; what the browser draws
from the runtime is `measure-conformance --check`'s job.

The slider tree's `plain` and `empty` sliders declare neither key either, but they have no content to
size from, so a renderer holds them at a `min-height` of their `trackThickness`, the extent their stack
already reserves for them. Their `height` and `interactiveHeight` are that resolved length.

One disagreement remains: the modifier tree's `card`, `press`, `wrapper` and `circle` declare a
`mainSize` or a `frame`, so a renderer does resolve their height and sets it inline, and the table states
that height; the root holds more than it, so the browser shrinks them below it.

So a table states the resolved length where a renderer resolves one, and the browser's height where it
does not. A renderer matches the measured file, because that is what the web client shows.

A change to a measured file is a change to what every renderer has to draw: the Companion App checks its
Compose renderer against these files, and the host's key-image renderer (`MacroDeckHost.Rendering`) is
held to them by `host/tests/MacroDeckHost.Tests.Rendering`, so both have to follow in the same release.

## What the text-fit tree deliberately contains

Measured at four tiles, so the same tree is squeezed by different amounts:

- a row with a `fill` title and a count with no `mainSize` - the browser shrinks both, and the count is
  cut off at every tile;
- a `digits` reservation that is not a whole number, beside a label pushed to the other end;
- a `minSize` text that fits by shrinking, and a `maxLines: 1` text that cannot, cut off at every tile but
  the widest;
- a `maxLines: 2` text long enough to be clamped, so `truncated.y` is exercised;
- a `clip-start` stack holding more lines than fit, so the oldest ones are clipped at the start;
- a `fill` column of four lines with less height than they need at three of the tiles, so the browser
  shrinks each line, and enough at the fourth.

## What the tree deliberately contains

Trimming any of these turns the fixture into one a wrong renderer passes:

- across the trees, every primitive - including `ui.stack`, `ui.text`, `ui.image`,
  `ui.range-bar`, `macrodeck.dynamic-text`, `macrodeck.clock-dial`, `macrodeck.progress-bar`,
  `macrodeck.progress-text`, `macrodeck.video-stream`, `ui.slider`, `ui.button`, `ui.layer`, `ui.chart`, `ui.transform`, `ui.shape`, `ui.icon`, `ui.grid`, `ui.gauge`, `ui.toggle`, `ui.segmented`, `ui.dial` - and every
  property key the profile ships; coverage is a property of the fixture set, not of any one file alone;
- a length whose `maxOfCross` **binds** (the forecast weekday, clamped by its row height) *and* one where
  `basis` binds (the range-bar thickness, in the same row) - a renderer that ignores `maxOfCross` passes a
  fixture containing only the second;
- a node whose `mainSize` and `size` differ by a factor of **1.9**, which a renderer conflating the column
  width with the font size cannot reproduce;
- all three text roles, so a renderer that hardcodes one colour fails;
- range bars covering a mid-track span with a marker, and a span ending exactly at `1` with **no `marker`
  property at all** - absent, not null;
- a day icon and a night icon as separate resources, so the day/night rule is visible in the fixture;
- a `UiResource` with all four members and one carrying only `resourceId`;
- a localization reference **with** arguments and one **without** - the argument map is ordinal-sorted and
  omitted when empty, and both spellings are part of the canonical bytes;
- an unknown type (`macrodeck.sparkline`) carrying `requiredComponentVersion` and a `fallback`, so
  degradation is exercised rather than assumed.

## What the modifier tree deliberately contains

- **every `modifiers` member** - `background` in all three shapes (hex, `linear`, `radial`), `radius`,
  `borderWidth`, `borderColor`, every `borderLine` value, `accessibilityLabel` both as a plain string and
  `accessibilityHint` as a localization reference, and `disabled`;
- a disabled `ui.button` that **still declares** `press` - a hand-written tree can say that, and the fixture
  states that a reader emits nothing inside a disabled region, dims the node once and marks it
  `aria-disabled`, while the button keeps its own corner because `radius` is absent;
- a labelled container and a labelled press claimant, which take `role` `group` and `button` respectively;
- **every `ui.modifier` property** - `padding`, `opacity`, all three `clip` values, `mask` in both shapes and
  `frame` with every one of its keys spread over three wrappers - including an `aspectRatio` that derives the
  side the parent leaves open and a `maxWidth` that binds before it does;
- a wrapper carrying its own `modifiers`, so the background covers the padding, and its opacity is the one
  value a reader writes, never multiplied into a second copy;
- every recognised gesture event name (`drag`, `drag-end`, `swipe`, `pinch`, `pinch-end`) on one wrapper,
  which is also what keeps the platform from panning under it;
- an explicit `fallback` on that wrapper, so a reader without `ui.modifier` still shows the content;
- the pointer stream (`pointer-down`, `pointer-move`, `pointer-up`) and `tap` each on a node of its own after
  the last wrapper, so the wrapper's meaning and every earlier node's box stay as they were, and each still
  keeps the platform from panning under it.

## What the history-graph tree deliberately contains

- **three series lengths**: twelve points, three points, and **none at all** - the empty one is what
  separates a renderer that draws nothing from one that draws a flat line along the foot of the band,
  which would read as a real value of zero;
- a chart **with** `plotTop` and one **without** - absent means the band is the whole element, and a
  renderer that defaults it to anything else puts the series in the wrong place;
- a chart nested in a stack with a `mainSize`, so the band's own box is not the widget's box;
- a length whose `maxOfCell` **binds** (the title, held to 12.996 where the basis alone would give 26.4)
  *and* one where it does not (the subtitle, whose clamp sits far above the basis term) - a renderer that
  ignores `maxOfCell` passes a fixture containing only the second;
- a `digits` reservation that is **not a whole number**, so a renderer rounding it to digits loses the
  separator's width;
- `align: baseline` on a row of two runs at different sizes, which is the only alignment their boxes
  cannot fake;
- a `ui.layer` whose children are read in paint order, first furthest back.

## What the gauge tree deliberately contains

- a needle carrying **every** transform key at a non-default value - a `rotation`, a pivot below the centre
  (`originY: 0.875`), a `zoom` away from `1` and offsets of **opposite sign** - so a reader that applies the
  steps in a different order, or pivots zoom about the centre, resolves a different transform;
- a transform with **no keys at all**, which draws no transform whatsoever - absent, never a written `0` or
  `1` - so a reader that always writes an identity transform (and with it a new stacking context) fails;
- a transform **nested** in another, each resolving only its own keys, which is what lets them compose;
- a `fallback` on the needle that still shows the reading as text - a reader too old for `ui.transform`
  loses the needle, never the value.

The layout table states the same strings at both bases: offsets and the pivot are fractions of the element's
own box, so a transform is resolution-independent by construction.

## What the clock tree deliberately contains

- a time reference **with** a zone and one **without** - the zone-less spelling is `{"$time":{}}`, with
  the member omitted rather than written null, and both spellings are part of the canonical bytes;
- the three `format` values every reader can draw, including `zone-name`, which otherwise ships with no
  producer to conform to - the nine that have to be negotiated live in the formats tree below;
- `seconds` set on one dial and **absent** on another - absent, not `false`, for the same reason `marker`
  is absent on a range bar;
- a **two-step** fallback chain, `macrodeck.clock-dial` to `macrodeck.dynamic-text` to `ui.text`: the useful
  degradation is not the last one, because a reader that draws no dial but understands a dynamic text can
  still show the right time;
- a dial in a **non-square** box (`conformance.dialPlain`), which is what separates a renderer that fits
  the largest centred square from one that scales by the box - a square-only fixture passes both.

Like the weather tree, it is authored for the fixture rather than captured from a shipped widget view:
the point is to exercise the profile's rules, not to record what one producer happens to emit.

## What the clock formats tree deliberately contains

Held apart from the clock tree rather than folded into it: that tree's dial declares `fill`, so it takes
whatever space its siblings leave, and adding a node to it would move the very geometry it exists to pin.

- **every `format` value the profile ships past the first three** - the four `time-*` faces, the three
  ordered dates, `date-long` and `zone-offset`. A reader that quietly fell back to the locale's own shape
  passes a fixture carrying only `time` and `date`;
- both padded and unpadded spellings of **each** hour cycle, which is the pair that separates a reader
  honouring the format from one passing `hour: "numeric"` to its own formatter and letting the language
  answer;
- a run carrying `color` and runs carrying only `role`, so the override and the theme path are both drawn;
- a `macrodeck.clock-dial` with `color`, whose **second hand and hub stay on the accent** - a reader that
  tinted every mark passes a fixture that only checks the hands;
- a `macrodeck.dynamic-text` asking for `requiredComponentVersion: 3` - one past what this profile ships -
  beside its version 1 fallback. This is the degradation the pinned formats depend on: an unknown format
  value is caught by nothing, so without the version ask a reader draws an empty run rather than a clock.
  The fixture states that the asking node is **not** drawn and its fallback is.

## What the clock widget tree deliberately contains

Not authored for the fixture, unlike the other trees: it is the default Clock widget as
`ClockWidgetView` builds it, and `ClockWidgetViewTests` fails when the two drift apart. It is here
because the authored clock tree pads less than the widget does, so its time never had to shrink much.
While the runtime fitted the clock against a stale size for its seconds, both clock files recorded the
cut-off time as `truncated.x: true`, and regenerating them carried the bug along; the minimum rule above is
what refuses that now.

- a time with `seconds` that is wider than its box at its declared size, so it has to be fitted with
  the seconds at 0.55 of every size the fit tries - a reader that measures the seconds at a stale size
  fits too large and cuts the time off with an ellipsis;
- measured in a 1x1 tile, where the fit settles a fraction of a unit inside the box, and in a 2x1 and
  a 1x2 tile, where the time has room or the same width as in 1x1.

## What the action-button label trees deliberately contain

Not authored for the fixture either: each `conformance-action-button-labels-<case>-tree.json` is one Action
Button with freely placed or several labels (ADR 0114) as a host at c42bb6a48 sent it over the UI socket,
first captured for the Companion App and re-serialized here in canonical form without changing a value.
`state-two` and `preset-layered` are `state-one` and `preset` with the host's own patch applied, so their
`surface.attributes.data` still describes the tree before the patch. Nothing regenerates them when
`ActionButtonWidgetView` changes; recapture them from a host when it does.

- `preset`, `preset-boxed`, `preset-layered`: one label in the single-row form a former preset place
  builds, the same with a label box and a wrapping text, and a second label that turns it into the
  layered form;
- `state-one`, `state-two`: a state switch that moves and retexts every label;
- `four`: four labels at different places, sizes and alignments;
- `wrap`, `boxed-wrap`: long labels that wrap inside their slot, bare and in a label box;
- `outline`: labels with a glyph outline beside a label whose text is a single space;
- `empty`: a label with no `text` at all beside a centred one. The browser lays out no line for it, so
  its row is 0 tall; a reader that reserves one line for it draws the same picture but fails these boxes;
- `overflow-plain`, `overflow-start`, `overflow-end`: in a 1x1 tile, a label taller than the button's
  content box, with the content at the centre, start and end; it reaches past the box instead of being
  squeezed;
- measured in a 1x1, a 2x1 and a 1x2 tile at basis 120, except `boxed-wrap`, which has no 1x2 case.

## What the GitHub notifications trees deliberately contain

Not authored for the fixture: each is the GitHub Notifications widget with its sample data as
`GitHubNotificationsWidget` builds it, every tier of its `ui.responsive` included, and
`GitHubNotificationsFixtureTests` fails when the two drift apart (regenerate with
`MACRODECK_UPDATE_GENERATED=1`, then re-measure). Its header is the only `ui.first-fit` a host widget
builds, and the synthetic first-fit tree says nothing about which of its layouts the browser picks.

- every `$localized` value, accessibility labels included, resolved to plain text in the tree's
  culture, because the measurer resolves references through one catalog and one locale. The German tree
  is the same widget built for `de`: "Alle als gelesen markieren" is what pushes the header out of
  `beside` at 252 wide;
- measured at 384x384 and 252x384 (the `large` tier) and 120x252 (the `tall` tier) at basis 120, so
  `beside`, `below` and `compact` are each chosen somewhere;
- the measured files record every candidate, because the ones not chosen are hidden, not removed. Which
  one the browser drew follows from them by the runtime's content fit: the first candidate with no text
  cut off and no box past the first-fit's box beyond the fit tolerance, else the last.
  `ComponentProfileConformanceFixtureTests` derives it that way.

## What the slider typography trees deliberately contain

Not authored for the fixture either: each `conformance-slider-typography-<case>-tree.json` is a Slider
as `SliderWidgetView` builds it, bound to a value of 100 in 0 to 100, and
`SliderTypographyFixtureTests` fails when they drift apart. No `fontFace` is set, because the measurer
draws one face.

- `default`: no text size of its own, label `Big font`;
- `big`, `biglong`: a text size of 40, label `Big font` and `Volume of the music`, so the header holds
  more than its width;
- `vert`: vertical at a text size of 25, where the value sits below the track instead of in the header;
- `mid`: a text size of 22, label `Big font`, where label and value fit beside each other only once both
  shrink towards their minimum;
- `huge`: a text size of 60 with an icon, label `Big font`, where the value is wider than the 1x1 header
  at its declared size but fits at its minimum;
- measured in a 2x1 and a 1x1 tile at basis 120, `vert` in a 1x2 tile.

The value is whole in every case: the row holds it at its minimum and the label gives way, cut off
where it cannot fit beside it (`big` at 1x1, both `biglong` cases, `huge`).

## What the slider tree deliberately contains

The slider is the profile's only interactive element, so most of what this tree pins is what a reader is
allowed to *offer*, which no other fixture exercises:

- **three declaration shapes** - `events` of `["adjust","change"]`, `events` of `["change"]` alone, and no
  `events` key **at all** (absent, not an empty array). A tree carrying only the first passes a reader that
  ignores the declaration and offers interaction unconditionally; a tree carrying only the last passes one
  that never interacts. The rule is "send what the node declares", and it takes all three to check it;
- a `levelColor` **and** a slider with none - the second is the accent case, and a reader that resolved its
  own accent colour into the tree would pass a fixture containing only the first;
- `step` present on one slider and **absent** on another - absent, not `0`, for the reason `marker` is
  absent on a range bar. The two draw the same picture and land on different values;
- both axes, including the `vertical` one, whose fill runs bottom to top;
- `interaction` of `relative` on one slider and **absent** on the others - absent is absolute, and a
  reader that spelled the default into the tree would pass a fixture containing only the first;
- an `origin` of `0.5` on one slider and **absent** on the others - its filled span runs from the origin
  to the level and an origin tick marks it, while the others fill from the start and draw no tick;
- a `level` of exactly `0`, which is where a reader tends to paint a rounded stub one radius wide instead
  of nothing;
- a one-step fallback to `ui.range-bar` carrying **both** colours - a reader too old to draw the
  slider still shows the right level and honestly cannot drag it;
- `background` on a stack and `color` on a text - the profile's two literal colours, which exist because a
  colour the *user* chose must not move with the reader's theme.

`conformance-slider-layout.json` resolves the track and thumb geometry at both bases and, for every
slider, states the **interactive surface separately from the drawn track**. Those two numbers differ on purpose: the
element's whole box takes the pointer while the pill is a fraction of it, and a renderer that closes the
gap draws the right picture and ships a control no thumb can hit. That is the one part of this primitive's
contract a screenshot comparison would never catch.

## What the action-button tree deliberately contains

The button is the profile's other interactive element, and unlike the slider it also carries its own
artwork and its own ring, so this tree pins three things no other fixture exercises:

- **five declaration shapes** - `events` declaring all four press names, `events` of `["press"]` alone,
  `events` of `["press-end","press-start"]` alone, and no `events` key at all. A tree carrying only the
  pair passes a reader that infers `press` from `press-start`/`press-end` ending back to back, which is
  exactly the inference the contract forbids; a tree missing the undeclared case passes a reader that
  offers interaction unconditionally; and `conformance.double` with `["double-press","press"]`, the only
  declaration under which a reader may hold `press` back for a double tap;
- a backdrop with **every** framing key at a non-default value - `fit: "cover"`, a `zoom` away from `1`,
  `offsetX`/`offsetY` non-zero and of **opposite sign**, and an `opacity` below `1` - next to a button
  that carries a `source` and **none** of those keys. The second is the case that matters: a reader that
  resolved its own defaults into the wire, or that treated absence as zero and drew a collapsed or
  invisible rect, passes a fixture containing only the first;
- a **second artwork** on both of those buttons: on `conformance.full` with every `secondary*` framing key
  at a non-default value, `secondaryPlacement: "behind"` and a `secondaryTint`, and on `conformance.press`
  as a bare `secondarySource` with none of them, which resolves to its own defaults and is drawn in front
  of the first. The second artwork's framing never borrows the first's, which is why the two buttons
  frame their first artwork in the opposite way to their second;
- a button with **no `source` at all** - a label-only face, distinct from a backdrop resolved to
  defaults, which is why both live in the tree side by side;
- a tinted ring (`borderStyle: "static"` with a `borderColor`), a `hue-shift` ring with **no**
  `borderColor` - the style that supplies its own colour and must not echo one back - and a button with
  **no `borderStyle`**, which is absence, never a `"static"` default and never the wire spelling `"off"`
  that this profile deliberately does not have;
- `background` present on one button and absent on another - absent means the reader's own accent
  colour on a button, unlike a stack, where absent paints nothing at all;
- text children spanning `wrap`'s three states - `true` alone, `true` together with `maxLines`, and the
  key left out entirely - plus one child with `fontFace` and one without, reusing the same properties
  `ui.text` already ships rather than inventing button-only ones;
- one button label with `shadow: false` and a glyph outline (`strokeColor` + `strokeWidth`) next to
  labels with none of the three: a reader without the keys keeps its own legibility shadow and draws no
  outline, and one with them must not draw either default on the label that declared otherwise;
- a `justify: "start"` + `align: "end"` layer next to a centred one, so a renderer that conflates the
  button's own main and cross axis cannot reproduce both from one fixture;
- a **one-step** fallback to `ui.stack` on the fully-declared button, carrying the same layout,
  background and children and none of the button-only properties - a reader too old for `ui.button`
  still shows the right face and honestly cannot be pressed.

## What the music-player tree deliberately contains

The music player is the widget that made the profile grow a second reader-resolved reference (ADR 0064),
so this tree pins the four things a renderer can get wrong about a position that keeps moving, one about
artwork that changes, and one about the box that artwork fills:

- **`rate` absent and `rate: 0` side by side.** Absent means normal speed - the case whose display
  changes every second, and the one kept key-free for exactly that reason - while a halted medium writes
  `0`. A tree carrying only one of them passes a reader that ignores `rate` entirely, which would leave a
  paused track counting up forever or a playing one frozen;
- **a reference with `durationMs` and one with none at all** (`conformance.stream`, a live stream). The
  second is the case a reader that divided by a missing length would fail: there is no fraction to draw,
  so the track stays empty and `remaining`/`duration` resolve to nothing;
- **a `macrodeck.progress-bar` with no `value` at all** (`conformance.loading.progress`) - absent, not a
  zero-position reference. It draws the same empty track and is what a widget still waiting for its first
  read shows;
- **all three duration formats**, each on its own node, and each stated in the layout table at two
  instants - the anchor and thirty seconds after it. That pair is the whole point: a reader that draws the
  anchor and stops reproduces the first column and fails the second;
- **both progress colour cases** - a bar carrying `startColor`/`endColor` and one carrying neither, which
  is the accent case a reader that resolved its own accent into the tree would pass without;
- **`transition: "crossfade"` present on an image and on a button's artwork, and absent on a third
  image** (`conformance.playing.badge`). Absence is not a slower crossfade: the source is replaced
  immediately, which is also what a reader that never heard of the key does;
- **`brightness` and `saturation` on the paused cover, and on nothing else.** They are what a paused
  album cover is drawn with, and the layout table states the luma coefficients: two readers using
  different ones desaturate the same cover to visibly different greys. Every other image carries
  neither key, so a reader that resolved an identity filter into every image fails the second half;
- **an events-less `ui.button` carrying a `source`** - artwork behind children, with no affordance at
  all. The action-button tree has an events-less button and a button with artwork, but never both in one
  node, and this is the shape the Music Player's full cover style actually ships;
- **`corner: "tile"` on that same button, and on no other button in any tree.** It is the one nested
  button in the fixtures drawn to the edges of the tile, so it is the one whose corner is the tile's
  rather than a fraction of its own height - and every button in the action-button tree, which pins that
  fraction by example, deliberately carries no `corner` at all;
- **both fallback chains**: `macrodeck.progress-bar` to a `ui.range-bar` frozen at the anchor, and
  `macrodeck.progress-text` to a `ui.text` holding the run the producer composed for that moment. Both
  are honest - the wrong second, never the wrong picture.

Every reference in the tree is anchored at the same instant, so the layout table can state one
resolution for all of them.

`conformance-action-button-layout.json` resolves the content box, the artwork rect and the ring at both
bases, and states the press feedback's constants once rather than per node, since they are durations and
an alpha, not lengths. `ringWidth` is the one resolved length in this table that does **not** halve between the
two bases - `2.0` at both - which is the profile's deliberate exception to the halving rule. The buttons'
own heights and what derives from them are the browser's, see "The measured files", and do not halve
exactly either.

## The layout table

`conformance-layout.json`, `conformance-clock-layout.json`, `conformance-clock-formats-layout.json`,
`conformance-slider-layout.json`,
`conformance-action-button-layout.json` and `conformance-music-player-layout.json` give the resolved
geometry in device-independent units for two tile
sizes, 240 and 120. Every resolved value at 120 is exactly half its counterpart at 240 - `ringWidth` in the
button table stated as the one deliberate exception, and the browser's heights of content-sized nodes (see
"The measured files") not being resolved values - which is the fixture's second job: it demonstrates that a
widget tree is resolution-independent, so a resize is a client-side relayout and never a host round-trip.

`conformance-clock-layout.json` additionally resolves the dial's normative geometry - face, tick and hand
radii and stroke widths, and the hub - as multiples of the dial edge, and states the three hand angles for
one named instant so a renderer can reproduce them deterministically. Without that, the geometry paragraph
on `macrodeck.clock-dial` would be an assertion no test can check.

A renderer claims component-profile support by reproducing these tables within its own rounding tolerance.

## Where each side is checked

| side | what asserts it |
|---|---|
| the wire form | `MacroDeck.Ui.Tests.UnitTests`' `ComponentProfileConformanceFixtureTests` - every tree is canonical, the set covers the whole vocabulary, and the trees still carry both length branches, both reference spellings, the slider's affordance shapes, the button's declaration shapes and the degradation paths |
| the Angular renderer | `ui-widget-node.component.spec.ts` - resolves the same lengths this table lists, in both the cross-clamped and basis-bound branches, and asserts the 1.9 ratio; `widget-slider-interaction.spec.ts` covers the affordance and the drag; `widget-button-interaction.spec.ts` covers the press ordering and the artwork/ring painting; `widget-progress.spec.ts` covers the position carried forward, the three runs and the crossfade |
| what the browser lays out | `ui/scripts/measure-conformance.mjs --check` in CI, against the pinned Chrome |
| the host renderer | `host/tests/MacroDeckHost.Tests.Rendering` - the .NET renderer that draws device key images lays out every scene of `measured-scenes.json` against its measured file (boxes and text widths within 0.1 px, text and truncation exact) and resolves every layout table |
| a future renderer | this table, reproduced in its own test suite |

The Angular assertions restate the table's numbers rather than reading this file: the fixture lives outside
the Angular workspace, and CI invokes `ng test` directly rather than through an npm script, so a copy step
would silently not run there. If the two ever disagree, this file is the contract and the renderer is
wrong.

## What the building-blocks tree deliberately contains

- a `ui.grid` with a declared `rows`, a child spanning two columns and one spanning two rows, so the dense
  row-major placement is visible in the cell geometry rather than assumed;
- every new type with the fallback the issue recommends: a stack with the same background, a text label, a
  range bar at the same level, a button, a stack of buttons, and a slider keeping the dial's own events;
- a decorative path shape with **no fallback at all**, because drawing nothing is an allowed degradation;
- a toggle that is on and a segmented control with a selection, so the painted state is checked, not only
  the track;
- a gauge with a `levelColor` and a literal `trackColor`: a reader paints the unfilled arc in it, and one that
  does not know the key draws the theme's track colour;
- a full-turn dial (`0` to `360`), the case the seam rule exists for.

## What the chat tree deliberately contains

- a `ui.text` carrying `spans` **and** a `text` that is their plain equivalent - a reader without `spans`
  draws the text, one with them draws only the spans;
- a text span with a literal `color` and a `weight`, one with neither, and one whose `color` is `red` -
  not `#rrggbb`, so a reader ignores it and the run takes the node's own colour;
- an image span with `alt` and a decorative one with none - the first draws its alt text while the image
  is unavailable, the second draws nothing;
- a `ui.stack` with `overflow: "clip-start"` holding a `fill` child, a `mainSize` child and a wrapping text:
  the fill child keeps its natural size instead of taking the rest of the box, the `mainSize` child keeps
  its declared size, and the content sits at the end even though the stack says `justify: "start"`;
- that stack asking for `requiredComponentVersion: 2` with a shrinking fallback of the newest message in at
  most two lines - the layout file's `withoutStackVersion2` entry states that a reader whose `ui.stack` is
  version 1 draws that fallback and never the clipping stack;
- an explicit `overflow: "shrink"` and an unknown `overflow: "wrap"` beside it, both laid out exactly like a
  stack without the key.

Clipping itself is not a number the layout table can state: the table pins the boxes and the end
alignment, and the desktop client's layout spec (`widget-stack-clip-start.spec.ts`) checks the pixels.

## What the anchored list tree deliberately contains

- a `ui.list` with `anchor: "end"` that `fill`s the rest of the box, so it has a bounded height to scroll
  inside;
- that list asking for `requiredComponentVersion: 3` with a fallback holding the same rows in the opposite
  order and no `anchor` - the layout file's `withoutListVersion3` entry states that a reader whose `ui.list`
  is version 2 draws that fallback and never the anchored list;
- an explicit `anchor: "start"` and an unknown `anchor: "middle"` beside it, both drawn exactly like a list
  without the key;
- a horizontal list with `anchor: "end"`, which a reader leaves alone: only a vertical list follows its end.

Following itself is not a number the layout table can state: it depends on where the user has scrolled.
The table pins which lists follow, and the runtime renderer specs and the desktop client's layout spec
(`widget-list-anchor-end.spec.ts`) check the scrolling.
