#Requires -Version 5.1
param(
    [switch]$NoLaunch,
    [string]$ManifestUrl = "https://github.com/ngoctienvt/VLKT/releases/latest/download/manifest.json"
)

$ErrorActionPreference = "Stop"
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
Add-Type -AssemblyName System.IO.Compression.FileSystem

$InstallRoot = Split-Path -Parent $PSScriptRoot
$LauncherDir = $PSScriptRoot
$StateFile   = Join-Path $LauncherDir "state.json"
$TmpDir      = Join-Path $LauncherDir ".tmp"
$GameExe     = Join-Path $InstallRoot "game\VoLamKyTruyen.exe"

function Format-Bytes([long]$Bytes) {
    if ($Bytes -ge 1MB) { return ("{0:N2} MB" -f ($Bytes / 1MB)) }
    if ($Bytes -ge 1KB) { return ("{0:N1} KB" -f ($Bytes / 1KB)) }
    return "$Bytes B"
}

function Get-FileSha256([string]$Path) {
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

function Invoke-DownloadFile([string]$Url, [string]$DestPath, [string]$Label) {
    $req = [System.Net.HttpWebRequest]::Create($Url)
    $req.UserAgent = "VLKT-Launcher/1.0"
    $req.AllowAutoRedirect = $true
    $req.Timeout = 30000
    $req.ReadWriteTimeout = 60000

    $resp = $req.GetResponse()
    try {
        $total = $resp.ContentLength
        $inStream = $resp.GetResponseStream()
        $outStream = [System.IO.File]::Create($DestPath)
        try {
            $buf = New-Object byte[] 65536
            [long]$readTotal = 0
            $sw = [System.Diagnostics.Stopwatch]::StartNew()
            $lastDraw = 0
            while (($n = $inStream.Read($buf, 0, $buf.Length)) -gt 0) {
                $outStream.Write($buf, 0, $n)
                $readTotal += $n
                if ($sw.ElapsedMilliseconds - $lastDraw -ge 150) {
                    $lastDraw = $sw.ElapsedMilliseconds
                    $speed = if ($sw.Elapsed.TotalSeconds -gt 0.1) { Format-Bytes ([long]($readTotal / $sw.Elapsed.TotalSeconds)) } else { "..." }
                    if ($total -gt 0) {
                        $pct = [int](($readTotal * 100) / $total)
                        Write-Host ("`r  {0}: {1,3}% ({2} / {3}) - {4}/s   " -f $Label, $pct, (Format-Bytes $readTotal), (Format-Bytes $total), $speed) -NoNewline
                    } else {
                        Write-Host ("`r  {0}: {1} - {2}/s   " -f $Label, (Format-Bytes $readTotal), $speed) -NoNewline
                    }
                }
            }
            if ($total -gt 0) {
                Write-Host ("`r  {0}: 100% ({1} / {1}) - Xong!          " -f $Label, (Format-Bytes $total))
            } else {
                Write-Host ("`r  {0}: {1} - Xong!          " -f $Label, (Format-Bytes $readTotal))
            }
        } finally {
            $outStream.Dispose()
            $inStream.Dispose()
        }
    } finally {
        $resp.Dispose()
    }
}

function Expand-PackSafe([string]$ZipPath, [string]$DestRoot) {
    $rootFull = [System.IO.Path]::GetFullPath($DestRoot).TrimEnd('\') + '\'
    $zip = [System.IO.Compression.ZipFile]::OpenRead($ZipPath)
    try {
        foreach ($entry in $zip.Entries) {
            $rel = $entry.FullName -replace '/', '\'
            if ([string]::IsNullOrWhiteSpace($rel) -or $rel.EndsWith('\')) { continue }

            # Never touch player saves
            if ($rel -match '^(?i)saves(\\|$)') { continue }

            $targetPath = [System.IO.Path]::GetFullPath((Join-Path $DestRoot $rel))
            if (-not $targetPath.StartsWith($rootFull, [System.StringComparison]::OrdinalIgnoreCase)) {
                throw "Duong dan khong hop le trong goi cap nhat: $rel"
            }

            $parentDir = Split-Path -Parent $targetPath
            if (-not (Test-Path -LiteralPath $parentDir)) {
                New-Item -ItemType Directory -Path $parentDir -Force | Out-Null
            }

            # Skip overwriting Choi game.bat if contents are identical (avoids touching running batch file)
            if ($rel -ieq "Choi game.bat" -and (Test-Path -LiteralPath $targetPath)) {
                $ms = New-Object System.IO.MemoryStream
                $es = $entry.Open()
                try { $es.CopyTo($ms) } finally { $es.Dispose() }
                $newBytes = $ms.ToArray()
                $ms.Dispose()
                $oldBytes = [System.IO.File]::ReadAllBytes($targetPath)
                if ($newBytes.Length -eq $oldBytes.Length -and [System.Linq.Enumerable]::SequenceEqual($newBytes, $oldBytes)) {
                    continue
                }
                [System.IO.File]::WriteAllBytes($targetPath, $newBytes)
                continue
            }

            [System.IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $targetPath, $true)
        }
    } finally {
        $zip.Dispose()
    }
}

function Start-GameAndExit {
    if ($NoLaunch) {
        Write-Host "Bo qua mo game (-NoLaunch)." -ForegroundColor DarkGray
        exit 0
    }
    if (-not (Test-Path -LiteralPath $GameExe)) {
        Write-Host "Khong tim thay file game: $GameExe" -ForegroundColor Red
        exit 1
    }
    Start-Process -FilePath $GameExe -WorkingDirectory (Split-Path -Parent $GameExe)
    exit 0
}

Write-Host "=========================================" -ForegroundColor Cyan
Write-Host "   VO LAM KY TRUYEN - TU DONG CAP NHAT   " -ForegroundColor Cyan
Write-Host "=========================================" -ForegroundColor Cyan

# Guard against extracting VLKT-cai-launcher.zip into a subfolder instead of VLKT-playtest root
$DataRawDir = Join-Path $InstallRoot "data\raw"
if (-not (Test-Path -LiteralPath $DataRawDir)) {
    $parentRoot = Split-Path -Parent $InstallRoot
    $parentDataRaw = if ($parentRoot) { Join-Path $parentRoot "data\raw" } else { "" }
    Write-Host ""
    Write-Host "LOI: Khong tim thay thu muc 'data\raw' trong thu muc nay!" -ForegroundColor Red
    if ($parentDataRaw -and (Test-Path -LiteralPath $parentDataRaw)) {
        Write-Host "Co ve ban da giai nen nham vao thu muc con ($InstallRoot)." -ForegroundColor Yellow
        Write-Host "Hay copy 'Choi game.bat' va thu muc 'launcher' ra thu muc cha:" -ForegroundColor Yellow
        Write-Host "  $parentRoot" -ForegroundColor White
        Write-Host "(cung cap voi thu muc 'data' va 'saves'), roi chay lai 'Choi game.bat'." -ForegroundColor Yellow
    } else {
        Write-Host "Hay giai nen 'VLKT-cai-launcher.zip' vao dung thu muc game VLKT-playtest cu" -ForegroundColor Yellow
        Write-Host "(noi co san thu muc 'data' va 'saves'), roi chay lai 'Choi game.bat'." -ForegroundColor Yellow
    }
    exit 1
}

# Load local state
$state = @{ version = ""; packs = @{} }
if (Test-Path -LiteralPath $StateFile) {
    try {
        $rawState = Get-Content -LiteralPath $StateFile -Raw -Encoding UTF8 | ConvertFrom-Json
        if ($rawState.version) { $state.version = [string]$rawState.version }
        if ($rawState.packs) {
            foreach ($prop in $rawState.packs.PSObject.Properties) {
                $state.packs[$prop.Name] = [string]$prop.Value
            }
        }
    } catch {
        Write-Host "Canh bao: Khong doc duoc state.json, se kiem tra lai tu dau." -ForegroundColor Yellow
    }
}

# Fetch latest manifest
Write-Host "Dang kiem tra phien ban moi..." -ForegroundColor Gray
$manifest = $null
try {
    $wc = New-Object System.Net.WebClient
    $wc.Headers.Add("User-Agent", "VLKT-Launcher/1.0")
    $wc.Encoding = [System.Text.Encoding]::UTF8
    $manifestJson = $wc.DownloadString($ManifestUrl)
    $wc.Dispose()
    $manifest = $manifestJson | ConvertFrom-Json
} catch {
    Write-Host "Khong ket noi duoc may chu cap nhat ($($_.Exception.Message))." -ForegroundColor Yellow
    Write-Host "Dang mo phien ban hien tai..." -ForegroundColor Yellow
    Start-Sleep -Seconds 2
    Start-GameAndExit
}

# Determine which packs need updating
$packsToDownload = @()
$dataReinstall = $false
foreach ($pack in $manifest.packs) {
    $packId = [string]$pack.id
    $localHash = if ($state.packs.ContainsKey($packId)) { $state.packs[$packId] } else { "" }
    $checkOk = $true
    if ($pack.checkFile) {
        $checkFull = Join-Path $InstallRoot ($pack.checkFile -replace '/', '\')
        if (-not (Test-Path -LiteralPath $checkFull)) { $checkOk = $false }
    }
    # Data packs overlay each other in order, so newer ones must follow any older one reinstalled
    $isData = $packId -notin @("engine", "patch")
    if (($localHash -ne [string]$pack.sha256) -or (-not $checkOk) -or ($dataReinstall -and $packId -like "data-*")) {
        $packsToDownload += $pack
        if ($isData) { $dataReinstall = $true }
    }
}

if ($packsToDownload.Count -eq 0 -and $state.version -eq [string]$manifest.version) {
    Write-Host "Ban game da moi nhat ($($manifest.version)). Dang mo game..." -ForegroundColor Green
    Start-GameAndExit
}

[long]$totalBytes = 0
foreach ($p in $packsToDownload) { $totalBytes += [long]$p.sizeBytes }

Write-Host ""
Write-Host "Phat hien ban cap nhat moi: $($manifest.version)" -ForegroundColor Green
if ($manifest.notes) {
    Write-Host "Thay doi: $($manifest.notes)" -ForegroundColor White
}
Write-Host ("Can tai {0} goi ({1}). Thu muc saves\ duoc giu nguyen." -f $packsToDownload.Count, (Format-Bytes $totalBytes)) -ForegroundColor Cyan
Write-Host ""

# Ensure game is not currently running before replacing binaries
while (Get-Process -Name "VoLamKyTruyen" -ErrorAction SilentlyContinue) {
    Write-Host "Game dang chay! Hay dong cua so Vo Lam Ky Truyen roi nhan Enter de tiep tuc..." -ForegroundColor Yellow
    Read-Host | Out-Null
}

# Prepare temp dir
if (Test-Path -LiteralPath $TmpDir) { Remove-Item -LiteralPath $TmpDir -Recurse -Force }
New-Item -ItemType Directory -Path $TmpDir -Force | Out-Null

try {
    foreach ($pack in $packsToDownload) {
        $destZip = Join-Path $TmpDir ([string]$pack.asset)
        Invoke-DownloadFile -Url ([string]$pack.url) -DestPath $destZip -Label ([string]$pack.id)

        Write-Host "  Kiem tra tinh toan ven ($($pack.id))..." -ForegroundColor Gray
        $actualHash = Get-FileSha256 $destZip
        if ($actualHash -ne ([string]$pack.sha256).ToLowerInvariant()) {
            throw "File tai ve bi loi (SHA256 khong khop) cho goi '$($pack.id)'. Hay thu lai."
        }

        Write-Host "  Dang cai dat ($($pack.id))..." -ForegroundColor Gray
        Expand-PackSafe -ZipPath $destZip -DestRoot $InstallRoot
        $state.packs[[string]$pack.id] = [string]$pack.sha256
    }

    # Remove obsolete files if listed in manifest
    if ($manifest.deleteFiles) {
        $rootFull = [System.IO.Path]::GetFullPath($InstallRoot).TrimEnd('\') + '\'
        foreach ($delRel in $manifest.deleteFiles) {
            $rel = ([string]$delRel) -replace '/', '\'
            if ($rel -match '^(?i)saves(\\|$)') { continue }
            $delFull = [System.IO.Path]::GetFullPath((Join-Path $InstallRoot $rel))
            if ($delFull.StartsWith($rootFull, [System.StringComparison]::OrdinalIgnoreCase) -and (Test-Path -LiteralPath $delFull)) {
                Remove-Item -LiteralPath $delFull -Force -ErrorAction SilentlyContinue
            }
        }
    }

    # Save updated state
    $state.version = [string]$manifest.version
    $state | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $StateFile -Encoding UTF8

    Write-Host ""
    Write-Host "Cap nhat thanh cong len phien ban $($manifest.version)! Dang mo game..." -ForegroundColor Green
} finally {
    if (Test-Path -LiteralPath $TmpDir) {
        Remove-Item -LiteralPath $TmpDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}

Start-GameAndExit
