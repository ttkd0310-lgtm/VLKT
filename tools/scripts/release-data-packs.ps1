# Gói dữ liệu cộng dồn cho launcher.
# published-packs.json: các gói đã đăng (engine + gói dữ liệu theo thứ tự giải nén).
# published-data-index.json: hash của mọi file data/raw mà người chơi đã có (bản cài gốc + các gói trên).
# Launcher chỉ đọc manifest mới nhất, nên MỌI manifest phải liệt kê đủ tất cả các gói này.

$script:DevDataPattern = '^(cast-traces/|boss-briefs/|sandbox-dump/|war3map\.|script-callgraph\.json$|boss-skill-functions\.json$|asset-report\.json$)'

function Read-PublishedPacks([string]$Path) {
    $raw = Get-Content -LiteralPath $Path -Raw -Encoding UTF8 | ConvertFrom-Json
    if (-not $raw.engine -or -not $raw.data) { throw "published-packs.json hong: thieu engine hoac data." }
    return $raw
}

function Read-DataIndex([string]$Path) {
    $index = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([StringComparer]::Ordinal)
    $raw = Get-Content -LiteralPath $Path -Raw -Encoding UTF8 | ConvertFrom-Json
    foreach ($prop in $raw.PSObject.Properties) { $index[$prop.Name] = [string]$prop.Value }
    if ($index.Count -eq 0) { throw "published-data-index.json rong." }
    return , $index
}

# Trả về file data/raw mới hoặc đã đổi so với những gì người chơi đang có.
function Get-DataDelta([string]$RawDataDir, $Index) {
    $delta = @{ Files = @{}; Hashes = @{} }
    $root = [System.IO.Path]::GetFullPath($RawDataDir).TrimEnd('\')
    foreach ($file in (Get-ChildItem -LiteralPath $root -Recurse -File)) {
        $rel = $file.FullName.Substring($root.Length + 1) -replace '\\', '/'
        if ($rel -match $script:DevDataPattern) { continue }
        $hash = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant().Substring(0, 16)
        if ($Index.ContainsKey($rel) -and $Index[$rel] -ceq $hash) { continue }
        $delta.Files["data/raw/$rel"] = $file.FullName
        $delta.Hashes[$rel] = $hash
    }
    return $delta
}

function Save-DataIndex([string]$Path, $Index, [hashtable]$NewHashes) {
    foreach ($rel in $NewHashes.Keys) { $Index[$rel] = $NewHashes[$rel] }
    $keys = [string[]]@($Index.Keys)
    [Array]::Sort($keys, [StringComparer]::Ordinal)
    $lines = $keys | ForEach-Object { (ConvertTo-Json $_ -Compress) + ': "' + $Index[$_] + '"' }
    [System.IO.File]::WriteAllText($Path, "{`n" + ($lines -join ",`n") + "`n}`n")
}

# Dừng phát hành nếu manifest thiếu gói, có gói rỗng, hoặc link gói không tải được đúng dung lượng.
function Assert-ManifestComplete([string]$ManifestPath, [string[]]$RequiredIds, [string]$NewReleaseUrlPrefix, [string]$ReleaseDir) {
    $manifest = Get-Content -LiteralPath $ManifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
    $seen = @()
    foreach ($pack in $manifest.packs) {
        if ($null -eq $pack) { throw "Manifest co goi rong (null)." }
        foreach ($field in @("id", "asset", "url", "sha256", "sizeBytes", "checkFile")) {
            if (-not $pack.$field) { throw "Goi '$($pack.id)' thieu truong '$field'." }
        }
        if ($seen -contains $pack.id) { throw "Goi '$($pack.id)' bi trung." }
        $seen += [string]$pack.id
        if ($pack.url.StartsWith($NewReleaseUrlPrefix)) {
            $localZip = Join-Path $ReleaseDir $pack.asset
            if ((Get-Item -LiteralPath $localZip).Length -ne $pack.sizeBytes) { throw "Goi '$($pack.id)' sai dung luong." }
            if ((Get-FileHash -LiteralPath $localZip -Algorithm SHA256).Hash -ne $pack.sha256) { throw "Goi '$($pack.id)' sai SHA256." }
        } else {
            $req = [System.Net.HttpWebRequest]::Create([string]$pack.url)
            $req.Method = "HEAD"; $req.UserAgent = "VLKT-Publisher/1.0"; $req.Timeout = 30000
            $resp = $req.GetResponse()
            $remoteLength = $resp.ContentLength
            $resp.Dispose()
            if ($remoteLength -ne $pack.sizeBytes) { throw "Goi '$($pack.id)' tren GitHub co dung luong $remoteLength, can $($pack.sizeBytes)." }
        }
    }
    $missing = @($RequiredIds | Where-Object { $seen -notcontains $_ })
    if ($missing.Count -gt 0) { throw "Manifest thieu goi: $($missing -join ', ')." }
}

# Chỉ đóng gói từ code đã commit và đã có đủ những gì trên origin/master.
function Assert-SourceReady([string]$RepoRoot) {
    & git -C $RepoRoot fetch --quiet origin master
    if ($LASTEXITCODE -ne 0) { throw "Khong lay duoc origin/master." }
    & git -C $RepoRoot merge-base --is-ancestor origin/master HEAD
    if ($LASTEXITCODE -ne 0) { throw "May dang thieu commit tren origin/master. Chay 'git pull' truoc khi phat hanh." }
    & git -C $RepoRoot merge-base --is-ancestor HEAD origin/master
    if ($LASTEXITCODE -ne 0) { throw "Con commit chua day len origin/master. Chay 'git push' truoc khi phat hanh." }
    $dirty = @(& git -C $RepoRoot status --porcelain -- game tools vfx-custom ":(exclude)*.import" | Where-Object { $_ })
    if ($dirty.Count -gt 0) { throw "Con thay doi chua commit:`n$($dirty -join "`n")" }
}
