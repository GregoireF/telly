# Downloads the LGPL build of libmpv that Telly plays France Télévisions and Dailymotion with
# (docs/adr/0011-playback-engine.md) into lib/libmpv/libmpv-2.dll, which git ignores and the build copies next to
# Telly.exe. The release and its SHA-256 are pinned here: changing them is a reviewed change. The LGPL build matters:
# Telly is Apache-2.0, so it may ship libmpv as a separate, replaceable DLL, never a GPL build.
#
# Usage:
#   pwsh build/get-libmpv.ps1 [-Force]
#
# Requires: tar (built into Windows 10 and 11, reads .7z).
param([switch]$Force)
$ErrorActionPreference = 'Stop'
$release = '2026-11-27-1eab28e7b5'
$asset = 'mpv-dev-lgpl-x86_64-20261127-git-1eab28e7b5.7z'
$sha256 = 'a9476cc15ab1b8d486307ba1fd5066a4e44ce40d86a103a51e9c0608f226d2ba'
$root = Split-Path $PSScriptRoot -Parent
$dir = Join-Path $root 'lib\libmpv'
$dll = Join-Path $dir 'libmpv-2.dll'
if ((Test-Path $dll) -and -not $Force) { "libmpv already in $dir"; return }

$work = Join-Path ([IO.Path]::GetTempPath()) "telly-libmpv-$PID"
New-Item -ItemType Directory -Force $work, $dir | Out-Null
try {
    $archive = Join-Path $work $asset
    Invoke-WebRequest "https://github.com/zhongfly/mpv-winbuild/releases/download/$release/$asset" -OutFile $archive
    $actual = (Get-FileHash $archive -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($actual -ne $sha256) { throw "SHA-256 mismatch for $asset`: $actual" }
    tar -xf $archive -C $work libmpv-2.dll
    if ($LASTEXITCODE) { throw 'tar could not extract libmpv-2.dll' }
    Move-Item (Join-Path $work 'libmpv-2.dll') $dll -Force
    "libmpv $release (LGPL) in $dir"
}
finally { Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue }
