<#
.SYNOPSIS
Captures the Milestone 7 WinUI screenshots (protocol views, dark and light, plus two French ones) into docs/screenshots/m7.
.DESCRIPTION
Publish the app with Native AOT first, build the local servers (dotnet build tools/screenshots/ProtocolServers -c Release), then run:
pwsh tools/screenshots/Capture-M7.ps1 [-Only <screen>]. Every capture is its own pwsh process on the "m7" seed of Capture-WinUI.ps1 (a "Protocols"
folder with one request per protocol, all open as tabs). Capture-WinUI.ps1 starts ProtocolServers.exe (HTTP 5201, WebSocket/SSE/Socket.IO 5202,
MQTT 5203, gRPC 5204, loopback only) for the capture and stops it afterwards. A capture is retried up to three times.
#>
param([string]$Only = '', [string]$Out = (Join-Path $PSScriptRoot '..\..\docs\screenshots\m7'))
$ErrorActionPreference = 'Stop'
$capture = Join-Path $PSScriptRoot 'Capture-WinUI.ps1'
$row = 'clickitem:@Rows:'
# Each entry: arguments of Capture-WinUI.ps1 (the active request, the steps and the optional -Screen/-Seed/-Language additions).
$screens = [ordered]@{
    'new-request-menu' = @('-Request', 'echo-socket', '-Seed', 'm7one', '-Screen', '-Steps', 'wait:1500|invoke:New...|wait:1000')
    'tabs'             = @('-Request', 'echo-socket', '-Steps', 'wait:1500')
    'websocket'        = @('-Request', 'echo-socket', '-Steps', "wait:1500|invoke:Connect|wait:1500|invoke:Send|wait:700|invoke:Send|wait:900|${row}-2|wait:900")
    'sse'              = @('-Request', 'event-stream', '-Steps', "wait:1500|invoke:Connect|wait:3000|${row}-2|wait:900")
    'socketio'         = @('-Request', 'admin-socket', '-Steps', "wait:1500|invoke:Connect|wait:2000|invoke:Emit|wait:1200|${row}-2|wait:900")
    'socketio-settings' = @('-Request', 'admin-socket', '-Steps', 'wait:1500|invoke:SettingsTab|wait:900')
    'mqtt-publish'     = @('-Request', 'sensors', '-Steps', "wait:1500|invoke:SubscriptionsTab|wait:600|invoke:ProtocolTab|wait:600|invoke:Connect|wait:2000|invoke:Publish#2|wait:1200|${row}-2|wait:900")
    'mqtt-subscriptions' = @('-Request', 'sensors', '-Steps', 'wait:1500|invoke:SubscriptionsTab|wait:900')
    'mqtt-connection'  = @('-Request', 'sensors', '-Steps', 'wait:1500|invoke:ConnectionTab|wait:900')
    'grpc-unary'       = @('-Request', 'lab', '-Steps', 'wait:1500|invoke:ServiceTab|wait:600|invoke:LoadButton|wait:2500|invoke:ProtocolTab|wait:600|invoke:Invoke|wait:2000')
    'grpc-streaming'   = @('-Request', 'count-stream', '-Steps', 'wait:1500|invoke:ServiceTab|wait:600|invoke:LoadButton|wait:2500|invoke:ProtocolTab|wait:600|invoke:Invoke|wait:3500')
    'graphql'          = @('-Request', 'users-query', '-Steps', 'wait:1500|invoke:BodyTab|wait:600|invoke:Fetch schema|wait:2500')
    'soap-fault'       = @('-Request', 'ping', '-Steps', 'wait:1500|invoke:Send|wait:2500')
}
foreach ($name in $screens.Keys) {
    if ($Only -and $Only -ne $name) { continue }
    foreach ($theme in 'dark', 'light') {
        $args2 = @($screens[$name]); if ($args2 -notcontains '-Seed') { $args2 += '-Seed', 'm7' }
        $done = $false
        for ($try = 1; $try -le 3 -and -not $done; $try++) {
            & pwsh -NoProfile -File $capture -Theme $theme -Language english @args2 -Out (Join-Path $Out "$name-$theme.png")
            $done = $LASTEXITCODE -eq 0
        }
        if (-not $done) { throw "Capture $name-$theme failed." }
    }
}
if (-not $Only -or $Only -eq 'french') {
    foreach ($f in @(@('websocket-fr', 'echo-socket', "wait:1500|invoke:Se connecter|wait:1500|invoke:Envoyer|wait:900|${row}-2|wait:900"), @('grpc-fr', 'lab', 'wait:1500|invoke:ServiceTab|wait:600|invoke:LoadButton|wait:2500|invoke:ProtocolTab|wait:600|invoke:Invoquer|wait:2000'))) {
        $done = $false
        for ($try = 1; $try -le 3 -and -not $done; $try++) {
            & pwsh -NoProfile -File $capture -Theme dark -Language french -Seed m7 -Request $f[1] -Steps $f[2] -Out (Join-Path $Out "$($f[0]).png")
            $done = $LASTEXITCODE -eq 0
        }
        if (-not $done) { throw "Capture $($f[0]) failed." }
    }
}
