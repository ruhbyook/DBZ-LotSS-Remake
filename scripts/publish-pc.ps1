#Requires -Version 7
param(
    [string]$ContentPack = (Join-Path $PSScriptRoot '../generated/qa-image-audit-20261207/candidate-v1/game.pcdata'),
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '../generated/current'),
    [string]$AndroidSagaZip = (Join-Path $PSScriptRoot '../generated/The-Android-Saga.zip'),
    [string[]]$VerificationSaves = @(),
    [string]$AudioPack = (Join-Path $PSScriptRoot '../generated/qa-vegeta-zarbon-film-20261205/candidate-v2/audio.pcaudio'),
    [switch]$UseCompiledPacks,
    [switch]$SetCurrent,
    [switch]$ReleaseZip,
    [switch]$FrameworkDependent,
    [switch]$SkipAudioVerification
)
$ErrorActionPreference = 'Stop'
$taskRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$taskSaga = if ($AndroidSagaZip) { (Resolve-Path -LiteralPath $AndroidSagaZip).Path }
$taskContent = (Resolve-Path -LiteralPath $ContentPack).Path
$taskOutput = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
$taskCurrent = Join-Path $taskRoot 'generated/current'
if ($taskOutput -eq $taskCurrent) {
    $SetCurrent = $true
    $taskOutput = Join-Path $taskRoot "generated/build-$(Get-Date -Format yyyyMMdd-HHmmss-fff)"
}
if (Test-Path -LiteralPath $taskOutput) { throw 'Choose a fresh output directory; existing game files are preserved.' }
$publishOptions = @()
if ($ReleaseZip) {
    $package = "$taskOutput-package"
    if ((Test-Path -LiteralPath $package) -or (Test-Path -LiteralPath "$taskOutput.zip")) {
        throw 'Choose a fresh package path.'
    }
    New-Item -ItemType Directory -Path $package | Out-Null
    $launcher = Join-Path $package 'LotSS Launcher.exe'
    $publishOptions += "-p:ReleaseLauncher=$launcher"
}
& dotnet publish (Join-Path $taskRoot 'src/RemakePc/RemakePc.csproj') -c Release -r win-x64 --self-contained (!$FrameworkDependent).ToString().ToLowerInvariant() @publishOptions -p:DebugType=None -p:DebugSymbols=false -o $taskOutput
if ($LASTEXITCODE -ne 0) { throw 'Independent PC publication failed.' }
New-Item -ItemType Directory -Path (Join-Path $taskOutput 'content') | Out-Null
function Install-GamePack([string]$Source, [string]$Name, [string]$Command) {
    $target = Join-Path $taskOutput "content/$Name"
    if ($UseCompiledPacks) {
        Copy-Item -LiteralPath $Source -Destination $target
        return
    }
    $start = [Diagnostics.ProcessStartInfo]::new((Join-Path $taskOutput 'RemakePc.exe'))
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.WindowStyle = [Diagnostics.ProcessWindowStyle]::Hidden
    foreach ($argument in @($Command, $Source, $target)) { $start.ArgumentList.Add($argument) }
    $process = [Diagnostics.Process]::Start($start)
    try {
        $process.WaitForExit()
        if ($process.ExitCode -ne 0) { throw "Packing $Name failed." }
    } finally { $process.Dispose() }
}
Install-GamePack $taskContent 'game.pcdata' '--pack-game'
if ($AudioPack) {
    $taskAudio = (Resolve-Path -LiteralPath $AudioPack).Path
    Install-GamePack $taskAudio 'audio.pcaudio' '--pack-audio'
}
Copy-Item -LiteralPath (Join-Path $taskRoot 'NOTICE.md') -Destination (Join-Path $taskOutput 'NOTICE.md')
Copy-Item -LiteralPath (Join-Path $taskRoot 'README.md') -Destination $taskOutput
$licenseFolder = Join-Path $taskOutput 'licenses'
Get-ChildItem -LiteralPath (Join-Path $taskRoot 'licenses') -File | Where-Object {
    -not $FrameworkDependent -or $_.Name -ne 'windowsdesktop-LICENSE.txt'
} | Copy-Item -Destination $licenseFolder -Force

