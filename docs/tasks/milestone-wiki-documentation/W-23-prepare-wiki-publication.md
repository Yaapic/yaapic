# W-23: Prepare the wiki publication (push only with the product owner's approval)

Status: todo
Platform: any
Depends on: W-22

## Goal

A script that mirrors `docs/wiki/` into the GitHub wiki repository and shows exactly what would change, and a documented hand-over. The
push itself is **not** part of this card: it happens only when the product owner explicitly approves it in the session.

## Design decisions

- `tools/wiki/Publish-Wiki.ps1` (PowerShell 7): parameters `-Remote` (default `https://github.com/Yaapic/yaapic.wiki.git`), `-Push`.
  Without `-Push` (the default): clone the wiki repository into `%TEMP%\yaapic-wiki-publish-<guid>` (or reuse a given `-Clone <dir>`),
  mirror `docs/wiki/` into it (copy every file, delete wiki files that are not in `docs/wiki/`, never touch `.git`), run
  `git status --short` and `git diff --stat`, print the clone path, and stop. With `-Push`: refuse unless the clone has changes, commit
  with the message `Update the wiki from <main repo short hash>`, GPG-signed (pass `-c gpg.program=...` the same way the main repository
  commits are made; never `--no-gpg-sign`), and push. No trailer in the commit message.
- If the clone fails because the wiki was never created (GitHub only creates `yaapic.wiki.git` after the first page is saved in the web
  UI), the script says so and stops; creating that first page is the product owner's action.
- Image paths: after the dry run, open the mirrored `Home.md` in the clone and check every image path is `images/<file>`. Document in
  `tools/wiki/README.md` the check to do right after the first real push: open the wiki Home page on GitHub and confirm images render;
  if they do not, the fallback of ADR 0030 (raw.githubusercontent.com URLs) is applied with a `-RawImageUrls` switch of the script,
  which rewrites `](images/` in the clone only (implement the switch now, off by default).
- `tools/wiki/README.md`, "Publish" section: the dry run, the approval rule, the push command, the post-push check, and how to update the
  wiki after a later release (rerun the capture of changed pages, W-22's checks, then the dry run).

## Out of scope

Running `-Push`, creating the wiki in the GitHub UI, changing repository settings (wiki visibility, who can edit).

## Acceptance criteria

- [ ] A dry run (no `-Push`) against the real remote clones, mirrors and prints the diff, or, if the wiki does not exist yet, stops with
  the documented message; the output is summarised in the Notes.
- [ ] `-RawImageUrls` rewrites the image links in a test clone only; `docs/wiki/` is unchanged.
- [ ] Nothing was pushed to the wiki repository; the card's Notes say so and give the exact command the product owner can approve.
- [ ] 0 warnings, all tests green.

## Suggested commit message

`docs: add the wiki publication script`

## Notes
