# Liệt kê và dọn file tạm trong thư mục dự án. Mặc định chỉ liệt kê.
#   don-rac.bat              xem danh sách, hỏi rồi mới chuyển vào Thùng rác
#   don-rac.ps1              chỉ xem
#   don-rac.ps1 -Xoa         xem, hỏi, rồi dọn
#   don-rac.ps1 -Ngay 7      chỉ tính file cũ hơn 7 ngày (mặc định 1)
param(
    [switch]$Xoa,
    [ValidateRange(0, 3650)][double]$Ngay = 1,
    [string]$Goc = (Join-Path $PSScriptRoot '..\..')
)
$ErrorActionPreference = 'Stop'
$Goc = (Resolve-Path -LiteralPath $Goc).ProviderPath
if (-not (Test-Path -LiteralPath (Join-Path $Goc 'game/VLKT.csproj'))) { throw "Không phải thư mục dự án VLKT: $Goc" }

# Log của lần chạy gần nhất, còn cần để xem lỗi.
$giuLog = 'run-vlkt.log', 'game-run.log', 'run-vfxlab.log', 'vfxlab-run.log'
$duoiTam = '\.(bundle|patch|tar|txt|part\d+)$'
$moc = (Get-Date).AddDays(-$Ngay)

function Get-Con([string]$Duong) {
    if (Test-Path -LiteralPath $Duong) { Get-ChildItem -LiteralPath $Duong -Force }
}

# Chỉ xét đúng các chỗ dưới đây. Game, data, saves, playtest-logs, art-source không bao giờ bị quét.
$ungVien = @(
    Get-Con $Goc | Where-Object {
        -not $_.PSIsContainer -and (
            ($_.Name -like '_*' -and $_.Name -match $duoiTam) -or
            ($_.Extension -in '.log', '.err' -and $_.Name -notin $giuLog))
    }
    Get-Con (Join-Path $Goc '_tmp')
    Get-Con (Join-Path $Goc '_truoc-pull-goc')
    # Khóa git cũ và file tạm mà các phiên làm việc đổi tên vì không xóa được.
    Get-Con (Join-Path $Goc '.git') | Where-Object {
        -not $_.PSIsContainer -and ($_.Name -like 'stale-*' -or $_.Name -like '*.stale-*' -or $_.Name -like '_*')
    }
)

# Bỏ qua mọi thứ git đang theo dõi, phòng khi có file trùng kiểu tên.
$theoDoi = @()
if (Get-Command git -ErrorAction SilentlyContinue) {
    $theoDoi = @(& git -C $Goc -c core.quotepath=off ls-files -- '_*' '*.log' '*.err')
}

$rac = @(foreach ($f in $ungVien) {
    $ten = $f.FullName.Substring($Goc.TrimEnd('\', '/').Length + 1).Replace('\', '/')
    if ($theoDoi | Where-Object { $_ -eq $ten -or $_.StartsWith("$ten/") }) { continue }
    $moi = $f.LastWriteTime
    $byte = $f.Length
    if ($f.PSIsContainer) {
        $trong = @(Get-ChildItem -LiteralPath $f.FullName -Recurse -Force -File)
        $byte = ($trong | Measure-Object Length -Sum).Sum
        $moi = (@($f) + $trong | Measure-Object LastWriteTime -Maximum).Maximum
    }
    if ($moi -gt $moc) { continue }
    [pscustomobject]@{ MB = [math]::Round($byte / 1MB, 2); Ngay = $moi.ToString('yyyy-MM-dd HH:mm'); Ten = $ten; Duong = $f.FullName; Muc = $f.PSIsContainer; Byte = $byte }
})

if ($rac.Count -eq 0) { Write-Host "Không có file tạm nào cũ hơn $Ngay ngày."; return }
$rac | Sort-Object Byte -Descending | Format-Table MB, Ngay, Ten -AutoSize | Out-String -Width 160 | Write-Host
$tong = [math]::Round(($rac | Measure-Object Byte -Sum).Sum / 1MB, 1)
Write-Host "$($rac.Count) mục, $tong MB, đều cũ hơn $Ngay ngày."
if (-not $Xoa) { return }

if ((Read-Host 'Chuyển tất cả vào Thùng rác? Gõ C để đồng ý') -ne 'C') { Write-Host 'Không dọn gì.'; return }
Add-Type -AssemblyName Microsoft.VisualBasic
$loi = 0
foreach ($r in $rac) {
    try {
        if ($r.Muc) { [Microsoft.VisualBasic.FileIO.FileSystem]::DeleteDirectory($r.Duong, 'OnlyErrorDialogs', 'SendToRecycleBin') }
        else { [Microsoft.VisualBasic.FileIO.FileSystem]::DeleteFile($r.Duong, 'OnlyErrorDialogs', 'SendToRecycleBin') }
    } catch { $loi++; Write-Warning "Không dọn được $($r.Ten): $($_.Exception.Message)" }
}
Write-Host "Đã dọn $($rac.Count - $loi) mục, lỗi $loi."
