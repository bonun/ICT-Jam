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

    // ---------------- Level 2 helpers ----------------

    // Paints over a pasted white box with the pixels mirrored from its left (sea/sand bands keep going).
    public static void FillMirrorLeft(Bitmap b, Rectangle r)
    {
        for (int y = r.Top; y < r.Bottom; y++)
            for (int x = r.Left; x < r.Right; x++)
            {
                int sx = Math.Max(0, r.Left - 1 - (x - r.Left));
                b.SetPixel(x, y, b.GetPixel(sx, y));
            }
    }

    // Covers a region with a smooth blend of its surroundings (removes a pasted emoji / watermark).
    public static void Smudge(Bitmap b, Rectangle r, int margin)
    {
        var src = Rectangle.Intersect(new Rectangle(r.X - margin, r.Y - margin, r.Width + 2 * margin, r.Height + 2 * margin),
                                      new Rectangle(0, 0, b.Width, b.Height));
        using (var tiny = new Bitmap(4, 4, PixelFormat.Format32bppArgb))
        {
            using (var tg = Graphics.FromImage(tiny))
            {
                tg.InterpolationMode = InterpolationMode.HighQualityBilinear;
                tg.DrawImage(b, new Rectangle(0, 0, 4, 4), src, GraphicsUnit.Pixel);
            }
            using (var g = Graphics.FromImage(b))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                // Draw the 4x4 blend over the whole margin box, clipped to an ellipse around r
                // so the edge fades into the photo instead of a hard square.
                using (var path = new GraphicsPath())
                {
                    path.AddEllipse(r.X - margin / 2, r.Y - margin / 2, r.Width + margin, r.Height + margin);
                    g.SetClip(path);
                    g.DrawImage(tiny, src, new Rectangle(0, 0, 4, 4), GraphicsUnit.Pixel);
                    g.ResetClip();
                }
            }
        }
    }

    // Dark gradient from x0 (alpha 0) to the right edge (alpha max): hides what burns there.
    public static void ShadeRight(Bitmap b, float x0, int max)
    {
        using (var g = Graphics.FromImage(b))
        using (var br = new LinearGradientBrush(new PointF(x0, 0), new PointF(b.Width, 0),
                                                Color.FromArgb(0, 0, 0, 0), Color.FromArgb(max, 8, 6, 10)))
            g.FillRectangle(br, x0, 0, b.Width - x0, b.Height);
    }

    // Solid fill (e.g. a watermark on a black background, a stray arrow on a white slide).
    public static void Fill(Bitmap b, Rectangle r, int red, int green, int blue)
    {
        using (var g = Graphics.FromImage(b))
        using (var br = new SolidBrush(Color.FromArgb(255, red, green, blue)))
            g.FillRectangle(br, r);
    }

    // White paper on a white slide: keeps everything inside the convex outline of its ink and
    // grey edge (the flood-fill cut would eat the paper itself). Soft 1 px edge.
    public static Bitmap CutPaper(Bitmap b, int inkBelow)
    {
        int w = b.Width, h = b.Height;
        var px = Get(b);
        var pts = new List<PointF>();
        for (int i = 0; i < px.Length; i++)
        {
            int c = px[i], m = Math.Min((c >> 16) & 255, Math.Min((c >> 8) & 255, c & 255));
            if (m < inkBelow) pts.Add(new PointF(i % w + 0.5f, i / w + 0.5f));
        }
        var hull = Hull(pts);
        var o = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        if (hull.Length < 3) return o;
        using (var g = Graphics.FromImage(o))
        using (var brush = new TextureBrush(b))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.FillPolygon(brush, hull);
        }
        return o;
    }

    static PointF[] Hull(List<PointF> p)
    {
        p.Sort((a, c) => a.X != c.X ? a.X.CompareTo(c.X) : a.Y.CompareTo(c.Y));
        var h = new List<PointF>();
        Func<PointF, PointF, PointF, float> cross = (o, a, c) => (a.X - o.X) * (c.Y - o.Y) - (a.Y - o.Y) * (c.X - o.X);
        for (int pass = 0; pass < 2; pass++)
        {
            int start = h.Count;
            for (int k = 0; k < p.Count; k++)
            {
                var q = pass == 0 ? p[k] : p[p.Count - 1 - k];
                while (h.Count >= start + 2 && cross(h[h.Count - 2], h[h.Count - 1], q) <= 0) h.RemoveAt(h.Count - 1);
                h.Add(q);
            }
            h.RemoveAt(h.Count - 1);
        }
        return h.ToArray();
    }

    // Red marker scribbles on a white area -> white.
    public static void Unred(Bitmap b, Rectangle r)
    {
        r = Rectangle.Intersect(r, new Rectangle(0, 0, b.Width, b.Height));
        for (int y = r.Top; y < r.Bottom; y++)
            for (int x = r.Left; x < r.Right; x++)
            {
                var c = b.GetPixel(x, y);
                if (c.R > 140 && c.R - c.G > 30 && c.R - c.B > 30) b.SetPixel(x, y, Color.White);
            }
    }

    // Whole-picture grade toward dark (night): k = 0 .. 1.
    public static void Dim(Bitmap b, float k)
    {
        using (var g = Graphics.FromImage(b))
        using (var br = new SolidBrush(Color.FromArgb((int)(255 * k), 10, 10, 18)))
            g.FillRectangle(br, 0, 0, b.Width, b.Height);
    }

    // Keeps the biggest yellow/brown blob (a banana on a photo), holes filled, soft 1 px edge.
    public static Bitmap CutYellow(Bitmap b) { return CutYellow(b, 100); }

    // minGreen: 100 = any yellow-brown (banana); ~200 = only bright yellow (cartoon fire, not the orange dog).
    public static Bitmap CutYellow(Bitmap b, int minGreen)
    {
        int w = b.Width, h = b.Height;
        var px = Get(b);
        var keep = new bool[w * h];
        for (int i = 0; i < px.Length; i++)
        {
            int c = px[i], r = (c >> 16) & 255, g = (c >> 8) & 255, bl = c & 255;
            bool yellow = r > 130 && g > minGreen && bl < g - 30 && r - bl > 70;
            bool tip = minGreen <= 100 && r < 110 && g < 90 && bl < 60 && r > bl + 10 && r >= g;
            keep[i] = yellow || tip;
        }
        // Biggest 4-connected component.
        var label = new int[w * h];
        int best = 0, bestSize = 0, next = 0;
        var q = new Queue<int>();
        for (int s = 0; s < keep.Length; s++)
        {
            if (!keep[s] || label[s] != 0) continue;
            next++; int size = 0;
            label[s] = next; q.Enqueue(s);
            while (q.Count > 0)
            {
                int i = q.Dequeue(), x = i % w, y = i / w; size++;
                foreach (int n in new[] { x > 0 ? i - 1 : -1, x < w - 1 ? i + 1 : -1, y > 0 ? i - w : -1, y < h - 1 ? i + w : -1 })
                    if (n >= 0 && keep[n] && label[n] == 0) { label[n] = next; q.Enqueue(n); }
            }
            if (size > bestSize) { bestSize = size; best = next; }
        }
        // Fill holes: everything not reachable from the border through non-banana is banana.
        var outside = new bool[w * h];
        for (int x = 0; x < w; x++) { Out(x, label, best, outside, q); Out((h - 1) * w + x, label, best, outside, q); }
        for (int y = 0; y < h; y++) { Out(y * w, label, best, outside, q); Out(y * w + w - 1, label, best, outside, q); }
        while (q.Count > 0)
        {
            int i = q.Dequeue(), x = i % w, y = i / w;
            if (x > 0) Out(i - 1, label, best, outside, q);
            if (x < w - 1) Out(i + 1, label, best, outside, q);
            if (y > 0) Out(i - w, label, best, outside, q);
            if (y < h - 1) Out(i + w, label, best, outside, q);
        }
        var o = new int[w * h];
        for (int i = 0; i < o.Length; i++)
        {
            if (outside[i]) continue;
            int x = i % w, y = i / w;
            bool edge = (x > 0 && outside[i - 1]) || (x < w - 1 && outside[i + 1]) || (y > 0 && outside[i - w]) || (y < h - 1 && outside[i + w]);
            o[i] = ((edge ? 150 : 255) << 24) | (px[i] & 0xFFFFFF);
        }
        return Put(o, w, h);
    }

    static void Out(int i, int[] label, int best, bool[] outside, Queue<int> q)
    {
        if (outside[i] || label[i] == best) return;
        outside[i] = true; q.Enqueue(i);
    }

    // Water bucket -> empty bucket: the blue water becomes the dark grey inside of the bucket.
    public static Bitmap Empty(Bitmap b)
    {
        var px = Get(b);
        for (int i = 0; i < px.Length; i++)
        {
            int c = px[i], a = (c >> 24) & 255, r = (c >> 16) & 255, g = (c >> 8) & 255, bl = c & 255;
            if (a == 0 || bl < r + 40 || bl < g + 10) continue;
            int lum = (r * 3 + g * 6 + bl) / 10;
            int v = 40 + lum / 4;
            px[i] = (a << 24) | (v << 16) | (v << 8) | (v + 4);
        }
        return Put(px, b.Width, b.Height);
    }

    // Rounded-rectangle alpha (a photo sticker, e.g. the pianist "GIF").
    public static Bitmap RoundRect(Bitmap b, int r)
    {
        var o = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(o))
        using (var path = new GraphicsPath())
        using (var brush = new TextureBrush(b))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int d = 2 * r, w = b.Width - 1, h = b.Height - 1;
            path.AddArc(0, 0, d, d, 180, 90); path.AddArc(w - d, 0, d, d, 270, 90);
            path.AddArc(w - d, h - d, d, d, 0, 90); path.AddArc(0, h - d, d, d, 90, 90);
            path.CloseFigure();
            g.FillPath(brush, path);
        }
        return o;
    }

    // Pixel art (Minecraft bucket) scaled up without blurring its pixels.
    public static Bitmap Nearest(Bitmap b, float k)
    {
        var o = new Bitmap((int)(b.Width * k), (int)(b.Height * k), PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(o))
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(b, 0, 0, o.Width, o.Height);
        }
        return o;
    }
}
