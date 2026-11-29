# Level 2: cuts the meme images out of the Level 2 design slides (Tools/ArtGen/slides/*.jpg) and
# builds the feed pictures and item stickers. Real images only (no drawn shapes).
#
# SUPERSEDED: the team's own Level 2 art is imported with ImportArtL2.ps1, and the drop spots in
# PhoneSceneBuilder now line up with that art. Running this script (without -Out) overwrites the
# team's art with these slide cuts; use -Out <folder> to try it without touching Assets.
#
#   powershell -ExecutionPolicy Bypass -File Tools/ArtGen/MemeCutterL2.ps1             # writes Assets/Art/...
#   powershell -ExecutionPolicy Bypass -File Tools/ArtGen/MemeCutterL2.ps1 -Preview    # also preview sheets
#   ... -Out <folder>   writes everything to <folder> instead (for trying crops)
#
# Slide coordinates are pixels in the 1920x1080 slides. Feed pictures are 508 x 1032 screen units
# (written at 1.5x); "place" = x, y, w, h in screen units, top-down. Drop spots in the preview use
# Unity screen units (centre origin, y up) - keep them in sync with PhoneSceneBuilder.Level2Feeds.
# Then: Tools > Build Level 2 Scene.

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
# Die-cut from the white slide: background removed, trimmed, white sticker edge.
function Cutout($s, $x, $y, $w, $h, $thr = 232) { [MC]::Sticker([MC]::Trim([MC]::CutWhite((Crop $s $x $y $w $h), $thr), 2), 6) }

$fire = Slide 'firebeat'; $neuron = Slide 'neuron'; $flash = Slide 'flashbang'
$heaven = Slide 'heaven'; $bid = Slide 'mrbid'; $dark = Slide 'lightout'
$f = [ordered]@{}

# ---------------- Fire Beat (right phone) ----------------
# Before: the beach piano at dusk, nobody playing. The slide's white box is painted over with the
# sea/sand to its left; the burning side is pushed off the right edge and shaded dark.
# After: the same photo with the pianist and the fire (it is offset 56 px in the slide).
$fb = Crop $fire 1224 170 621 292                       # below the red handwriting
[MC]::FillMirrorLeft($fb, (Rect 174 54 110 190))
[MC]::Dim($fb, 0.12)
$f.firebeat = [MC]::Feed($fb, -18, 306, 923, 434, $true, 0, 0, 0, 0.55)
[MC]::ShadeRight($f.firebeat, 405 * 1.5, 250)
$f.firebeat_solved = [MC]::Feed((Crop $fire 1280 615 620 350), 65, 220, 921, 520, $true, 0, 0, 0, 0.45)

# ---------------- Neuron Activation (left phone) ----------------
# Before: empty plate over the bored monkey. After: banana over the activated monkey.
$f.neuron = [MC]::Feed((Crop $neuron 1209 140 286 312), 64, 60, 380, 415, $false, 238, 238, 238, 0)
[MC]::DrawOn($f.neuron, (Crop $neuron 1495 140 312 312), 64, 475, 380, 380)
$f.neuron_solved = [MC]::Feed((Crop $neuron 1209 562 226 333), 104, 60, 300, 442, $false, 238, 238, 238, 0)
[MC]::DrawOn($f.neuron_solved, (Crop $neuron 1435 562 372 333), 44, 502, 420, 376)

# ---------------- Flashbang (right phone) ----------------
# Before: the Scout with the flashbang (die-cut). After: the white-out "text" cat.
$sc = Crop $flash 560 60 590 640
[MC]::Fill($sc, (Rect 495 0 95 85), 255, 255, 255)        # tail of the red arrow
$scout = [MC]::Trim([MC]::CutWhite($sc, 236), 0)
$sw = 470.0; $sh = $scout.Height * $sw / $scout.Width
$f.flashbang = [MC]::Feed($scout, (508 - $sw) / 2, 170, $sw, $sh, $false, 232, 236, 242, 0)
$f.flashbang_solved = [MC]::Feed((Crop $flash 1239 130 591 547), 0, 230, 508, 470, $false, 255, 255, 255, 0)

