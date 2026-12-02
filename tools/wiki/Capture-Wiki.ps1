<#
.SYNOPSIS
Regenerates the screenshots of one wiki page (or all) from the sample workspace into docs/wiki/images.
.DESCRIPTION
A thin driver over tools/screenshots/Capture-WinUI.ps1: every capture runs in its own pwsh process (up to three tries) on the sample
workspace, with the local sample servers, in English, light theme, 1920 x 1200. Build first (see tools/wiki/README.md).
Add a screenshot by adding an entry to $pages: '<NN-page-topic>' = @(<extra Capture-WinUI.ps1 arguments>).
.EXAMPLE
pwsh tools/wiki/Capture-Wiki.ps1 -Page getting-started
#>
param([string]$Page = '', [string]$Only = '', [switch]$All, [string]$Exe = '', [string]$Out = (Join-Path $PSScriptRoot '..\..\docs\wiki\images'))
$ErrorActionPreference = 'Stop'
$capture = Join-Path $PSScriptRoot '..\screenshots\Capture-WinUI.ps1'
$workspace = Join-Path $PSScriptRoot 'sample-workspace'
# Page slug (page file name in lower case) -> screen name (NN-page-topic) -> extra arguments of Capture-WinUI.ps1.
$pages = [ordered]@{
    'getting-started' = [ordered]@{
        '03-getting-started-main-window' = @('-Steps', 'wait:1500|invoke:Send|wait:2500')
        '03-getting-started-new-request' = @('-Steps', 'wait:1500|keys:^t|wait:1000|click:1000,213|type:{{baseUrl}}/api/books/1|wait:800', '-Crop', '490,70,1420,260')
        '03-getting-started-side-by-side' = @('-Steps', 'wait:1500|invoke:Send|wait:2500|invoke:Switch request layout|wait:1000')
    }
    'collections-folders-and-history' = [ordered]@{
        '08-collections-tree' = @('-Steps', 'wait:1500|click:119,211|wait:800', '-Crop', '12,76,700,420')
        '08-collections-folder-menu' = @('-Screen', '-Steps', 'wait:1500|click:119,211|wait:800|rclick:260,307|wait:800', '-Crop', '12,76,720,760')
        '08-collections-folder-settings' = @('-Steps', 'wait:1500|rclick:260,211|wait:800|click:300,377|wait:1200', '-Crop', '482,87,956,1016')
        '08-collections-history' = @('-Steps', 'wait:1500|click:46,172|wait:1000', '-Crop', '12,76,700,820')
    }
    'sending-http-requests' = [ordered]@{
        '05-sending-params-sync' = @('-Steps', 'wait:1500|keys:^t|wait:1000|click:1000,213|type:{{baseUrl}}/api/books?authorId=1&page=1|wait:800|click:546,284|wait:800', '-Crop', '490,130,1420,340')
        '05-sending-headers' = @('-Request', 'list-books', '-Steps', 'wait:1500|click:640,284|wait:600|click:544,490|wait:600', '-Crop', '490,250,1420,330')
        '05-sending-body-raw-json' = @('-Request', 'create-book', '-Steps', 'wait:1500|click:745,284|wait:1000', '-Crop', '490,250,1420,400')
        '05-sending-body-form-data' = @('-Request', 'upload-cover-form-data', '-Steps', 'wait:1500|click:745,284|wait:1200', '-Crop', '490,250,1420,350')
        '05-sending-settings' = @('-Screen', '-Request', 'list-books', '-Steps', 'wait:1500|click:1000,284|wait:800|click:710,620|wait:800', '-Crop', '490,430,1000,520')
        '05-sending-in-progress' = @('-Request', 'slow-request', '-Steps', 'wait:1500|invoke:Send|wait:300', '-Crop', '490,130,1420,790')
    }
    'installation-and-updates' = [ordered]@{
        '02-installation-update-banner' = @('-UpdateDemo', 'available', '-Steps', 'wait:1500', '-Crop', '0,0,1920,200')
        '02-installation-settings-updates' = @('-UpdateDemo', 'uptodate', '-Steps', 'invoke:Settings|wait:500|keys:{DOWN}{DOWN}{DOWN}{ENTER}|wait:800', '-Crop', '613,85,695,1020')
    }
}
if (-not $All -and -not $Page) { throw 'Give -Page <slug> or -All.' }
if ($Page -and -not $pages.Contains($Page)) { throw "Unknown page '$Page'. Known: $($pages.Keys -join ', ')." }
New-Item -ItemType Directory -Force $Out | Out-Null
# A short temp folder keeps the capture machine's user name out of the file paths the app shows (form-data file path).
$tmp = 'C:\yaapic-wiki-tmp'
New-Item -ItemType Directory -Force $tmp | Out-Null
$env:TEMP = $tmp; $env:TMP = $tmp
$Out = (Resolve-Path $Out).Path
$count = 0
$exeArgs = if ($Exe) { @('-Exe', $Exe) } else { @() } # default: the publish folder of the project, as Capture-WinUI.ps1
foreach ($slug in $pages.Keys) {
    if (-not $All -and $slug -ne $Page) { continue }
    foreach ($screen in $pages[$slug].Keys) {
        if ($Only -and $Only -ne $screen) { continue }
        $file = Join-Path $Out "$screen.png"
        $done = $false
        for ($try = 1; $try -le 3 -and -not $done; $try++) {
            & pwsh -NoProfile -File $capture -Workspace $workspace -Servers -NoStub -Language english -Theme light -Width 1920 -Height 1200 @exeArgs @($pages[$slug][$screen]) -Out $file
            $done = $LASTEXITCODE -eq 0
        }
        if (-not $done) { throw "Capture $screen failed." }
        $kb = [math]::Round((Get-Item $file).Length / 1KB)
        if ($kb -gt 300) { throw "$file is $kb KB (limit 300 KB): crop it with -Crop x,y,w,h." }
        $count++
    }
}
if (-not $count) { throw 'Nothing captured (check -Page and -Only).' }
Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
