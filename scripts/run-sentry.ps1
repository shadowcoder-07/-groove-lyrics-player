# SPDX-License-Identifier: MIT
param([switch]$Test)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$dsnFile = Join-Path $root '.sentry-dsn.local'
$localDotnet = Join-Path (Split-Path -Parent $root) 'dotnet-sdk\dotnet.exe'
$dotnet = if (Test-Path -LiteralPath $localDotnet) { $localDotnet } else { 'dotnet' }
$previousDsn = $env:SENTRY_DSN
$previousTest = $env:GROOVE_SENTRY_TEST
try {
    if (-not $env:SENTRY_DSN -and (Test-Path -LiteralPath $dsnFile)) {
        $env:SENTRY_DSN = (Get-Content -LiteralPath $dsnFile -Raw).Trim()
    }
    if (-not $env:SENTRY_DSN) { throw 'Set SENTRY_DSN to the Sentry project DSN first.' }
    & $dotnet build (Join-Path $root 'Groove.Sentry.csproj') -c Release
    if ($LASTEXITCODE -ne 0) { throw 'Sentry build failed.' }
    $env:GROOVE_SENTRY_TEST = if ($Test) { '1' } else { '0' }
    & (Join-Path $root 'bin\Release\net48\Groove.exe')
} finally {
    $env:SENTRY_DSN = $previousDsn
    $env:GROOVE_SENTRY_TEST = $previousTest
}
