# M9-25: Docs: flows

Status: done
Platform: any
Depends on: M9-14, M9-21, M9-23, M9-96, M9-99

## Goal

Document flows for contributors and users: architecture, automation guide, command line, file format and the user wiki.

## Design decisions

- Read first: ADR 0030 and `docs/wiki-style-guide.md`; M6-60, M7-71 (milestone docs cards); `docs/architecture.md`,
  `docs/automation.md`, `docs/file-format.md` (the "Flow file" section from M9-06), `docs/wiki/` (`Home.md`, `_Sidebar.md`, the Runner
  and command-line pages), `README.md`.
- `docs/architecture.md`: `Yaapic.Core.Flows` (runner, values, reports, `Canvas` geometry), `Yaapic.Domain.Flows`,
  `Yaapic.ViewModels.Flows`, the canvas split (geometry in Core, interaction in ViewModels, rendering in the apps).
- `docs/automation.md`: a "Flows" section: node kinds and ports, payloads, variables (flow layer, locals copied after a node), loops and
  the step guard, error ports, results and reports, one run at a time, sub-flows (interface, input and output mapping, isolated
  scope, depth limit, nested results); link ADRs 0031, 0032 and 0037.
- Command-line docs (where `yaapic-cli run` is documented): the `flow` command, options, exit codes, an example CI step.
- `docs/file-format.md`: the variable precedence paragraph mentions the flow layer (same place as iteration data).
- Wiki: a `Flows.md` page (what a flow is, building one on the canvas with mouse and keyboard, each node kind, reusing a flow as a
  sub-flow with inputs and outputs, running, results, exporting, the command line) with placeholders for the screenshots of M9-26 following the style guide; `_Sidebar.md` and `Home.md`
  link it.
- `README.md` feature list: flows.

## Out of scope

Screenshots (M9-26).

## Acceptance criteria

- [x] Every document above updated; links resolve (relative links checked by hand or with the wiki link check of W-23).
- [x] No code changed; 0 warnings, all tests green.

## Suggested commit message

`docs: document flows`
