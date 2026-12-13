# The nightly check of the channel list: tests every direct stream of src/Telly.App/channels.json and its backup,
# notes the best picture each source offers, writes channels/report.md, copies the list to channels/channels.json
# and signs it (Ed25519, build/sign-channels.cs). Telly only accepts a list signed with the key built into it.
# Nothing is removed automatically: the report says what failed or lost quality, a human decides.
#
# Usage:
#   pwsh build/check-channels.ps1 [-KeyFile <private-key.pem>]
#
# Requires: the .NET SDK of global.json. The private key comes from $env:CHANNELS_SIGNING_KEY (the channels workflow
# gets it from the channels environment), else from -KeyFile (default %USERPROFILE%\.telly\channels-signing-key.pem).
param([string]$KeyFile = "$env:USERPROFILE\.telly\channels-signing-key.pem")
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$src = Join-Path $root 'src\Telly.App\channels.json'
$outDir = Join-Path $root 'channels'
New-Item -ItemType Directory -Force $outDir | Out-Null
$list = (Get-Content $src -Raw | ConvertFrom-Json).channels

$http = [System.Net.Http.HttpClient]::new(); $http.Timeout = [TimeSpan]::FromSeconds(10)
$http.DefaultRequestHeaders.UserAgent.ParseAdd('Telly/1.0')

# One source: "OK" / "HTTP 403" / "ERR", and for an HLS master the best variant it offers ("1080p 6.5 Mb/s").
function Test-Source([string]$url) {
    try {
        # Headers first: radios are endless streams, only an HLS manifest (a small text file) is read.
        $resp = $http.GetAsync($url, [System.Net.Http.HttpCompletionOption]::ResponseHeadersRead).GetAwaiter().GetResult()
        if (-not $resp.IsSuccessStatusCode) { $s = "HTTP $([int]$resp.StatusCode)"; $resp.Dispose(); return @($s, '') }
        $best = ''
        $type = "$($resp.Content.Headers.ContentType)"
        if ($type -match 'mpegurl' -or $url -match '\.m3u8') {
            $text = $resp.Content.ReadAsStringAsync().GetAwaiter().GetResult()
            $top = [regex]::Matches($text, '#EXT-X-STREAM-INF:([^\r\n]+)') | ForEach-Object {
                $a = $_.Groups[1].Value
                [pscustomobject]@{
                    h  = [int]('0' + [regex]::Match($a, 'RESOLUTION=\d+x(\d+)').Groups[1].Value)
                    bw = [int]('0' + [regex]::Match($a, '(?<![-A-Z])BANDWIDTH=(\d+)').Groups[1].Value)
                }
            } | Sort-Object h, bw | Select-Object -Last 1
            if ($top -and $top.h -gt 0) { $best = '{0}p {1:0.#} Mb/s' -f $top.h, ($top.bw / 1e6) }
        }
        $resp.Dispose()
        return @('OK', $best)
    } catch { return @('ERR', '') }
}

$rows = foreach ($c in $list) {
    if ($c.type -notin 'hls', 'audio') { [pscustomobject]@{ n = $c.number; name = $c.name; state = 'API'; best = ''; backup = ''; detail = $c.type }; continue }
    $main = Test-Source $c.url
    $backup = if ($c.backup) { (Test-Source $c.backup)[0] } else { '' }
    [pscustomobject]@{ n = $c.number; name = $c.name; state = $main[0]; best = $main[1]; backup = $backup; detail = ([uri]$c.url).Host }
}
$ok = @($rows | Where-Object state -in 'OK', 'API').Count
$low = @($rows | Where-Object { $_.best -match '^(\d+)p' -and [int]$Matches[1] -lt 720 }).Count
$md = @("# Contrôle des chaînes — $(Get-Date -Format 'yyyy-MM-dd HH:mm')", '',
    "$ok / $($rows.Count) OK · $low source(s) sous 720p", '',
    '| N° | Chaîne | État | Meilleure image | Secours | Source |', '|---|---|---|---|---|---|')
$md += $rows | ForEach-Object { "| $($_.n) | $($_.name) | $($_.state) | $($_.best) | $($_.backup) | $($_.detail) |" }
Set-Content (Join-Path $outDir 'report.md') $md -Encoding utf8

$json = Join-Path $outDir 'channels.json'
Copy-Item $src $json -Force
# Ed25519 signature (build/sign-channels.cs, NSec/libsodium): key from $env:CHANNELS_SIGNING_KEY, else -KeyFile.
dotnet run (Join-Path $PSScriptRoot 'sign-channels.cs') -- $json $KeyFile
if ($LASTEXITCODE -ne 0) { Write-Warning 'channels.json copied but NOT signed (Telly will ignore it).'; exit $LASTEXITCODE }
"channels.json signed · $ok/$($rows.Count) OK · $low below 720p · report in channels/report.md"
