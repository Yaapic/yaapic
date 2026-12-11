<#
.SYNOPSIS
  Mirrors docs/wiki into the GitHub wiki repository and shows what would change; pushes only with -Push.
.DESCRIPTION
  Default (dry run): clones the wiki repository into %TEMP%\yaapic-wiki-publish-<guid> (or reuses -Clone), mirrors docs/wiki
  into it (copies every file, deletes wiki files that are not in docs/wiki, never touches .git), prints git status and
  git diff --stat plus the clone path, and stops.
  -Push: refuses unless the clone has changes, commits "Update the wiki from <short hash>" GPG-signed (no trailer) and pushes.
  The push is the product owner's decision: never run -Push without their explicit approval.
  If the clone fails, the wiki probably does not exist yet: GitHub creates it only after the first page is saved in the web UI.
.PARAMETER Remote
  The wiki repository (default the Yaapic wiki); a local path works for tests.
.PARAMETER Clone
  An existing clone to reuse instead of a fresh one.
.PARAMETER Push
  Commit and push the mirrored changes.
.PARAMETER RawImageUrls
  Rewrites "](images/" to raw.githubusercontent.com URLs in the clone only (fallback of ADR 0030). Off by default.
.PARAMETER Gpg
  The gpg.exe that holds the signing key (the default git gpg.program lacks it).
#>
param(
  [string]$Remote = 'https://github.com/Yaapic/yaapic.wiki.git',
  [string]$Clone,
  [switch]$Push,
  [switch]$RawImageUrls,
  [string]$Gpg = 'C:/Program Files (x86)/GnuPG/bin/gpg.exe'
)
$ErrorActionPreference = 'Stop'
function Invoke-Git { & git @args; if ($LASTEXITCODE -ne 0) { throw "git $($args -join ' ') failed ($LASTEXITCODE)" } }

$repo = (git rev-parse --show-toplevel)
$src = Join-Path $repo 'docs/wiki'
if (-not $Clone) {
  $Clone = Join-Path ([IO.Path]::GetTempPath()) "yaapic-wiki-publish-$([guid]::NewGuid())"
  # autocrlf off: the wiki stores LF, like docs/wiki.
  & git clone -c core.autocrlf=false $Remote $Clone
  if ($LASTEXITCODE -ne 0) {
    Write-Host "Cannot clone $Remote. The wiki probably does not exist yet: GitHub creates it only after the first page is saved in the web UI (product owner's action)."
    exit 1
  }
}

# Mirror: remove everything but .git, then copy docs/wiki.
Get-ChildItem $Clone -Force | Where-Object Name -ne '.git' | Remove-Item -Recurse -Force
Copy-Item "$src/*" $Clone -Recurse -Force

if ($RawImageUrls) {
  foreach ($f in Get-ChildItem $Clone -Filter *.md) {
    $text = [IO.File]::ReadAllText($f.FullName)
    [IO.File]::WriteAllText($f.FullName, $text.Replace('](images/', '](https://raw.githubusercontent.com/wiki/Yaapic/yaapic/images/'))
  }
}

Invoke-Git -C $Clone add -A
Invoke-Git -C $Clone status --short
Invoke-Git -C $Clone diff --cached --stat
Write-Host "Clone: $Clone"
if (-not $Push) { return }

if (-not (git -C $Clone status --porcelain)) { throw 'Nothing to publish: the clone has no changes.' }
$hash = git -C $repo rev-parse --short HEAD
$name = git -C $repo config user.name; $mail = git -C $repo config user.email; $key = git -C $repo config user.signingkey
Invoke-Git -C $Clone -c user.name=$name -c user.email=$mail -c user.signingkey=$key -c gpg.program=$Gpg commit -S -m "Update the wiki from $hash"
Invoke-Git -C $Clone push origin HEAD
