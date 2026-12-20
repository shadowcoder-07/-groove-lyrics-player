# SPDX-License-Identifier: MIT
param([switch]$IncludeUi)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$dist = Join-Path $root 'dist'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath (Join-Path $dist 'Groove.exe'))) {
    throw 'Run scripts/build.ps1 first.'
}
$tests = @('LyricsTest')
if ($IncludeUi) { $tests += 'SeekTest' }
Push-Location $dist
try {
    foreach ($test in $tests) {
        $source = Join-Path $root "tests\$test.cs"
        $output = Join-Path $dist "$test.exe"
        & $compiler /nologo "/out:$output" /reference:System.Windows.Forms.dll $source
        if ($LASTEXITCODE -ne 0) { throw "Could not compile $test." }
        & $output
        if ($LASTEXITCODE -ne 0) { throw "$test failed." }
    }
} finally { Pop-Location }
