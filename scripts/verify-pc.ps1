param([string]$ContentPack, [string]$ReferenceRom, [string]$Report = './generated/pc-checks.json', [string]$AudioPack, [string]$BaseAudioPack)
$ErrorActionPreference = 'Stop'
$taskRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
Push-Location $taskRoot
try {
    & ./scripts/check-repository.ps1
    & dotnet build LotssIndependentPc.sln --configuration Release
    if ($LASTEXITCODE -ne 0) { throw 'Independent PC source build failed.' }
    & dotnet run --project tests/RemakeCore.Tests/RemakeCore.Tests.csproj --configuration Release --no-build
    if ($LASTEXITCODE -ne 0) { throw 'Pure C# mechanics tests failed.' }
    & dotnet run --project tests/RemakeMod.Tests/RemakeMod.Tests.csproj --configuration Release --no-build
    if ($LASTEXITCODE -ne 0) { throw 'Mod loader checks failed.' }
    $taskAudioArgs = @()
    if ($AudioPack) {
        $taskAudioReport = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Report + '.audio.json')
        New-Item -ItemType Directory -Path (Split-Path $taskAudioReport -Parent) -Force | Out-Null
        $taskAudioArgs = @($AudioPack, $taskAudioReport)
        if($ContentPack){$taskAudioArgs += $ContentPack}
    }
    & dotnet run --project tests/RemakeAudio.Tests/RemakeAudio.Tests.csproj --configuration Release --no-build -- @taskAudioArgs
    if ($LASTEXITCODE -ne 0) { throw 'Independent PCM audio checks failed.' }
    if ($ContentPack -or $ReferenceRom) {
        if (-not $ContentPack -or -not $ReferenceRom) { throw 'Decoder comparison requires both converted content and a development reference ROM.' }
        $taskReport = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Report)
        New-Item -ItemType Directory -Path (Split-Path $taskReport -Parent) -Force | Out-Null
        $taskRuntimeArgs = @($ContentPack,$ReferenceRom,$taskReport)
        if($AudioPack){$taskRuntimeArgs += @("--with-audio",$AudioPack);if($BaseAudioPack){$taskRuntimeArgs += $BaseAudioPack}}
        & dotnet run --project tests/RemakeRuntime.Tests/RemakeRuntime.Tests.csproj --configuration Release --no-build -- @taskRuntimeArgs
        if ($LASTEXITCODE -ne 0) { throw 'Independent content/game/save checks failed.' }
    } else {
        Write-Output 'Converted-data integration checks were not run: provide local conversion/reference inputs. This is a build/core-mechanics check only.'
    }
    Write-Output 'Independent PC sources compile without native emulator build targets. No game window or audio device opened.'
} finally { Pop-Location }
