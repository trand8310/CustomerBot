using System;
using System.Security.Cryptography;
using SkiaSharp;

namespace CustomerBot.Authentication.Captcha;

public static class CaptchaImage
{
    // Exclude ambiguous 0/O, 1/I/L, S/5, B/8 and Z/2.
    private const string Alphabet = "34679ACDEFGHJKMNPQRTUVWXY";
    private static int Next(int min, int max) => RandomNumberGenerator.GetInt32(min, max);

    public static string NewCode() => RandomNumberGenerator.GetString(Alphabet, 5);

    public static byte[] Render(string code)
    {
        const int width = 300, height = 100;
        using var surface = SKSurface.Create(new SKImageInfo(width, height));
        var canvas = surface.Canvas;
        canvas.Clear(new SKColor(239, 245, 253));
        using var ink = new SKPaint { IsAntialias = true };
        using var face = SKTypeface.FromFamilyName("Arial", SKFontStyle.Bold) ?? SKTypeface.Default;
        using var font = new SKFont(face);
        for (var i = 0; i < code.Length; i++)
        {
            font.Size = Next(61, 73);
            font.SkewX = Next(-17, 18) / 100f;
            font.ScaleX = Next(91, 109) / 100f;
            ink.Color = new SKColor((byte)Next(18, 85), (byte)Next(38, 90), (byte)Next(95, 154));
            canvas.Save();
            canvas.Translate(38 + i * 56 + Next(-3, 4), 50 + Next(-7, 8));
            canvas.RotateDegrees(Next(-21, 22));
            canvas.DrawText(code[i].ToString(), 0, font.Size * 0.35f, SKTextAlign.Center, font, ink);
            canvas.Restore();
        }

        ink.Style = SKPaintStyle.Stroke;
        for (var i = 0; i < 3; i++)
        {
            ink.StrokeWidth = Next(2, 5);
            ink.Color = new SKColor(51, 92, 161, (byte)Next(105, 185));
            using var path = new SKPath();
            path.MoveTo(0, Next(12, 88));
            path.CubicTo(90, Next(-60, 160), 210, Next(-60, 160), width, Next(12, 88));
            canvas.DrawPath(path, ink);
        }
        ink.Style = SKPaintStyle.Fill;
        for (var i = 0; i < 240; i++)
        {
            ink.Color = new SKColor(53, 90, 148, (byte)Next(45, 165));
            canvas.DrawCircle(Next(0, width), Next(0, height), Next(1, 4) * 0.6f, ink);
        }

        // Warp raster columns together so glyph contours and the crossing lines bend naturally.
        using var source = surface.Snapshot();
        using var warped = SKSurface.Create(new SKImageInfo(width, height));
        warped.Canvas.Clear(new SKColor(239, 245, 253));
        var period = Next(15, 29);
        var phase = Next(0, 63) / 10.0;
        for (var x = 0; x < width; x++)
        {
            var dy = (float)(4 * Math.Sin(x / (double)period + phase));
            warped.Canvas.DrawImage(source, new SKRect(x, 0, x + 1, height), new SKRect(x, dy, x + 1, height + dy));
        }
        using var image = warped.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }
}
