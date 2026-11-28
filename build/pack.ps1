# Builds Telly's installer and update packages with Velopack: Telly-win-Setup.exe, the portable zip, and the
# *.nupkg + RELEASES files that installed copies update from. Publishing is done by the release workflow.
#
# Usage:
#   pwsh build/pack.ps1 -Version 1.0.0 [-OutputDir releases]
#
# Never run the resulting Telly-win-Setup.exe on a PC where Telly should not be installed (installer-test.ps1 does).
param([Parameter(Mandatory)][string]$Version, [string]$OutputDir = 'releases')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Push-Location $root
try {
    & (Join-Path $PSScriptRoot 'get-libmpv.ps1') # the LGPL libmpv ships next to Telly.exe
    $publish = Join-Path $root 'publish'
    Remove-Item $publish -Recurse -Force -ErrorAction SilentlyContinue
    # Locked restore: exactly the packages of packages.lock.json, as tested.
    dotnet publish src/Telly.App/Telly.App.csproj -c Release -r win-x64 --self-contained true -p:Version=$Version -p:RestoreLockedMode=true -o $publish
    if ($LASTEXITCODE) { throw "publish failed" }
    dotnet tool restore | Out-Null
    dotnet vpk pack --packId Telly --packVersion $Version --packDir $publish --mainExe Telly.exe `
        --packTitle Telly --packAuthors Telly --icon src/Telly.App/Telly.ico --outputDir $OutputDir
    if ($LASTEXITCODE) { throw "vpk pack failed" }
    Get-ChildItem $OutputDir | Select-Object Name, @{ n = 'MB'; e = { [math]::Round($_.Length / 1MB, 1) } } | Format-Table -AutoSize
}
finally { Pop-Location }
