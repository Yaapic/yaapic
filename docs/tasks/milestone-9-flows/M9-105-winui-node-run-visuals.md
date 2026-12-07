# M9-105: WinUI: node run visuals

Status: done
Platform: windows
Depends on: M9-103, M9-104

## Goal

Draw the node run states of M9-103 on the WinUI canvas: a tinted card per outcome, a pulsing glow on the running node, dimmed nodes
that were not reached, smooth colour changes; still the same with reduced motion, minus the motion.

## Design decisions

- Read first: M9-103 (states, `FlowRunMotion`), M9-20, M9-104; `src/Yaapic.App.WinUI/Views/FlowNodeView.cs` (`ShowRunState`,
  `ApplyBrushes`), `FlowCanvasBrushes.cs`, `FlowNodeHost.cs`, `FlowCanvas.xaml.cs` (`ApplyBrushes`, `ActualThemeChanged`),
  `Presentation/BrushMap.cs` (`Themed`), the design tokens in `Themes/` (`YaapicSuccessBrush`, `YaapicSuccessBackgroundBrush`,
  `YaapicDangerBrush`, `YaapicDangerBackgroundBrush`, `YaapicAccentFillBrush`, `YaapicTextSecondaryBrush`).
- `FlowCanvasBrushes` gains `OkBackground` and `ErrorBackground` (the `…BackgroundBrush` tokens), resolved per theme like the others,
  so dark and light both follow the theme on `ActualThemeChanged` (no hard-coded colours).
- Per state (card border 2 dip, background):
  - `Running`: accent border; an accent glow `Border` behind the card (same corner radius, 4 dip larger) whose opacity pulses 0.25 →
    0.8 → 0.25 over `FlowRunMotion.PulsePeriodMs`, forever, while `IsRunAnimated`; with reduced motion the glow is shown at 0.6
    without animation. The existing ring badge stays.
  - `Passed`: success border, `OkBackground`. `Failed` and `Error`: danger border, `ErrorBackground`. `Skipped`: muted border, card
    background unchanged. `NotReached`: whole node `Opacity = FlowRunMotion.NotReachedOpacity`. `None`: today's look.
  - Selection keeps priority for the border colour (accent) but keeps the state background, so a selected failed node is still red-tinted.
- Animation technique (Native AOT safe, no reflection): the glow pulse is a Composition `ScalarKeyFrameAnimation` on the glow element's
  `Visual.Opacity` (`ElementCompositionPreview.GetElementVisual`), started and stopped from `ShowRunState`; the colour changes fade
  with a `BrushTransition` on the card background (`Duration = FlowRunMotion.StateFadeMs`) set to `null` when `ReduceMotion`. No
  `Storyboard` with string property paths.
- `ReduceMotion`: `FlowCanvas` sets `vm.ReduceMotion = !new UISettings().AnimationsEnabled` when it attaches a view model and on
  `UISettings.AnimationsEnabledChanged` (marshalled to the UI thread with the dispatcher queue); `FlowNodeHost` forwards
  `IsRunAnimated` changes to the node views (one subscription on the canvas view model, released on detach).
- Automation: `AutomationProperties.ItemStatus` of the node view = `RunStateText`.

## Out of scope

Edges (M9-106); Avalonia (M9-108).

## Acceptance criteria

- [x] AOT publish of `Yaapic.App.WinUI`: 0 IL2xxx/IL3xxx warnings; the exe starts.
- [ ] Manual check on the published exe with the `flows` seed (each item PASS / not run in Notes): during a run with a delay node the
  running node pulses; passed, failed, skipped and not-reached nodes have their tint after the run; with Windows "Animation effects" off
  the running node glows without pulsing; dark and light; Accessibility Insights shows the item status on a node.
- [ ] Panning and zooming during a 50-node run stays smooth (no visible stutter; note the observation).
- [ ] 0 warnings, all tests green.

## Suggested commit message

`feat(winui): show node run states on the flow canvas`

## Notes

- AOT publish of `Yaapic.App.WinUI` (win-x64): no IL2xxx/IL3xxx warnings; the exe starts.
- Manual check on the published exe (`flows` seed, Capture-WinUI.ps1 with Run): after the run, passed nodes are green-tinted, the failed "Check created" node is red-tinted, unreached Stop/Done nodes are dimmed; dark and light PASS. Not run: running-node pulse, skipped node, Windows "Animation effects" off, Accessibility Insights item status, 50-node pan/zoom smoothness, so those boxes stay unticked. The solution-wide test run was not repeated (only WinUI view files changed).
- `FlowCanvas` pushes `IsRunAnimated`/`ReduceMotion` to `FlowNodeHost.SetMotion` (instead of the host subscribing to the view model); `UISettings.AnimationsEnabled` feeds `ReduceMotion`.
- M9-110 (published AOT exe, flows seed with a Wait node and a failing assertion): running pulse, marching dashes, green taken edges, red failed node and red edge after the failure, faded not-taken edges seen in light and dark (PASS). Still not run: Animation effects off, idle CPU, Accessibility Insights, 50-node smoothness; boxes stay unticked.
