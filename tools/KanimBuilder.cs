using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;

/// <summary>
/// Frost Hearth Sprite-to-ONI-KAnim Compiler (.NET Framework 4.8 + System.Drawing).
/// Converts a clean solid-background PNG into a valid ONI U60 kanim bundle:
///   anim/assets/<name>/<name>_0.png
///   anim/assets/<name>/<name>_build.bytes  (BILD v10 with 'body', 'ui', and 'place' symbols!)
///   anim/assets/<name>/<name>_anim.bytes   (ANIM v5: ui, place, off, on, working_pre, working_loop, working_pst)
///
/// Generates 6 frames (3x2 atlas):
///   0 = UI / Place (crisp full-color icon)
///   1 = Off (extinguished / cooled idle state)
///   2..5 = Active 4-frame animated loop (real flickering flame wave + rising embers / shimmering ice-heat pulse)
/// </summary>
public static class KanimBuilder
{
    public static int Main(string[] args)
    {
        if (args.Length < 3)
        {
            Console.Error.WriteLine("Usage: KanimBuilder build <inPng> <outRoot> <baseName> <w> <h> <glowMode>");
            Console.Error.WriteLine("   or: KanimBuilder preview <inPng> <outPng>");
            return 1;
        }

        string cmd = args[0].ToLowerInvariant();
        if (cmd == "preview")
        {
            BuildPreview(args[1], args[2]);
            return 0;
        }

        if (cmd == "build" && args.Length >= 7)
        {
            string inputPng = args[1];
            string outRoot = args[2];
            string baseName = args[3];
            int tilesW = int.Parse(args[4]);
            int tilesH = int.Parse(args[5]);
            string glowMode = args[6].ToLowerInvariant();
            BuildKanim(inputPng, outRoot, baseName, tilesW, tilesH, glowMode);
            return 0;
        }

        Console.Error.WriteLine("Invalid arguments.");
        return 1;
    }

