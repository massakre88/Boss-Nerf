$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
dotnet build .\src\BossNerf\BossNerf.csproj --configuration Release
if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar.' }
Copy-Item .\src\BossNerf\bin\Release\net10.0\BossNerf.dll .\SPT_Runtime\user\mods\BossNerf\BossNerf.dll -Force
dotnet run --project .\tests\BossNerf.Tests\BossNerf.Tests.csproj --configuration Release -- .\SPT_Runtime\user\mods\BossNerf\config.json
if ($LASTEXITCODE -ne 0) { throw 'Falha nos testes.' }
Write-Host 'DLL compilada e testes concluídos.'
