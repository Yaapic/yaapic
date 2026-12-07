# M9-108: Avalonia: node run visuals

Status: todo
Platform: unix
Depends on: M9-105, M9-107

## Goal

The Avalonia counterpart of M9-105: node run states of M9-103 drawn on the Avalonia canvas with the same colours, pulse, dimming and
reduced-motion rule.

## Design decisions

- Read first: M9-103, M9-105 (state table and its Notes); `src/Yaapic.App.Avalonia/Views/FlowNodeView.cs` (`ShowRunState`,
  `ApplyBrushes`, `ActualThemeVariantChanged`), `Controls/FlowBrushes.cs` (`Find`), `Views/FlowCanvas.axaml(.cs)`.
- Same state table as M9-105 (border, background from `YaapicSuccessBackgroundBrush` / `YaapicDangerBackgroundBrush`, not-reached
  opacity, selection priority), brushes looked up with `FlowBrushes.Find` so dark and light follow `ActualThemeVariantChanged`.
- Pulse: a glow `Border` behind the card animated with an `Avalonia.Animation.Animation` built in code (`IterationCount =
  IterationCount.Infinite`, `Duration = FlowRunMotion.PulsePeriodMs`, key frames on `Visual.OpacityProperty` 0.25 / 0.8 / 0.25), run with
  a `CancellationTokenSource` that `ShowRunState` cancels when the node leaves `Running` or `IsRunAnimated` turns false. Colour fades:
  `Transitions` with a `BrushTransition` on the card `Background` (`FlowRunMotion.StateFadeMs`), cleared when `ReduceMotion`. Property
  references are `StyledProperty` fields, no reflection, AOT safe.
- `ReduceMotion`: Avalonia exposes no reduced-motion setting, so the canvas sets `vm.ReduceMotion` from the environment variable
  `YAAPIC_REDUCE_MOTION` (`1` or `true`), with a `shortcut:` comment (no OS query on macOS/Linux; upgrade when Avalonia exposes one).
  Document the variable in M9-110.
- Automation: `AutomationProperties.ItemStatus` of the node view = `RunStateText`.

## Out of scope

Edges (M9-109).

## Acceptance criteria

- [ ] AOT publish of `Yaapic.App.Avalonia` for the host RID: 0 IL2xxx/IL3xxx warnings; the exe starts and exits cleanly.
- [ ] Runtime check on macOS or Linux (the M9-105 manual list, reduced motion through the variable); if not possible, say so in Notes
  and tick only the build and AOT items.
- [ ] 0 warnings, all tests green.

## Suggested commit message

`feat(avalonia): show node run states on the flow canvas`
