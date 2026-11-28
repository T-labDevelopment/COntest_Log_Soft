$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')
function Invoke-Dotnet { & dotnet @args; if ($LASTEXITCODE -ne 0) { throw "dotnet failed: $LASTEXITCODE" } }
Invoke-Dotnet --version
Invoke-Dotnet run --project tests/CoreSmoke/CoreSmoke.csproj -c Release
Invoke-Dotnet publish src/Desktop/Desktop.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -o dist/ContestLogger
Write-Host 'Output: dist/ContestLogger/ContestLogger.exe'
