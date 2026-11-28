# Runs the tests with coverage of Telly.Core, the logic, and fails below a minimum share of covered lines.
#
# Writes TestResults/coverage/: an HTML report, Summary.md, and the README badges (coverage.json, tests.json) that the
# ci workflow publishes on the `badges` branch. In GitHub Actions the summary is added to the run page.
#
# Usage:
#   pwsh build/coverage.ps1 [-Min 80] [-Configuration Release] [-NoBuild]
#
# Requires: the .NET SDK of global.json, and `dotnet tool restore` (reportgenerator).
param([int]$Min = 80, [string]$Configuration = 'Debug', [switch]$NoBuild)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$results = Join-Path $root 'TestResults'
if (Test-Path $results) { Remove-Item -Recurse -Force $results }

$testArgs = @('test', (Join-Path $root 'tests/Telly.Tests/Telly.Tests.csproj'), '-c', $Configuration,
  '--settings', (Join-Path $root 'tests/coverage.runsettings'), '--collect:XPlat Code Coverage',
  '--results-directory', $results, '--logger', 'trx;LogFileName=tests.trx', '-nologo')
if ($NoBuild) { $testArgs += '--no-build' }
& dotnet @testArgs
if ($LASTEXITCODE) { throw "Tests failed ($LASTEXITCODE)" }

$report = Join-Path $results 'coverage'
& dotnet tool run reportgenerator "-reports:$results/**/coverage.cobertura.xml" "-targetdir:$report" '-reporttypes:Html;MarkdownSummaryGithub;JsonSummary' '-verbosity:Warning'
if ($LASTEXITCODE) { throw 'reportgenerator failed' }

$summary = Get-Content (Join-Path $report 'Summary.json') -Raw | ConvertFrom-Json
$line = [double]$summary.summary.linecoverage
$branch = [double]$summary.summary.branchcoverage
if ($env:GITHUB_STEP_SUMMARY) { Get-Content (Join-Path $report 'SummaryGithub.md') | Add-Content $env:GITHUB_STEP_SUMMARY }
"Telly.Core: {0:0.0} % of lines, {1:0.0} % of branches (minimum {2} %)" -f $line, $branch, $Min

# README badges (shields.io "endpoint" format), published on the `badges` branch by the CI on main.
$trx = [xml](Get-Content (Get-ChildItem $results -Recurse -Filter tests.trx | Select-Object -First 1).FullName)
$counters = $trx.TestRun.ResultSummary.Counters
$color = if ($line -ge 90) { 'brightgreen' } elseif ($line -ge 80) { 'green' } else { 'red' }
$badges = Join-Path $report 'badges'
New-Item -ItemType Directory -Force $badges | Out-Null
@{ schemaVersion = 1; label = 'coverage'; message = ('{0:0}%' -f [Math]::Floor($line)); color = $color } |
    ConvertTo-Json -Compress | Set-Content (Join-Path $badges 'coverage.json') -Encoding utf8NoBOM
@{ schemaVersion = 1; label = 'tests'; message = "$($counters.passed) passed"; color = $(if ([int]$counters.failed -eq 0) { 'brightgreen' } else { 'red' }) } |
    ConvertTo-Json -Compress | Set-Content (Join-Path $badges 'tests.json') -Encoding utf8NoBOM
if ($line -lt $Min) { throw ("Coverage {0:0.0} % is below {1} %" -f $line, $Min) }
