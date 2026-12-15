# ADR 0038: AI in CI (`yaapic-cli ai`) and the CLI agent provider

Status: Accepted

See also: [ADR 0035](0035-ai-assistant.md), [ADR 0036](0036-ai-privacy-and-providers.md) (consent, redaction, keys in the vault),
[ADR 0022](0022-command-line-runner.md) (`yaapic-cli`, exit codes).

## Context

The assistant of ADR 0035 needs the workspace vault (API key), a consent stored in `.yaapic/ai.json` and an interactive preview. A CI
job has none of them, and a runner often already has an agent CLI (`claude -p`, `codex exec`, ...) signed in, which needs no API key.

## Decision

- **`yaapic-cli ai <report> --allow-ai (--agent <command> | --provider <id> --model <id> [--base-url <url>]) [--output <file>]`**
  sends a run report (`--reporter json|junit` output) to a model with the existing `ExplainResponse` prompt and prints the answer
  (stdout, or `--output`). Exit codes: 0 answered, 2 usage, 3 input, 4 provider failure, 130 canceled.
- **Consent.** `--allow-ai` is required on every call; there is no `ai.json` in CI and nothing is read from the workspace. Without it the
  command line is refused and nothing is sent.
- **Preview.** Replaced by one line on stderr (bytes, redaction count, target host or agent) in the CI log. What is sent is the report
  only: no workspace file, no variable value.
- **Redaction.** `AiRedactor` over a `FixedSecretRedactor` of the `YAAPIC_VAR_*` values and the API key, so the ADR 0036 rules (JWTs,
  bearer tokens, PEM keys) apply. The report is cut at 64 KiB.
- **API providers.** The same two adapters as the app. The key comes from `YAAPIC_AI_KEY` (the vault does not exist in the CLI); a remote
  provider without it is an input error, a loopback one needs none. The https rule of ADR 0036 applies.
- **CLI agent provider** (`AiProviderKind.CliAgent`, id `cli-agent`, `CliAgentProvider` in Infrastructure). The command line is split on
  spaces (double quotes group), started without a shell with the inherited environment; the prompt (system, then messages) is written to
  its standard input, its standard output is the answer, a non-zero exit code is an `InvalidResponse` failure carrying its stderr,
  10 minutes at most. It cannot be selected by `ai.json` (`AiProviderIds.TryParse` refuses `cli-agent`), so the app and its consent are
  unchanged.

## Accepted limits

- An agent CLI is a program the job chose to run with the report as its prompt: it may use its own tools and send data wherever its
  configuration says. Yaapic only redacts what it passes in.
- No retry, no streaming to the log, no cost estimate for an agent.
- Only the explain-a-report task exists in the CLI.
