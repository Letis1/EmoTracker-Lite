<#
.SYNOPSIS
    Collect a CPU-sampling trace of a running EmoTracker for the orientation-switch freeze.

.DESCRIPTION
    Free alternative to the Rider profiler. Attaches dotnet-trace to the already-running
    EmoTracker process, samples for -Seconds, and emits a .speedscope.json you can open
    at https://www.speedscope.app (the page runs locally in the browser; the file is not
    uploaded anywhere).

    Usage:
      1. Start EmoTracker and load the pack.
      2. Run this script.
      3. While it counts down, drag the window across the aspect-ratio threshold
         (portrait <-> landscape) three or four times.
      4. Open the printed .speedscope.json file.

    Pair with EMOTRACKER_LAYOUT_TIMING=1 on the app to get per-phase timings in the log,
    which tells you whether the cost is the teardown, the rebuild, or the layout pass.

.PARAMETER Seconds
    Sampling duration. Default 20.

.PARAMETER OutDir
    Where to write the trace. Default: the repo's artifacts/ folder.
#>
[CmdletBinding()]
param(
    [int]$Seconds = 20,
    [string]$OutDir = (Join-Path $PSScriptRoot '..\artifacts')
)

$ErrorActionPreference = 'Stop'

$proc = Get-Process -Name 'EmoTracker' -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $proc) {
    Write-Error 'EmoTracker is not running. Start it (and load a pack) first, then re-run this script.'
}

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$out = Join-Path $OutDir "relayout-$stamp.nettrace"

$duration = [TimeSpan]::FromSeconds($Seconds).ToString('dd\:hh\:mm\:ss')

Write-Host ''
Write-Host "Attaching to EmoTracker (PID $($proc.Id)) for $Seconds seconds." -ForegroundColor Cyan
Write-Host 'NOW: flip the window between portrait and landscape a few times.' -ForegroundColor Yellow
Write-Host ''

dotnet-trace collect `
    --process-id $proc.Id `
    --profile cpu-sampling `
    --format Speedscope `
    --duration $duration `
    --output $out

$speedscope = [IO.Path]::ChangeExtension($out, '.speedscope.json')
Write-Host ''
if (Test-Path $speedscope) {
    Write-Host "Trace written: $speedscope" -ForegroundColor Green
    Write-Host 'Open it at https://www.speedscope.app (file stays local), then:' -ForegroundColor Green
    Write-Host '  - switch to "Left Heavy" view' -ForegroundColor Green
    Write-Host '  - search for RefreshTrackerLayout / MeasureOverride / ApplyTemplate' -ForegroundColor Green
} else {
    Write-Host "Trace written: $out (speedscope conversion not found)" -ForegroundColor Yellow
}
