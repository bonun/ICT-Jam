<#
.SYNOPSIS
  Imports the team's Level 3 art into the project by file name (replaces the slide cuts of
  MemeCutterL3.ps1).

.DESCRIPTION
  Point -Source at the art folder (searched recursively). <n> is the post's order on that phone
  (PhoneSceneBuilder Level3LeftFeeds / Level3RightFeeds); post 1 on each phone is the evidence clip
  (its pictures come from the video, see StreamingAssets/level3_clip.mp4):

    Left : 1 clip (left person), 2 à¸ˆà¸²à¸£à¸¢à¹Œà¹€à¸­à¸µà¹ˆà¸¢à¸§ F (eiaof)
    Right: 1 clip (right person), 2 Gu Don Krean (gudon), 3 SakamoAiew (sakamoto)

    <Left|Right>Phone_Before_<n> / _After_<n>  -> Feeds/<id>.png / <id>_solved.png
    F_Paper                                   -> Items/exam_f.png (the graded exam)
  The hidden snacks use the chocolate bar of Level 2: Items/chocolate.png is copied to
  Items/snack.png (import Level 2 first).
  Afterwards: Tools > Build Level 3 Scene in Unity.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File Tools/ArtGen/ImportArtL3.ps1 -Source "$env:USERPROFILE\Downloads\Gu Don Krean-20261128T193159Z-1-001"
#>
param(
    [Parameter(Mandatory = $true)][string]$Source,
    [string]$Project
)

$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not $Project) { $Project = (Resolve-Path (Join-Path $here "..\..")).Path }
Add-Type -AssemblyName System.Drawing

if (-not ('ImportArtL3Tools' -as [type])) {
    Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class ImportArtL3Tools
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

    static Rectangle VisibleBounds(Bitmap b)
    {
        var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var px = new int[b.Width * b.Height];
        Marshal.Copy(d.Scan0, px, 0, px.Length);
        b.UnlockBits(d);
        int w = b.Width, h = b.Height, x0 = w, y0 = h, x1 = -1, y1 = -1;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            if (((px[y * w + x] >> 24) & 255) > 16)
            { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
        return x1 < 0 ? new Rectangle(0, 0, w, h) : new Rectangle(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
    }

    public static string Size(string path) { using (var b = new Bitmap(path)) return b.Width + "x" + b.Height; }

    public static void Feed(string path, string outPath)
    {
        using (var b = Load(path))
        {
            if (b.Width == 508 && b.Height == 1032) { b.Save(outPath, ImageFormat.Png); return; }
            using (var o = new Bitmap(508, 1032, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(o))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(b, new Rectangle(0, 0, 508, 1032));
                }
                o.Save(outPath, ImageFormat.Png);
            }
        }
    }

    /// <summary>Draws a sticker onto a feed picture (box in 508 x 1032 picture pixels).</summary>
    public static void Overlay(string picture, string sticker, int x, int y, int w, int h)
    {
        Bitmap b;
        using (var src = Load(picture)) b = new Bitmap(src);
        using (b)
        using (var s = Load(sticker))
        {
            using (var g = Graphics.FromImage(b))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(s, new Rectangle(x, y, w, h));
            }
            b.Save(picture, ImageFormat.Png);
        }
    }

    /// <summary>Item sticker: visible pixels plus a 4 px margin, at most maxSide px.</summary>
    public static string Item(string path, string outPath, int maxSide)
    {
        using (var b = Load(path))
        {
            var r = VisibleBounds(b);
            int pad = 4;
            using (var o = new Bitmap(r.Width + pad * 2, r.Height + pad * 2, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(o))
                {
                    g.Clear(Color.Transparent);
                    g.DrawImage(b, new Rectangle(pad, pad, r.Width, r.Height), r, GraphicsUnit.Pixel);
                }
                float s = Math.Min(1f, (float)maxSide / Math.Max(o.Width, o.Height));
                if (s < 1f)
                {
                    using (var small = new Bitmap((int)Math.Round(o.Width * s), (int)Math.Round(o.Height * s), PixelFormat.Format32bppArgb))
                    {
                        using (var g = Graphics.FromImage(small))
                        {
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            g.DrawImage(o, new Rectangle(0, 0, small.Width, small.Height));
                        }
                        small.Save(outPath, ImageFormat.Png);
                    }
                }
                else o.Save(outPath, ImageFormat.Png);
            }
            return r.X + "," + r.Y + "," + r.Width + "," + r.Height;
        }
    }
}
'@
}

$feeds = Join-Path $Project "Assets\Art\Feeds"
$items = Join-Path $Project "Assets\Art\Items"

# Feed id per phone, in post order (post 1 = the evidence clip: no pictures to import).
$order = @{ Left = @('evidence', 'eiaof'); Right = @('evidence2', 'gudon', 'sakamoto') }
$named = @{ 'F_Paper' = 'exam_f' }

$done = 0
foreach ($f in Get-ChildItem -LiteralPath $Source -Recurse -File | Where-Object { $_.Extension -match '^\.(png|jpe?g)$' }) {
    $n = $f.BaseName.Trim()
    if ($n -match '^(Left|Right)Ph[io]ne_(Before|After)_?(\d+)$') {
        $list = $order[$Matches[1]]; $i = [int]$Matches[3]
        if ($i -lt 2 -or $i -gt $list.Count) { Write-Host "  skip  $($f.Name) (no picture post $($Matches[1]) $i)"; continue }
        $id = $list[$i - 1] + $(if ($Matches[2] -eq 'After') { '_solved' } else { '' })
        [ImportArtL3Tools]::Feed($f.FullName, (Join-Path $feeds "$id.png"))
        Write-Host ("  feed  {0,-28} -> Feeds/{1}.png ({2})" -f $f.Name, $id, [ImportArtL3Tools]::Size($f.FullName))
        $done++
    }
    elseif ($named.ContainsKey($n)) {
        $id = $named[$n]; $out = Join-Path $items "$id.png"
        $box = [ImportArtL3Tools]::Item($f.FullName, $out, 600)
        Write-Host ("  item  {0,-28} -> Items/{1}.png ({2}; visible box {3})" -f $f.Name, $id, [ImportArtL3Tools]::Size($out), $box)
        $done++
    }
    else { Write-Host "  skip  $($f.Name) (name not recognised)" }
}

# The student holds up his F in the after picture, low on the left, over his shoulder (lower than the first
# version of Level 3 had it). Keep in sync with the gudon hint in PhoneSceneBuilder.
$gudonAfter = Join-Path $feeds "gudon_solved.png"; $paper = Join-Path $items "exam_f.png"
if ((Test-Path $gudonAfter) -and (Test-Path $paper)) {
    [ImportArtL3Tools]::Overlay($gudonAfter, $paper, -20, 700, 261, 330)
    Write-Host "  pic   Items/exam_f.png              -> on Feeds/gudon_solved.png (lower left, 261x330)"
}

$choc = Join-Path $items "chocolate.png"
if (Test-Path $choc) { Copy-Item $choc (Join-Path $items "snack.png") -Force; Write-Host "  item  Items/chocolate.png          -> Items/snack.png (the hidden snacks)" }
else { Write-Host "  skip  snack: Items/chocolate.png not found (run ImportArtL2.ps1 first)" }

& (Join-Path $here "MakeHintShapes.ps1") -Project $Project 6>$null
Write-Host "Imported $done file(s); hint shapes remade. In Unity: Tools > Build Level 3 Scene."
