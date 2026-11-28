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
  Needs ffmpeg (winget install Gyan.FFmpeg). Afterwards: Tools > Build Level Game Scene.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File Tools/ArtGen/ImportSound.ps1 -Source "$env:USERPROFILE\Downloads\Level 1" -Prefer "Gem Found ×2"
#>
param(
    [Parameter(Mandatory = $true)][string]$Source,
    [string[]]$Prefer = @(),
    [string[]]$Only = @(),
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

# Feed id per phone, in post order (PhoneSceneBuilder LeftFeeds / RightFeeds).
$order = @{ Left = @('brainrot', 'meme'); Right = @('news', 'gem', 'hero') }
# "-Only a,b" through -File arrives as one string: split it.
$Only = @($Only | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })

# Per-sound gain in dB (too loud in the mix -> negative). Slots not listed stay as recorded.
# news_after: the alarm is +2.4 LUFS as recorded; -17.8 dB matched the median of the other feed
# sounds (-15.4 LUFS); -14.8 dB keeps it 3 dB above that for impact (about -12.4 LUFS).
$gainDb = @{ 'hero_before' = -3; 'hero_after' = -3; 'news_after' = -14.8 }
$out = Join-Path $Project "Assets\Audio\Feeds"
New-Item -ItemType Directory -Force $out | Out-Null

$slots = @{}
foreach ($f in Get-ChildItem -LiteralPath $Source -Recurse -File | Where-Object { $_.Extension -match '^\.(mp3|m4a|wav|ogg|aac)$' }) {
    if ($f.BaseName -notmatch '^\s*([12])\s*-.*?(Left|Right)Phone_(\d+)\s*$') { Write-Host "  skip  $($f.Name) (name not recognised)"; continue }
    $stage = if ($Matches[1] -eq '1') { 'before' } else { 'after' }
    $side = $Matches[2]; $n = [int]$Matches[3]
    if ($n -lt 1 -or $n -gt $order[$side].Count) { Write-Host "  skip  $($f.Name) (no post $side $n)"; continue }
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

$count = 0
foreach ($key in $slots.Keys | Sort-Object) {
    if ($Only.Count -gt 0 -and $Only -notcontains $key) { continue }
    $src = $slots[$key].FullName
    $dst = Join-Path $out "$key.ogg"
    $filter = @()
    $gainNote = ''
    if ($gainDb.ContainsKey($key)) { $filter = @('-af', "volume=$($gainDb[$key])dB"); $gainNote = " ($($gainDb[$key]) dB)" }
    & $ffmpeg -hide_banner -loglevel error -y -i $src -vn @filter -ac 2 -ar 44100 -c:a libvorbis -q:a 5 $dst
    if ($LASTEXITCODE -ne 0) { throw "ffmpeg failed on $src" }
    Write-Host ("  sound {0,-60} -> Audio/Feeds/{1}.ogg{2}" -f $slots[$key].Name, $key, $gainNote)
    $count++
}
Write-Host "Imported $count sound(s). In Unity: Tools > Build Level Game Scene."
