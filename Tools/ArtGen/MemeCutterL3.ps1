# Level 3: cuts the images out of the Level 3 design slides (Tools/ArtGen/slides/*.jpg) and builds
# the feed pictures and item stickers. Real images only (no drawn shapes).
#
# SUPERSEDED: the team's own Level 3 art is imported with ImportArtL3.ps1 (the posts are now
# evidence / eiaof on the left, evidence2 / gudon / sakamoto on the right). Running this script
# (without -Out) overwrites the team's art with these slide cuts.
#
#   powershell -ExecutionPolicy Bypass -File Tools/ArtGen/MemeCutterL3.ps1 -Preview
#   ... -Out <folder>   writes everything to <folder> instead (for trying crops)
#
# Same conventions as MemeCutterL2.ps1 (1920x1080 slide pixels; feeds 508 x 1032 screen units).
# Then: Tools > Build Level 3 Scene.

param([switch]$Preview, [string]$Out)
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$slides = Join-Path $PSScriptRoot 'slides'
$feedDir = if ($Out) { $Out } else { Join-Path $root 'Assets\Art\Feeds' }
$itemDir = if ($Out) { $Out } else { Join-Path $root 'Assets\Art\Items' }
$previewDir = if ($Out) { $Out } else { $PSScriptRoot }
New-Item -ItemType Directory -Force $feedDir, $itemDir | Out-Null
Add-Type -ReferencedAssemblies System.Drawing -Path (Join-Path $PSScriptRoot 'MemeTools.cs')

function Slide($name) { [MC]::Load((Join-Path $slides "$name.jpg")) }
function Crop($s, $x, $y, $w, $h) { [MC]::Crop($s, $x, $y, $w, $h) }
function Rect($x, $y, $w, $h) { New-Object System.Drawing.Rectangle $x, $y, $w, $h }
function SaveFeed($bmp, $name) { [MC]::Save($bmp, (Join-Path $feedDir "$name.png")); Write-Host "feed  $name" }
function SaveItem($bmp, $name) { [MC]::Save($bmp, (Join-Path $itemDir "$name.png")); Write-Host "item  $name" }
function Cutout($s, $x, $y, $w, $h, $thr = 232) { [MC]::Sticker([MC]::Trim([MC]::CutWhite((Crop $s $x $y $w $h), $thr), 2), 6) }

$eiao = Slide 'eiao'; $saka = Slide 'sakamoto'; $fun = Slide 'fun'; $ev = Slide 'evidence'
$f = [ordered]@{}

# ---------------- จารย์เอี่ยว ตรวจงาน (right phone) ----------------
# Before: waiting to grade (the middle photo, no paper). After: laughing with the F paper.
$f.eiao = [MC]::Feed((Crop $eiao 998 48 375 500), 0, 160, 508, 677, $true, 0, 0, 0, 0.45)
# The After keeps its F paper (his copy); the exam_f reward item pops in beside it.
$laugh = Crop $eiao 1411 48 375 500
$f.eiao_solved = [MC]::Feed($laugh, 0, 160, 508, 677, $true, 0, 0, 0, 0.45)

# ---------------- ภาพเก่าจารย์เอี่ยว / Sakamoto (right phone) ----------------
# Before: REAL LIFE. After: Anime (all 5 snacks eaten).
$f.sakamoto = [MC]::Feed((Crop $saka 818 44 435 405), 0, 250, 508, 473, $true, 0, 0, 0, 0.45)
$f.sakamoto_solved = [MC]::Feed((Crop $saka 1375 57 468 392), 0, 270, 508, 426, $true, 0, 0, 0, 0.45)

# ---------------- ไอฝุ่น: Class ซ้อน (left phone) ----------------
# Before: with the clipboard (his exam is a real item on the post). After: holding up the F.
# The After is cropped above the F-paper sticker pasted on its bottom-left corner.
$f.fun = [MC]::Feed((Crop $fun 843 182 370 470), 0, 160, 508, 645, $true, 0, 0, 0, 0.45)
$after = Crop $fun 1426 182 370 366                       # above the pasted F sticker
$f.fun_solved = [MC]::Feed($after, 0, 220, 508, 503, $true, 0, 0, 0, 0.45)

# ---------------- คลิปหลักฐาน (left phone) ----------------
# The Discord call, its two windows stacked like a portrait video.
$e = [MC]::Feed((Crop $ev 474 414 667 390), 0, 210, 508, 297, $false, 0, 0, 0, 0)
[MC]::DrawOn($e, (Crop $ev 1141 414 671 390), 0, 507, 508, 295)
$f.evidence = $e

foreach ($k in $f.Keys) { SaveFeed $f[$k] $k }

# ---------------- items ----------------
$items = [ordered]@{
    exam   = [MC]::Sticker([MC]::Trim([MC]::CutPaper((Crop $fun 535 200 185 255), 236), 2), 6)
    exam_f = [MC]::Sticker([MC]::Trim([MC]::CutPaper((Crop $eiao 1108 756 190 256), 236), 2), 6)
    # ขนม: no picture in the Level 3 brief; the Feastables bar (ขนมช็อกโกแลต, MR. บิด slide).
    snack  = Cutout (Slide 'mrbid') 1540 55 280 360
}
foreach ($k in $items.Keys) { SaveItem $items[$k] $k }

if ($Preview) {
    $marks = @{
        eiao     = [float[]](0, -150, 260, 220)
        sakamoto = [float[]](0, 40, 300, 320)
        fun      = [float[]](140, -9, 200, 160)
        evidence = [float[]]@()
    }
    $order = 'evidence', 'fun', 'eiao', 'sakamoto'
    $sheet = [MC]::Sheet([System.Drawing.Bitmap[]]($order | ForEach-Object { [MC]::Marked($f[$_], $marks[$_]) }), 620)
    [MC]::Save($sheet, (Join-Path $previewDir 'l3-preview.png'))
    $solved = [MC]::Sheet([System.Drawing.Bitmap[]]('fun_solved', 'eiao_solved', 'sakamoto_solved' | ForEach-Object { $f[$_] }), 620)
    [MC]::Save($solved, (Join-Path $previewDir 'l3-solved-preview.png'))
    $it = [MC]::Sheet([System.Drawing.Bitmap[]]($items.Values), 200)
    [MC]::Save($it, (Join-Path $previewDir 'l3-items-preview.png'))
    Write-Host 'previews written'
}
