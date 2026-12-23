#Requires -Version 5.1
param(
    [string]$Version = "",
    [string]$Notes = "",
    [string]$Repo = "ngoctienvt/VLKT",
    [switch]$SkipExport,
    [switch]$ForceEngine,
    [switch]$DryRun,
    # Dang dang prerelease: launcher cua nguoi choi chua thay, dung de thu truoc khi --latest
    [switch]$Preview
)

$ErrorActionPreference = "Stop"
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$RepoRoot   = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot "..\.."))
$GameDir    = Join-Path $RepoRoot "game"
$BuildDir   = Join-Path $RepoRoot "build"
$LauncherSrc = Join-Path $RepoRoot "tools\launcher"
$PlaytestDir = Join-Path $BuildDir "VLKT-playtest"

$PacksPath  = Join-Path $LauncherSrc "published-packs.json"
$IndexPath  = Join-Path $LauncherSrc "published-data-index.json"
. (Join-Path $PSScriptRoot "release-data-packs.ps1")

function Get-FileSha256([string]$Path) {
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

function Get-StringSha256([string]$Text) {
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try {
        $bytes = [System.Text.Encoding]::UTF8.GetBytes($Text)
        $hash = $sha.ComputeHash($bytes)
        return ([System.BitConverter]::ToString($hash) -replace '-', '').ToLowerInvariant()
    } finally {
        $sha.Dispose()
    }
}

function Find-GodotConsole {
    $candidates = @()
    if ($env:VLKT_GODOT) { $candidates += $env:VLKT_GODOT }
    $candidates += (Join-Path $RepoRoot "Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe")
    $godotPathScript = Join-Path $PSScriptRoot "godot-path.ps1"
    if (Test-Path -LiteralPath $godotPathScript) {
        . $godotPathScript
        if ($env:VLKT_GODOT) { $candidates += $env:VLKT_GODOT }
    }
    foreach ($c in $candidates) {
        if ($c -and (Test-Path -LiteralPath $c)) { return $c }
    }
    throw "Khong tim thay Godot_v4.7.2-stable_mono_win64_console.exe."
}

function New-ZipFromFileMap([string]$ZipPath, [hashtable]$FileMap) {
    if (Test-Path -LiteralPath $ZipPath) { Remove-Item -LiteralPath $ZipPath -Force }
    $zip = [System.IO.Compression.ZipFile]::Open($ZipPath, [System.IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($entryName in ($FileMap.Keys | Sort-Object)) {
            $srcPath = $FileMap[$entryName]
            [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                $zip,
                $srcPath,
                $entryName,
                [System.IO.Compression.CompressionLevel]::Optimal
            ) | Out-Null
        }
    } finally {
        $zip.Dispose()
    }
}

function Get-MapContentHash([hashtable]$FileMap) {
    $sb = New-Object System.Text.StringBuilder
    foreach ($entryName in ($FileMap.Keys | Sort-Object)) {
        $h = Get-FileSha256 $FileMap[$entryName]
        [void]$sb.AppendLine("$entryName=$h")
    }
    return Get-StringSha256 $sb.ToString()
}

function Format-MB([long]$Bytes) {
    return ("{0:N2} MB" -f ($Bytes / 1MB))
}

if (-not $DryRun) { Assert-SourceReady $RepoRoot }

# 1. Export Godot build
if (-not $SkipExport) {
    $godot = Find-GodotConsole
    Write-Host "[1/5] Dang export ban game bang Godot..." -ForegroundColor Cyan
    if (-not (Test-Path -LiteralPath $BuildDir)) {
        New-Item -ItemType Directory -Path $BuildDir -Force | Out-Null
    }
    $proc = Start-Process -FilePath $godot `
        -ArgumentList @("--headless", "--path", "`"$GameDir`"", "--export-release", "`"Windows Desktop (VLKT Co-op)`"", "`"../build/VoLamKyTruyen.exe`"") `
        -NoNewWindow -Wait -PassThru
    if ($proc.ExitCode -ne 0) {
        throw "Godot export that bai (exit code $($proc.ExitCode))."
    }
} else {
    Write-Host "[1/5] Bo qua buoc export (-SkipExport)." -ForegroundColor DarkGray
}

# Verify exported outputs
$exePath  = Join-Path $BuildDir "VoLamKyTruyen.exe"
$pckPath  = Join-Path $BuildDir "VoLamKyTruyen.pck"
$dataDir  = Join-Path $BuildDir "data_VLKT_windows_x86_64"
$contentDir = Join-Path $GameDir "Content"

foreach ($req in @($exePath, $pckPath, (Join-Path $dataDir "VLKT.dll"), (Join-Path $dataDir "VLKT.Core.dll"))) {
    if (-not (Test-Path -LiteralPath $req)) {
        throw "Thieu file sau khi export: $req (kiem tra binary_format/embed_pck=false trong game/export_presets.cfg)."
    }
}

if ($SkipExport) {
    $headTime = [DateTimeOffset]::FromUnixTimeSeconds([long](& git -C $RepoRoot log -1 --format=%ct -- game)).LocalDateTime
    if ((Get-Item -LiteralPath $pckPath).LastWriteTime -lt $headTime) {
        throw "Ban export cu hon commit moi nhat cua game/. Chay lai khong kem -SkipExport."
    }
}

# Clear invalid GITHUB_TOKEN if keyring auth is available
$savedGhToken = $env:GITHUB_TOKEN
if ($env:GITHUB_TOKEN) {
    $env:GITHUB_TOKEN = $null
}

try {
    # 2. Determine release version tag
    if (-not $Version) {
        $datePrefix = "v" + (Get-Date -Format "yyyy.MM.dd")
        $existingTags = @()
        try {
            $tagLines = & gh release list --repo $Repo --limit 30 --json tagName -q ".[].tagName" 2>$null
            if ($LASTEXITCODE -eq 0 -and $tagLines) { $existingTags = @($tagLines) }
        } catch {}
        $n = 1
        while ($existingTags -contains "$datePrefix-$n") { $n++ }
        $Version = "$datePrefix-$n"
    }
    if (-not $Notes) {
        $shortHash = (& git -C $RepoRoot rev-parse --short HEAD 2>$null)
        $Notes = "Ban cap nhat $Version (commit $shortHash)."
    }

    Write-Host "[2/5] Dong goi phien ban $Version..." -ForegroundColor Cyan
    $releaseDir = Join-Path $BuildDir ("release\" + $Version)
    if (Test-Path -LiteralPath $releaseDir) { Remove-Item -LiteralPath $releaseDir -Recurse -Force }
    New-Item -ItemType Directory -Path $releaseDir -Force | Out-Null

    # Build file maps for engine pack and patch pack
    $engineMap = @{
        "game/VoLamKyTruyen.exe" = $exePath
    }
    $patchMap = @{
        "game/VoLamKyTruyen.pck"    = $pckPath
        "Choi game.bat"             = (Join-Path $LauncherSrc "Choi game.bat")
        "launcher/VLKT-Updater.ps1" = (Join-Path $LauncherSrc "VLKT-Updater.ps1")
        "DOC-TRUOC.txt"             = (Join-Path $LauncherSrc "DOC-TRUOC.txt")
    }

    Get-ChildItem -LiteralPath $dataDir -File | ForEach-Object {
        $rel = "game/data_VLKT_windows_x86_64/$($_.Name)"
        if ($_.Name -like "VLKT.*") {
            $patchMap[$rel] = $_.FullName
        } else {
            $engineMap[$rel] = $_.FullName
        }
    }

    Get-ChildItem -LiteralPath $contentDir -Recurse -File | ForEach-Object {
        $relSub = $_.FullName.Substring($contentDir.Length).TrimStart('\') -replace '\\', '/'
        $patchMap["game/Content/$relSub"] = $_.FullName
    }

    # Skill VFX overrides sit outside game/ and data/; without them the game silently shows the original effects
    $vfxCustomDir = Join-Path $RepoRoot "vfx-custom"
    if (-not (Test-Path -LiteralPath (Join-Path $vfxCustomDir "overrides.json"))) { throw "Thieu vfx-custom/overrides.json: VFX ky nang se mat trong ban dong goi." }
    $vfxCustomMap = @{}
    Get-ChildItem -LiteralPath $vfxCustomDir -Recurse -File | Where-Object { $_.Extension -ne ".md" } | ForEach-Object {
        $vfxCustomMap["vfx-custom/" + ($_.FullName.Substring($vfxCustomDir.Length + 1) -replace '\\', '/')] = $_.FullName
    }
    foreach ($entryName in $vfxCustomMap.Keys) { $patchMap[$entryName] = $vfxCustomMap[$entryName] }

    # Data packs are cumulative: every manifest lists all published packs plus one new delta pack
    $published = Read-PublishedPacks $PacksPath
    $dataIndex = Read-DataIndex $IndexPath
    Write-Host "  Dang so sanh data\raw voi nhung gi nguoi choi da co..." -ForegroundColor Gray
    $delta = Get-DataDelta (Join-Path $RepoRoot "data\raw") $dataIndex
    $assetsMap = $delta.Files

    $uploadAssets = @()
    $packs = @()
    $releaseUrl = "https://github.com/$Repo/releases/download/$Version/"

    $engineContentHash = Get-MapContentHash $engineMap
    $enginePack = $published.engine
    if ((-not $ForceEngine) -and $enginePack.contentHash -eq $engineContentHash) {
        Write-Host "  Engine khong doi -> dung lai goi da dang." -ForegroundColor Green
    } else {
        Write-Host "  Dang nen vlkt-engine.zip..." -ForegroundColor Gray
        $engineZip = Join-Path $releaseDir "vlkt-engine.zip"
        New-ZipFromFileMap -ZipPath $engineZip -FileMap $engineMap
        $uploadAssets += $engineZip
        $enginePack = [pscustomobject][ordered]@{
            id          = "engine"
            asset       = "vlkt-engine.zip"
            url         = $releaseUrl + "vlkt-engine.zip"
            sha256      = Get-FileSha256 $engineZip
            sizeBytes   = (Get-Item -LiteralPath $engineZip).Length
            contentHash = $engineContentHash
            checkFile   = "game/VoLamKyTruyen.exe"
        }
    }
    $packs += $enginePack

    $dataPacks = @($published.data)
    if ($assetsMap.Count -gt 0) {
        $dataZip = Join-Path $releaseDir "vlkt-data.zip"
        New-ZipFromFileMap -ZipPath $dataZip -FileMap $assetsMap
        $dataLen = (Get-Item -LiteralPath $dataZip).Length
        Write-Host ("  -> vlkt-data.zip: {0} file moi, {1}" -f $assetsMap.Count, (Format-MB $dataLen)) -ForegroundColor Green
        $uploadAssets += $dataZip
        $dataPacks += [pscustomobject][ordered]@{
            id          = "data-$Version"
            asset       = "vlkt-data.zip"
            url         = $releaseUrl + "vlkt-data.zip"
            sha256      = Get-FileSha256 $dataZip
            sizeBytes   = $dataLen
            contentHash = Get-MapContentHash $assetsMap
            checkFile   = [string]@($assetsMap.Keys | Sort-Object)[0]
        }
    }
    $packs += $dataPacks

    Write-Host "  Dang nen vlkt-patch.zip..." -ForegroundColor Gray
    $patchZip = Join-Path $releaseDir "vlkt-patch.zip"
    New-ZipFromFileMap -ZipPath $patchZip -FileMap $patchMap
    $patchLen = (Get-Item -LiteralPath $patchZip).Length
    $patchSha = Get-FileSha256 $patchZip
    $patchContentHash = Get-MapContentHash $patchMap
    Write-Host ("  -> vlkt-patch.zip:  {0}" -f (Format-MB $patchLen)) -ForegroundColor Green
    $uploadAssets += $patchZip
    $packs += [ordered]@{
        id          = "patch"
        asset       = "vlkt-patch.zip"
        url         = "https://github.com/$Repo/releases/download/$Version/vlkt-patch.zip"
        sha256      = $patchSha
        sizeBytes   = $patchLen
        contentHash = $patchContentHash
        checkFile   = "game/VoLamKyTruyen.pck"
    }

    $manifest = [ordered]@{
        version     = $Version
        publishedAt = (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ")
        notes       = $Notes
        packs       = $packs
        deleteFiles = @()
    }
    $manifestPath = Join-Path $releaseDir "manifest.json"
    $manifest | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $manifestPath -Encoding UTF8
    $uploadAssets += $manifestPath
    $requiredIds = @("engine", "patch") + @($dataPacks | ForEach-Object { $_.id })
    Assert-ManifestComplete $manifestPath $requiredIds $releaseUrl $releaseDir

    # 3. Create tiny one-time launcher zip for friends who already have the old playtest folder
    Write-Host "[3/5] Tao goi cai dat Launcher nho (VLKT-cai-launcher.zip)..." -ForegroundColor Cyan
    $launcherSetupZip = Join-Path $BuildDir "VLKT-cai-launcher.zip"
    New-ZipFromFileMap -ZipPath $launcherSetupZip -FileMap @{
        "Choi game.bat"             = (Join-Path $LauncherSrc "Choi game.bat")
        "launcher/VLKT-Updater.ps1" = (Join-Path $LauncherSrc "VLKT-Updater.ps1")
        "DOC-TRUOC.txt"             = (Join-Path $LauncherSrc "DOC-TRUOC.txt")
    }
    Write-Host ("  -> {0} ({1:N1} KB)" -f $launcherSetupZip, ((Get-Item -LiteralPath $launcherSetupZip).Length / 1KB)) -ForegroundColor Gray

    # 4. Sync local build/VLKT-playtest folder (keeps data/ and saves/ untouched)
    $playtestRunning = @(Get-Process -Name "VoLamKyTruyen" -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith($PlaytestDir, [StringComparison]::OrdinalIgnoreCase) }).Count -gt 0
    if ($playtestRunning) {
        Write-Host "[4/5] Game playtest dang mo -> bo qua dong bo, launcher se tu cap nhat lan sau." -ForegroundColor Yellow
    } elseif (Test-Path -LiteralPath $PlaytestDir) {
        Write-Host "[4/5] Dong bo thu muc build/VLKT-playtest cuc bo..." -ForegroundColor Cyan
        $ptGameDir = Join-Path $PlaytestDir "game"
        $ptDataDir = Join-Path $ptGameDir "data_VLKT_windows_x86_64"
        $ptContentDir = Join-Path $ptGameDir "Content"
        $ptLauncherDir = Join-Path $PlaytestDir "launcher"

        New-Item -ItemType Directory -Path $ptDataDir -Force | Out-Null
        New-Item -ItemType Directory -Path $ptContentDir -Force | Out-Null
        New-Item -ItemType Directory -Path $ptLauncherDir -Force | Out-Null

        Copy-Item -LiteralPath $exePath -Destination (Join-Path $ptGameDir "VoLamKyTruyen.exe") -Force
        Copy-Item -LiteralPath $pckPath -Destination (Join-Path $ptGameDir "VoLamKyTruyen.pck") -Force
        Copy-Item -Path (Join-Path $dataDir "*") -Destination $ptDataDir -Recurse -Force
        Copy-Item -Path (Join-Path $contentDir "*") -Destination $ptContentDir -Recurse -Force
        Copy-Item -LiteralPath (Join-Path $LauncherSrc "Choi game.bat") -Destination (Join-Path $PlaytestDir "Choi game.bat") -Force
        Copy-Item -LiteralPath (Join-Path $LauncherSrc "DOC-TRUOC.txt") -Destination (Join-Path $PlaytestDir "DOC-TRUOC.txt") -Force
        Copy-Item -LiteralPath (Join-Path $LauncherSrc "VLKT-Updater.ps1") -Destination (Join-Path $ptLauncherDir "VLKT-Updater.ps1") -Force

        $looseMap = $assetsMap + $vfxCustomMap
        foreach ($entryName in $looseMap.Keys) {
            $dst = Join-Path $PlaytestDir ($entryName -replace '/', '\')
            $dstDir = Split-Path -Parent $dst
            if (-not (Test-Path -LiteralPath $dstDir)) { New-Item -ItemType Directory -Path $dstDir -Force | Out-Null }
            Copy-Item -LiteralPath $looseMap[$entryName] -Destination $dst -Force
        }

        # Only record packs copied just now; the launcher fetches any other pack this folder lacks
        $localStatePath = Join-Path $ptLauncherDir "state.json"
        $localPacks = [ordered]@{}
        if (Test-Path -LiteralPath $localStatePath) {
            $oldState = Get-Content -LiteralPath $localStatePath -Raw -Encoding UTF8 | ConvertFrom-Json
            if ($oldState.packs) { foreach ($prop in $oldState.packs.PSObject.Properties) { $localPacks[$prop.Name] = [string]$prop.Value } }
        }
        foreach ($p in $packs) {
            if ($p.id -in @("engine", "patch", "data-$Version")) { $localPacks[$p.id] = $p.sha256 }
        }
        $localState = [ordered]@{
            version = $Version
            packs   = $localPacks
        }
        $localState | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $ptLauncherDir "state.json") -Encoding UTF8
    }

    # 5. Publish GitHub Release
    if ($DryRun) {
        Write-Host "[5/5] Che do -DryRun: bo qua buoc day len GitHub Releases." -ForegroundColor Yellow
        Write-Host "  Manifest: $manifestPath"
    } else {
        Write-Host "[5/5] Dang tai len GitHub Release $Version ($Repo)..." -ForegroundColor Cyan
        $headSha = (& git -C $RepoRoot rev-parse HEAD)
        $visibility = if ($Preview) { "--prerelease" } else { "--latest" }
        & gh release create $Version @uploadAssets --repo $Repo --target $headSha --title "VLKT $Version" --notes $Notes $visibility
        if ($LASTEXITCODE -ne 0) {
            throw "gh release create that bai (exit code $LASTEXITCODE)."
        }
        Save-DataIndex $IndexPath $dataIndex $delta.Hashes
        $packsJson = [ordered]@{ engine = $enginePack; data = $dataPacks } | ConvertTo-Json -Depth 5
        [System.IO.File]::WriteAllText($PacksPath, ($packsJson -replace "`r`n", "`n") + "`n")
        Write-Host ""
        Write-Host "Nho commit tools/launcher/published-*.json: lan phat hanh sau can hai file nay." -ForegroundColor Yellow
        if ($Preview) {
            Write-Host "Day la ban xem truoc. Thu: VLKT-Updater.ps1 -ManifestUrl ${releaseUrl}manifest.json" -ForegroundColor Yellow
            Write-Host "Mo cho nguoi choi: gh release edit $Version --repo $Repo --prerelease=false --latest" -ForegroundColor Yellow
        }
        Write-Host "HOAN TAT! Ban cap nhat $Version da san sang." -ForegroundColor Green
        Write-Host "URL: https://github.com/$Repo/releases/tag/$Version" -ForegroundColor Cyan
    }
} finally {
    if ($savedGhToken) { $env:GITHUB_TOKEN = $savedGhToken }
}
