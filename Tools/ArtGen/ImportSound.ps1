<#
.SYNOPSIS
  Imports the feed sounds by file name and converts them to .ogg (Unity can't import .m4a).

.DESCRIPTION
  Names: "<1|2> - <anything>_<Left|Right>Phone_<n>.<mp3|m4a|wav|ogg>"
    1 = before the post is solved, 2 = after; <n> = the post's order on that phone.
    (The "_" before LeftPhone/RightPhone may be missing.)
  Output: Assets/Audio/Feeds/<feed id>_before.ogg / <feed id>_after.ogg
  Each sound loops while its post is showing on the phone the player touched last.
  When two files want the same slot, pass the one to use with -Prefer (a part of its name).
  Loudness: $gainDb below lowers (or raises) single sounds, e.g. hero_before = -3 dB.
  -Only hero_before,news_after re-imports just those slots and leaves the others untouched.
  -Level 2 uses the Level 2 post order; names like left_before_1, left_3_before, Right2_before work,
  and a name without before/after (Right_5) is used for both.
  Needs ffmpeg (winget install Gyan.FFmpeg). Afterwards: Tools > Build Level Game Scene.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File Tools/ArtGen/ImportSound.ps1 -Source "$env:USERPROFILE\Downloads\Level 1" -Prefer "Gem Found Ã—2"
#>
param(
    [Parameter(Mandatory = $true)][string]$Source,
    [string[]]$Prefer = @(),
    [string[]]$Only = @(),
    [int]$Level = 1,
    [string]$Project
)

$ErrorActionPreference = 'Stop'
if (-not $Project) { $Project = (Resolve-Path (Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) "..\..")).Path }

$ffmpeg = (Get-Command ffmpeg -ErrorAction SilentlyContinue).Source
if (-not $ffmpeg) {
    $ffmpeg = Get-ChildItem "$env:LOCALAPPDATA\Microsoft\WinGet\Packages" -Recurse -Filter ffmpeg.exe -ErrorAction SilentlyContinue |
              Select-Object -First 1 -ExpandProperty FullName
}
if (-not $ffmpeg) { throw "ffmpeg not found. Install it with: winget install Gyan.FFmpeg" }

# Feed id per phone, in post order (PhoneSceneBuilder LeftFeeds / RightFeeds, Level2LeftFeeds / ...).
$orders = @{
    1 = @{ Left = @('brainrot', 'meme'); Right = @('news', 'gem', 'hero') }
    2 = @{ Left = @('neuron', 'firebeat', 'lightout', 'youtuber', 'heaven'); Right = @('mrbid', 'cinema', 'thisisfine', 'deadinternet', 'flashbang') }
    3 = @{ Left = @('evidence', 'eiaof'); Right = @('evidence2', 'gudon', 'sakamoto') }
}
if (-not $orders.ContainsKey($Level)) { throw "No post order for level $Level" }
$order = $orders[$Level]
# "-Only a,b" through -File arrives as one string: split it.
$Only = @($Only | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })

# Per-sound gain in dB (too loud in the mix -> negative). Slots not listed stay as recorded.
# news_after: the alarm is +2.4 LUFS as recorded; -17.8 dB matched the median of the other feed
# sounds (-15.4 LUFS); -14.8 dB keeps it 3 dB above that for impact (about -12.4 LUFS).
# Level 2 (measured against the same -15.4 LUFS median): lightout_before -3.6 LUFS -> about -12.6,
# youtuber_after -7.5 -> -13, firebeat_after -10.3 -> -13.3, heaven_before -24.1 -> -19 (boosts get a limiter).
$gainDb = @{ 'hero_before' = -3; 'hero_after' = -3; 'news_after' = -14.8
             'lightout_before' = -9; 'youtuber_after' = -5.5; 'firebeat_after' = -3; 'heaven_before' = 5 }
$out = Join-Path $Project "Assets\Audio\Feeds"
New-Item -ItemType Directory -Force $out | Out-Null

$slots = @{}
foreach ($f in Get-ChildItem -LiteralPath $Source -Recurse -File | Where-Object { $_.Extension -match '^\.(mp3|m4a|wav|ogg|aac)$' }) {
    # Level 1 style: "<1|2> - ..._<Left|Right>Phone_<n>" (1 = before, 2 = after).
    # Level 2 style: side, post number and before/after in any order, e.g. left_before_1,
    # left_3_before, Right2_before, Left_after_5; no before/after (Right_5) = the same sound for both.
    $stages = $null
    if ($f.BaseName -match '^\s*([12])\s*-.*?(Left|Right)Phone_(\d+)\s*$') {
        $stages = @($(if ($Matches[1] -eq '1') { 'before' } else { 'after' })); $side = $Matches[2]; $n = [int]$Matches[3]
    }
    elseif ($f.BaseName -match '^(?i)(left|right)[ _-]*(?:(before|after)[ _-]*)?(\d+)(?:[ _-]*(before|after))?\s*$') {
        $side = (Get-Culture).TextInfo.ToTitleCase($Matches[1].ToLower()); $n = [int]$Matches[3]
        $st = if ($Matches[2]) { $Matches[2] } elseif ($Matches[4]) { $Matches[4] } else { $null }
        $stages = if ($st) { @($st.ToLower()) } else { @('before', 'after') }
    }
    if (-not $stages) { Write-Host "  skip  $($f.Name) (name not recognised)"; continue }
    if ($n -lt 1 -or $n -gt $order[$side].Count) { Write-Host "  skip  $($f.Name) (no post $side $n)"; continue }
    foreach ($stage in $stages) {
    $key = "$($order[$side][$n - 1])_$stage"
    if ($slots.ContainsKey($key)) {
        $keep = $slots[$key]
        $preferNew = $Prefer | Where-Object { $f.Name -like "*$_*" }
        $preferOld = $Prefer | Where-Object { $keep.Name -like "*$_*" }
        if ($preferNew -and -not $preferOld) { $slots[$key] = $f; Write-Host "  note  $key : using $($f.Name) over $($keep.Name)" }
        else { Write-Host "  note  $key : using $($keep.Name) over $($f.Name)" }
    }
    else { $slots[$key] = $f }
    }
}

$count = 0
foreach ($key in $slots.Keys | Sort-Object) {
    if ($Only.Count -gt 0 -and $Only -notcontains $key) { continue }
    $src = $slots[$key].FullName
    $dst = Join-Path $out "$key.ogg"
    $filter = @()
    $gainNote = ''
    if ($gainDb.ContainsKey($key)) {
        $af = "volume=$($gainDb[$key])dB"
        if ($gainDb[$key] -gt 0) { $af += ",alimiter=limit=0.97:level=0" }          # a boost must not clip
        $filter = @('-af', $af); $gainNote = " ($($gainDb[$key]) dB)"
    }
    & $ffmpeg -hide_banner -loglevel error -y -i $src -vn @filter -ac 2 -ar 44100 -c:a libvorbis -q:a 5 $dst
    if ($LASTEXITCODE -ne 0) { throw "ffmpeg failed on $src" }
    Write-Host ("  sound {0,-60} -> Audio/Feeds/{1}.ogg{2}" -f $slots[$key].Name, $key, $gainNote)
    $count++
}
Write-Host "Imported $count sound(s). In Unity: Tools > Build Level Game Scene."
