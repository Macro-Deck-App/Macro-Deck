---
title: Button
description: A pressable tile that lays out its children like a stack and adds artwork, a ring and a press.
---

A tile the user presses. It lays out its children exactly as `ui.stack` does, and adds artwork behind
them, a ring around the edge, and the press itself.

`ui.button`

## Example

```csharp
new UiButton
{
    Key = "mute",
    Justify = UiComponentJustify.Center,
    Background = UiValue.From(() => state.Value.Face),
    Source = UiValue.From(() => state.Value.Icon),
    Fit = UiComponentImageFits.Cover,
    Events = [UiEventHandler.On(UiComponentEvents.Press, () => ToggleMute())],
    Children = [new UiTextRun { Key = "label", Text = UiText.Of("Mute"), Size = 0.14 }],
}
```

![A red button tile with a crossed-out microphone icon and the label Mute centred beneath it](../../../../assets/ui/button.png)

A tile with an icon covering its face and a centred label; a completed press calls `ToggleMute`.

## Handling a press

```csharp
Events =
[
    UiEventHandler.On(UiComponentEvents.Press, () => Run()),
    UiEventHandler.On(UiComponentEvents.LongPress, () => OpenOptions()),
],
```

Declare only the names you handle. Declaring just `Press` is how you say the button has no long-press
behaviour. A button with no events is still drawn, but accepts nothing. To show it as unavailable as well,
wrap it in a [modifier](/ui/components/modifier/#disabled) with `Disabled`.
Use `PressStart` and `PressEnd` to drive something for as long as the finger is down.

Declare `DoublePress` next to `Press` for a separate action on a double tap. The trade-off: once
`DoublePress` is declared, every single tap's `Press` arrives 400 ms late, because the reader waits to see
whether a second tap follows. A double tap sends `DoublePress` only, never `Press`. A reader that predates
`double-press` sends `Press` for each tap, so a button stays usable there.

## Artwork and ring

```csharp
Source = UiValue.From(() => state.Value.Artwork),
Fit = UiComponentImageFits.Cover,
Zoom = 1.2,
Brightness = UiValue.From(() => state.Value.Paused ? 0.6 : 1.0),
BorderStyle = UiComponentBorderStyles.Breathing,
BorderColor = "#ff3b30",
```

![A button whose face is a zoomed album cover filling the whole tile, with a thin red ring along its edge](../../../../assets/ui/button-artwork.png)

The artwork fills the whole box behind the children, so swapping the face is a property patch rather than
a rebuilt subtree. `hue-shift` and `rgb` rings cycle their own colours and ignore `BorderColor`.

`Tint = "#4f8cff"` draws the artwork as a silhouette in that colour: every pixel keeps its own
transparency, so a white icon on a transparent background becomes a blue icon, while an image without
transparency becomes a solid rectangle. A reader that does not know `tint` draws the artwork in its own
colours, and so does one whose engine can neither filter nor mask. The tint is drawn on the artwork itself,
so changing it does not restart an animated picture, except on an engine that can only mask, where the mask is
a second image with a play of its own. Tint is unrelated to the press feedback.

## A second artwork

```csharp
Source = UiValue.From(() => state.Value.Artwork),
SecondarySource = UiValue.From(() => state.Value.Muted ? mutedBadge : null),
SecondaryZoom = 0.4,
SecondaryOffsetX = 0.3,
SecondaryOffsetY = -0.3,
SecondaryPlacement = UiComponentArtworkPlacements.Front,
```

`SecondarySource` draws a second picture across the same box, in front of `Source` or behind it as
`SecondaryPlacement` says, with its own `SecondaryFit`, `SecondaryZoom`, `SecondaryOffsetX`,
`SecondaryOffsetY`, `SecondaryOpacity` and `SecondaryTint`. Each one means what its `Source` counterpart
means, for the second picture alone. A badge in a corner, a status overlay or a frame behind an icon needs
no extra child and no extra element.

Some things stay with `Source` only, on purpose:

- `Brightness`, `Saturation` and `Transition` apply to `Source` alone. The second artwork is drawn at its
  own colours and brightness, and a new `SecondarySource` replaces the old one without a crossfade.
- The second artwork has no framing rule of its own: a new `SecondarySource` and new secondary values apply
  together as soon as they arrive.
- A reader that predates the second artwork draws `Source` alone and ignores every `Secondary` property, so
  never put the only meaningful picture there.

## Filling the tile

```csharp
new UiButton { Key = "backdrop", Fill = true, Corner = UiComponentButtonCorners.Tile, /* ... */ }
```

A button that is the whole tree already takes the tile's corner. A nested full-bleed button asks for it
with `Corner = Tile`; otherwise it rounds itself by a share of its own height and cuts an arc across the
tile.

## Properties

| Property | Values | Default (absent) | Meaning |
|---|---|---|---|
| `Direction` (`direction`) | `vertical`, `horizontal` | `vertical` | The layout axis for children. |
| `Justify` (`justify`) | `UiComponentJustify` | `start` | How free space is distributed on the main axis. |
| `Align` (`align`) | `UiComponentAlignments` | `stretch` | How children align on the cross axis. |
| `Gap` (`gap`) | length | No gap | The gap between children. |
| `Padding` (`padding`) | length | No padding | Inner padding on every edge. |
| `Background` (`background`) | `#rrggbb` or `transparent` | The reader's own accent colour | The button's face - unlike a stack, a button always has one. `transparent` asks for no face at all, and on the widget's root also removes the tile face behind it. |
| `Source` (`source`) | resource | None | Artwork drawn across the whole box behind the children. |
| `Transition` (`transition`) | `crossfade` | The new artwork replaces the old without a fade | How a change of `Source` is drawn. |
| `Fit` (`fit`) | `contain`, `cover` | `contain` | How the artwork fills the box. |
| `Zoom` (`zoom`) | `0.1..4` | `1` | Scales the artwork about its own centre. |
| `OffsetX` (`offsetX`) | `-1..1` | `0` | Shifts the artwork across by a fraction of the element's width, after `Zoom`. |
| `OffsetY` (`offsetY`) | `-1..1` | `0` | Shifts the artwork down by a fraction of the element's height, after `Zoom`. |
| `Opacity` (`opacity`) | `0..1` | Fully opaque | How opaque the artwork is drawn. |
| `Brightness` (`brightness`) | `0..2` | `1` | Multiplies the artwork's luminance. |
| `Saturation` (`saturation`) | `0..2` | `1` | Multiplies the artwork's saturation. |
| `Tint` (`tint`) | `#rrggbb` | The artwork's own colours | Draws the artwork in this colour, keeping each pixel's transparency. |
| `SecondarySource` (`secondarySource`) | resource | None | A second artwork drawn across the same box, in front of or behind `Source`. |
| `SecondaryFit` (`secondaryFit`) | `contain`, `cover` | `contain` | How the second artwork fills the box. |
| `SecondaryZoom` (`secondaryZoom`) | `0.1..4` | `1` | Scales the second artwork about its own centre. |
| `SecondaryOffsetX` (`secondaryOffsetX`) | `-1..1` | `0` | Shifts the second artwork across, after `SecondaryZoom`. |
| `SecondaryOffsetY` (`secondaryOffsetY`) | `-1..1` | `0` | Shifts the second artwork down, after `SecondaryZoom`. |
| `SecondaryOpacity` (`secondaryOpacity`) | `0..1` | Fully opaque | How opaque the second artwork is drawn. |
| `SecondaryTint` (`secondaryTint`) | `#rrggbb` | Its own colours | Draws the second artwork in this colour, keeping each pixel's transparency. |
| `SecondaryPlacement` (`secondaryPlacement`) | `front`, `behind` | `front` | Whether the second artwork is drawn over `Source` or under it. An unknown value draws `front`. |
| `BorderStyle` (`borderStyle`) | `static`, `heartbeat`, `breathing`, `blink`, `comet`, `ants`, `hue-shift`, `rgb` | No ring - no value spells "off" | How the ring is drawn. |
| `BorderColor` (`borderColor`) | `#rrggbb` | The style's own colour | The ring's tint, ignored by `hue-shift` and `rgb`. |
| `Corner` (`corner`) | `tile` | `0.12` of the button's own height | How round the button's own corners are. |

Enum values live in `UiComponentImageFits`, `UiComponentImageTransitions`, `UiComponentArtworkPlacements`,
`UiComponentBorderStyles` and `UiComponentButtonCorners`. For `background`'s default see [Colours and text](/ui/concepts/theming/).

## Events

| Event | Fires when | Payload |
|---|---|---|
| `press` (`UiComponentEvents.Press`) | The user completed a press without holding it | None |
| `long-press` (`UiComponentEvents.LongPress`) | The press was still held after 600 ms | None |
| `press-start` (`UiComponentEvents.PressStart`) | The press began | None |
| `press-end` (`UiComponentEvents.PressEnd`) | The press ended, however it ended | None |
| `double-press` (`UiComponentEvents.DoublePress`) | A second tap completed shortly after the first; the taps send no `press` | None |

## Children

Any elements, any number, laid out as `ui.stack` lays out its children along `direction`.

## Layout

Identical to `ui.stack`: `direction`, `justify`, `align`, `gap` and `padding` divide the button's content
box among its children. On its parent's main axis a button follows the ordinary rule - `MainSize` or
`Fill` if declared, otherwise its content extent. See [Sizing](/ui/concepts/sizing/).

## Reader behaviour

- **Interaction only where declared.** A button with no events is drawn but accepts nothing.
- **`press` is primary.** A reader that implements one press name implements `press`. It never infers
  `press` from a `press-start`/`press-end` pair, never sends `press` in an interaction where `long-press`
  already fired, and never sends a name the node did not declare.
- **`press-end` always follows `press-start`**, including when the pointer left the element or the gesture
  was cancelled.
- **Double tap:** only with `double-press` declared, a completed tap holds its `press` for 400 ms. A second
  press starting within that window and within 24 px of the first tap, and released before the long-press
  threshold, sends `double-press` after its `press-end`, and neither tap sends `press`. If the second press
  becomes a long press or is cancelled, the held `press` is sent at that moment, after the second press's
  `press-start`. A second press starting farther away sends the held `press` first and counts as a new first
  tap. Without `double-press` declared, `press` is never delayed. This is a pointer reader's rule: a press
  from a hardware deck reaches your tree as `press` for every tap, never as `double-press`. The same rule applies to any
  other node that declares a press name. The slider's own `double-press` rule is different; see
  [Slider](/ui/components/slider/).
- **Press feedback is local and immediate:** tint the whole element white at `0.2` alpha, fade in over
  `20 ms`, out over `140 ms`, visible at least `60 ms`. Never wait for the producer before painting.
- **Paint order:** `background`, the second artwork when it is `behind`, artwork, the second artwork when
  it is `front`, children, press feedback, ring. The layer order is fixed by `secondaryPlacement`, never by
  which artwork arrived or loaded first.
- **Framing belongs to its artwork:** without a `transition`, a new `source` that arrives together with new
  `fit`, `zoom`, `offsetX`, `offsetY`, `opacity`, `brightness`, `saturation` or `tint` values keeps the outgoing
  artwork drawn with its own values until the incoming artwork can be drawn, then switches the artwork and its
  values in the same frame. A new value for an unchanged `source` applies at once.
- **Animated artwork** follows [Animated pictures](/ui/reference/resources/#animated-pictures): its own
  timeline, never restarted by a change of its look.
- **Transparent face:** a `background` of `transparent` paints nothing instead of the accent colour. On a
  button that is the widget's root, draw the tile without its face fill and shadow too. Any other value
  that is not `#rrggbb` still falls back to the accent colour, and a modifier's `background` stays
  `#rrggbb` only.
- **Ring:** a fixed `2` device-independent units along the inner edge, following the corner radius - the
  one length not relative to the basis. Looping styles are phase-locked to Macro Deck's shared clock and
  keep animating regardless of the viewer's reduced-motion preference.
- **Corner:** absent means `0.12` of the button's own height, except a button that is the whole widget tree,
  which takes the tile's corner. An older reader ignores `corner` and paints its own corner.
- The button conformance fixtures in `ui-model/fixtures/component-profile/` pin the exact event ordering.

## See also

- [Events](/ui/concepts/events/)
- [State and bindings](/ui/concepts/state-and-bindings/)
- [Stack and layer](/ui/components/stack-and-layer/)
