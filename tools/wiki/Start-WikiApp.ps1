<#
.SYNOPSIS
Starts the published Yaapic WinUI app on a throw-away copy of the wiki sample workspace, with the local sample servers.
.DESCRIPTION
Copies tools/wiki/sample-workspace to a temp folder, writes a throw-away data directory whose preferences.json selects the
language (so the real %APPDATA%\Yaapic and the OS language are never touched), starts ProtocolServers.exe (the sample "Bookstore
API" on 127.0.0.1:5200 and the protocol servers on 5201 to 5204), starts the app with --workspace, --data-dir and --theme,
resizes its window, and waits for the app to exit. Servers, app and temp folders are always cleaned up.
Build first: dotnet publish src/Yaapic.App.WinUI -c Release -r win-x64 -p:PublishAot=true
             dotnet build tools/screenshots/ProtocolServers -c Release
.PARAMETER NoApp
Servers only: prints the ports and waits for Enter (for the command-line runner page).
.PARAMETER KeepWorkspace
Prints the temp paths and does not delete them.
.PARAMETER TempRoot
Where the throw-away folders go (default: the user temp folder). Use a short root such as C:\ when a screenshot shows a path.
#>
param(
    [string]$Exe = (Join-Path $PSScriptRoot '..\..\src\Yaapic.App.WinUI\bin\Release\net11.0-windows10.0.26100\win-x64\publish\Yaapic.App.WinUI.exe'),
    [ValidateSet('light', 'dark')][string]$Theme = 'light',
    [int]$Width = 1920,
    [int]$Height = 1200,
    [ValidateSet('english', 'french')][string]$Language = 'english',
    [switch]$NoApp,
    [switch]$KeepWorkspace,
    [string]$TempRoot = [IO.Path]::GetTempPath()
)
$ErrorActionPreference = 'Stop'
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class WikiWin32 {
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
}
'@
[void][WikiWin32]::SetProcessDPIAware() # real pixels: the window is then exactly Width x Height

$servers = Join-Path $PSScriptRoot '..\screenshots\ProtocolServers\bin\Release\net11.0\ProtocolServers.exe'
if (-not (Test-Path $servers)) { throw 'ProtocolServers.exe is missing. Build it: dotnet build tools/screenshots/ProtocolServers -c Release' }
$servers = (Resolve-Path $servers).Path
if (-not $NoApp) {
    if (-not (Test-Path $Exe)) { throw 'The app is missing. Publish it: dotnet publish src/Yaapic.App.WinUI -c Release -r win-x64 -p:PublishAot=true' }
    $Exe = (Resolve-Path $Exe).Path
}

$temp = Join-Path $TempRoot ('yaapic-wiki-' + [Guid]::NewGuid().ToString('N'))
$data = "$temp-data"
$proc = $null; $serversProc = $null; $log = $null
try {
    Copy-Item (Join-Path $PSScriptRoot 'sample-workspace') $temp -Recurse
    # The form-data request uploads a file of the workspace; request files need an absolute path, so the placeholder is resolved here.
    $upload = Join-Path $temp 'requests\bookstore-api\books\upload-cover-form-data.request.yaml'
    # The value sits in a double-quoted YAML scalar, so the backslashes of the path are doubled.
    [IO.File]::WriteAllText($upload, [IO.File]::ReadAllText($upload).Replace('__WORKSPACE__', $temp.Replace('\', '\\')), [Text.UTF8Encoding]::new($false))
    New-Item -ItemType Directory -Force "$data\Yaapic" | Out-Null
    [ordered]@{ language = $Language } | ConvertTo-Json | Set-Content "$data\Yaapic\preferences.json" -Encoding utf8

    $log = Join-Path $TempRoot ('yaapic-wiki-servers-' + [Guid]::NewGuid().ToString('N') + '.log')
    $serversProc = Start-Process $servers -PassThru -WindowStyle Hidden -RedirectStandardOutput $log
    $deadline = [DateTime]::UtcNow.AddSeconds(30)
    while (-not ((Test-Path $log) -and (Get-Content $log -Raw -ErrorAction SilentlyContinue) -match 'READY')) {
        if ($serversProc.HasExited -or [DateTime]::UtcNow -gt $deadline) { throw 'The sample servers did not report READY.' }
        Start-Sleep -Milliseconds 200
    }

    if ($NoApp) {
        Write-Host "Sample API http://127.0.0.1:5200 | GraphQL and SOAP 5201 | WebSocket, SSE, Socket.IO 5202 | MQTT 5203 | gRPC 5204"
        Write-Host "Workspace: $temp"
        [void](Read-Host 'Press Enter to stop the servers')
        return
    }

    $proc = Start-Process $Exe -ArgumentList @('--workspace', "`"$temp`"", '--data-dir', "`"$data`"", '--theme', $Theme) -PassThru
    $deadline = [DateTime]::UtcNow.AddSeconds(30)
    while ($proc.MainWindowHandle -eq [IntPtr]::Zero -and [DateTime]::UtcNow -lt $deadline) { Start-Sleep -Milliseconds 200; $proc.Refresh() }
    if ($proc.MainWindowHandle -eq [IntPtr]::Zero) { throw 'The main window did not appear.' }
    [void][WikiWin32]::SetWindowPos($proc.MainWindowHandle, [IntPtr]::Zero, 0, 0, $Width, $Height, 0x0044) # SWP_NOZORDER | SWP_SHOWWINDOW
    if ($KeepWorkspace) { Write-Host "Workspace: $temp`nData directory: $data" }
    $proc.WaitForExit()
}
finally {
    if ($proc -and -not $proc.HasExited) { Stop-Process -Id $proc.Id -Force }
    if ($serversProc -and -not $serversProc.HasExited) { Stop-Process -Id $serversProc.Id -Force }
    if (-not $KeepWorkspace) {
        foreach ($d in @($temp, $data, $log) | Where-Object { $_ }) {
            for ($i = 0; $i -lt 5 -and (Test-Path $d); $i++) {
                try { Remove-Item $d -Recurse -Force -ErrorAction Stop } catch { Start-Sleep -Milliseconds 500 }
            }
        }
    }
}
