<#
Measures what Isoletta costs while it sits idle.

    ./scripts/measure.ps1 -App <Isoletta.exe>[,<other Isoletta.exe>] [-Seconds 60] [-Runs 3] [-Settle 120]

Each app starts with its own empty profile, so an installed Isoletta and its files are not touched.
With two apps both run at the same time and share the same conditions, which makes before and after comparable.
Leave the mouse still and pause media while it runs. The report says when that was not the case.
Processor figures are percent of one core. The median of the runs is the result.
#>
param(
    [Parameter(Mandatory)][string[]]$App,
    [int]$Seconds = 60,
    [int]$Runs = 3,
    [int]$Settle = 120,
    [string]$Preferences = 'left auto no-hotkeys lang=en timer=1500',
    [string]$Json
)
$ErrorActionPreference = 'Stop'
Add-Type -Namespace Measure -Name Native -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool GetCursorPos(out System.Drawing.Point p);
[System.Runtime.InteropServices.DllImport("kernel32.dll")] public static extern bool QueryProcessCycleTime(System.IntPtr h, out ulong cycles);
'@ -ReferencedAssemblies System.Drawing.Primitives, System.Runtime

function Get-Median([double[]]$Values) { $s = $Values | Sort-Object; $s[[math]::Floor(($s.Count - 1) / 2)] }
function Get-Cursor { $p = [System.Drawing.Point]::Empty; [void][Measure.Native]::GetCursorPos([ref]$p); "$($p.X),$($p.Y)" }

$root = Join-Path ([IO.Path]::GetTempPath()) ('isoletta-measure-' + [guid]::NewGuid().ToString('N').Substring(0, 8))
$targets = @()
try {
    foreach ($path in $App) {
        $exe = (Resolve-Path $path).Path
        $profileFolder = Join-Path $root "p$($targets.Count)"
        New-Item $profileFolder -ItemType Directory -Force | Out-Null
        Set-Content (Join-Path $profileFolder 'preferences.txt') $Preferences -NoNewline
        $start = [Diagnostics.Stopwatch]::StartNew()
        $process = Start-Process $exe -ArgumentList '--profile', "`"$profileFolder`"" -PassThru
        $shown = $null
        while ($start.Elapsed.TotalSeconds -lt 12) {
            $process.Refresh()
            if (!$shown -and $process.MainWindowHandle -ne 0) { $shown = $start.Elapsed.TotalSeconds }
            Start-Sleep -Milliseconds 50
        }
        $process.Refresh()
        if ($process.HasExited) { throw "$exe closed during startup" }
        $targets += [pscustomobject]@{ App = $exe; Process = $process; WindowSeconds = $shown
            StartupCpuSeconds = [math]::Round($process.TotalProcessorTime.TotalSeconds, 2); Cpu = @(); Cycles = @() }
    }
    Start-Sleep -Seconds $Settle
    $moved = 0
    for ($run = 0; $run -lt $Runs; $run++) {
        $cursor = Get-Cursor
        $before = foreach ($t in $targets) { $t.Process.Refresh(); $c = [uint64]0; [void][Measure.Native]::QueryProcessCycleTime($t.Process.Handle, [ref]$c); [pscustomobject]@{ Ms = $t.Process.TotalProcessorTime.TotalMilliseconds; Cycles = $c } }
        $clock = [Diagnostics.Stopwatch]::StartNew()
        for ($i = 0; $i -lt $Seconds; $i++) { Start-Sleep -Seconds 1; if ((Get-Cursor) -ne $cursor) { $moved++; $cursor = Get-Cursor } }
        $elapsed = $clock.Elapsed.TotalMilliseconds
        for ($n = 0; $n -lt $targets.Count; $n++) {
            $t = $targets[$n]; $t.Process.Refresh(); $c = [uint64]0
            [void][Measure.Native]::QueryProcessCycleTime($t.Process.Handle, [ref]$c)
            $t.Cpu += [math]::Round(100 * ($t.Process.TotalProcessorTime.TotalMilliseconds - @($before)[$n].Ms) / $elapsed, 2)
            $t.Cycles += [math]::Round(($c - @($before)[$n].Cycles) / $elapsed / 1000, 2)
        }
    }
    $result = foreach ($t in $targets) {
        $t.Process.Refresh()
        [pscustomobject]@{
            App = $t.App
            IdleCpuPercent = Get-Median $t.Cpu
            IdleRuns = $t.Cpu -join ' / '
            IdleMegacyclesPerSecond = Get-Median $t.Cycles
            PrivateMB = [math]::Round($t.Process.PrivateMemorySize64 / 1MB, 1)
            WorkingSetMB = [math]::Round($t.Process.WorkingSet64 / 1MB, 1)
            Handles = $t.Process.HandleCount
            Threads = $t.Process.Threads.Count
            StartupCpuSeconds = $t.StartupCpuSeconds
            WindowSeconds = if ($t.WindowSeconds) { [math]::Round($t.WindowSeconds, 2) }
            CursorMovedSeconds = $moved
            Battery = (Get-CimInstance Win32_Battery -ErrorAction SilentlyContinue | Select-Object -First 1).BatteryStatus -eq 1
        }
    }
    $result | Format-List
    if ($Json) { $result | ConvertTo-Json | Set-Content $Json }
}
finally {
    foreach ($t in $targets) { if (!$t.Process.HasExited) { Stop-Process -Id $t.Process.Id -Force } }
    Start-Sleep -Milliseconds 500
    if (Test-Path $root) { Remove-Item $root -Recurse -Force -ErrorAction SilentlyContinue }
}