$taskMods = Join-Path $taskOutput 'mods'
New-Item -ItemType Directory -Path $taskMods | Out-Null
[IO.File]::WriteAllText((Join-Path $taskMods 'active.json'), '{"mod": null}' + "`n")
# Keep verification fixtures out of the player's installed project list.
$taskFixtures = [IO.Path]::TrimEndingDirectorySeparator($taskOutput) + '-fixtures'
if (Test-Path -LiteralPath $taskFixtures) { throw 'Choose a fresh verification folder.' }
New-Item -ItemType Directory -Path $taskFixtures | Out-Null
$taskBundle = [Diagnostics.ProcessStartInfo]::new((Join-Path $taskOutput 'RemakePc.exe'))
$taskBundle.UseShellExecute = $false
$taskBundle.CreateNoWindow = $true
$taskBundle.WorkingDirectory = $taskOutput
$taskBundle.ArgumentList.Add('--bundle-projects')
$taskBundle.ArgumentList.Add($taskMods)
if ($taskSaga) { $taskBundle.ArgumentList.Add($taskSaga) }
$taskBundleProcess = [Diagnostics.Process]::Start($taskBundle)
try {
    $taskBundleProcess.WaitForExit()
    if ($taskBundleProcess.ExitCode -ne 0) { throw 'Failed to install the Studio tutorial or the Android Saga.' }
} finally { $taskBundleProcess.Dispose() }
$taskExampleStart = [Diagnostics.ProcessStartInfo]::new((Join-Path $taskOutput 'RemakePc.exe'))
$taskExampleStart.UseShellExecute = $false
$taskExampleStart.CreateNoWindow = $true
foreach ($taskArgument in @('--create-example-mod', (Join-Path $taskFixtures 'example-mod'))) { $taskExampleStart.ArgumentList.Add($taskArgument) }
$taskExampleProcess = [Diagnostics.Process]::Start($taskExampleStart)
try { $taskExampleProcess.WaitForExit(); $taskExampleExit = $taskExampleProcess.ExitCode } finally { $taskExampleProcess.Dispose() }
if ($taskExampleExit -ne 0) { throw 'Example mod creation/validation failed.' }
$taskContentExample = Join-Path $taskFixtures 'content-example'
$taskContentStart = [Diagnostics.ProcessStartInfo]::new((Join-Path $taskOutput 'RemakePc.exe'))
$taskContentStart.UseShellExecute = $false
$taskContentStart.CreateNoWindow = $true
foreach ($taskArgument in @('--create-content-example', $taskContentExample)) { $taskContentStart.ArgumentList.Add($taskArgument) }
$taskContentProcess = [Diagnostics.Process]::Start($taskContentStart)
try { $taskContentProcess.WaitForExit(); $taskContentExit = $taskContentProcess.ExitCode } finally { $taskContentProcess.Dispose() }
if ($taskContentExit -ne 0) { throw 'Content example creation/validation failed.' }
foreach ($taskLauncher in @('LotSS Studio.cmd', 'Play Unmodded.cmd')) {
    Copy-Item -LiteralPath (Join-Path $taskRoot ('scripts/launchers/' + $taskLauncher)) -Destination $taskOutput
}

