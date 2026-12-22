# Chup nhieu khoanh khac trong phong thu VFX (toi da 6 cua so cung luc) roi ghep thanh mot anh .jpg.
# Vi du: tools/vfx-lab-sheet.ps1 -Hero minh_giao:tran_binh -Sheet thu1 -Shots 'q1|Q|2.84','r1|R|2.95|zone-end=4'
# Moi shot: ten|phim|giay[|tham so them]. Mac dinh ghi vao plans/reports/vfx-lab.
param([Parameter(Mandatory)][string]$Hero, [Parameter(Mandatory)][string]$Sheet, [Parameter(Mandatory)][string[]]$Shots, [string]$Out = "plans\reports\vfx-lab", [int]$W = 800, [int]$H = 450)
$root = Split-Path $PSScriptRoot -Parent
$g = Join-Path $root "Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe"
$d = Join-Path $root $Out; New-Item -ItemType Directory -Force $d | Out-Null
$run = @()
foreach ($s in $Shots) {
  $f = $s.Split('|'); $n = $f[0]
  Remove-Item "$d\$n.png" -ErrorAction SilentlyContinue
  $a = @('--path', 'game', 'res://VfxLab.tscn', '--', "hero=$Hero", "shot=$d\$n.png", "at=$($f[2])", 'video', 'aim=6,0')
  if ($f[1]) { $a += "cast=$($f[1])" }
  if ($f.Count -gt 3) { $a += $f[3].Split(' ') }
  while (@($run | ? { -not $_.P.HasExited }).Count -ge 6) { Start-Sleep -Milliseconds 200 }
  $run += [pscustomobject]@{ N = $n; P = (Start-Process $g -ArgumentList $a -WorkingDirectory $root -PassThru -WindowStyle Minimized -RedirectStandardOutput "$env:TEMP\lab_$n.log" -RedirectStandardError "$env:TEMP\lab_$n.err") }
}
foreach ($r in $run) { if (-not $r.P.WaitForExit(45000)) { $r.P.Kill(); "timeout $($r.N)" } }
foreach ($r in $run) { Get-Content "$env:TEMP\lab_$($r.N).err", "$env:TEMP\lab_$($r.N).log" | Select-String 'SHADER ERROR|Exception|\[VFX\]' | Select-Object -First 4 | % { "$($r.N): $_" } }
Add-Type -AssemblyName System.Drawing
$cols = [Math]::Min(2, $Shots.Count); $rows = [Math]::Ceiling($Shots.Count / $cols)
$bmp = New-Object Drawing.Bitmap ($W * $cols), ($H * $rows); $gr = [Drawing.Graphics]::FromImage($bmp)
$i = 0
foreach ($r in $run) {
  if (Test-Path "$d\$($r.N).png") {
    $im = [Drawing.Image]::FromFile("$d\$($r.N).png")
    $gr.DrawImage($im, ($i % $cols) * $W, [Math]::Floor($i / $cols) * $H, $W, $H); $im.Dispose()
    $gr.DrawString($r.N, (New-Object Drawing.Font 'Arial', 14), [Drawing.Brushes]::Yellow, ($i % $cols) * $W + 6, [Math]::Floor($i / $cols) * $H + 6)
  }
  $i++
}
$bmp.Save("$d\$Sheet.jpg", [Drawing.Imaging.ImageFormat]::Jpeg); $bmp.Dispose()



