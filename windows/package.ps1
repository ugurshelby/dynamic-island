$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$out = Join-Path $PSScriptRoot '..\dist'
$target = Join-Path $out 'Kenar-Windows'
dotnet publish Kenar.csproj -c Release -r win-x64 --self-contained true -o $target -p:DebugType=None
if ($LASTEXITCODE) { throw 'Publish failed' }
$check = Start-Process "$target\Kenar.exe" -ArgumentList '--check' -Wait -PassThru -WindowStyle Hidden
if ($check.ExitCode -ne 0 -or !(Select-String -Path checks.log -Pattern 'Checks completed' -Quiet)) {
    Get-Content checks.log -Tail 10
    throw 'Windows checks failed'
}
Copy-Item ..\LICENSE, NOTICE.txt -Destination $target
$runtime = Get-ChildItem "$HOME\.nuget\packages\microsoft.netcore.app.runtime.win-x64\9.*" -Directory |
    Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
Copy-Item "$runtime\LICENSE.TXT" "$target\DOTNET-LICENSE.txt"
Copy-Item "$runtime\THIRD-PARTY-NOTICES.TXT" "$target\DOTNET-NOTICES.txt"
Compress-Archive -Path $target -DestinationPath "$out\Kenar-Windows-x64.zip" -Force