@'
@echo off
cd /d "%~dp0"
start "" "%~dp0RemakePc.exe" --launcher
'@ | Set-Content -LiteralPath (Join-Path $taskOutput 'Play DBZ.cmd')
$taskForbidden = @(Get-ChildItem -LiteralPath $taskOutput -File -Recurse | Where-Object {
    $_.Extension -in @('.smc','.sfc','.spc','.srm','.sav') -or
    $_.Name -in @('lotss_cpu.dll','lotss_apu.dll','lotss_spc.dll','RemakeGame.dll','RemakeDesktop.dll')
})
if ($taskForbidden.Count) { throw 'A ROM or original runtime leaked into the PC installation.' }
$taskVerification = Join-Path $taskFixtures 'install-check.json'
$taskProcess = Start-Process -FilePath (Join-Path $taskOutput 'RemakePc.exe') -ArgumentList @('--verify-install', "`"$taskVerification`"") -WorkingDirectory $taskOutput -WindowStyle Hidden -PassThru -Wait
if ($taskProcess.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $taskVerification)) { throw 'Independent installed startup check failed.' }
$taskResult = Get-Content -LiteralPath $taskVerification -Raw | ConvertFrom-Json
if (-not $taskResult.Passed) { throw 'Independent installed content/field/save check failed.' }

$taskModReport = Join-Path $taskFixtures 'mod-check.json'
$taskModStart = [Diagnostics.ProcessStartInfo]::new((Join-Path $taskOutput 'RemakePc.exe'))
$taskModStart.UseShellExecute = $false
$taskModStart.CreateNoWindow = $true
foreach ($taskArgument in @('--verify-mod', (Join-Path $taskFixtures 'example-mod'), $taskModReport)) { $taskModStart.ArgumentList.Add($taskArgument) }
$taskModProcess = [Diagnostics.Process]::Start($taskModStart)
try { $taskModProcess.WaitForExit(); $taskModExit = $taskModProcess.ExitCode } finally { $taskModProcess.Dispose() }
if ($taskModExit -ne 0 -or -not (Test-Path -LiteralPath $taskModReport)) { throw 'Installed example mod verification failed.' }
$taskModResult = Get-Content -LiteralPath $taskModReport -Raw | ConvertFrom-Json
if (-not $taskModResult.Passed) { throw 'Installed example mod editing/render/save checks failed.' }

$taskContentReport = Join-Path $taskFixtures 'content-example-check.json'
$taskContentCheckStart = [Diagnostics.ProcessStartInfo]::new((Join-Path $taskOutput 'RemakePc.exe'))
$taskContentCheckStart.UseShellExecute = $false
$taskContentCheckStart.CreateNoWindow = $true
foreach ($taskArgument in @('--verify-content-example', $taskContentExample, $taskContentReport)) { $taskContentCheckStart.ArgumentList.Add($taskArgument) }
$taskContentCheck = [Diagnostics.Process]::Start($taskContentCheckStart)
try { $taskContentCheck.WaitForExit(); $taskContentCheckExit = $taskContentCheck.ExitCode } finally { $taskContentCheck.Dispose() }
if ($taskContentCheckExit -ne 0 -or -not (Test-Path -LiteralPath $taskContentReport)) { throw 'Installed content example check failed.' }
$taskContentResult = Get-Content -LiteralPath $taskContentReport -Raw | ConvertFrom-Json
if (-not $taskContentResult.Passed) { throw 'Installed story event and campaign battle checks failed.' }

if ($AudioPack -and -not $SkipAudioVerification) {
    $taskIntroProcess = Start-Process -FilePath (Join-Path $taskOutput 'RemakePc.exe') -ArgumentList @('--verify-intro', "`"$(Join-Path $taskFixtures 'intro-check.json')`"") -WorkingDirectory $taskOutput -WindowStyle Hidden -PassThru -Wait
    if ($taskIntroProcess.ExitCode -ne 0 -or -not (Test-Path -LiteralPath (Join-Path $taskFixtures 'intro-check.json'))) { throw 'Independent intro check failed.' }
    $taskAudioVerification = Join-Path $taskFixtures 'audio-check.json'
    $taskAudioProcess = Start-Process -FilePath (Join-Path $taskOutput 'RemakePc.exe') -ArgumentList @('--verify-audio', "`"$taskAudioVerification`"") -WorkingDirectory $taskOutput -WindowStyle Hidden -PassThru -Wait
    if ($taskAudioProcess.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $taskAudioVerification)) { throw 'Independent installed PCM check failed.' }
    $taskAudioResult = Get-Content -LiteralPath $taskAudioVerification -Raw | ConvertFrom-Json
    if (-not $taskAudioResult.Passed -or -not $taskAudioResult.NoAudioDevice -or -not $taskAudioResult.NoEmulatorCore) { throw 'Installed PCM verification failed.' }
}
# Optional read-only developer fixtures exercise the installed executable,
# never the old Earth route. Normal players need none of these files.
$taskSaveIndex = 0
foreach ($taskSave in $VerificationSaves) {
    $taskInputSave = (Resolve-Path -LiteralPath $taskSave).Path
    $taskSaveReport = Join-Path $taskFixtures ("save-check-{0}.json" -f $taskSaveIndex)
    $taskSaveStart = [Diagnostics.ProcessStartInfo]::new((Join-Path $taskOutput 'RemakePc.exe'))
    $taskSaveStart.UseShellExecute = $false
    $taskSaveStart.CreateNoWindow = $true
    $taskSaveStart.WindowStyle = [Diagnostics.ProcessWindowStyle]::Hidden
    $taskSaveStart.WorkingDirectory = $taskOutput
    foreach ($taskArgument in @('--verify-startup-save', $taskInputSave, $taskSaveReport)) { $taskSaveStart.ArgumentList.Add($taskArgument) }
    $taskSaveProcess = [Diagnostics.Process]::Start($taskSaveStart)
    try { $taskSaveProcess.WaitForExit(); $taskSaveExit = $taskSaveProcess.ExitCode } finally { $taskSaveProcess.Dispose() }
    if ($taskSaveExit -ne 0 -or -not (Test-Path -LiteralPath $taskSaveReport)) { throw "Installed saved continuation failed: $taskInputSave" }
    $taskSavedResult = Get-Content -LiteralPath $taskSaveReport -Raw | ConvertFrom-Json
    if (-not $taskSavedResult.Passed -or -not $taskSavedResult.SourceSaveReadOnly) { throw 'Installed saved continuation or input preservation failed.' }
    $taskSaveIndex++
}
# Generate the same example that New project creates. Keep checks, exports
# and recovery history outside the playable directory.
# The Studio checks are a separate program; run them against the package.
$taskChapterOut = [IO.Path]::TrimEndingDirectorySeparator($taskOutput) + '-chapter'
$taskChecks = [IO.Path]::TrimEndingDirectorySeparator($taskOutput) + '-checks'
& dotnet build (Join-Path $taskRoot 'tests/RemakePc.Checks/RemakePc.Checks.csproj') -c Release -o $taskChecks
if ($LASTEXITCODE -ne 0) { throw 'Studio checks build failed.' }
$taskChapter = [Diagnostics.ProcessStartInfo]::new((Join-Path $taskChecks 'RemakePc.Checks.exe'))
$taskChapter.UseShellExecute = $false
$taskChapter.CreateNoWindow = $true
$taskChapter.WorkingDirectory = $taskOutput
$taskChapter.RedirectStandardOutput = $true
$taskChapter.RedirectStandardError = $true
$taskChapter.ArgumentList.Add('--game')
$taskChapter.ArgumentList.Add($taskOutput)
$taskChapter.ArgumentList.Add('--studio-chapter')
$taskChapter.ArgumentList.Add($taskChapterOut)
$taskProcess = [Diagnostics.Process]::Start($taskChapter)
try {
    $outTask = $taskProcess.StandardOutput.ReadToEndAsync()
    $errTask = $taskProcess.StandardError.ReadToEndAsync()
    $taskProcess.WaitForExit()
    Write-Output $outTask.Result
    if ($taskProcess.ExitCode -ne 0) { throw "Chapter verification failed. $($errTask.Result)" }
} finally { $taskProcess.Dispose() }
$taskExpected = if ($taskSaga) { 'android-saga,studio-tutorial,studio-workshop' } else { 'studio-tutorial,studio-workshop' }
$taskIncluded = (Get-ChildItem -LiteralPath $taskMods -Directory | Sort-Object Name).Name -join ','
if ($taskIncluded -ne $taskExpected) { throw "Unexpected projects in package $taskIncluded" }
$taskManifests = @(Get-ChildItem -LiteralPath $taskOutput -File -Recurse -Filter mod.json)
$taskIds = ($taskManifests | ForEach-Object { $_.Directory.Name } | Sort-Object) -join ','
if ($taskIds -ne $taskExpected -or (Get-ChildItem -LiteralPath $taskOutput -Recurse -Filter '*.pcsave.json')) {
    throw 'Unexpected mod manifest or test save in the release.'
}
Write-Output "Bundled projects: $taskIncluded"
Write-Output "Independent PC executable: $(Join-Path $taskOutput 'RemakePc.exe')"
if ($SkipAudioVerification) { Write-Output 'Installed startup/save checks passed. Full PCM verification skipped by explicit option; audio remains packaged.' }
else { Write-Output 'Standalone PC bundle verified. No ROM, firmware or emulator library is required.' }

if ($ReleaseZip) {
    $game = New-Item -ItemType Directory -Path (Join-Path $package 'Game')
    Get-ChildItem -LiteralPath $taskOutput | Where-Object {
        $_.Name -notin @('RemakePc.exe','README.md') -and $_.Extension -notin @('.cmd','.bat')
    } | Copy-Item -Destination $game.FullName -Recurse
    # The ZIP keeps notices under Game and source examples on GitHub.
    $readme = Get-Content -LiteralPath (Join-Path $taskOutput 'README.md') -Raw
    $readme = $readme.Replace('](NOTICE.md)', '](Game/NOTICE.md)')
    $readme = $readme -replace '\]\((examples/|src/|tests/|schemas/|tools/)', '](https://github.com/ruhbyook/DBZ-LotSS-Remake/tree/main/$1'
    Set-Content -LiteralPath (Join-Path $package 'README.md') -Value $readme -NoNewline -Encoding utf8
    $report = Join-Path $taskFixtures 'launcher-check.json'
    $check = Start-Process -FilePath $launcher -ArgumentList @('--verify-install', "`"$report`"") -WorkingDirectory $package -WindowStyle Hidden -PassThru -Wait
    if ($check.ExitCode -ne 0 -or -not (Get-Content -LiteralPath $report -Raw | ConvertFrom-Json).Passed) {
        throw 'Release launcher startup check failed.'
    }
    [IO.Compression.ZipFile]::CreateFromDirectory($package, "$taskOutput.zip")
    Write-Output "Verified release: $taskOutput.zip"
}

# Switch local shortcuts only after all package checks have passed.
if ($SetCurrent) {
    $previous = Get-Item -LiteralPath $taskCurrent -Force -ErrorAction SilentlyContinue
    if ($previous -and $previous.LinkType -ne 'Junction') {
        throw "Refusing to replace $taskCurrent because it is not a junction."
    }
    $backup = "$taskCurrent-previous-$([guid]::NewGuid())"
    if ($previous) { [IO.Directory]::Move($taskCurrent, $backup) }
    try {
        New-Item -ItemType Junction -Path $taskCurrent -Target $taskOutput -ErrorAction Stop | Out-Null
    } catch {
        if ($previous) { [IO.Directory]::Move($backup, $taskCurrent) }
        throw
    }
    if ($previous) { [IO.Directory]::Delete($backup, $false) }
    Write-Output "Local shortcuts now use $taskOutput"
}