    private static void BuildPreview(string inputPng, string outputPng)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(outputPng));
        using (var src = new Bitmap(inputPng))
        using (var dst = new Bitmap(512, 512, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(dst))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            int side = Math.Min(src.Width, src.Height);
            int sx = (src.Width - side) / 2;
            int sy = (src.Height - side) / 2;
            g.DrawImage(src, new Rectangle(0, 0, 512, 512), new Rectangle(sx, sy, side, side), GraphicsUnit.Pixel);
            dst.Save(outputPng, ImageFormat.Png);
        }
        Console.WriteLine("[KanimBuilder] Preview saved: " + outputPng);
    }

    private static void BuildKanim(string inputPng, string outRoot, string baseName, int tilesW, int tilesH, string glowMode)
    {
        // Fit 6 frames cleanly in 3 columns x 2 rows within <= 2048x2048
        int pxPerTile = tilesH >= 5 ? 96 : (tilesW >= 3 || tilesH >= 3 ? 112 : 128);
        int frameW = tilesW * pxPerTile;
        int frameH = tilesH * pxPerTile;

        Bitmap cleanSprite;
        using (var raw = new Bitmap(inputPng))
        {
            cleanSprite = ExtractAndFitSprite(raw, frameW, frameH);
        }

        try
        {
            // 6 world-scale frames: 0=Place, 1=Off, 2..5=Animated Active Loop
            var frames = new Bitmap[6];
            frames[0] = (Bitmap)cleanSprite.Clone();
            frames[1] = CreateOffFrame(cleanSprite, glowMode);
            frames[2] = CreateAnimatedActiveFrame(cleanSprite, glowMode, 0);
            frames[3] = CreateAnimatedActiveFrame(cleanSprite, glowMode, 1);
            frames[4] = CreateAnimatedActiveFrame(cleanSprite, glowMode, 2);
            frames[5] = CreateAnimatedActiveFrame(cleanSprite, glowMode, 3);

            // Dedicated crisp UI icon (max 190x175 px & 190x175 KAnim units — exact match to vanilla Campfire/IceKettle build menu!)
            Bitmap uiIcon = CreateMiniatureUiIcon(cleanSprite, 190, 175);

            int pad = 6;
            int cols = 3;
            int rows = 2;
            int mainW = frameW * cols + pad * (cols + 1);
            int mainH = frameH * rows + pad * (rows + 1);
            int reqW = Math.Max(mainW, uiIcon.Width + pad * 2);
            int reqH = mainH + uiIcon.Height + pad;
            int texW = NextPow2(reqW);
            int texH = NextPow2(reqH);

            var rects = new Rectangle[6];
            Rectangle uiRect = new Rectangle(pad, mainH, uiIcon.Width, uiIcon.Height);
            string outDir = Path.Combine(outRoot, baseName);
            Directory.CreateDirectory(outDir);

            using (var atlas = new Bitmap(texW, texH, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(atlas))
            {
                g.Clear(Color.Transparent);
                g.CompositingMode = CompositingMode.SourceCopy;
                for (int i = 0; i < 6; i++)
                {
                    int col = i % cols;
                    int row = i / cols;
                    int rx = pad + col * (frameW + pad);
                    int ry = pad + row * (frameH + pad);
                    rects[i] = new Rectangle(rx, ry, frameW, frameH);
                    g.DrawImageUnscaled(frames[i], rx, ry);
                }

                g.DrawImageUnscaled(uiIcon, uiRect.X, uiRect.Y);

                string pngPath = Path.Combine(outDir, baseName + "_0.png");
                atlas.Save(pngPath, ImageFormat.Png);
            }

            foreach (var f in frames) f.Dispose();
            uiIcon.Dispose();

            float unitW = tilesW * 200f;
            float unitH = tilesH * 200f;
            WriteBuildBytes(Path.Combine(outDir, baseName + "_build.bytes"), baseName, unitW, unitH, texW, texH, rects, uiRect);
            WriteAnimBytes(Path.Combine(outDir, baseName + "_anim.bytes"), unitW, unitH);

            Console.WriteLine(string.Format(
                "[KanimBuilder] Built {0}_kanim ({1}x{2} tiles, ui={3}x{4}px, atlas {5}x{6}, glow={7})",
                baseName, tilesW, tilesH, uiRect.Width, uiRect.Height, texW, texH, glowMode));
        }
        finally
        {
            cleanSprite.Dispose();
        }
    }

    private static Bitmap ExtractAndFitSprite(Bitmap src, int targetW, int targetH)
    {
        int w = src.Width;
        int h = src.Height;
        var rgba = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(rgba))
        {
            g.DrawImage(src, 0, 0, w, h);
        }

        Color[] samples =
        {
            rgba.GetPixel(2, 2),
            rgba.GetPixel(w - 3, 2),
            rgba.GetPixel(2, h - 3),
            rgba.GetPixel(w - 3, h - 3),
            rgba.GetPixel(w / 2, 2),
            rgba.GetPixel(2, h / 2),
            rgba.GetPixel(w - 3, h / 2)
        };

        int bgR = 0, bgG = 0, bgB = 0;
        foreach (var c in samples) { bgR += c.R; bgG += c.G; bgB += c.B; }
        bgR /= samples.Length;
        bgG /= samples.Length;
        bgB /= samples.Length;

        bool isMagentaKey = (bgR > 170 && bgB > 170 && bgG < 110);
        int hardThreshSq = isMagentaKey ? 105 * 105 : 58 * 58;
        int softThreshSq = isMagentaKey ? 155 * 155 : 90 * 90;

        var rect = new Rectangle(0, 0, w, h);
        var bd = rgba.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        byte[] buf = new byte[Math.Abs(bd.Stride) * h];
        System.Runtime.InteropServices.Marshal.Copy(bd.Scan0, buf, 0, buf.Length);
        int stride = bd.Stride;

        var visited = new bool[w * h];
        var isBg = new bool[w * h];
        var q = new Queue<int>(w * 4);

        Action<int, int> trySeed = (sx, sy) =>
        {
            int idx = sy * w + sx;
            if (visited[idx]) return;
            int off = sy * stride + sx * 4;
            int dr = buf[off + 2] - bgR;
            int dg = buf[off + 1] - bgG;
            int db = buf[off + 0] - bgB;
            if (dr * dr + dg * dg + db * db <= softThreshSq)
            {
                visited[idx] = true;
                isBg[idx] = true;
                q.Enqueue(idx);
            }
        };

        for (int x = 0; x < w; x++) { trySeed(x, 0); trySeed(x, h - 1); }
        for (int y = 0; y < h; y++) { trySeed(0, y); trySeed(w - 1, y); }

        int[] dxs = { 1, -1, 0, 0 };
        int[] dys = { 0, 0, 1, -1 };

        while (q.Count > 0)
        {
            int cur = q.Dequeue();
            int cy = cur / w;
            int cx = cur - cy * w;
            for (int d = 0; d < 4; d++)
            {
                int nx = cx + dxs[d];
                int ny = cy + dys[d];
                if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                int nidx = ny * w + nx;
                if (visited[nidx]) continue;

                int off = ny * stride + nx * 4;
                int b = buf[off + 0];
                int g = buf[off + 1];
                int r = buf[off + 2];
                int dr = r - bgR;
                int dg = g - bgG;
                int db = b - bgB;
                int distSq = dr * dr + dg * dg + db * db;

                bool magentaMatch = isMagentaKey && (r > 135 && b > 135 && (r - g) > 45 && (b - g) > 45);
                if (distSq <= hardThreshSq || magentaMatch)
                {
                    visited[nidx] = true;
                    isBg[nidx] = true;
                    q.Enqueue(nidx);
                }
            }
        }

        if (isMagentaKey)
        {
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int idx = y * w + x;
                    if (isBg[idx]) continue;
                    int off = y * stride + x * 4;
                    int b = buf[off + 0];
                    int g = buf[off + 1];
                    int r = buf[off + 2];
                    if (r > 175 && b > 175 && g < 95 && (r - g) > 95 && (b - g) > 95)
                    {
                        isBg[idx] = true;
                    }
                }
            }
        }

        int minX = w, minY = h, maxX = -1, maxY = -1;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int idx = y * w + x;
                int off = y * stride + x * 4;
                if (isBg[idx])
                {
                    buf[off + 0] = 0;
                    buf[off + 1] = 0;
                    buf[off + 2] = 0;
                    buf[off + 3] = 0;
                    continue;
                }

                if (isMagentaKey)
                {
                    int b = buf[off + 0];
                    int g = buf[off + 1];
                    int r = buf[off + 2];
                    if (b > 135 && r > 150 && (b - g) > 35 && (r - g) > 45)
                    {
                        if (r > 215 && b > 175 && g < 130)
                        {
                            buf[off + 3] = 0;
                            buf[off + 0] = buf[off + 1] = buf[off + 2] = 0;
                            continue;
                        }
                        buf[off + 0] = (byte)Math.Min(b, g);
                    }
                }

                bool edge = (x > 0 && isBg[idx - 1]) || (x < w - 1 && isBg[idx + 1]) ||
                            (y > 0 && isBg[idx - w]) || (y < h - 1 && isBg[idx + w]);
                if (edge && isMagentaKey)
                {
                    int b = buf[off + 0];
                    int g = buf[off + 1];
                    int r = buf[off + 2];
                    int dr = r - bgR;
                    int dg = g - bgG;
                    int db = b - bgB;
                    if (dr * dr + dg * dg + db * db < softThreshSq || (r > 120 && b > 120 && g < 90))
                    {
                        buf[off + 3] = 110;
                        int avg = (r + b) / 2;
                        if (r > g + 30 && b > g + 30)
                        {
                            buf[off + 2] = (byte)Math.Min(r, g + 25);
                            buf[off + 0] = (byte)Math.Min(b, g + 25);
                        }
                        else if (avg > 180)
                        {
                            buf[off + 3] = 60;
                        }
                    }
                }

                if (buf[off + 3] > 32)
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }

        System.Runtime.InteropServices.Marshal.Copy(buf, 0, bd.Scan0, buf.Length);
        rgba.UnlockBits(bd);

        if (maxX <= minX || maxY <= minY)
        {
            minX = 0; minY = 0; maxX = w - 1; maxY = h - 1;
        }

        int cropW = maxX - minX + 1;
        int cropH = maxY - minY + 1;

        int marginX = Math.Max(4, targetW / 24);
        int marginTop = Math.Max(4, targetH / 24);
        int marginBottom = 2;
        float availW = targetW - marginX * 2;
        float availH = targetH - marginTop - marginBottom;
        float scale = Math.Min(availW / cropW, availH / cropH);
        int drawW = Math.Max(1, (int)Math.Round(cropW * scale));
        int drawH = Math.Max(1, (int)Math.Round(cropH * scale));
        int drawX = (targetW - drawW) / 2;
        int drawY = targetH - marginBottom - drawH;

        var fitted = new Bitmap(targetW, targetH, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(fitted))
        {
            g.Clear(Color.Transparent);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(rgba, new Rectangle(drawX, drawY, drawW, drawH), new Rectangle(minX, minY, cropW, cropH), GraphicsUnit.Pixel);
        }

        rgba.Dispose();
        return fitted;
    }

    /// <summary>
    /// Creates a crisp miniature UI icon (maxW x maxH pixels, tightly cropped & aspect-ratio preserved)
    /// so ONI's Build Menu PlanBuildingToggle renders it at the exact same clean scale as vanilla Campfire!
    /// </summary>
    private static Bitmap CreateMiniatureUiIcon(Bitmap sprite, int maxW, int maxH)
    {
        int w = sprite.Width;
        int h = sprite.Height;
        int minX = w, minY = h, maxX = -1, maxY = -1;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (sprite.GetPixel(x, y).A > 32)
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }
        if (maxX <= minX || maxY <= minY) { minX = 0; minY = 0; maxX = w - 1; maxY = h - 1; }

        int cw = maxX - minX + 1;
        int ch = maxY - minY + 1;
        float scale = Math.Min((float)maxW / cw, (float)maxH / ch);
        int outW = Math.Max(16, (int)Math.Round(cw * scale));
        int outH = Math.Max(16, (int)Math.Round(ch * scale));

        var icon = new Bitmap(outW, outH, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(icon))
        {
            g.Clear(Color.Transparent);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(sprite, new Rectangle(0, 0, outW, outH), new Rectangle(minX, minY, cw, ch), GraphicsUnit.Pixel);
        }
        return icon;
    }

    private static Bitmap CreateOffFrame(Bitmap src, string glowMode)
    {
        var dst = (Bitmap)src.Clone();
        var rect = new Rectangle(0, 0, dst.Width, dst.Height);
        var bd = dst.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        byte[] buf = new byte[Math.Abs(bd.Stride) * dst.Height];
        System.Runtime.InteropServices.Marshal.Copy(bd.Scan0, buf, 0, buf.Length);

        for (int i = 0; i < buf.Length; i += 4)
        {
            byte a = buf[i + 3];
            if (a == 0) continue;
            float b = buf[i + 0];
            float g = buf[i + 1];
            float r = buf[i + 2];

            if (IsEmissivePixel(r, g, b, glowMode))
            {
                float luma = 0.299f * r + 0.587f * g + 0.114f * b;
                r = luma * 0.36f;
                g = luma * 0.38f;
                b = luma * 0.42f;
            }
            else
            {
                r *= 0.84f;
                g *= 0.86f;
                b *= 0.90f;
            }

            buf[i + 0] = ClampByte(b);
            buf[i + 1] = ClampByte(g);
            buf[i + 2] = ClampByte(r);
        }

        System.Runtime.InteropServices.Marshal.Copy(buf, 0, bd.Scan0, buf.Length);
        dst.UnlockBits(bd);
        return dst;
    }

    /// <summary>
    /// Creates genuinely animated active frames (phase 0..3) with visible dancing flame wave,
    /// rising glowing embers, and pulsing luminous core so running buildings look alive in ONI!
    /// </summary>
    private static Bitmap CreateAnimatedActiveFrame(Bitmap src, string glowMode, int phase)
    {
        int w = src.Width;
        int h = src.Height;
        var dst = (Bitmap)src.Clone();
        var rect = new Rectangle(0, 0, w, h);

        var srcBd = src.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var dstBd = dst.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        int stride = Math.Abs(srcBd.Stride);
        byte[] srcBuf = new byte[stride * h];
        byte[] dstBuf = new byte[stride * h];
        System.Runtime.InteropServices.Marshal.Copy(srcBd.Scan0, srcBuf, 0, srcBuf.Length);
        Buffer.BlockCopy(srcBuf, 0, dstBuf, 0, srcBuf.Length);
        src.UnlockBits(srcBd);

        float phaseRad = (float)(phase * Math.PI * 0.5); // 0, 90, 180, 270 deg
        float globalPulse = 0.5f + 0.5f * (float)Math.Sin(phaseRad); // 0.5 -> 1.0 -> 0.5 -> 0.0

        // Collect emissive bounding box for rising sparks/embers
        int emMinX = w, emMaxX = -1, emMinY = h, emMaxY = -1;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int off = y * stride + x * 4;
                if (srcBuf[off + 3] < 40) continue;

                float b = srcBuf[off + 0];
                float g = srcBuf[off + 1];
                float r = srcBuf[off + 2];

                if (!IsEmissivePixel(r, g, b, glowMode))
                    continue;

                if (x < emMinX) emMinX = x;
                if (x > emMaxX) emMaxX = x;
                if (y < emMinY) emMinY = y;
                if (y > emMaxY) emMaxY = y;

                // Animated flame/energy wave displacement inside emissive zone
                int shiftX = (int)Math.Round(Math.Sin(y * 0.18f + phaseRad) * 2.2f);
                int shiftY = (int)Math.Round(Math.Cos(x * 0.14f - phaseRad) * 1.8f);
                int sx = Math.Max(0, Math.Min(w - 1, x + shiftX));
                int sy = Math.Max(0, Math.Min(h - 1, y + shiftY));
                int soff = sy * stride + sx * 4;

                if (srcBuf[soff + 3] > 80 && IsEmissivePixel(srcBuf[soff + 2], srcBuf[soff + 1], srcBuf[soff + 0], glowMode))
                {
                    r = srcBuf[soff + 2];
                    g = srcBuf[soff + 1];
                    b = srcBuf[soff + 0];
                }

                // Scrolling brightness wave upward through fire / energy core
                float wave = 0.5f + 0.5f * (float)Math.Sin((y * 0.16f) + phaseRad * 2.0f + (x * 0.08f));
                float boost = 0.92f + 0.34f * wave + 0.16f * globalPulse;
                float addGlow = (20f * wave + 16f * globalPulse);

                if (glowMode == "fire")
                {
                    r = r * boost + addGlow * 1.2f;
                    g = g * (0.88f + 0.38f * wave + 0.18f * globalPulse) + addGlow * 0.95f;
                    b = b * 1.05f + addGlow * 0.45f * wave;
                }
                else if (glowMode == "red")
                {
                    r = r * (boost + 0.12f) + addGlow * 1.4f;
                    g = g * (0.95f + 0.25f * wave) + addGlow * 0.5f;
                    b = b * 1.02f + addGlow * 0.2f;
                }
                else if (glowMode == "cyan" || glowMode == "ice")
                {
                    r = r * 1.05f + addGlow * 0.5f * wave;
                    g = g * boost + addGlow * 1.0f;
                    b = b * (boost + 0.10f) + addGlow * 1.3f;
                }
                else if (glowMode == "bio")
                {
                    r = r * 1.04f + addGlow * 0.4f;
                    g = g * (boost + 0.12f) + addGlow * 1.3f;
                    b = b * 1.05f + addGlow * 0.5f * wave;
                }

                dstBuf[off + 0] = ClampByte(b);
                dstBuf[off + 1] = ClampByte(g);
                dstBuf[off + 2] = ClampByte(r);
            }
        }

        System.Runtime.InteropServices.Marshal.Copy(dstBuf, 0, dstBd.Scan0, dstBuf.Length);
        dst.UnlockBits(dstBd);

        // Overlay subtle rising glowing embers / pulse highlights inside the active region
        if (emMaxX > emMinX + 6 && emMaxY > emMinY + 6 && glowMode != "none")
        {
            using (var g = Graphics.FromImage(dst))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Color sparkColor = glowMode == "cyan" || glowMode == "ice"
                    ? Color.FromArgb(220, 180, 245, 255)
                    : (glowMode == "bio"
                        ? Color.FromArgb(210, 160, 255, 140)
                        : Color.FromArgb(230, 255, 240, 150));

                int emW = emMaxX - emMinX;
                int emH = emMaxY - emMinY;
                using (var brush = new SolidBrush(sparkColor))
                {
                    for (int s = 0; s < 5; s++)
                    {
                        float t = ((s * 0.23f) + (phase * 0.25f)) % 1.0f;
                        int px = emMinX + (int)(emW * (0.18f + 0.64f * ((s * 37 % 10) / 10f)));
                        int py = emMaxY - (int)(emH * t);
                        int rad = (s % 2 == 0) ? 3 : 2;
                        // Only draw spark over non-transparent pixels of the building
                        if (px >= rad && px < w - rad && py >= rad && py < h - rad && src.GetPixel(px, py).A > 120)
                        {
                            g.FillEllipse(brush, px - rad, py - rad, rad * 2, rad * 2);
                        }
                    }
                }
            }
        }

        return dst;
    }

    private static bool IsEmissivePixel(float r, float g, float b, string glowMode)
    {
        switch (glowMode)
        {
            case "fire":
                return r > 205 && g > 95 && (r - b) > 85;
            case "red":
                return r > 165 && (r - g) > 45 && (r - b) > 55;
            case "cyan":
            case "ice":
                return b > 160 && g > 140 && (b - r) > 22;
            case "bio":
                return g > 145 && (g - r) > 20 && (g - b) > 20;
            default:
                return false;
        }
    }

    private static byte ClampByte(float v) => (byte)(v < 0f ? 0 : (v > 255f ? 255 : (int)Math.Round(v)));

    private static int NextPow2(int v)
    {
        int p = 1;
        while (p < v) p <<= 1;
        return p;
    }

    private static int SdbmLower(string s)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        uint hash = 0;
        for (int i = 0; i < s.Length; i++)
        {
            char c = char.ToLowerInvariant(s[i]);
            hash = c + (hash << 6) + (hash << 16) - hash;
        }
        return unchecked((int)hash);
    }

    private static void WriteKleiString(BinaryWriter bw, string s)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(s);
        bw.Write(bytes.Length);
        bw.Write(bytes);
    }

    private static void WriteSymbolFrame(BinaryWriter bw, int srcFrameNum, float pivotX, float pivotY, float unitW, float unitH, int texW, int texH, Rectangle r)
    {
        bw.Write(srcFrameNum);
        bw.Write(1); // duration
        bw.Write(0); // imageIdx (_0.png)

        bw.Write(pivotX);
        bw.Write(pivotY);
        bw.Write(unitW);
        bw.Write(unitH);

        bw.Write((float)r.Left / texW);
        bw.Write((float)r.Top / texH);
        bw.Write((float)r.Right / texW);
        bw.Write((float)r.Bottom / texH);
    }

    private static void WriteBuildBytes(string path, string buildName, float unitW, float unitH, int texW, int texH, Rectangle[] rects, Rectangle uiRect)
    {
        int bodyHash = SdbmLower("body");
        int uiHash = SdbmLower("ui");
        int placeHash = SdbmLower("place");

        float pivotX = 0f;
        float pivotY = -unitH * 0.5f;

        using (var fs = File.Create(path))
        using (var bw = new BinaryWriter(fs, Encoding.UTF8))
        {
            bw.Write(Encoding.ASCII.GetBytes("BILD"));
            bw.Write(10); // version 10
            bw.Write(3);  // symbolCount: body, ui, place
            bw.Write(rects.Length + 2); // totalFrameCount
            WriteKleiString(bw, buildName);

            // Symbol #0: "body" (all 6 world-scale frames)
            bw.Write(bodyHash);
            bw.Write(bodyHash);
            bw.Write(0);
            bw.Write(0);
            bw.Write(rects.Length);
            for (int i = 0; i < rects.Length; i++)
            {
                WriteSymbolFrame(bw, i, pivotX, pivotY, unitW, unitH, texW, texH, rects[i]);
            }

            // Symbol #1: "ui" (compact <= 72x64 px build menu icon matching vanilla Campfire!)
            bw.Write(uiHash);
            bw.Write(uiHash);
            bw.Write(0);
            bw.Write(0);
            bw.Write(1);
            WriteSymbolFrame(bw, 0, 0f, -uiRect.Height * 0.5f, uiRect.Width, uiRect.Height, texW, texH, uiRect);

            // Symbol #2: "place" (world-scale building blueprint / placement preview!)
            bw.Write(placeHash);
            bw.Write(placeHash);
            bw.Write(0);
            bw.Write(0);
            bw.Write(1);
            WriteSymbolFrame(bw, 0, pivotX, pivotY, unitW, unitH, texW, texH, rects[0]);

            // HashTable
            bw.Write(3);
            bw.Write(bodyHash); WriteKleiString(bw, "body");
            bw.Write(uiHash); WriteKleiString(bw, "ui");
            bw.Write(placeHash); WriteKleiString(bw, "place");
        }
    }

    private struct AnimSpec
    {
        public string Name;
        public int SymbolHash;
        public float FrameRate;
        public int[] FrameIndices;
    }

    private static void WriteAnimBytes(string path, float unitW, float unitH)
    {
        int rootHash = SdbmLower("root");
        int bodyHash = SdbmLower("body");
        int uiHash = SdbmLower("ui");
        int placeHash = SdbmLower("place");

        var anims = new[]
        {
            new AnimSpec { Name = "ui",           SymbolHash = uiHash,    FrameRate = 30f, FrameIndices = new[] { 0 } },
            new AnimSpec { Name = "place",        SymbolHash = placeHash, FrameRate = 30f, FrameIndices = new[] { 0 } },
            new AnimSpec { Name = "off",          SymbolHash = bodyHash,  FrameRate = 10f, FrameIndices = new[] { 1 } },
            new AnimSpec { Name = "on",           SymbolHash = bodyHash,  FrameRate = 8f,  FrameIndices = new[] { 2, 3, 4, 5 } },
            new AnimSpec { Name = "working_pre",  SymbolHash = bodyHash,  FrameRate = 12f, FrameIndices = new[] { 1, 2 } },
            new AnimSpec { Name = "working_loop", SymbolHash = bodyHash,  FrameRate = 8f,  FrameIndices = new[] { 2, 3, 4, 5 } },
            new AnimSpec { Name = "working_pst",  SymbolHash = bodyHash,  FrameRate = 12f, FrameIndices = new[] { 2, 1 } }
        };

        int totalFrames = 0;
        foreach (var a in anims) totalFrames += a.FrameIndices.Length;

        using (var fs = File.Create(path))
        using (var bw = new BinaryWriter(fs, Encoding.UTF8))
        {
            bw.Write(Encoding.ASCII.GetBytes("ANIM"));
            bw.Write((uint)5); // version 5
            bw.Write(totalFrames);
            bw.Write(totalFrames);
            bw.Write(anims.Length);

            foreach (var a in anims)
            {
                WriteKleiString(bw, a.Name);
                bw.Write(rootHash);
                bw.Write(a.FrameRate);
                bw.Write(a.FrameIndices.Length);

                for (int f = 0; f < a.FrameIndices.Length; f++)
                {
                    bw.Write(0f);
                    bw.Write(-unitH * 0.5f);
                    bw.Write(unitW);
                    bw.Write(unitH);

                    bw.Write(1); // 1 element

                    bw.Write(a.SymbolHash);
                    bw.Write(a.FrameIndices[f]);
                    bw.Write(a.SymbolHash);
                    bw.Write(0); // flags
                    bw.Write(1f); // a
                    bw.Write(1f); // b
                    bw.Write(1f); // g
                    bw.Write(1f); // r
                    bw.Write(1f); // m00
                    bw.Write(0f); // m10
                    bw.Write(0f); // m01
                    bw.Write(1f); // m11
                    bw.Write(0f); // m02
                    bw.Write(0f); // m12
                    bw.Write(0f);
                }
            }

            bw.Write(1); // maxVisSymbolFrames

            bw.Write(4);
            bw.Write(rootHash);  WriteKleiString(bw, "root");
            bw.Write(bodyHash);  WriteKleiString(bw, "body");
            bw.Write(uiHash);    WriteKleiString(bw, "ui");
            bw.Write(placeHash); WriteKleiString(bw, "place");
        }
    }
}
