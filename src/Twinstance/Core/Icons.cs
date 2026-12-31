using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;

namespace Twinstance.Core;

/// <summary>
/// Makes numbered icons on the user's PC: the icon of the installed Claude with a coloured number badge. No Anthropic
/// artwork is shipped with the app.
/// </summary>
public sealed class Icons
{
    private static readonly int[] Sizes = { 16, 20, 24, 32, 40, 48, 64, 256 };
    private readonly AppEnv env;

    public Icons(AppEnv env)
    {
        this.env = env;
    }

    /// <summary>
    /// Path of the instance's icon file, made if needed. The name holds everything that affects the picture.
    /// </summary>
    public string PathFor(Instance instance)
    {
        var path = System.IO.Path.Combine(
            env.IconDir,
            $"claude-{instance.Number}{instance.Color.Replace("#", "-").ToLowerInvariant()}.ico");
        if (!File.Exists(path))
        {
            Directory.CreateDirectory(env.IconDir);
            using var source = BaseImage();
            File.WriteAllBytes(path, Build(source, instance.IsMain ? "" : instance.Number.ToString(), instance.Color));
        }
        return path;
    }

    private Image BaseImage()
    {
        try
        {
            if (ClaudeInstall.Find(env) is { } claude)
            {
                var logo = System.IO.Path.Combine(
                    System.IO.Path.GetDirectoryName(claude.Exe)!,
                    @"..\assets\Square44x44Logo.targetsize-256_altform-unplated.png");
                if (File.Exists(logo))
                    using (var stream = new MemoryStream(File.ReadAllBytes(logo))) return new Bitmap(stream);
                using var icon = Icon.ExtractAssociatedIcon(claude.Exe);
                if (icon != null) return icon.ToBitmap();
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Log.Write($"Could not read Claude's icon: {e.Message}");
        }
        return Plain();
    }

    internal static Bitmap Plain()
    {
        var plain = new Bitmap(256, 256);
        using var g = Graphics.FromImage(plain);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Rounded(new RectangleF(16, 16, 224, 224), 48);
        using var brush = new SolidBrush(ColorTranslator.FromHtml("#64748B"));
        g.FillPath(brush, path);
        return plain;
    }

    internal static GraphicsPath Rounded(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        var d = radius * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    /// <summary>A Windows icon file with every size as PNG, which Windows 10 and 11 read at all sizes.</summary>
    internal static byte[] Build(Image source, string badge, string color)
    {
        var pictures = new List<byte[]>();
        foreach (var size in Sizes)
        {
            using var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                g.DrawImage(source, 0, 0, size, size);
                if (badge.Length > 0) DrawBadge(g, size, badge, color);
            }
            using var stream = new MemoryStream();
            bitmap.Save(stream, ImageFormat.Png);
            pictures.Add(stream.ToArray());
        }
        using var file = new MemoryStream();
        using var w = new BinaryWriter(file);
        w.Write((ushort)0);
        w.Write((ushort)1);
        w.Write((ushort)pictures.Count);
        var offset = 6 + 16 * pictures.Count;
        for (var i = 0; i < pictures.Count; i++)
        {
            var edge = (byte)(Sizes[i] >= 256 ? 0 : Sizes[i]);
            w.Write(edge);
            w.Write(edge);
            w.Write((ushort)0);
            w.Write((ushort)1);
            w.Write((ushort)32);
            w.Write(pictures[i].Length);
            w.Write(offset);
            offset += pictures[i].Length;
        }
        foreach (var p in pictures) w.Write(p);
        w.Flush();
        return file.ToArray();
    }

    private static void DrawBadge(Graphics g, int size, string text, string color)
    {
        var d = (float)Math.Round(size * (size <= 24 ? 0.74 : 0.62));
        var at = size - d;
        var ring = (float)Math.Max(1, Math.Round(size * 0.05));
        using var fill = new SolidBrush(ColorTranslator.FromHtml(color.Length > 0 ? color : "#475569"));
        g.FillEllipse(Brushes.White, at, at, d, d);
        g.FillEllipse(fill, at + ring, at + ring, d - 2 * ring, d - 2 * ring);
        using var font = new Font("Segoe UI", d * (text.Length > 1 ? 0.5f : 0.68f), FontStyle.Bold, GraphicsUnit.Pixel);
        using var format = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center
        };
        g.DrawString(text, font, Brushes.White, new RectangleF(at, at + d * 0.03f, d, d), format);
    }
}