# ---------------- สวรรค์ชั้นลวง / Heaven (left phone) ----------------
# Before: the priest (die-cut) waiting for the water. After: portal + tears.
$pucci = [MC]::Trim([MC]::CutWhite((Crop $heaven 940 20 280 640), 236), 0)
$ph = 780.0; $pw = $pucci.Width * $ph / $pucci.Height
$f.heaven = [MC]::Feed($pucci, (508 - $pw) / 2, 90, $pw, $ph, $false, 214, 226, 240, 0)
$f.heaven_solved = [MC]::Feed((Crop $heaven 1371 287 549 511), 0, 240, 508, 473, $true, 0, 0, 0, 0.45)

# ---------------- MR. บิด (right phone) ----------------
# Before: the swing photo; the pasted banana emoji is smudged away (the banana is a real item on
# the post now). After: the Feastables face.
$swing = Crop $bid 839 50 636 357
[MC]::Smudge($swing, (Rect 278 158 122 122), 26)
$f.mrbid = [MC]::Feed($swing, -191, 200, 855, 480, $true, 0, 0, 0, 0.5)
$f.mrbid_solved = [MC]::Feed((Crop $bid 1331 534 524 524), 0, 240, 508, 508, $true, 0, 0, 0, 0.45)

# ---------------- Light Out (left phone) ----------------
# Before: the dark hooded figure (stock watermark and id smudged). After: the screaming baby;
# the bucket on its head is smudged out - it is the reward item, worn on the picture.
$hood = Crop $dark 743 40 492 492
[MC]::Fill($hood, (Rect 288 302 204 54), 0, 0, 0)        # stock watermark (black background)
[MC]::Fill($hood, (Rect 0 468 66 24), 0, 0, 0)            # stock id
$f.lightout = [MC]::Feed($hood, 0, 200, 508, 508, $false, 0, 0, 0, 0)
$baby = Crop $dark 1287 526 530 530
[MC]::Smudge($baby, (Rect 200 86 138 118), 30)
$f.lightout_solved = [MC]::Feed($baby, 0, 200, 508, 508, $false, 0, 0, 0, 0)

$yt = Slide 'youtuber'; $dead = Slide 'deadinternet'; $cine = Slide 'cinema'; $fine = Slide 'thisisfine'

# ---------------- Youtuber Reaction (left phone) ----------------
# Before: the reaction short, the cat's half still black. After: Evil Larry in the black half.
$card = Crop $yt 1356 117 430 758
$f.youtuber = [MC]::Feed($card, 0, 60, 508, 895, $false, 0, 0, 0, 0)
$f.youtuber_solved = [MC]::Feed($card, 0, 60, 508, 895, $false, 0, 0, 0, 0)
[MC]::DrawOn($f.youtuber_solved, (Crop $yt 972 497 350 352), 104, 425, 300, 302)

# ---------------- Dead Internet Theory (right phone, no puzzle) ----------------
# The emoji comment + comment list; Evil Larry's thumbnail is taken out (he is a real GIF comment).
$di = Crop $dead 1524 0 396 1080
[MC]::Fill($di, (Rect 40 618 86 96), 33, 33, 33)
[MC]::Fill($di, (Rect 0 600 10 75), 33, 33, 33)              # tip of the red arrow
$f.deadinternet = [MC]::Feed($di, 65, 0, 378, 1032, $false, 24, 24, 26, 0)

# ---------------- Absolute Cinema (right phone) ----------------
# Before: ABSOLUTE CINEMA (the pianist is a real item on the post). After: ABSOLUTE NOTHING.
$f.cinema = [MC]::Feed((Crop $cine 823 28 488 398), 0, 250, 508, 414, $true, 0, 0, 0, 0.5)
$f.cinema_solved = [MC]::Feed((Crop $cine 1353 28 488 425), 0, 240, 508, 442, $false, 255, 255, 255, 0)
# The pool meme lives in a comment: drop the empty bucket on it for water.
SaveFeed (Crop $cine 1312 662 482 343) 'cinema_pool'

