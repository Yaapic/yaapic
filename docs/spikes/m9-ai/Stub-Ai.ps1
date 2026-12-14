<#
.SYNOPSIS
Throw-away loopback stub of an OpenAI-compatible provider, for the M9-88 visual check (not part of Yaapic.sln, never a real provider).
.DESCRIPTION
Listens on 127.0.0.1:<port>. GET /v1/models lists two fake models. POST /v1/chat/completions streams (SSE) a canned answer made of Markdown text,
a JavaScript block and a yaapic-request proposal; when the last user message contains "rate limit" it answers 429 with retry-after: 5; when it
contains "slow" it streams one chunk every 600 ms so Stop can be tested. Every request line is appended to -Log (method, path, headers' names only
and the Authorization value is never logged), so a run can prove that nothing was sent while the assistant was off.
#>
param([int]$Port = 5198, [Parameter(Mandatory)][string]$Log)
$ErrorActionPreference = 'Stop'
$l = [Net.HttpListener]::new(); $l.Prefixes.Add("http://127.0.0.1:$Port/"); $l.Start()
$f = '```'
$answer = @(
    "Sure, here is a quick look at this request.`n`n", "The **status check** is missing; add a test and a proposal:`n`n",
    "${f}javascript`npm.test('Status is 200', () => pm.response.to.have.status(200));`n${f}`n`n",
    "${f}yaapic-request`n{`"name`":`"Create user (draft)`",`"method`":`"POST`",`"url`":`"{{baseUrl}}/users`",`"headers`":[{`"name`":`"Content-Type`",`"value`":`"application/json`"}],`"body`":{`"kind`":`"json`",`"text`":`"{\`"name\`":\`"Ada\`"}`"}}`n${f}`n`n",
    "${f}markdown`n# Create user`nCreates a user from a JSON body.`n${f}`n`n",
    "Let me know if you want more.")
while ($l.IsListening) {
    $c = $l.GetContext(); $r = $c.Request; $p = $r.Url.AbsolutePath
    $auth = if ($r.Headers['Authorization']) { 'authorization:present' } else { 'authorization:none' }
    Add-Content $Log "$([DateTime]::UtcNow.ToString('O')) $($r.HttpMethod) $p $auth"
    $o = $c.Response.OutputStream
    if ($p -eq '/v1/models') {
        $b = [Text.Encoding]::UTF8.GetBytes('{"object":"list","data":[{"id":"stub-small","object":"model"},{"id":"stub-large","object":"model"}]}')
        $c.Response.ContentType = 'application/json'; $o.Write($b, 0, $b.Length); $c.Response.Close(); continue
    }
    if ($p -eq '/v1/chat/completions') {
        $body = [IO.StreamReader]::new($r.InputStream).ReadToEnd()
        if ($body -match 'rate limit') {
            $c.Response.StatusCode = 429; $c.Response.Headers.Add('retry-after', '5'); $c.Response.ContentType = 'application/json'
            $b = [Text.Encoding]::UTF8.GetBytes('{"error":{"message":"Rate limit reached (stub)","type":"rate_limit"}}'); $o.Write($b, 0, $b.Length); $c.Response.Close(); continue
        }
        $slow = $body -match 'slow'
        $c.Response.ContentType = 'text/event-stream'; $c.Response.SendChunked = $true
        try {
            foreach ($piece in $answer) {
                $chunk = @{ choices = @(@{ index = 0; delta = @{ content = $piece } }) } | ConvertTo-Json -Compress -Depth 6
                $b = [Text.Encoding]::UTF8.GetBytes("data: $chunk`n`n"); $o.Write($b, 0, $b.Length); $o.Flush()
                Start-Sleep -Milliseconds $(if ($slow) { 1500 } else { 150 })
            }
            $fin = '{"choices":[{"index":0,"delta":{},"finish_reason":"stop"}],"usage":{"prompt_tokens":812,"completion_tokens":96}}'
            $b = [Text.Encoding]::UTF8.GetBytes("data: $fin`n`ndata: [DONE]`n`n"); $o.Write($b, 0, $b.Length); $c.Response.Close()
        } catch { try { $c.Response.Abort() } catch { } }
        continue
    }
    $c.Response.StatusCode = 404; $c.Response.Close()
}
