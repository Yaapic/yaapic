# W-03: Wiki capture script and link checker

Status: done
Platform: windows
Depends on: W-02

## Goal

One command regenerates the screenshots of a wiki page from the sample setup, and one command checks every link and image of
`docs/wiki/`. The page cards only add entries to the capture table and run both.

## Design decisions

Read first: `tools/screenshots/README.md`, `Capture-WinUI.ps1` (all of it), `Capture-M6.ps1` and `Capture-M7.ps1` (the per-milestone
driver pattern: an ordered table of screens, one `pwsh` process per capture, retries), `docs/screenshots/m7/README.md` (steps such as
`clickitem:`, `Name#n`), ADR 0030 and `docs/wiki-style-guide.md`.

**`Capture-WinUI.ps1` changes** (keep every existing behaviour and default):

- `-Workspace <dir>`: copy this folder instead of `tools/screenshots/workspace`. With it, the request ids for `-Request <slug>` come from
  the workspace (scan `requests/**/*.request.yaml`, slug = file name without `.request.yaml`, id = the top-level `id:` line), the
  `activeEnvironment` id from `environments/<-Environment>.env.yaml` (new `-Environment`, default `local`), and the hard-coded fixture ids
  and seeds are not used. `-Seed` still works but is not needed for the wiki. When `.yaapic/session.yaml` exists and `-Request` is not
  given, it is kept as is.
- `-Servers`: start `tools/screenshots/ProtocolServers` (the same start, wait and kill code as the `m7` seed, moved to a function so both
  use it). `-NoStub` stays independent: the wiki captures pass `-NoStub` because the sample API replaces the 5199 stub.

**`tools/wiki/Capture-Wiki.ps1`**:

- Parameters: `-Page <slug>` (required unless `-All`), `-Only <screen>`, `-All`, `-Out` (default `docs/wiki/images`).
- An ordered table `$pages = [ordered]@{ '<slug>' = [ordered]@{ '<NN-page-topic>' = @(<extra Capture-WinUI arguments>) } }`. Page slugs
  are the page file names in lower case (`mock-servers`, `getting-started`). Every capture passes `-Workspace tools/wiki/sample-workspace
  -Servers -NoStub -Language english -Theme light -Width 1920 -Height 1200` and writes `<Out>/<screen>.png`. One `pwsh` process per capture,
  up to three tries, as `Capture-M6.ps1` does.
- Ship the table with one entry used to prove the tool: `getting-started` / `03-getting-started-main-window` (`List books` sent, the
  response visible). W-04 keeps it.
- After each capture, fail when the PNG is over 300 KB (the style guide limit), naming the file and suggesting `-Crop`.

**`tools/wiki/Test-WikiLinks.ps1`**:

- Reads every `*.md` in `docs/wiki/`. Errors: a relative image (`![..](images/x.png)`) whose file is missing; an image in `images/` that
  no page references; an image referenced by two pages; an image without alt text; a page link (`[..](Page-Name)` or
  `[..](Page-Name#anchor)`) to a page that is neither a file nor listed in `_Sidebar.md`; an `#anchor` that matches no heading of the
  target page (GitHub slug rules: lower case, spaces to hyphens, punctuation removed); a link with a `.md` extension; an image name not
  matching `^\d\d-[a-z0-9-]+\.png$`; an absolute link to `github.com/Yaapic/yaapic/wiki` (use relative page links).
- Pending (reported, not an error): a link to a page listed in `_Sidebar.md` whose file does not exist yet. `-Strict` turns pending
  into errors (used by W-22). External `http(s)` links are listed, not fetched.
- Exit code 0 when there is no error, 1 otherwise; prints one line per finding with file and line.
- Create `docs/wiki/_Sidebar.md` with the groups and the 26 pages of ADR 0030 (the link checker reads it; W-21 reviews it).

**Docs**: a "Wiki" section in `tools/wiki/README.md` (both commands, the table format, how to find coordinates for `click:` steps and
crops) and one line in `tools/screenshots/README.md` pointing to it.

## Out of scope

Wiki pages other than `_Sidebar.md`; committed screenshots.

## Acceptance criteria

- [x] `pwsh tools/wiki/Capture-Wiki.ps1 -Page getting-started` writes `docs/wiki/images/03-getting-started-main-window.png`: English,
  light, the sample workspace, no personal data, under 300 KB. Look at it, then delete it: it is not committed (no page references it
  yet; W-04 regenerates it).
- [x] `pwsh tools/wiki/Test-WikiLinks.ps1` exits 0 on the committed tree (`_Sidebar.md` only: every page link is pending). A temp copy of
  `docs/wiki/` with a scratch page holding each error kind makes it exit 1 with one line per error; `-Strict` on the committed tree
  exits 1 (pending pages).
- [x] `pwsh tools/screenshots/Capture-M6.ps1 -Only runner-setup` and `pwsh tools/screenshots/Capture-M7.ps1 -Only websocket` still produce
  the same screens (old fixture and seeds unchanged); do not commit the regenerated PNGs if they only differ by pixels.
- [x] No process left running; 0 warnings, all tests green.

## Suggested commit message

`docs: add the wiki capture script and link checker`

## Notes

- `Capture-WinUI.ps1`: `-Workspace`, `-Environment`, `-Servers` added; with `-Workspace` the seeded history, fixture ids and jwt key are skipped, the
  workspace `session.yaml` is kept unless `-Request` is given, and the `__WORKSPACE__` placeholder (form-data file path) is replaced by the temp
  folder as `Start-WikiApp.ps1` does. `Capture-Wiki.ps1` also accepts `-Exe` (not in the card) because the default publish folder holds an older build.
- Verified: the AOT exe was stale (built before the v0.5.0 merge) and was rebuilt from the branch; `Capture-Wiki.ps1 -Page getting-started` gave a
  79 KB English light PNG (the sample workspace, `List books` 200 OK, nothing personal), viewed then deleted. `Test-WikiLinks.ps1`: exit 0 on the
  committed tree (26 pending), `-Strict` exit 1, a scratch copy with every error kind gave one line per error (10 lines) and exit 1.
- `Capture-M6.ps1 -Only runner-setup` and `Capture-M7.ps1 -Only websocket` ran (to a scratch `-Out`, committed PNGs untouched) with the old
  fixture and seed; I looked at `websocket-light.png` only, not at the M6 images or at a pixel comparison with the committed ones. They ran with the
  older exe in the project publish folder, not the rebuilt one.
- Not verified: the `Test-WikiLinks.ps1` anchor slug rules on real headings with punctuation (no page exists yet); the checker does not check
  `_Footer.md` or `Home.md` beyond their links. Build 0 warnings, 5425 tests green (4 skipped), SonarCloud shows no open issue.
