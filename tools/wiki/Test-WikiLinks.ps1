<#
.SYNOPSIS
Checks the links and images of the wiki pages (docs/wiki by default).
.DESCRIPTION
Errors: missing, unreferenced, duplicated or badly named images, images without alt text, links to unknown pages or anchors,
.md links, absolute links to the wiki. A link to a page listed in _Sidebar.md whose file is missing is "pending" (an error with -Strict).
External http(s) links are listed, not fetched. Exit code 0 without errors, 1 otherwise.
#>
param([string]$Dir = (Join-Path $PSScriptRoot '..\..\docs\wiki'), [switch]$Strict)
$ErrorActionPreference = 'Stop'
$Dir = (Resolve-Path $Dir).Path
$files = Get-ChildItem $Dir -Filter '*.md'
$pageNames = @($files | ForEach-Object { $_.BaseName })
$sidebar = Join-Path $Dir '_Sidebar.md'
$listed = if (Test-Path $sidebar) { @([regex]::Matches([IO.File]::ReadAllText($sidebar), '\]\(([A-Za-z0-9-]+)\)') | ForEach-Object { $_.Groups[1].Value }) } else { @() }
$errors = [Collections.Generic.List[string]]::new(); $pending = [Collections.Generic.List[string]]::new(); $external = [Collections.Generic.List[string]]::new()
$imageUse = @{}
$fenceRx = '^\s*(```|~~~)'
function Get-Slugs([string]$file) { # GitHub heading slugs of a page (headings inside code fences are ignored)
    $fence = $false; $seen = @{}
    foreach ($l in [IO.File]::ReadAllLines($file)) {
        if ($l -match $fenceRx) { $fence = -not $fence; continue }
        if ($fence -or $l -notmatch '^#{1,6}\s+(.*?)\s*#*\s*$') { continue }
        $t = $Matches[1] -replace '`|\*', '' -replace '\[([^\]]*)\]\([^)]*\)', '$1'
        $slug = ([regex]::Replace($t.ToLowerInvariant(), '[^\p{L}\p{N}\s_-]', '') -replace '\s', '-')
        if ($seen.ContainsKey($slug)) { $seen[$slug]++; $slug += "-$($seen[$slug] - 1)" } else { $seen[$slug] = 1 }
        $slug
    }
}
foreach ($f in $files) {
    $fence = $false; $n = 0
    foreach ($line in [IO.File]::ReadAllLines($f.FullName)) {
        $n++; $where = "$($f.Name):$n"
        if ($line -match $fenceRx) { $fence = -not $fence; continue }
        if ($fence) { continue }
        $plain = $line -replace '`[^`]*`', ''
        foreach ($m in [regex]::Matches($plain, '(!?)\[([^\]]*)\]\(([^)\s]+)(?:\s+"[^"]*")?\)')) {
            $isImage = $m.Groups[1].Value -eq '!'; $alt = $m.Groups[2].Value; $target = $m.Groups[3].Value
            if ($isImage) {
                if ($target -match '^https?://') { $external.Add("$where $target"); continue }
                if (-not $alt.Trim()) { $errors.Add("$where image without alt text: $target") }
                $name = Split-Path $target -Leaf
                if ($target -ne "images/$name") { $errors.Add("$where image path must be images/<file>: $target") }
                if ($name -cnotmatch '^\d\d-[a-z0-9-]+\.png$') { $errors.Add("$where bad image name (NN-page-topic.png): $name") }
                if (-not (Test-Path (Join-Path $Dir $target))) { $errors.Add("$where missing image: $target") }
                if (-not $imageUse.ContainsKey($name)) { $imageUse[$name] = [Collections.Generic.List[string]]::new() }
                if ($imageUse[$name] -notcontains $f.Name) { $imageUse[$name].Add($f.Name) }
                continue
            }
            if ($target -match '^https?://') {
                if ($target -match '^https?://github\.com/Yaapic/yaapic/wiki(/|$|#)') { $errors.Add("$where absolute wiki link (use a relative page link): $target") }
                else { $external.Add("$where $target") }
                continue
            }
            if ($target -match '^(mailto:|ftp:)') { continue }
            $page, $anchor = $target -split '#', 2
            if ($page -match '\.md$') { $errors.Add("$where link with a .md extension: $target"); $page = $page -replace '\.md$', '' }
            if (-not $page) { $page = $f.BaseName } # "#anchor" alone: this page
            elseif ($page -match '[/\\.]') { continue } # a repository path, not a wiki page
            if ($pageNames -contains $page) {
                if ($anchor -and (Get-Slugs (Join-Path $Dir "$page.md")) -notcontains $anchor.ToLowerInvariant()) { $errors.Add("$where anchor '#$anchor' not found in $page") }
            } elseif ($listed -contains $page) { $pending.Add("$where pending page: $page") }
            else { $errors.Add("$where link to unknown page: $page") }
        }
    }
}
$imagesDir = Join-Path $Dir 'images'
if (Test-Path $imagesDir) {
    foreach ($img in Get-ChildItem $imagesDir -File) {
        if (-not $imageUse.ContainsKey($img.Name)) { $errors.Add("images/$($img.Name): not referenced by any page") }
        if ($img.Name -cnotmatch '^\d\d-[a-z0-9-]+\.png$') { $errors.Add("images/$($img.Name): bad image name (NN-page-topic.png)") }
    }
}
foreach ($k in $imageUse.Keys) { if ($imageUse[$k].Count -gt 1) { $errors.Add("images/${k}: referenced by $($imageUse[$k].Count) pages ($($imageUse[$k] -join ', '))") } }
foreach ($e in $errors) { Write-Host "ERROR   $e" -ForegroundColor Red }
foreach ($p in $pending) { Write-Host "$(if ($Strict) { 'ERROR  ' } else { 'PENDING' }) $p" -ForegroundColor Yellow }
foreach ($x in $external) { Write-Host "EXTERNAL $x" }
$bad = $errors.Count + $(if ($Strict) { $pending.Count } else { 0 })
Write-Host "$($errors.Count) error(s), $($pending.Count) pending, $($external.Count) external link(s) not fetched."
exit $(if ($bad) { 1 } else { 0 })
