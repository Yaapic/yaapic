# M9-35: Core: plugin package rules and content hash

Status: done
Platform: any
Depends on: M9-31

## Goal

The pure checks every plugin's files pass, whether they come from a ZIP or a folder on disk, and the content hash that binds an
approval to exact files (ADR 0034, "Packages and folders", "Trust and consent").

## Design decisions

- Read first: ADR 0034.
- `src/Yaapic.Core/Plugins/Packages/`:
  - `PluginFile(string Path, ReadOnlyMemory<byte> Content)` (sealed record; `Path` relative with `/`).
  - `PluginPackage(IReadOnlyList<PluginFile> Files)` (sealed record): `PluginFile? Find(string path)` (ordinal),
    `PluginFile Manifest` (the root `plugin.yaml`; throws `InvalidOperationException` when absent).
  - `PluginPackageRules` (static): constants `MaxFiles = 200`, `MaxTotalBytes = 10 * 1024 * 1024`, `MaxFileBytes = 5 * 1024 * 1024`,
    `MaxCompressionRatio = 100`, `MaxSegmentLength = 100`, `MaxPathLength = 260`, `ManifestFileName = "plugin.yaml"`.
    `bool IsSafePath(string path, out string? error)` (every ADR 0034 path rule, one message each, EN and FR: "Unsafe path in the
    plugin: {0}." with the rule as a second sentence, for example "Paths cannot contain '..'.");
    `IReadOnlyList<string> Check(IReadOnlyList<(string Path, long Size)> entries)`: path rules, duplicates ignoring case ("Two
    files differ only by case: {0} and {1}."), counts and sizes ("The plugin has more than 200 files.", "The plugin is larger than
    10 MiB.", "{0} is larger than 5 MiB."), missing root `plugin.yaml` ("The plugin has no plugin.yaml at its root."). Returns all
    problems, empty when valid.
  - `PluginContentHash` (static): `string Compute(IEnumerable<PluginFile> files)`: files sorted by ordinal path; for each, UTF-8 path
    bytes, `\n`, decimal length, `\n`, content; SHA-256 over the whole stream (incremental `IncrementalHash`, no concatenated
    buffer); lower-case hex.
  - `PluginPackageException(string message)` (`Exception`): thrown by readers (M9-37) with one of the messages above or a reader
    message.

## Out of scope

ZIP reading, compression ratio measurement and symlink detection (M9-37, they need the archive), the manifest (M9-34).

## Acceptance criteria

- [x] Tests in `Yaapic.Core.Tests/Plugins/PluginPackageRulesTests.cs`: one case per path rule (`..`, `.`, empty segment, leading `/`,
  `C:`, `\`, each forbidden character, control character, long segment, long path, `CON`, `nul.txt`, `COM1`, `LPT9.js`), valid
  nested paths, duplicates by case, the three size limits at the limit and one byte over, missing `plugin.yaml`, `plugin.yaml` only
  in a sub-folder.
- [x] `PluginContentHashTests`: a fixed expected hex for a two-file package; order-independent input; changing one byte, renaming a
  file, adding an empty file each change the hash; an empty file list has the SHA-256 of nothing.
- [x] Strings in both language files; architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): add plugin package rules and content hash`
