<#
.SYNOPSIS
Captures the Milestone 9 AI assistant WinUI screenshots into docs/screenshots/m9-ai (M9-88).
.DESCRIPTION
Publish the app with Native AOT first (see README.md), then run: pwsh tools/screenshots/Capture-M9Ai.ps1 [-Only <screen>].
Every capture is its own pwsh process on the "ai" seeds of Capture-WinUI.ps1: .yaapic/ai.json points at the throw-away loopback stub
docs/spikes/m9-ai/Stub-Ai.ps1 (127.0.0.1:5198); no real provider and no real key is ever used. The vault is created with an obviously fake
passphrase in a throw-away data dir. The stub's request log is printed by every capture ("AILOG").
#>
param([string]$Only = '', [string]$Out = (Join-Path $PSScriptRoot '..\..\docs\screenshots\m9-ai'))
$ErrorActionPreference = 'Stop'
$capture = Join-Path $PSScriptRoot 'Capture-WinUI.ps1'
$vault = 'invoke:Vault|wait:500|click:435,524|wait:500|focus:Passphrase|type:fake-passphrase-123|focus:Confirm passphrase|type:fake-passphrase-123|keys:{ENTER}|wait:2500'
$panel = "$vault|invoke:Assistant|wait:800"
$ask = { param($text) "focus:Message to the assistant|type:$text|invoke:Send#2|wait:1500" }
$settings = 'invoke:Assistant|wait:800|invoke:Set up...|wait:1200'
# name = seed, steps, screen capture (dialogs and popups) or not
$screens = [ordered]@{
    'panel-off'          = @('ai-off', 'invoke:Assistant|wait:1000', $false)
    'settings-off'       = @('ai-off', $settings, $true)
    'settings-ollama'    = @('ai-off', "$settings|pickcombo:Provider=Ollama|wait:600", $true)
    'settings-models'    = @('ai-off', "$settings|pickcombo:Provider=Custom|wait:400|focus:Base URL|keys:^a|type:http://127.0.0.1:5198/v1|invoke:Load models|wait:1800|invoke:Continue|wait:1800|invoke:Model|wait:800", $true)
    'settings-key'       = @('ai-off', "$vault|$settings|pickcombo:Provider=OpenAI|wait:600|focus:API key|type:fake-key-0000", $true)
    'consent'            = @('ai-model', "$settings|invoke:Turn on|wait:1200", $true)
    'panel-ready'        = @('ai', $panel, $false)
    'preview'            = @('ai', ("$panel|" + (& $ask 'Please explain this request')), $true)
    'streaming'          = @('ai', ("$panel|" + (& $ask 'Please explain this request, slow') + '|invoke:PrimaryButton|wait:4500'), $false)
    'answer'             = @('ai', ("$panel|" + (& $ask 'Please explain this request') + '|invoke:PrimaryButton|wait:5000'), $false)
    'review-script'      = @('ai', ("$panel|" + (& $ask 'Please explain this request') + '|invoke:PrimaryButton|wait:5000|invoke:Review...|wait:1500'), $true)
    'review-request'     = @('ai', ("$panel|" + (& $ask 'Please explain this request') + '|invoke:PrimaryButton|wait:5000|invoke:Review...#1|wait:1500'), $true)
    'review-doc'         = @('ai', ("$panel|" + (& $ask 'Please explain this request') + '|invoke:PrimaryButton|wait:5000|invoke:Review...#2|wait:1500'), $true)
    'entry-off'          = @('ai-off', 'invoke:New...|wait:1000', $true)
    'entry-on'           = @('ai', "$vault|invoke:New...|wait:1000", $true)
    'stopped'            = @('ai', ("$panel|" + (& $ask 'Please explain this request, slow') + '|invoke:PrimaryButton|wait:2500|invoke:Stop|wait:1200'), $false)
    'rate-limit'         = @('ai', ("$panel|" + (& $ask 'rate limit please') + '|invoke:PrimaryButton|wait:2500'), $false)
}
foreach ($name in $screens.Keys) {
    if ($Only -and $Only -ne $name) { continue }
    $seed, $steps, $screen = $screens[$name]
    foreach ($theme in 'dark', 'light') {
        $a = @('-Theme', $theme, '-Language', 'english', '-Seed', $seed, '-Steps', $steps, '-Out', (Join-Path $Out "$name-$theme.png"))
        if ($screen) { $a += '-Screen' }
        $done = $false
        for ($try = 1; $try -le 3 -and -not $done; $try++) { & pwsh -NoProfile -File $capture @a; $done = $LASTEXITCODE -eq 0 }
        if (-not $done) { throw "Capture $name-$theme failed." }
    }
}
if (-not $Only -or $Only -eq 'french') {
    # One French screen: the settings dialog opened from the panel's "Set up" button (clicked by position, its French name is not typed here).
    $a = @('-Screen', '-Theme', 'dark', '-Language', 'french', '-Seed', 'ai-off', '-Steps', 'invoke:Assistant|wait:800|click:940,256|wait:1500', '-Out', (Join-Path $Out 'settings-fr.png'))
    $done = $false
    for ($try = 1; $try -le 3 -and -not $done; $try++) { & pwsh -NoProfile -File $capture @a; $done = $LASTEXITCODE -eq 0 }
    if (-not $done) { throw 'Capture settings-fr failed.' }
}
