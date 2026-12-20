$ErrorActionPreference = 'Stop'
$taskRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
Push-Location $taskRoot
try {
    # Fresh source builds and the normal launcher must select the same output.
    $taskPublisher = Get-Content -LiteralPath 'scripts/publish-pc.ps1' -Raw
    $taskDefaultOutput = [regex]::Match($taskPublisher, 'OutputDirectory = .*''\.\./(generated/[^'']+)''')
    $taskLauncher = Get-Content -LiteralPath 'Play DBZ.cmd' -Raw
    if (-not $taskDefaultOutput.Success -or
        -not $taskLauncher.Contains('%~dp0' + $taskDefaultOutput.Groups[1].Value.Replace('/', '\') + '\RemakePc.exe')) {
        throw 'Play DBZ must launch the publisher default output directory.'
    }
    $taskFiles = @(& git -c core.quotepath=false ls-files --cached --others --exclude-standard)
    if ($LASTEXITCODE -ne 0) { throw 'Cannot enumerate repository files.' }
    $taskIgnoredTracked = @(& git ls-files --cached --ignored --exclude-standard)
    if ($taskIgnoredTracked.Count) { throw "Ignored files were force-added: $($taskIgnoredTracked -join ', ')" }
    # Qualified production inputs must survive Git staging and fresh checkouts.
    $taskBaseline = Get-Content -LiteralPath 'docs/source-baseline.json' -Raw | ConvertFrom-Json
    foreach ($taskInput in $taskBaseline.files) {
        if ($taskFiles -cnotcontains $taskInput.path) { throw "Required source missing from Git: $($taskInput.path)" }
        $taskDigest = (Get-FileHash -LiteralPath $taskInput.path -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($taskDigest -ne $taskInput.sha256) { throw "Qualified source hash changed: $($taskInput.path). Review and update the source baseline for intentional changes." }
    }
    foreach ($taskName in $taskFiles) {
        if ($taskName -match '(^|/)(bin|obj|generated|artifacts|captures|roms|saves|local|\.vs|\.idea|node_modules)/' -or
            $taskName -match '(?i)(DBZ LotSS Editor|Form_Main|Data_Battlers|GameDataExporter)' -or
            $taskName -match '(?i)\.(pcaudio|pcm|pcdata|rgba|smc|sfc|swc|fig|spc|srm|sav|state|ips|bps|ups|xdelta|i64|idb|dll|exe|pdb|obj|lib|exp|zip|7z|rar|png|jpg|jpeg|gif|webp|bmp|wav|mp3|ogg|flac|vgm|mid|m4a|ttf|pfx|p12|pem|key)$' -or
            $taskName -match '(^|/)\.env($|\.)' -and $taskName -notmatch '\.env\.example$' -or
            $taskName -match '(?i)(\.desktop\.json|\.campaign\.json|\.pcsave\.json|desktop-settings\.json)$') {
            throw "Forbidden repository input: $taskName"
        }
        $taskPath = Join-Path $taskRoot $taskName
        if ((Get-Item -LiteralPath $taskPath).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Unexpected linked input: $taskName" }
        $taskBytes = [IO.File]::ReadAllBytes($taskPath)
        # Only the reviewed Windows application icon may contain binary data.
        if ($taskName -ceq 'src/RemakePc/LotSS.ico' -and
            (Get-FileHash -LiteralPath $taskPath -Algorithm SHA256).Hash -eq '727992A6BF9CB19D4B0FADB3EBFF15652353D64A71EB147F7B2A364B30B5DA83') {
            continue
        }
        if ($taskBytes -contains [byte]0) { throw "Binary source-tree input: $taskName" }
        $taskText = [Text.Encoding]::UTF8.GetString($taskBytes)
        if ($taskText -match '(gh[pousr]_[A-Za-z0-9]{30,}|github_pat_[A-Za-z0-9_]{40,}|-----BEGIN (RSA |EC |OPENSSH )?PRIVATE KEY-----)') {
            throw "Possible credential in: $taskName"
        }
        if ($taskName.EndsWith('.json')) {
            $taskJson = $taskText | ConvertFrom-Json
            if ($taskJson.PSObject.Properties['format'] -and $taskJson.format -match '(?i)(desktop-save|campaign-save|clocked-save)') {
                throw "Player save in: $taskName"
            }
        }
    }
    Write-Output "Repository boundary passed ($($taskFiles.Count) files)."
} finally { Pop-Location }
