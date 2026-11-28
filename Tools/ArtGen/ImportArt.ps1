<#
.SYNOPSIS
  Imports the team's hand-made feed art into the project by file name.

.DESCRIPTION
  Point -Source at the art folder (searched recursively, sub-folder names don't matter).
  Names follow "<side>Phone_<Before|After><n>" and "Element_For_<side>Phone<n>", where <n> is the
  post's order on that phone (top to bottom, as in PhoneSceneBuilder LeftFeeds / RightFeeds):

    LeftPhone_Before1 / LeftPhone_After1      -> Feeds/brainrot.png / brainrot_solved.png
    Element_For_LeftPhone1                    -> Items/tripleT.png  (+ Feeds/brainrot_silhouette.png)
    LeftPhone_Before2 / LeftPhone_After2      -> Feeds/meme.png     / meme_solved.png
    Element_For_LeftPhone2                    -> Items/mug.png
    RightPhone_Before1 / RightPhone_After1    -> Feeds/news.png     / news_solved.png
    Element_For_RightPhone1                   -> Items/glasses.png
    RightPhone_Before2 / RightPhone_After2    -> Feeds/gem.png      / gem_solved.png
    RightPhone_Before3 / RightPhone_After3    -> Feeds/hero.png     / hero_solved.png

  Feed pictures are copied as PNG (they should be 508 x 1032, the phone screen).
  "Element" items are trimmed to their visible pixels (transparent background expected).
  Files that are missing are skipped. Afterwards run Tools > Build Level Game Scene in Unity.
  Drop spots that line up with the pictures live in PhoneSceneBuilder.cs (LeftFeeds / RightFeeds).

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File Tools/ArtGen/ImportArt.ps1 -Source "$env:USERPROFILE\Downloads\Meme Person"
#>
param(
    [Parameter(Mandatory = $true)][string]$Source,
    [string]$Project
)

$ErrorActionPreference = 'Stop'
# Windows PowerShell 5.1 has no $PSScriptRoot inside param defaults, so resolve it here.
if (-not $Project) { $Project = (Resolve-Path (Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) "..\..")).Path }
Add-Type -AssemblyName System.Drawing

if (-not ('ImportArtTools' -as [type])) {
    Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class ImportArtTools
{
    static Bitmap Load(string path)
    {
        using (var src = new Bitmap(path))
        {
            var b = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(b)) g.DrawImage(src, 0, 0, src.Width, src.Height);
            return b;
        }
    }

    static int[] Pixels(Bitmap b)
    {
        var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var px = new int[b.Width * b.Height];
        Marshal.Copy(d.Scan0, px, 0, px.Length);
        b.UnlockBits(d);
        return px;
    }

    static Rectangle VisibleBounds(Bitmap b)
    {
        var px = Pixels(b);
        int w = b.Width, h = b.Height, x0 = w, y0 = h, x1 = -1, y1 = -1;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            if (((px[y * w + x] >> 24) & 255) > 16)
            { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
        return x1 < 0 ? new Rectangle(0, 0, w, h) : new Rectangle(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
    }

    public static string Size(string path) { using (var b = new Bitmap(path)) return b.Width + "x" + b.Height; }

    public static void SavePng(string path, string outPath) { using (var b = Load(path)) b.Save(outPath, ImageFormat.Png); }

    // Crop to the visible pixels plus a transparent margin. Returns "x,y,w,h" of the visible box in the source.
    public static string Trim(string path, string outPath, int pad)
    {
        using (var b = Load(path))
        {
            var r = VisibleBounds(b);
            using (var o = new Bitmap(r.Width + pad * 2, r.Height + pad * 2, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(o))
                {
                    g.Clear(Color.Transparent);
                    g.DrawImage(b, new Rectangle(pad, pad, r.Width, r.Height), r, GraphicsUnit.Pixel);
                }
                o.Save(outPath, ImageFormat.Png);
            }
            return r.X + "," + r.Y + "," + r.Width + "," + r.Height;
        }
    }

    // Solid near-black copy of the visible pixels, cropped like Trim(pad 0): the "MISSING" shape.
    public static void Silhouette(string path, string outPath)
    {
        using (var b = Load(path))
        {
            var r = VisibleBounds(b);
            using (var o = b.Clone(r, PixelFormat.Format32bppArgb))
            {
                var px = Pixels(o);
                for (int i = 0; i < px.Length; i++) px[i] = (((px[i] >> 24) & 255) << 24) | 0x080808;
                var d = o.LockBits(new Rectangle(0, 0, o.Width, o.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                Marshal.Copy(px, 0, d.Scan0, px.Length);
                o.UnlockBits(d);
                o.Save(outPath, ImageFormat.Png);
            }
        }
    }
}
'@
}

$feeds = Join-Path $Project "Assets\Art\Feeds"
$items = Join-Path $Project "Assets\Art\Items"

# Feed id per phone, in the order the posts appear (PhoneSceneBuilder LeftFeeds / RightFeeds).
$order = @{ Left = @('brainrot', 'meme'); Right = @('news', 'gem', 'hero') }
# Item each post's puzzle needs ("Element_For_<side>Phone<n>").
$elements = @{ 'Left1' = 'tripleT'; 'Left2' = 'mug'; 'Right1' = 'glasses' }
# Extra shape made from an element (the empty spot on the "before" picture).
$silhouettes = @{ 'Left1' = 'brainrot_silhouette' }

$files = Get-ChildItem -LiteralPath $Source -Recurse -File | Where-Object { $_.Extension -match '^\.(png|jpe?g)$' }
function Find-Art([string]$name) { $files | Where-Object { $_.BaseName -ieq $name } | Select-Object -First 1 }

$done = 0
foreach ($side in 'Left', 'Right') {
    for ($n = 1; $n -le $order[$side].Count; $n++) {
        $id = $order[$side][$n - 1]
        foreach ($stage in @(@('Before', ''), @('After', '_solved'))) {
            $f = Find-Art "$($side)Phone_$($stage[0])$n"
            if (-not $f) { Write-Host "  skip  $($side)Phone_$($stage[0])$n (not found)"; continue }
            $out = Join-Path $feeds "$id$($stage[1]).png"
            [ImportArtTools]::SavePng($f.FullName, $out)
            $size = [ImportArtTools]::Size($f.FullName)
            $warn = if ($size -ne '508x1032') { "  <- expected 508x1032" } else { '' }
            Write-Host ("  feed  {0,-24} -> Feeds/{1}{2}.png ({3}){4}" -f $f.Name, $id, $stage[1], $size, $warn)
            $done++
        }
        $key = "$side$n"
        if ($elements.ContainsKey($key)) {
            $f = Find-Art "Element_For_$($side)Phone$n"
            if (-not $f) { Write-Host "  skip  Element_For_$($side)Phone$n (not found)"; continue }
            $box = [ImportArtTools]::Trim($f.FullName, (Join-Path $items "$($elements[$key]).png"), 4)
            Write-Host ("  item  {0,-24} -> Items/{1}.png (visible box {2})" -f $f.Name, $elements[$key], $box)
            if ($silhouettes.ContainsKey($key)) {
                [ImportArtTools]::Silhouette($f.FullName, (Join-Path $feeds "$($silhouettes[$key]).png"))
                Write-Host ("  shape {0,-24} -> Feeds/{1}.png" -f '', $silhouettes[$key])
            }
            $done++
        }
    }
}
& (Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) "MakeHintShapes.ps1") -Project $Project
Write-Host "Imported $done file(s). In Unity: Tools > Build Level Game Scene."
