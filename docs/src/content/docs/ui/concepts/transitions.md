---
title: Transitions
description: Let the client animate a change of position, scale, rotation, opacity or text colour, so a view sends one patch per change instead of one per frame.
---

A `UiTransition` on a node tells every reader to draw a change of that node's values over a duration
and on a curve, at its own frame rate. Your view sends the new value once; the reader animates there.
Streaming the in-between values as patches is limited by the update rate of a session and is sent once
per device, so it never looks smooth. A transition does.

## Example

A lyrics line that slides up one slot when the next line starts:

```csharp
new UiTransform
{
    Key = $"line-{line.Index}",
    OffsetY = UiValue.From(() => line.Index - current.Value),
    Transition = UiTransition.Of(TimeSpan.FromMilliseconds(600), UiComponentEasings.EaseOut),
    Children =
    [
        new UiTextRun
        {
            Key = "words",
            Text = line.Words,
            Role = UiValue.From(() => line.Index == current.Value
                ? UiComponentTextRoles.Primary
                : UiComponentTextRoles.Secondary),
            Transition = UiTransition.Of(TimeSpan.FromMilliseconds(600)),
        },
    ],
}
```

When `current` changes, every line moves up and the new current line brightens, all in one patch.

## What a transition animates

| Element | Animated values | Wire key |
|---|---|---|
| [`UiTransform`](/ui/components/transform/) | `Rotation`, `Zoom`, `OffsetX`, `OffsetY` | `transition` on `ui.transform` |
| [`UiModifier`](/ui/components/modifier/) (wrapper) | `Opacity`, the dimming of `Disabled` included | `transition` on `ui.modifier` |
| [`UiTextRun`](/ui/components/text/) | The run's colour, from `Color` or `Role`; a theme switch moves a role's colour the same way | `transition` on `ui.text` |

Everything else changes at once: a transform's pivot, layout, text, a span's own colour.

A change that arrives while a transition is still running starts from the value shown at that moment,
so nothing jumps.

`Transition` is a wrapper member of `UiModifier`. A modifier that sets only `Transition` wraps any element
in a node of its own that fades in and out; a modifier that sets only node modifiers and gains a
`Transition` becomes a wrapper, so its child may no longer set `MainSize`, `Fill`, `ColumnSpan` or `RowSpan` - see
[Modifier](/ui/components/modifier/).

## Duration and easing

`UiTransition.Of(duration, easing)` takes a duration from 1 ms to 10 s, rounded to whole milliseconds,
and throws outside that range. The easing defaults to `UiComponentEasings.EaseOut`.

| `UiComponentEasings` | Wire value | Curve |
|---|---|---|
| `Linear` | `linear` | Constant speed: `cubic-bezier(0, 0, 1, 1)` |
| `EaseIn` | `easeIn` | Starts slowly: `cubic-bezier(0.42, 0, 1, 1)` |
| `EaseOut` | `easeOut` | Settles at the end: `cubic-bezier(0, 0, 0.58, 1)` |
| `EaseInOut` | `easeInOut` | Starts and ends slowly: `cubic-bezier(0.42, 0, 0.58, 1)` |

The value can be bound like any other: `Transition = UiValue.From(() => ...)`.

## Appearing and leaving

A node with a transition also fades in from fully transparent when it appears under a parent that is
already drawn, and fades out when it is removed from a parent that stays: it keeps being drawn where it
was, out of layout, so its siblings take their new places at once and can run their own transitions.
While it fades out it takes no presses and is hidden from assistive technology. A key that comes back
while its old node is still fading out replaces it at once and fades in again.

The tree's first draw does not fade, and neither do the descendants of a node that appears or leaves.
A layout that [`UiResponsive`](/ui/components/responsive/) switches to is a node that appears, so a
variant whose root carries a transition fades when the box changes.
[`UiFirstFit`](/ui/components/first-fit/) keeps every candidate drawn and only shows another, so its
switch does not fade. A leaving node that holds live media, such as a video stream or a chart, may show
blank or load its picture again while it fades.

## Reduced motion

A reader honours the device's reduced-motion setting: every change, appearance and removal is drawn at
once, as if no transition were declared. A view needs no reduce-motion option of its own for this.

## On the wire

```json
{
  "type": "ui.transform",
  "properties": { "offsetY": -1, "transition": { "duration": 600, "easing": "easeOut" } }
}
```

A reader draws no transition for a `duration` that is missing, not a number or not greater than `0`,
caps one above `10000` at `10000`, and draws an `easing` it does not know as `linear`. On `ui.image` and
`ui.button` the same `transition` key keeps its own meaning, the `crossfade` string - see
[Image](/ui/components/image/).

## Older readers

A reader that predates transitions ignores the key and jumps to each new value, as before. A reader that
draws still pictures, such as a hardware key, draws the new value. See
[Compatibility](/ui/reference/compatibility/#additions-that-moved-no-version).

## See also

- [Reactive updates](/ui/concepts/reactive-updates/)
- [Transform](/ui/components/transform/)
- [Modifier](/ui/components/modifier/)
- [Text](/ui/components/text/)