# ---------------- This is fine (right phone) ----------------
# Before: the room with no fire; the crossed-out speech bubble and the pasted flashlight are
# smudged away (the flashlight is a real item on the table). After: the fire + "This is fine".
$room = Crop $fine 870 130 435 555
[MC]::Unred($room, (Rect 240 120 205 200))                 # the red scribble...
[MC]::Fill($room, (Rect 262 172 173 136), 255, 255, 255)     # ...and the bubble under it (the wall is white)
[MC]::Fill($room, (Rect 352 136 90 40), 255, 255, 255)       # bubble top, right of the window
[MC]::Smudge($room, (Rect 298 336 137 64), 16)
$f.thisisfine = [MC]::Feed($room, 0, 160, 508, 648, $true, 0, 0, 0, 0.45)
$burning = Crop $fine 1372 130 436 555
[MC]::Smudge($burning, (Rect 298 336 138 64), 16)
$f.thisisfine_solved = [MC]::Feed($burning, 0, 160, 508, 648, $true, 0, 0, 0, 0.45)

foreach ($k in $f.Keys) { SaveFeed $f[$k] $k }

# ---------------- items (die-cut stickers) ----------------
$bucket = [MC]::Trim([MC]::CutWhite((Crop $heaven 680 140 260 290), 236), 0)
$items = [ordered]@{
    banana       = [MC]::Sticker([MC]::Trim([MC]::CutYellow((Crop $neuron 1230 655 190 240)), 2), 6)
    chocolate    = Cutout $bid 1540 55 280 360
    flashlight   = Cutout $dark 1295 110 460 290
    bucket_water = [MC]::Sticker($bucket, 6)
    bucket_empty = [MC]::Sticker([MC]::Empty($bucket), 6)
    pianist      = [MC]::Sticker([MC]::RoundRect((Crop $fire 1470 735 140 185), 18), 6)
    fire         = [MC]::Sticker([MC]::RoundRect((Crop $fire 1598 630 150 215), 18), 6)    # real flames (Fire Beat photo)
    evilLarry    = [MC]::Sticker([MC]::Trim([MC]::CutWhite((Crop $yt 972 497 350 352), 200), 2), 6)
}
foreach ($k in $items.Keys) { SaveItem $items[$k] $k }

if ($Preview) {
    $marks = @{
        firebeat  = [float[]](68, -11, 170, 270,  -150, -61, 180, 110)
        neuron    = [float[]](0, 200, 340, 170)
        flashbang = [float[]]@()
        heaven    = [float[]](120, 150, 150, 150)
        mrbid     = [float[]](10, 23, 160, 160)
        lightout  = [float[]](0, 160, 240, 260)
        youtuber  = [float[]](0, -60, 300, 300)
        deadinternet = [float[]]@()
        cinema    = [float[]](0, 40, 104, 135)
        thisisfine = [float[]](-150, -20, 200, 300,  150, -75, 174, 108)
    }
    $order = 'firebeat', 'neuron', 'flashbang', 'heaven', 'mrbid', 'lightout', 'youtuber', 'deadinternet', 'cinema', 'thisisfine'
    $sheet = [MC]::Sheet([System.Drawing.Bitmap[]]($order | ForEach-Object { [MC]::Marked($f[$_], $marks[$_]) }), 620)
    [MC]::Save($sheet, (Join-Path $previewDir 'l2-preview.png'))
    $solved = [MC]::Sheet([System.Drawing.Bitmap[]]($order | Where-Object { $f.Contains("$($_)_solved") } | ForEach-Object { $f["$($_)_solved"] }), 620)
    [MC]::Save($solved, (Join-Path $previewDir 'l2-solved-preview.png'))
    $it = [MC]::Sheet([System.Drawing.Bitmap[]]($items.Values), 200)
    [MC]::Save($it, (Join-Path $previewDir 'l2-items-preview.png'))
    Write-Host 'previews written'
}
