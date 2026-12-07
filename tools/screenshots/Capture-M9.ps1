<#
.SYNOPSIS
Captures the Milestone 9 WinUI screenshots (the Flows view, dark and light, plus two French ones) into docs/screenshots/m9.
.DESCRIPTION
Publish the app with Native AOT first (see README.md), then run: pwsh tools/screenshots/Capture-M9.ps1 [-Only <screen>].
Every capture is its own pwsh process on the "flows" seed of Capture-WinUI.ps1 (flows "Checkout", "Draft" and "Login" on the loopback stub on
127.0.0.1:5199; nothing leaves the machine). A capture is retried up to three times.
#>
param([string]$Only = '', [string]$Out = (Join-Path $PSScriptRoot '..\..\docs\screenshots\m9'))
$ErrorActionPreference = 'Stop'
$capture = Join-Path $PSScriptRoot 'Capture-WinUI.ps1'
$open = 'invoke:RailFlows|wait:1500|'
$node = { param($n) "${open}clickitem:${n}:0|wait:800" }
# Each entry: the "flows" seed unless -Seed is given, then the steps.
$screens = [ordered]@{
    'empty'               = @('-Seed', 'none', '-Steps', 'invoke:RailFlows|wait:1500')
    'canvas'              = @('-Steps', ($open + 'wait:500'))
    'inspector-request'   = @('-Steps', (& $node 'Request: List users'))
    'inspector-condition' = @('-Steps', (& $node 'Condition: Status ok?'))
    'inspector-foreach'   = @('-Steps', (& $node 'For each: Each user'))
    'inspector-script'    = @('-Steps', (& $node 'Script: Log user'))
    'inspector-subflow'   = @('-Steps', (& $node 'Sub-flow: Log in'))
    'settings'            = @('-Steps', ($open + 'clickitem:@FlowList:2|wait:1000'))
    'connection'          = @('-Steps', ($open + 'dragport:Request: Create user,1,60,110|wait:300'))
    'results'             = @('-Steps', ($open + 'invoke:Run|wait:9500|scrollto:9 Log in|wait:500'))
    'results-failed'      = @('-Steps', ($open + 'invoke:Run|wait:9500|clickitem:@FilterChips:1|wait:700|clickitem:@StepList:-1|wait:900'))
    'running'             = @('-Steps', ($open + 'invoke:Run|wait:2200'))
    'results-collapsed'   = @('-Steps', ($open + 'invoke:Run|wait:9500|invoke:Hide results|wait:900'))
    'issues'              = @('-Steps', ($open + 'clickitem:@FlowList:1|wait:1000'))
}
foreach ($name in $screens.Keys) {
    if ($Only -and $Only -ne $name) { continue }
    foreach ($theme in 'dark', 'light') {
        $args2 = @($screens[$name]); if ($args2 -notcontains '-Seed') { $args2 += '-Seed', 'flows' }
        $done = $false
        for ($try = 1; $try -le 3 -and -not $done; $try++) {
            & pwsh -NoProfile -File $capture -Theme $theme -Language english @args2 -Out (Join-Path $Out "$name-$theme.png")
            $done = $LASTEXITCODE -eq 0
        }
        if (-not $done) { throw "Capture $name-$theme failed." }
    }
}
if (-not $Only -or $Only -eq 'french') {
    foreach ($f in @(@('canvas-fr', ($open + 'wait:500')), @('results-fr', ($open + 'invoke:Exécuter|wait:9500|scrollto:9 Log in|wait:500')))) {
        $done = $false
        for ($try = 1; $try -le 3 -and -not $done; $try++) {
            & pwsh -NoProfile -File $capture -Theme dark -Language french -Seed flows -Steps $f[1] -Out (Join-Path $Out "$($f[0]).png")
            $done = $LASTEXITCODE -eq 0
        }
        if (-not $done) { throw "Capture $($f[0]) failed." }
    }
}
