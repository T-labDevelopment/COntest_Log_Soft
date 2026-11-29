$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')
function Invoke-Dotnet {
    param([string[]]$Arguments)
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) { throw "dotnet failed: $LASTEXITCODE" }
}
Invoke-Dotnet -Arguments @('--version')
Invoke-Dotnet -Arguments @('run','--project','tests/CoreSmoke/CoreSmoke.csproj','-c','Release')
Invoke-Dotnet -Arguments @('publish','src/Desktop/Desktop.csproj','-c','Release','-r','win-x64','--self-contained','true','-p:PublishSingleFile=false','-o','dist/ContestLogger')
Write-Host 'Output: dist/ContestLogger/ContestLogger.exe'
