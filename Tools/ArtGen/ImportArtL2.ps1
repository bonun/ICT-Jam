<#
.SYNOPSIS
  Imports the team's Level 2 art into the project by file name (replaces the slide cuts of
  MemeCutterL2.ps1).

.DESCRIPTION
  Point -Source at the art folder (searched recursively, sub-folder names don't matter).
  <n> is the post's order on that phone (PhoneSceneBuilder Level2LeftFeeds / Level2RightFeeds):

    Left : 1 Neuron Activation, 2 Fire Beat, 3 Light Out, 4 Youtuber Reaction, 5 Heaven
    Right: 1 MR. บิด, 2 Absolute Cinema, 3 This is fine, 4 Dead Internet Theory, 5 Flashbang

    <Left|Right>Phone_Before_<n> / _After_<n>  -> Feeds/<id>.png / <id>_solved.png
    <Left|Right>Phone_<n>                      -> Feeds/<id>.png  (a post with one picture)
    Element_<Left|Right>Phone_<n>              -> the item that post needs (Items/<item>.png)
    Element_Bucket / Element_Bucket_havewater  -> Items/bucket_empty.png / bucket_water.png
    Comment_RightPhone_2                       -> Feeds/cinema_pool.png (comment picture: bucket -> water)
    Comment_RightPhone_4                       -> Items/evilLarry.png   (comment GIF you drag out)

  Feed pictures should be 508 x 1032 (the phone screen). Another size with the same shape is
  resized; a smaller or differently shaped picture (the Flashbang Scout) is centred on a light
  background. Items are trimmed to their visible pixels (max 600 px on the long side).
  The Absolute Cinema cut-out keeps the man and the title only: its dark bottom is cut off with
  a soft edge, so it carries as a sticker (on the post it lies exactly over the picture).
  Afterwards: Tools > Build Level 2 Scene in Unity. The drop spots that line up with the
  pictures live in PhoneSceneBuilder.cs (Level2LeftFeeds / Level2RightFeeds).

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File Tools/ArtGen/ImportArtL2.ps1 -Source "$env:USERPROFILE\Downloads\Absolute Cinema-20261128T190220Z-1-001"
#>
param(
    [Parameter(Mandatory = $true)][string]$Source,
    [string]$Project
)

$ErrorActionPreference = 'Stop'
if (-not $Project) { $Project = (Resolve-Path (Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) "..\..")).Path }
Add-Type -AssemblyName System.Drawing

