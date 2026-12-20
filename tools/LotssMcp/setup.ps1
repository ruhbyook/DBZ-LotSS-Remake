param([string]$GamePack)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/../..").Path
$dev = Join-Path $root 'generated/automation'
if (!$GamePack) {
    $launcher = Get-Content -Raw "$root/Play DBZ.cmd"
    if ($launcher -notmatch 'generated\\([^\\"]+)\\RemakePc\.exe') { throw 'Pass -GamePack path\to\game.pcdata' }
    $GamePack = "$root/generated/$($Matches[1])/content/game.pcdata"
}
if (!(Test-Path -LiteralPath $GamePack -PathType Leaf)) { throw "Missing game pack: $GamePack" }
New-Item -ItemType Directory -Force "$dev/content" | Out-Null
Copy-Item -LiteralPath $GamePack -Destination "$dev/content/game.pcdata"
$python = "$dev/venv/Scripts/python.exe"
if (!(Test-Path $python)) {
    python -m venv "$dev/venv"
    if ($LASTEXITCODE) { throw 'Python environment setup failed.' }
}
& $python -m pip install --only-binary=:all: --disable-pip-version-check --quiet "mcp==1.30.0"
if ($LASTEXITCODE) { throw 'SDK installation failed.' }
dotnet build "$PSScriptRoot/LotssMcp.csproj" -c Release
if ($LASTEXITCODE) { throw 'Worker build failed.' }
Write-Output "MCP command: $python"
Write-Output "Argument: $PSScriptRoot/server.py"