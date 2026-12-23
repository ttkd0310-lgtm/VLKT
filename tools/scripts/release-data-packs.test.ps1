# Kiểm tra các hàm gói dữ liệu. Chạy: powershell -NoProfile -ExecutionPolicy Bypass -File tools/scripts/release-data-packs.test.ps1
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "release-data-packs.ps1")

$work = Join-Path ([System.IO.Path]::GetTempPath()) ("vlkt-packs-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path (Join-Path $work "raw\models"), (Join-Path $work "raw\cast-traces"), (Join-Path $work "rel") -Force | Out-Null
$script:failed = 0

function Assert-True([bool]$Condition, [string]$Name) {
    if ($Condition) { Write-Host "PASS $Name" } else { Write-Host "FAIL $Name"; $script:failed++ }
}
function Assert-Throws([scriptblock]$Body, [string]$Pattern, [string]$Name) {
    $message = ""
    try { & $Body } catch { $message = $_.Exception.Message }
    Assert-True ($message -match $Pattern) "$Name [$message]"
}
function New-TestPack([string]$Id) {
    $zip = Join-Path $work "rel\$Id.zip"
    [System.IO.File]::WriteAllText($zip, "zip-$Id")
    return [ordered]@{
        id = $Id; asset = "$Id.zip"; url = "https://test.invalid/$Id.zip"; checkFile = "x"
        sha256 = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
        sizeBytes = (Get-Item -LiteralPath $zip).Length
    }
}
function Test-Manifest([object[]]$Packs) {
    $path = Join-Path $work "rel\manifest.json"
    [ordered]@{ packs = $Packs } | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $path -Encoding UTF8
    Assert-ManifestComplete $path @("engine", "assets", "patch") "https://test.invalid/" (Join-Path $work "rel")
}

try {
    [System.IO.File]::WriteAllText((Join-Path $work "raw\same.json"), "same")
    [System.IO.File]::WriteAllText((Join-Path $work "raw\models\changed.glb"), "new")
    [System.IO.File]::WriteAllText((Join-Path $work "raw\models\added.glb"), "added")
    [System.IO.File]::WriteAllText((Join-Path $work "raw\cast-traces\dev.json"), "dev")
    $index = New-Object 'System.Collections.Generic.Dictionary[string,string]'
    $index["same.json"] = (Get-FileHash -LiteralPath (Join-Path $work "raw\same.json")).Hash.ToLowerInvariant().Substring(0, 16)
    $index["models/changed.glb"] = "0000000000000000"

    $delta = Get-DataDelta (Join-Path $work "raw") $index
    Assert-True ((@($delta.Files.Keys | Sort-Object) -join ",") -eq "data/raw/models/added.glb,data/raw/models/changed.glb") "delta chi gom file moi va file doi, bo du lieu dev"

    $indexPath = Join-Path $work "index.json"
    Save-DataIndex $indexPath $index $delta.Hashes
    Assert-True ((Get-DataDelta (Join-Path $work "raw") (Read-DataIndex $indexPath)).Files.Count -eq 0) "sau khi luu index thi khong con delta"

    $engine = New-TestPack "engine"; $assets = New-TestPack "assets"; $patch = New-TestPack "patch"
    Test-Manifest @($engine, $assets, $patch)
    Assert-True $true "manifest du goi duoc chap nhan"
    Assert-Throws { Test-Manifest @($null, $assets) } "rong" "chan goi null"
    Assert-Throws { Test-Manifest @($engine, $assets) } "thieu goi: patch" "chan manifest thieu patch"
    Assert-Throws { Test-Manifest @($engine, $assets, $patch, $patch) } "trung" "chan goi trung"
    $broken = New-TestPack "patch"; $broken.sha256 = "0" * 64
    Assert-Throws { Test-Manifest @($engine, $assets, $broken) } "sai SHA256" "chan goi sai hash"
} finally {
    Remove-Item -LiteralPath $work -Recurse -Force
}
if ($script:failed -gt 0) { exit 1 }
