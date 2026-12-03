<#
.SYNOPSIS
  Publishes docs/wiki of a committed ref to the GitHub wiki repository.
.DESCRIPTION
  Takes the committed content of docs/wiki at -Ref (git archive, so uncommitted edits are never published), copies
  *.md and images/ into a fresh clone of the wiki repository (outside the repository, in the temp folder), commits
  with a GPG signature and no trailer, and pushes to master. The clone is deleted at the end.
  Home.md: while docs/wiki has no Home.md (until card W-21), a temporary index of the published pages is generated
  from the links of _Sidebar.md whose page exists. Pages removed from docs/wiki are not removed from the wiki.
.PARAMETER Ref
  The commit to publish (default HEAD). Push the branch first so the published pages match the remote.
.PARAMETER Message
  The commit message, for example 'docs: publish wiki pages W-08'.
.PARAMETER WikiUrl
  The wiki repository (default the Yaapic wiki); a local path works for a dry run.
.PARAMETER Gpg
  The gpg.exe that holds the signing key (the default git gpg.program lacks it).
#>
param(
  [string]$Ref = 'HEAD',
  [Parameter(Mandatory)][string]$Message,
  [string]$WikiUrl = 'https://github.com/Yaapic/yaapic.wiki.git',
  [string]$Gpg = 'C:/Program Files (x86)/GnuPG/bin/gpg.exe'
)
$ErrorActionPreference = 'Stop'
function Invoke-Git { & git @args; if ($LASTEXITCODE -ne 0) { throw "git $($args -join ' ') failed ($LASTEXITCODE)" } }

$repo = (git rev-parse --show-toplevel)
$tmp = Join-Path ([IO.Path]::GetTempPath()) ("wiki-" + [guid]::NewGuid())
New-Item -ItemType Directory $tmp | Out-Null
try {
  $dst = "$tmp/clone"
  # autocrlf off: the wiki stores LF, like docs/wiki.
  Invoke-Git clone -c core.autocrlf=false $WikiUrl $dst
  Invoke-Git -C $repo archive --format=zip $Ref docs/wiki -o "$tmp/wiki.zip"
  Expand-Archive "$tmp/wiki.zip" -DestinationPath $tmp
  $src = "$tmp/docs/wiki"
  Get-ChildItem $src -Filter *.md | Copy-Item -Destination $dst -Force
  if (Test-Path "$src/images") {
    New-Item -ItemType Directory "$dst/images" -Force | Out-Null
    Copy-Item "$src/images/*" "$dst/images" -Force
  }
  if (-not (Test-Path "$src/Home.md") -and (Test-Path "$src/_Sidebar.md")) {
    $lines = @('# Yaapic user guide (work in progress)', '',
      'This is a temporary index; it will be replaced by the final Home page (card W-21).', '')
    foreach ($l in [IO.File]::ReadAllLines("$src/_Sidebar.md")) {
      if ($l -match '^- \[(?<t>[^\]]+)\]\((?<p>[^)]+)\)$' -and (Test-Path "$src/$($Matches.p).md")) { $lines += $l }
    }
    [IO.File]::WriteAllText("$dst/Home.md", (($lines -join "`n") + "`n"))
  }
  $name = git -C $repo config user.name; $mail = git -C $repo config user.email; $key = git -C $repo config user.signingkey
  Invoke-Git -C $dst add -A
  if (-not (git -C $dst status --porcelain)) { Write-Host 'Nothing to publish.'; return }
  Invoke-Git -C $dst -c user.name=$name -c user.email=$mail -c user.signingkey=$key -c gpg.program=$Gpg commit -S -m $Message
  Invoke-Git -C $dst -c gpg.program=$Gpg verify-commit HEAD
  Invoke-Git -C $dst push origin master
  git -C $dst log -1 --format='Published %h: %s'
} finally {
  Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
}
