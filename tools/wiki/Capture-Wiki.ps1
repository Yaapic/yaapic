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
# Steps shared by the response and dialog pages: a tall response pane (the splitter moves 16 px per key), the command palette, and the
# unsigned demo token that the OAuth 2.0 request of the Bookstore API returns (header and payload are fictional).
$tall = 'wait:1500|focus:Resize request and response panels|keys:{UP 25}|wait:600|click:1000,200|wait:300'
$palette = { param($text) "wait:1500|keys:^k|wait:500|type:$text|wait:500|keys:{ENTER}|wait:1000" }
$envDialog = 'wait:1500|keys:^+e|wait:1200' # the Environments dialog (Ctrl+Shift+E)
$demoJwt ='eyJhbGciOiJub25lIiwidHlwIjoiSldUIn0.eyJzdWIiOiJkZW1vIiwic2NvcGUiOiJib29rczpyZWFkIiwiaXNzIjoiYm9va3N0b3JlIn0.'
# The throw-away folder of the captures (short path, no user name) and the committed import samples (only used by the import-and-export page).
$tmp = 'C:\yaapic-wiki-tmp'
$samples = (Resolve-Path (Join-Path $PSScriptRoot 'sample-imports')).Path
$curlSample = (Get-Content (Join-Path $samples 'create-book.curl.txt') -Raw).Trim()
$importDialog = (& $palette 'Import a collection') + '|invoke:Choose a file...|wait:2500'
# Runner pages: expand the collection, open the folder menu of Health and choose "Run folder...".
$runnerOpen = 'wait:1500|click:119,211|wait:800|rclick:Health|wait:1500|invoke:Run folder...|wait:2500'
# Load test page: the same route as the Runner, with the folder menu item "Load test...".
$loadOpen = 'wait:1500|click:119,211|wait:800|rclick:Health|wait:1500|invoke:Load test...|wait:2500'
# Mock servers page: the Mock servers view; $mockCalls starts Bookstore, sends GET /books/1 from a new request tab without a token (403), then
# with a Bearer token (200), and returns to the view. $mockScroll scrolls the editor of the selected route to its Conditions table.
$mockOpen = 'wait:1500|invoke:RailMockServers|wait:1500'
$mockCalls = 'invoke:Start|wait:1000|click:46,112|wait:800|keys:^t|wait:1000|click:1000,213|type:http://127.0.0.1:3000/books/1|wait:500|invoke:Send|wait:2500|invoke:AuthTab|wait:800|pickcombo:Authentication type=Bearer Token|wait:800|focus:Token|type:demo-token|wait:500|invoke:Send|wait:2500|invoke:RailMockServers|wait:1500'
$mockScroll = 'click:900,430|wait:800|click:1541,900|wait:600|click:1541,900|wait:600'
# Monitors page: the Monitors view with the sample Health monitor. $monitorRuns points it at Protocols (every request passes or is skipped),
# runs it, points it back at Health (one request fails) and runs it again, then enables it: the history holds a passed and a failed run.
$monitorOpen = 'wait:1500|invoke:RailMonitors|wait:1500'
$monitorRuns = $monitorOpen + '|pickcombo:Folder=Bookstore API/Protocols|wait:500|invoke:Save|wait:1000|invoke:Run now|wait:5000|pickcombo:Folder=Bookstore API/Health|wait:500|invoke:Save|wait:1000|invoke:Run now|wait:4000|toggle:Enabled|wait:800'
# Closes the tab of the request the capture opened, then opens the New... menu of the tab strip: append the name of a menu item.
$newRequest = 'wait:1500|click:792,100|wait:800|invoke:New...|wait:800|invoke:'
$booksCsv = (Resolve-Path (Join-Path $PSScriptRoot 'sample-workspace\data\books.csv')).Path
# Page slug (page file name in lower case) -> screen name (NN-page-topic) -> extra arguments of Capture-WinUI.ps1.
$pages = [ordered]@{
    'home' = [ordered]@{
        '01-home-overview' = @('-Request', 'create-order', '-Steps', ($tall + '|invoke:Send|wait:2500|click:741,586|wait:800|click:119,211|wait:900'))
    }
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
    'working-with-responses' = [ordered]@{
        '06-responses-pretty-json' = @('-Request', 'list-books', '-Steps', ($tall + '|invoke:Send|wait:2500'), '-Crop', '490,550,1420,600')
        '06-responses-headers' = @('-Request', 'list-books', '-Steps', ($tall + '|invoke:Send|wait:2500|click:631,584|wait:800'), '-Crop', '490,550,1420,330')
        '06-responses-not-found' = @('-Request', 'get-missing-book', '-Steps', ($tall + '|invoke:Send|wait:2500'), '-Crop', '490,550,1420,400')
        '06-responses-timing' = @('-Request', 'list-books', '-Steps', ($tall + '|invoke:Send|wait:2500|wait:1000|click:735,586|wait:600|click:735,586|wait:1200'), '-Crop', '490,550,1420,330')
        '06-responses-diff' = @('-Request', 'stock-level', '-Steps', ($tall + '|invoke:Send|wait:2500|invoke:Send|wait:2500|click:805,584|wait:1200'), '-Crop', '490,550,1420,600')
    }
    'code-generation-and-jwt-decoder' = [ordered]@{
        '07-codegen-curl' = @('-Request', 'create-book', '-Steps', (& $palette 'Generate code'), '-Crop', '412,200,1096,790')
        '07-codegen-jwt-decoder' = @('-Steps', ((& $palette 'Decode JWT') + '|focus:Paste a JWT|type:' + $demoJwt + '|wait:3000'), '-Crop', '550,68,820,1055')
    }
    'environments-and-variables' = [ordered]@{
        '09-environments-editor' = @('-Steps', ($envDialog + '|click:308,270|wait:1000'), '-Crop', '238,134,1444,924')
        '09-environments-globals' = @('-Steps', ($envDialog + '|click:295,222|wait:1000'), '-Crop', '238,134,1444,430')
        '09-environments-variable-popup' = @('-Steps', 'wait:1500|hover:830,214|wait:1500', '-Crop', '490,170,1000,250')
        '09-environments-undefined-variable' = @('-Steps', 'wait:1500|click:1615,38|wait:800|invoke:No environment|wait:1000|hover:830,214|wait:1500', '-Crop', '490,130,1000,440')
    }
    'secrets-and-the-vault' = [ordered]@{
        '10-vault-setup' = @('-Steps', (& $palette 'Set up the secret vault'), '-Crop', '618,354,684,482')
        # A masked secret cell ignores typing after the first character: reveal it, type, then hide it again.
        '10-vault-secret-row' = @('-Steps', ((& $palette 'Set up the secret vault') + '|keys:{ENTER}|wait:2500|' + $envDialog + '|click:308,270|wait:1000|click:1519,514|wait:500|click:1200,514|type:demo-key|wait:500|click:1519,514|wait:600'), '-Crop', '632,300,1018,290')
    }
    'authentication' = [ordered]@{
        # The side-by-side layout gives the Auth tab the full window height.
        '11-auth-basic' = @('-Request', 'basic', '-Steps', 'wait:1500|invoke:Layout|wait:800|invoke:AuthTab|wait:800', '-Crop', '490,250,710,500')
        '11-auth-api-key' = @('-Request', 'api-key', '-Steps', 'wait:1500|invoke:Layout|wait:800|invoke:AuthTab|wait:800', '-Crop', '490,250,710,700')
        '11-auth-oauth2-client-credentials' = @('-Request', 'oauth-2-0-client-credentials', '-Steps', 'wait:1500|invoke:Layout|wait:800|invoke:Send|wait:2500|invoke:AuthTab|wait:800|wheel:700,700,15|wait:600', '-Crop', '490,250,710,900')
        '11-auth-jwt' = @('-Request', 'jwt-signing-hs256', '-Steps', 'wait:1500|invoke:Layout|wait:800|invoke:AuthTab|wait:800', '-Crop', '490,250,710,900')
        '11-auth-aws-sigv4' = @('-Request', 'aws-signature-v4', '-Steps', 'wait:1500|invoke:Layout|wait:800|invoke:AuthTab|wait:800', '-Crop', '490,250,710,900')
        '11-auth-client-certificates' = @('-Certificates', '-Steps', ((& $palette 'Client certificates') + '|click:210,200|wait:800'), '-Crop', '330,165,1260,860')
    }
    'scripting' = [ordered]@{
        '12-scripting-post-response-js' = @('-Request', 'create-order', '-Steps', 'wait:1500|invoke:ScriptsTab|wait:800|invoke:Post-response|wait:800', '-Crop', '490,260,1420,230')
        '12-scripting-lua' = @('-Request', 'create-order-lua-test', '-Steps', 'wait:1500|invoke:ScriptsTab|wait:800|invoke:Post-response|wait:800', '-Crop', '490,260,1420,290')
        # The completion list is a popup: -Screen copies the screen. The click parks the mouse away from the list (no tooltip).
        '12-scripting-autocompletion' = @('-Screen', '-Request', 'create-order', '-Steps', 'wait:1500|invoke:ScriptsTab|wait:800|invoke:Post-response|wait:800|click:1700,600|keys:^a|type:yaapic.|wait:1200', '-Crop', '490,370,830,418')
        '12-scripting-snippets' = @('-Screen', '-Request', 'create-order', '-Steps', 'wait:1500|invoke:ScriptsTab|wait:800|invoke:Post-response|wait:800|invoke:SnippetsButton|wait:1200', '-Crop', '490,300,830,715')
        # Edits the second test in the editor (not saved) so that one test fails; the list needs a tall response pane.
        '12-scripting-tests-tab' = @('-Request', 'create-order', '-Steps', 'wait:1500|invoke:ScriptsTab|wait:800|invoke:Post-response|wait:800|click:1700,600|keys:^a|type:yaapic.test("Status is 201", () => yaapic.response.to.have.status(201));|keys:{ENTER}|type:yaapic.test("Order has id 5002", () => yaapic.expect(yaapic.response.json().orderId).to.equal(5002));|wait:600|focus:Resize request and response panels|keys:{UP 25}|wait:600|invoke:Send|wait:2500|click:741,586|wait:800', '-Crop', '490,550,1420,330')
        '12-scripting-console' = @('-Request', 'create-order-lua-test', '-Steps', 'wait:1500|invoke:Send|wait:3000|invoke:Console|wait:1000', '-Crop', '12,780,1896,300')
    }
    'import-and-export' = [ordered]@{
        '14-import-source' = @('-Steps', (& $palette 'Import a collection'), '-Crop', '398,153,1124,884')
        '14-import-preview' = @('-Steps', ($importDialog + '|openpath:' + (Join-Path $samples 'bookstore-postman.postman_collection.json') + '|wait:2500'), '-Crop', '398,153,1124,884')
        '14-import-curl' = @('-Steps', ((& $palette 'Import a collection') + '|focus:...or paste a cURL command or the content of a file|type:' + $curlSample + '|wait:500|invoke:Preview|wait:1500'), '-Crop', '398,153,1124,560')
        '14-export-dialog' = @('-Steps', ((& $palette 'Export a collection') + '|invoke:Export...|wait:2500|savepath:' + $tmp + '\bookstore-api|wait:2000'), '-Crop', '458,168,1004,854')
    }
    'collection-runner' = [ordered]@{
        '15-runner-setup' = @('-Steps', ($runnerOpen + '|click:Choose a CSV or JSON file...|wait:3000|openpath:' + $booksCsv + '|wait:1500'))
        '15-runner-results' = @('-Steps', ($runnerOpen + '|invoke:Run|wait:3500|clickitem:RunnerResultRowViewModel:1|wait:800'))
        '15-runner-folder-menu' = @('-Screen', '-Steps', 'wait:1500|click:119,211|wait:800|rclick:Health|wait:1200', '-Crop', '12,76,720,760')
    }
    'load-tests' = [ordered]@{
        '17-load-tests-setup' = @('-Steps', ($loadOpen + '|setvalue:Virtual users=8|setvalue:Duration=40|invoke:Profile|wait:800|select:Ramp up|wait:600|setvalue:Ramp-up=30|focus:Start|wait:600'))
        '17-load-tests-confirmation' = @('-Steps', ($loadOpen + '|setvalue:Virtual users=8|setvalue:Duration=40|invoke:Profile|wait:800|select:Ramp up|wait:600|setvalue:Ramp-up=30|invoke:Start|wait:1200'), '-Crop', '500,400,920,400')
        '17-load-tests-running' = @('-Steps', ($loadOpen + '|setvalue:Virtual users=8|setvalue:Duration=40|invoke:Profile|wait:800|select:Ramp up|wait:600|setvalue:Ramp-up=30|invoke:Start|wait:1000|invoke:Continue|wait:9000|focus:Stop'))
    }
    'mock-servers' = [ordered]@{
        '18-mock-servers-overview' = @('-Steps', ($mockOpen + '|' + $mockCalls))
        '18-mock-servers-conditions' = @('-Steps', ($mockOpen + '|' + $mockScroll), '-Crop', '390,415,1160,230')
        # Disabling the else route is an edit: the server and the route get a dot and the bar shows "Unsaved changes".
        '18-mock-servers-unsaved' = @('-Steps', ($mockOpen + '|click:446,490|wait:1000'), '-Crop', '82,72,1468,1083')
        '18-mock-servers-request-log' = @('-Steps', ($mockOpen + '|' + $mockCalls), '-Crop', '1000,72,910,210')
        # Saves the disabled else route (a "Save changes" prompt follows the Save: Don't save, the file is already written), starts the
        # server and sends GET /books/1 without a token: no route matches and the 404 body names the route whose conditions failed.
        '18-mock-servers-404-explained' = @('-Steps', ($mockOpen + '|click:446,490|wait:1000|click:478,1085|wait:1500|invoke:SecondaryButton|wait:1000|click:230,122|wait:1000|invoke:Start|wait:1000|click:46,112|wait:800|keys:^t|wait:1000|click:1000,213|type:http://127.0.0.1:3000/books/1|wait:500|invoke:Send|wait:2500'), '-Crop', '490,815,1420,330')
    }
    'monitors' = [ordered]@{
        '19-monitors-editor' = @('-Steps', $monitorRuns)
        '19-monitors-history' = @('-Steps', $monitorRuns, '-Crop', '490,505,1420,170')
        # The detached window of the Monitors view (-Window captures that window at its default size).
        '19-monitors-detached' = @('-Steps', ($monitorRuns + '|invoke:DetachMonitors|wait:2500'), '-Window', 'Monitors - Yaapic', '-WindowSize', '1500,900')
    }
    # Protocol pages: the Protocols folder of the sample workspace against the servers on port 5202. $row selects a row of the message log.
    'websocket-sse-and-socket-io' = [ordered]@{
        '20-realtime-new-request-menu' = @('-Screen', '-Request', 'echo-socket', '-Steps', 'wait:1500|invoke:New...|wait:1000', '-Crop', '490,130,860,520')
        '20-realtime-websocket' = @('-Request', 'echo-socket', '-Steps', 'wait:1500|invoke:Layout|wait:800|invoke:Connect|wait:1500|invoke:Send|wait:700|invoke:Send|wait:900|clickitem:@Rows:-2|wait:900', '-Crop', '1200,180,710,980')
        '20-realtime-sse' = @('-Request', 'event-stream', '-Steps', 'wait:1500|invoke:Layout|wait:800|invoke:Connect|wait:3000', '-Crop', '490,180,1420,320')
        '20-realtime-socketio' = @('-Request', 'admin-socket', '-Steps', 'wait:1500|invoke:Layout|wait:800|invoke:Connect|wait:2000|invoke:Emit|wait:1200', '-Crop', '1200,180,710,330')
        '20-realtime-socketio-settings' = @('-Request', 'admin-socket', '-Steps', 'wait:1500|invoke:Layout|wait:800|invoke:SettingsTab|wait:900', '-Crop', '490,180,700,700')
    }
    # MQTT and gRPC pages: the Sensors and Lab requests of the Protocols folder against the servers on ports 5203 and 5204.
    # The message editors of a request opened from a file do not paint, so the publish and gRPC captures close that tab, create a new request
    # and fill it in. $newRequest closes the opened tab and picks a kind from the New... menu.
    'mqtt' = [ordered]@{
        '21-mqtt-publish' = @('-Request', 'sensors', '-Steps', ($newRequest + 'New MQTT request|wait:1500|invoke:Layout|wait:800|click:1000,213|type:mqtt://127.0.0.1:5203|wait:300|invoke:SubscriptionsTab|wait:600|invoke:Add subscription|wait:800|click:760,357|type:sensors/#|wait:400|pickcombo:QoS=1|wait:600|invoke:ProtocolTab|wait:600|click:843,387|type:sensors/led|wait:300|pickcombo:QoS=1|wait:600|click:843,800|type:on|wait:500|invoke:Connect|wait:2000|invoke:Publish#2|wait:1200|clickitem:@Rows:-2|wait:900'))
        '21-mqtt-connection' = @('-Request', 'sensors', '-Steps', 'wait:1500|invoke:Layout|wait:800|invoke:ConnectionTab|wait:900', '-Crop', '490,260,710,650')
    }
    'grpc' = [ordered]@{
        '22-grpc-reflection-unary' = @('-Request', 'lab', '-Steps', ($newRequest + 'New gRPC request|wait:1500|invoke:Layout|wait:800|click:1500,213|type:http://127.0.0.1:5204|wait:300|invoke:ServiceTab|wait:800|invoke:LoadButton|wait:2500|pickcombo:Service=lab.Lab|wait:600|pickcombo:Method=Echo|wait:600|invoke:ProtocolTab|wait:600|click:843,700|keys:^a|type:{"text": "hello|wait:500|invoke:Invoke|wait:2000'))
        # Adds protos/lab.proto of the workspace copy through the Open dialog (__WORKSPACE__ is the throw-away workspace folder).
        '22-grpc-proto-files' = @('-Request', 'lab', '-Steps', ($newRequest + 'New gRPC request|wait:1500|invoke:Layout|wait:800|click:1500,213|type:http://127.0.0.1:5204|wait:300|invoke:ServiceTab|wait:800|invoke:FilesRadio|wait:1000|invoke:Add .proto file|wait:2500|openpath:__WORKSPACE__\protos\lab.proto|wait:1500|invoke:LoadButton|wait:2500'), '-Crop', '490,260,710,520')
        '22-grpc-server-streaming' = @('-Request', 'lab', '-Steps', ($newRequest + 'New gRPC request|wait:1500|invoke:Layout|wait:800|click:1500,213|type:http://127.0.0.1:5204|wait:300|invoke:ServiceTab|wait:800|invoke:LoadButton|wait:2500|pickcombo:Service=lab.Lab|wait:600|pickcombo:Method=Count|wait:600|invoke:ProtocolTab|wait:600|click:843,700|keys:^a|type:{"value": 5|wait:500|invoke:Invoke|wait:3500'), '-Crop', '1200,260,710,420')
    }
    # GraphQL and SOAP page: the Users query request against port 5201 (the server echoes the body). The splitter moves down to show the
    # Operation name box. The SOAP request is created in the app from the palette; SOAPAction "fail" makes the server answer a fault.
    'graphql-and-soap' = [ordered]@{
        '23-graphql-body' = @('-Request', 'users-query', '-Steps', 'wait:1500|click:745,284|wait:1000|focus:Resize request and response panels|keys:{DOWN 10}|wait:800', '-Crop', '490,300,1420,680')
        '23-graphql-schema-explorer' = @('-Request', 'users-query', '-Steps', 'wait:1500|click:745,284|wait:1000|invoke:Fetch schema|wait:2500|focus:Resize request and response panels|keys:{DOWN 10}|wait:800|click:1560,598|wait:1000', '-Crop', '490,300,1420,680')
        '23-graphql-response' = @('-Request', 'users-query', '-Steps', ($tall + '|invoke:Send|wait:2500'), '-Crop', '490,550,1420,600')
        '23-soap-fault' = @('-Request', 'users-query', '-Steps', 'wait:1500|keys:^k|wait:500|type:New SOAP request|wait:500|keys:{ENTER}|wait:1500|click:1000,213|type:http://127.0.0.1:5201/soap|wait:500|focus:Resize request and response panels|keys:{UP 25}|wait:600|click:640,284|wait:800|click:1200,443|keys:^a|type:"fail"|wait:500|invoke:Send|wait:2500|click:1200,684|wait:1000', '-Crop', '490,320,1420,560')
    }
    'personalization' = [ordered]@{
        '24-personalization-settings' = @('-Steps', 'wait:1500|invoke:Settings|wait:500|keys:{DOWN}{DOWN}{DOWN}{ENTER}|wait:800', '-Crop', '613,290,695,340')
        '24-personalization-accent' = @('-Accent', 'purple', '-Steps', 'wait:1500|invoke:Send|wait:2500')
    }
    'keyboard-shortcuts-and-command-palette' = [ordered]@{
        '25-shortcuts-palette' = @('-Steps', 'wait:1500|keys:^k|wait:500|type:book|wait:800', '-Crop', '540,180,840,610')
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