if (-not ('ImportArtL2Tools' -as [type])) {
    Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class ImportArtL2Tools
{
    const int W = 508, H = 1032;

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

    static void SetPixels(Bitmap b, int[] px)
    {
        var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        Marshal.Copy(px, 0, d.Scan0, px.Length);
        b.UnlockBits(d);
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

    static Bitmap Scaled(Bitmap b, int w, int h)
    {
        var o = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(o))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingMode = CompositingMode.SourceCopy;
            using (var wrap = new ImageAttributes())
            {
                wrap.SetWrapMode(WrapMode.TileFlipXY);              // no dark fringe at the edges
                g.DrawImage(b, new Rectangle(0, 0, w, h), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel, wrap);
            }
        }
        return o;
    }

    public static string Size(string path) { using (var b = new Bitmap(path)) return b.Width + "x" + b.Height; }

    /// <summary>Feed picture as a 508 x 1032 PNG. Same shape: resized. Otherwise (e.g. a small
    /// square sticker) it is centred, fitted to 460 wide, on a light background. Returns a note.</summary>
    public static string Feed(string path, string outPath)
    {
        using (var b = Load(path))
        {
            if (b.Width == W && b.Height == H) { b.Save(outPath, ImageFormat.Png); return ""; }
            float aspect = (float)b.Width / b.Height, screen = (float)W / H;
            if (Math.Abs(aspect - screen) / screen < 0.02f)
            {
                using (var o = Scaled(b, W, H)) o.Save(outPath, ImageFormat.Png);
                return "resized";
            }
            // Only the visible part (a sticker's transparent margin is dropped), at most 2.4x up.
            var r = VisibleBounds(b);
            using (var o = new Bitmap(W, H, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(o))
                {
                    g.Clear(Color.FromArgb(255, 236, 239, 244));
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    float s = Math.Min(2.4f, Math.Min(440f / r.Width, 640f / r.Height));
                    int w = (int)(r.Width * s), h = (int)(r.Height * s);
                    g.DrawImage(b, new Rectangle((W - w) / 2, (int)(H * 0.42f) - h / 2, w, h), r, GraphicsUnit.Pixel);
                }
                o.Save(outPath, ImageFormat.Png);
            }
            return "centred on a light background";
        }
    }

    /// <summary>Item sticker: visible pixels plus a transparent margin, at most maxSide px.
    /// Returns "x,y,w,h" of the visible box in the source.</summary>
    public static string Item(string path, string outPath, int pad, int maxSide)
    {
        using (var b = Load(path)) return Item(b, outPath, pad, maxSide);
    }

    static string Item(Bitmap b, string outPath, int pad, int maxSide)
    {
        var r = VisibleBounds(b);
        using (var o = new Bitmap(r.Width + pad * 2, r.Height + pad * 2, PixelFormat.Format32bppArgb))
        {
            using (var g = Graphics.FromImage(o))
            {
                g.Clear(Color.Transparent);
                g.DrawImage(b, new Rectangle(pad, pad, r.Width, r.Height), r, GraphicsUnit.Pixel);
            }
            float s = Math.Min(1f, (float)maxSide / Math.Max(o.Width, o.Height));
            if (s < 1f) using (var small = Scaled(o, (int)Math.Round(o.Width * s), (int)Math.Round(o.Height * s))) small.Save(outPath, ImageFormat.Png);
            else o.Save(outPath, ImageFormat.Png);
        }
        return r.X + "," + r.Y + "," + r.Width + "," + r.Height;
    }

    /// <summary>A cut-out whose bottom is an opaque dark block (Absolute Cinema): keep everything
    /// down to the last row with bright pixels (the title), fade out below it, drop the rest.
    /// Returns "x,y,w,h" of the kept box in the source (= its place on the 508 x 1032 picture).</summary>
    public static string ItemCutDarkBottom(string path, string outPath, int maxSide)
    {
        using (var b = Load(path))
        {
            var px = Pixels(b);
            int w = b.Width, h = b.Height, lastBright = -1;
            for (int y = 0; y < h; y++)
            {
                int bright = 0;
                for (int x = 0; x < w; x++)
                {
                    int c = px[y * w + x];
                    if (((c >> 24) & 255) < 128) continue;
                    int l = (((c >> 16) & 255) + ((c >> 8) & 255) + (c & 255)) / 3;
                    if (l > 150) bright++;
                }
                if (bright > w / 50) lastBright = y;
            }
            if (lastBright < 0) return Item(b, outPath, 0, maxSide);
            int fade = 28, end = Math.Min(h, lastBright + 6 + fade);
            for (int y = lastBright + 6; y < h; y++)
            {
                float k = y >= end ? 0f : 1f - (float)(y - (lastBright + 6)) / fade;
                for (int x = 0; x < w; x++)
                {
                    int c = px[y * w + x];
                    int a = (int)(((c >> 24) & 255) * k);
                    px[y * w + x] = (a << 24) | (c & 0xFFFFFF);
                }
            }
            SetPixels(b, px);
            return Item(b, outPath, 0, maxSide);
        }
    }
}
'@
}

$feeds = Join-Path $Project "Assets\Art\Feeds"
$items = Join-Path $Project "Assets\Art\Items"

# Feed id per phone, in post order (PhoneSceneBuilder Level2LeftFeeds / Level2RightFeeds).
$order = @{
    Left  = @('neuron', 'firebeat', 'lightout', 'youtuber', 'heaven')
    Right = @('mrbid', 'cinema', 'thisisfine', 'deadinternet', 'flashbang')
}
# Item each post needs ("Element_<side>Phone_<n>"; the file sits in the folder of the post it is found on).
$elements = @{ 'Left1' = 'banana'; 'Right1' = 'chocolate'; 'Left2' = 'pianist'; 'Right3' = 'fire'; 'Left3' = 'flashlight' }
$named = @{ 'Element_Bucket' = 'bucket_empty'; 'Element_Bucket_havewater' = 'bucket_water' }
# Comment pictures: a picture in the post's comments, or a comment GIF that is an item.
$comments = @{ 'Right2' = @('feed', 'cinema_pool'); 'Right4' = @('item', 'evilLarry') }
$cutDarkBottom = @('pianist')
$maxItem = 600

