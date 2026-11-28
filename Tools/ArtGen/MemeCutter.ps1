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

Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

public static class MC
{
    public const float S = 1.5f;              // output pixels per screen unit (feeds)

    public static Bitmap Load(string path) { using (var b = new Bitmap(path)) return To32(b); }

    static Bitmap To32(Image src)
    {
        var r = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(r)) g.DrawImage(src, 0, 0, src.Width, src.Height);
        return r;
    }

    public static Bitmap Crop(Bitmap src, int x, int y, int w, int h)
    {
        var r = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(r))
            g.DrawImage(src, new Rectangle(0, 0, w, h), new Rectangle(x, y, w, h), GraphicsUnit.Pixel);
        return r;
    }

    static int[] Get(Bitmap b)
    {
        var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var px = new int[b.Width * b.Height];
        System.Runtime.InteropServices.Marshal.Copy(d.Scan0, px, 0, px.Length);
        b.UnlockBits(d);
        return px;
    }

    static Bitmap Put(int[] px, int w, int h)
    {
        var b = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        var d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        System.Runtime.InteropServices.Marshal.Copy(px, 0, d.Scan0, px.Length);
        b.UnlockBits(d);
        return b;
    }

    // Removes the white slide background: flood fill of near-white pixels from the border,
    // then a soft edge so the cut-out has no white fringe.
    public static Bitmap CutWhite(Bitmap b, int thr)
    {
        int w = b.Width, h = b.Height;
        var px = Get(b);
        var bg = new bool[w * h];
        var q = new Queue<int>();
        Func<int, bool> white = i => { int c = px[i]; return ((c >> 16) & 255) >= thr && ((c >> 8) & 255) >= thr && (c & 255) >= thr; };
        for (int x = 0; x < w; x++) { Seed(x, q, bg, white); Seed((h - 1) * w + x, q, bg, white); }
        for (int y = 0; y < h; y++) { Seed(y * w, q, bg, white); Seed(y * w + w - 1, q, bg, white); }
        while (q.Count > 0)
        {
            int i = q.Dequeue(), x = i % w, y = i / w;
            if (x > 0) Seed(i - 1, q, bg, white);
            if (x < w - 1) Seed(i + 1, q, bg, white);
            if (y > 0) Seed(i - w, q, bg, white);
            if (y < h - 1) Seed(i + w, q, bg, white);
        }
        var o = new int[w * h];
        for (int i = 0; i < o.Length; i++)
        {
            if (bg[i]) { o[i] = 0; continue; }
            int x = i % w, y = i / w;
            bool edge = (x > 0 && bg[i - 1]) || (x < w - 1 && bg[i + 1]) || (y > 0 && bg[i - w]) || (y < h - 1 && bg[i + w]);
            int c = px[i], a = 255;
            if (edge)
            {
                int m = Math.Min((c >> 16) & 255, Math.Min((c >> 8) & 255, c & 255));
                a = Math.Max(90, Math.Min(255, (255 - m) * 255 / Math.Max(1, 255 - thr + 40)));
            }
            o[i] = (a << 24) | (c & 0xFFFFFF);
        }
        return Put(o, w, h);
    }

    static void Seed(int i, Queue<int> q, bool[] bg, Func<int, bool> white)
    {
        if (bg[i] || !white(i)) return;
        bg[i] = true; q.Enqueue(i);
    }

    // Oval mask (for items cut from inside a photo, e.g. the diamond).
    public static Bitmap Oval(Bitmap b)
    {
        int w = b.Width, h = b.Height;
        var px = Get(b);
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            double dx = (x + 0.5 - w / 2.0) / (w / 2.0), dy = (y + 0.5 - h / 2.0) / (h / 2.0);
            double d = Math.Sqrt(dx * dx + dy * dy);
            int a = (int)(255 * Math.Max(0, Math.Min(1, (1 - d) * Math.Min(w, h) / 2.0)));
            int i = y * w + x;
            px[i] = (Math.Min(a, (px[i] >> 24) & 255) << 24) | (px[i] & 0xFFFFFF);
        }
        return Put(px, w, h);
    }

    // Crop to the opaque pixels plus padding.
    public static Bitmap Trim(Bitmap b, int pad)
    {
        var px = Get(b);
        int w = b.Width, h = b.Height, x0 = w, y0 = h, x1 = -1, y1 = -1;
        for (int i = 0; i < px.Length; i++)
            if (((px[i] >> 24) & 255) > 20) { int x = i % w, y = i / w; x0 = Math.Min(x0, x); y0 = Math.Min(y0, y); x1 = Math.Max(x1, x); y1 = Math.Max(y1, y); }
        if (x1 < 0) return b;
        x0 = Math.Max(0, x0 - pad); y0 = Math.Max(0, y0 - pad); x1 = Math.Min(w - 1, x1 + pad); y1 = Math.Min(h - 1, y1 + pad);
        return Crop(b, x0, y0, x1 - x0 + 1, y1 - y0 + 1);
    }

    // White sticker edge behind the cut-out (collage look, separates it from any picture).
    public static Bitmap Sticker(Bitmap b, int r)
    {
        int w = b.Width + 2 * r, h = b.Height + 2 * r;
        var src = Get(b);
        var alpha = new byte[w * h];
        for (int y = 0; y < b.Height; y++)
        for (int x = 0; x < b.Width; x++)
            alpha[(y + r) * w + x + r] = (byte)((src[y * b.Width + x] >> 24) & 255);
        var offs = new List<int[]>();
        for (int dy = -r; dy <= r; dy++) for (int dx = -r; dx <= r; dx++) if (dx * dx + dy * dy <= r * r) offs.Add(new[] { dx, dy });
        var o = new int[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int m = 0;
            foreach (var d in offs)
            {
                int xx = x + d[0], yy = y + d[1];
                if (xx < 0 || yy < 0 || xx >= w || yy >= h) continue;
                int a = alpha[yy * w + xx];
                if (a > m) { m = a; if (m == 255) break; }
            }
            o[y * w + x] = (m << 24) | 0xFFFFFF;
        }
        var outB = Put(o, w, h);
        using (var g = Graphics.FromImage(outB)) g.DrawImage(b, r, r, b.Width, b.Height);
        return outB;
    }

    // Mosaic over a region (meme-style "censored" patch).
    public static void Pixelate(Bitmap b, Rectangle r, int cell)
    {
        using (var g = Graphics.FromImage(b))
        using (var tiny = new Bitmap(Math.Max(1, r.Width / cell), Math.Max(1, r.Height / cell)))
        {
            using (var tg = Graphics.FromImage(tiny))
            {
                tg.InterpolationMode = InterpolationMode.HighQualityBilinear;
                tg.DrawImage(b, new Rectangle(0, 0, tiny.Width, tiny.Height), r, GraphicsUnit.Pixel);
            }
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(tiny, r, new Rectangle(0, 0, tiny.Width, tiny.Height), GraphicsUnit.Pixel);
        }
    }

    // A 508 x 1032 post: blurred, darkened photo filling the screen (like a landscape reel),
    // or a flat colour, with the image placed at (x, y, w, h) screen units (top-down).
    public static Bitmap Feed(Bitmap img, float x, float y, float w, float h, bool blurBg, int bgR, int bgG, int bgB, float darken)
    {
        int W = (int)(508 * S), H = (int)(1032 * S);
        var c = new Bitmap(W, H, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(c))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.FromArgb(255, bgR, bgG, bgB));
            if (blurBg)
            {
                using (var tiny = new Bitmap(img, Math.Max(2, img.Width / 28), Math.Max(2, img.Height / 28)))
                {
                    float sc = Math.Max((float)W / tiny.Width, (float)H / tiny.Height);
                    float tw = tiny.Width * sc, th = tiny.Height * sc;
                    g.DrawImage(tiny, (W - tw) / 2, (H - th) / 2, tw, th);
                }
                using (var dim = new SolidBrush(Color.FromArgb((int)(255 * darken), 0, 0, 0))) g.FillRectangle(dim, 0, 0, W, H);
            }
            g.DrawImage(img, x * S, y * S, w * S, h * S);
        }
        return c;
    }

    public static void DrawOn(Bitmap canvas, Bitmap img, float x, float y, float w, float h)
    {
        using (var g = Graphics.FromImage(canvas))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(img, x * S, y * S, w * S, h * S);
        }
    }

    public static void Save(Bitmap b, string path) { b.Save(path, ImageFormat.Png); }

    // Preview helper: draw screen-unit rectangles (centre x,y in Unity coords, w,h) in red.
    public static Bitmap Marked(Bitmap feed, float[] spots)
    {
        var c = new Bitmap(feed);
        using (var g = Graphics.FromImage(c))
        using (var pen = new Pen(Color.Red, 4))
            for (int i = 0; i + 3 < spots.Length; i += 4)
            {
                float cx = spots[i] + 254, cy = 516 - spots[i + 1];
                g.DrawRectangle(pen, (cx - spots[i + 2] / 2) * S, (cy - spots[i + 3] / 2) * S, spots[i + 2] * S, spots[i + 3] * S);
            }
        return c;
    }

    public static Bitmap Sheet(Bitmap[] imgs, int cellH)
    {
        int w = 0; foreach (var i in imgs) w += (int)(i.Width * (float)cellH / i.Height) + 10;
        var s = new Bitmap(w, cellH, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(s))
        {
            g.Clear(Color.FromArgb(255, 22, 161, 231));
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            int x = 0;
            foreach (var i in imgs) { int iw = (int)(i.Width * (float)cellH / i.Height); g.DrawImage(i, x, 0, iw, cellH); x += iw + 10; }
        }
        return s;
    }
}
'@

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
