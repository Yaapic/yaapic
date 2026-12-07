# M9-93: Infrastructure: sub-flow keys in the flow file

Status: done
Platform: any
Depends on: M9-91

## Goal

Read and write the flow interface and the `flow` node settings in `flows/<slug>.flow.yaml` (ADR 0037, "File format"), keeping files
without sub-flows byte-identical.

## Design decisions

- Read first: ADR 0037; M9-06; `src/Yaapic.Infrastructure/Storage/FlowFileDto.cs`, `FlowYamlSerializer.cs`, `FileFlowStore.cs`;
  `tests/Yaapic.TestDoubles/InMemoryFlowStore.cs`; `docs/file-format.md` ("Flow file").
- DTOs (`[YamlObject]`): `FlowFileDto` gains `inputs` (`FlowInputFileDto`: `name`, `default`) and `outputs` (`FlowOutputFileDto`:
  `name`) after `variables`; `FlowNodeFileDto` gains `flow` (GUID text), `inputs` (reuse `FlowAssignmentFileDto`) and `outputs`
  (`FlowOutputMappingFileDto`: `output`, `variable`) after `assignments`.
- Writing: the flow-level `inputs`/`outputs` only when non-empty; `default` omitted when null (required input), written as `''` when
  empty; node keys `flow`, `inputs`, `outputs` only for kind `flow`, the lists only when non-empty. Reading: a missing `default` is
  null; a `flow` value that is not a GUID leaves `FlowId` null (the validator reports `subFlowMissingId`); the version stays 1.
- `InMemoryFlowStore` needs no change beyond compiling (it stores records); check it.
- `docs/file-format.md`, "Flow file": the new keys, the required-input rule and the node example of ADR 0037.

## Out of scope

Validation (M9-91, M9-92), running.

## Acceptance criteria

- [x] Tests in `Yaapic.Infrastructure.Tests`: round trip of a flow with inputs (required, empty default, non-empty default) and outputs,
  and of a `flow` node with input and output mappings; the YAML text of the two ADR 0037 snippets matches expected literals; the M9-06
  expected literal of the ADR 0031 example is unchanged (no new key written); a `flow` node with an invalid GUID reads with a null
  `FlowId`.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green; no IL2xxx/IL3xxx in the build.

## Suggested commit message

`feat(infrastructure): store sub-flows in flow files`