$files = Get-ChildItem -LiteralPath $Source -Recurse -File | Where-Object { $_.Extension -match '^\.(png|jpe?g)$' }
$done = 0

function Save-Item($f, $id) {
    $out = Join-Path $items "$id.png"
    $box = if ($cutDarkBottom -contains $id) { [ImportArtL2Tools]::ItemCutDarkBottom($f.FullName, $out, $maxItem) }
           else { [ImportArtL2Tools]::Item($f.FullName, $out, 4, $maxItem) }
    $size = [ImportArtL2Tools]::Size($out)
    Write-Host ("  item  {0,-32} -> Items/{1}.png ({2}; visible box in source {3})" -f $f.Name, $id, $size, $box)
    $script:done++
}

foreach ($f in $files) {
    $n = $f.BaseName.Trim()
    if ($n -match '^(Left|Right)Ph[io]ne_(Before|After)_?(\d+)$') {                 # "RightPhine" typo too
        $list = $order[$Matches[1]]; $i = [int]$Matches[3]
        if ($i -lt 1 -or $i -gt $list.Count) { Write-Host "  skip  $($f.Name) (no post $($Matches[1]) $i)"; continue }
        $id = $list[$i - 1] + $(if ($Matches[2] -eq 'After') { '_solved' } else { '' })
        $note = [ImportArtL2Tools]::Feed($f.FullName, (Join-Path $feeds "$id.png"))
        Write-Host ("  feed  {0,-32} -> Feeds/{1}.png ({2}){3}" -f $f.Name, $id, [ImportArtL2Tools]::Size($f.FullName), $(if ($note) { "  <- $note" }))
        $done++
    }
    elseif ($n -match '^(Left|Right)Phone_?(\d+)$') {
        $list = $order[$Matches[1]]; $i = [int]$Matches[2]
        if ($i -lt 1 -or $i -gt $list.Count) { Write-Host "  skip  $($f.Name) (no post $($Matches[1]) $i)"; continue }
        $id = $list[$i - 1]
        $note = [ImportArtL2Tools]::Feed($f.FullName, (Join-Path $feeds "$id.png"))
        Write-Host ("  feed  {0,-32} -> Feeds/{1}.png ({2}){3}" -f $f.Name, $id, [ImportArtL2Tools]::Size($f.FullName), $(if ($note) { "  <- $note" }))
        $done++
    }
    elseif ($n -match '^Element_(Left|Right)Phone_?(\d+)$') {
        $key = "$($Matches[1])$([int]$Matches[2])"
        if (-not $elements.ContainsKey($key)) { Write-Host "  skip  $($f.Name) (no item for $key)"; continue }
        Save-Item $f $elements[$key]
    }
    elseif ($named.ContainsKey($n)) { Save-Item $f $named[$n] }
    elseif ($n -match '^Comment_(Left|Right)Phone_?(\d+)$') {
        $key = "$($Matches[1])$([int]$Matches[2])"
        if (-not $comments.ContainsKey($key)) { Write-Host "  skip  $($f.Name) (no comment picture for $key)"; continue }
        $kind, $id = $comments[$key]
        if ($kind -eq 'item') { Save-Item $f $id }
        else {
            [ImportArtL2Tools]::Item($f.FullName, (Join-Path $feeds "$id.png"), 0, 900) | Out-Null
            Write-Host ("  pic   {0,-32} -> Feeds/{1}.png ({2})" -f $f.Name, $id, [ImportArtL2Tools]::Size((Join-Path $feeds "$id.png")))
            $done++
        }
    }
    else { Write-Host "  skip  $($f.Name) (name not recognised)" }
}

& (Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) "MakeHintShapes.ps1") -Project $Project 6>$null
Write-Host "Imported $done file(s); hint shapes remade. In Unity: Tools > Build Level 2 Scene."
