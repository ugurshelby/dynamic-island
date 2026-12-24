$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$out = Join-Path $PSScriptRoot '..\dist'
$target = Join-Path $out 'Isoletta'
$checks = Join-Path $out 'checks'
Remove-Item $target, $checks -Recurse -Force -ErrorAction SilentlyContinue
New-Item $checks -ItemType Directory -Force | Out-Null

dotnet publish Isoletta.csproj -c Release -r win-x64 --self-contained true -o $target -p:DebugType=None -p:PublishReadyToRun=true
if ($LASTEXITCODE) { throw 'Publish failed' }

$log = Join-Path $checks 'checks.log'
$check = Start-Process "$target\Isoletta.exe" -ArgumentList '--check' -WorkingDirectory $checks -Wait -PassThru -WindowStyle Hidden
if ($check.ExitCode -ne 0 -or !(Select-String -Path $log -Pattern 'Checks completed' -Quiet)) {
    Get-Content $log -Tail 10
    throw 'Windows checks failed'
}

Copy-Item ..\LICENSE, NOTICE.txt -Destination $target
$packages = (dotnet nuget locals global-packages --list) -replace '^global-packages:\s*', ''
$runtime = Get-ChildItem (Join-Path $packages 'microsoft.netcore.app.runtime.win-x64\9.*') -Directory |
    Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
Copy-Item "$runtime\LICENSE.TXT" "$target\DOTNET-LICENSE.txt"
Copy-Item "$runtime\THIRD-PARTY-NOTICES.TXT" "$target\DOTNET-NOTICES.txt"
Compress-Archive -Path $target -DestinationPath "$out\Isoletta-Windows-x64.zip" -Force
Write-Host "Packaged $out\Isoletta-Windows-x64.zip"
