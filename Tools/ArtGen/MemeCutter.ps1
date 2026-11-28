# Cuts the meme images out of the game-design slides (Tools/ArtGen/slides/*.jpg) and builds
# the feed pictures and item stickers the game uses.
#
#   powershell -ExecutionPolicy Bypass -File Tools/ArtGen/MemeCutter.ps1            # writes Assets/Art/...
#   powershell -ExecutionPolicy Bypass -File Tools/ArtGen/MemeCutter.ps1 -Preview   # also writes preview sheet
#
# Slide coordinates are pixels in the 1920x1080 slides. Feed pictures are 508 x 1032 screen
# units, written at 1.5x. Change a crop here, re-run, then Tools > Build Level Game Scene.

param([switch]$Preview)
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$slides = Join-Path $PSScriptRoot 'slides'
$feedDir = Join-Path $root 'Assets\Art\Feeds'
$itemDir = Join-Path $root 'Assets\Art\Items'
New-Item -ItemType Directory -Force $feedDir, $itemDir | Out-Null

# The image helpers (class MC) live in MemeTools.cs, shared with MemeCutterL2.ps1.
Add-Type -ReferencedAssemblies System.Drawing -Path (Join-Path $PSScriptRoot 'MemeTools.cs')

function Slide($name) { [MC]::Load((Join-Path $slides "$name.jpg")) }
function SaveFeed($bmp, $name) { [MC]::Save($bmp, (Join-Path $feedDir "$name.png")); Write-Host "feed  $name" }
function SaveItem($bmp, $name) { [MC]::Save($bmp, (Join-Path $itemDir "$name.png")); Write-Host "item  $name" }
function Cutout($slide, $x, $y, $w, $h) { [MC]::Sticker([MC]::Trim([MC]::CutWhite([MC]::Crop($slide, $x, $y, $w, $h), 232), 2), 6) }

$news = Slide 'news'; $meme = Slide 'meme'; $gem = Slide 'gem'; $hero = Slide 'hero'; $rot = Slide 'brainrot'

# ---------------- feed pictures (place = x, y, w, h in screen units, top-down) ----------------

# News: studio photo without the pasted mug (the mug is a draggable item on the post).
$newsPhoto = [MC]::Crop($news, 1198, 48, 445, 340)
$f = @{}
$f.news = [MC]::Feed($newsPhoto, 0, 240, 508, 388, $true, 0, 0, 0, 0.45)

# Meme person: Harold photo; the mug in his hand is pixelated until you bring him one.
# (cropped above the big mug pasted at the slide's bottom-right)
$haroldSolved = [MC]::Crop($meme, 1057, 33, 659, 490)
$harold = [MC]::Crop($meme, 1057, 33, 659, 490)
[MC]::Pixelate($harold, (New-Object System.Drawing.Rectangle 403, 317, 140, 150), 16)
$f.meme = [MC]::Feed($harold, 0, 240, 508, 378, $true, 0, 0, 0, 0.45)
$f.meme_solved = [MC]::Feed($haroldSolved, 0, 240, 508, 378, $true, 0, 0, 0, 0.45)

# Brain Rot: MISSING poster with the black silhouette / with Triple T found.
$f.brainrot = [MC]::Feed([MC]::Crop($rot, 1020, 63, 338, 602), 0, 62, 508, 905, $true, 0, 0, 0, 0.5)
$f.brainrot_solved = [MC]::Feed([MC]::Crop($rot, 1460, 428, 340, 602), 0, 62, 508, 905, $true, 0, 0, 0, 0.5)

# Gem Found Peak: the man reaching out (cut out) / GEM ALERT photo.
# High threshold: only the pure-white slide is removed, not his light shirt.
$man = [MC]::Trim([MC]::CutWhite([MC]::Crop($gem, 1076, 126, 236, 396), 249), 0)
$f.gem = [MC]::Feed($man, (508 - $man.Width * 2) / 2, 110, $man.Width * 2, $man.Height * 2, $false, 238, 233, 224, 0)
$f.gem_solved = [MC]::Feed([MC]::Crop($gem, 1357, 652, 428, 313), 0, 250, 508, 371, $true, 0, 0, 0, 0.45)

# Hero: THE STRONGEST ONE vs BIG BAD RAT / hero with his glasses on.
# Two "VS" panels stacked, like a meme post: strongest one vs rat, hydrogen bomb vs coughing baby.
$f.hero = [MC]::Feed([MC]::Crop($hero, 775, 88, 585, 272), 0, 150, 508, 236, $false, 250, 250, 250, 0)
[MC]::DrawOn($f.hero, [MC]::Crop($hero, 927, 378, 322, 323), 24, 410, 460, 462)
$f.hero_solved = [MC]::Feed([MC]::Crop($hero, 1368, 628, 420, 344), 0, 250, 508, 416, $true, 0, 0, 0, 0.45)

foreach ($k in $f.Keys) { SaveFeed $f[$k] $k }

# ---------------- items (cut-out stickers) ----------------
$items = [ordered]@{
    tripleT   = Cutout $rot 1645 30 160 355
    magnifier = Cutout $gem 1480 100 320 315
    heart     = Cutout $hero 1742 40 112 100
    glasses   = Cutout $news 770 340 375 220
    mug       = Cutout $news 1655 200 225 240
    diamond   = [MC]::Sticker([MC]::Oval([MC]::Crop($gem, 1370, 782, 156, 92)), 6)
}
foreach ($k in $items.Keys) { SaveItem $items[$k] $k }

if ($Preview) {
    # Feeds with their drop spots (centre x, y, w, h in Unity screen units; keep in sync with the builder).
    $marks = @{
        news     = [float[]](-190, 92, 110, 50)
        meme     = [float[]](109, -24, 104, 112)
        brainrot = [float[]](16, -30, 175, 600)
        gem      = [float[]](-50, 160, 200, 170)
        hero     = [float[]]@()
    }
    $order = 'brainrot', 'meme', 'news', 'gem', 'hero'
    $sheet = [MC]::Sheet([System.Drawing.Bitmap[]]($order | ForEach-Object { [MC]::Marked($f[$_], $marks[$_]) }), 620)
    [MC]::Save($sheet, (Join-Path $PSScriptRoot 'memes-preview.png'))
    $solved = [MC]::Sheet([System.Drawing.Bitmap[]]('brainrot_solved', 'meme_solved', 'gem_solved', 'hero_solved' | ForEach-Object { $f[$_] }), 620)
    [MC]::Save($solved, (Join-Path $PSScriptRoot 'memes-solved-preview.png'))
    $it = [MC]::Sheet([System.Drawing.Bitmap[]]($items.Values), 160)
    [MC]::Save($it, (Join-Path $PSScriptRoot 'items-preview.png'))
    Write-Host 'previews written'
}
