using System.Windows;
using System.Windows.Media;

namespace Arkanoid.Game;

/// <summary>Цвета и кэш замороженных кистей.</summary>
public static class Palette
{
    public static readonly Color[] Rows =
    {
        FromHex("#FF2E88"), // неоновый розовый
        FromHex("#FF6A3D"), // оранжевый
        FromHex("#FFC531"), // жёлтый
        FromHex("#3DFF8B"), // зелёный
        FromHex("#22E4FF"), // циан
        FromHex("#4D7CFF"), // синий
        FromHex("#B44CFF"), // фиолетовый
    };

    public static readonly Brush Gloss = MakeGloss();

    static readonly Dictionary<Color, BrickStyle> Styles = new();

    public static Color FromHex(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    public static Color Lerp(Color a, Color b, double t) => Color.FromArgb(
        B(a.A + (b.A - a.A) * t), B(a.R + (b.R - a.R) * t),
        B(a.G + (b.G - a.G) * t), B(a.B + (b.B - a.B) * t));

    public static Color Lighten(Color c, double t) => Lerp(c, Colors.White, t);
    public static Color Darken(Color c, double t) => Lerp(c, Colors.Black, t);
    public static Color WithAlpha(Color c, double a) => Color.FromArgb(B(a * 255), c.R, c.G, c.B);

    public static SolidColorBrush Solid(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    public static Pen Pen(Color c, double thickness, bool round = false)
    {
        var p = new Pen(Solid(c), thickness);
        if (round)
        {
            p.StartLineCap = p.EndLineCap = PenLineCap.Round;
            p.LineJoin = PenLineJoin.Round;
        }
        p.Freeze();
        return p;
    }

    public static LinearGradientBrush Vertical(params (Color c, double o)[] stops) =>
        Gradient(new Point(0, 0), new Point(0, 1), stops);

    public static LinearGradientBrush Horizontal(params (Color c, double o)[] stops) =>
        Gradient(new Point(0, 0), new Point(1, 0), stops);

    static LinearGradientBrush Gradient(Point a, Point b, (Color c, double o)[] stops)
    {
        var g = new LinearGradientBrush { StartPoint = a, EndPoint = b };
        foreach (var (c, o) in stops) g.GradientStops.Add(new GradientStop(c, o));
        g.Freeze();
        return g;
    }

    public static RadialGradientBrush Radial(params (Color c, double o)[] stops)
    {
        var g = new RadialGradientBrush();
        foreach (var (c, o) in stops) g.GradientStops.Add(new GradientStop(c, o));
        g.Freeze();
        return g;
    }

    public static BrickStyle Brick(Color c)
    {
        if (Styles.TryGetValue(c, out var s)) return s;
        s = new BrickStyle(
            Solid(WithAlpha(c, 0.10)),
            Solid(WithAlpha(c, 0.22)),
            Vertical((Lighten(c, 0.35), 0), (c, 0.45), (Darken(c, 0.45), 1)),
            Pen(Lighten(c, 0.55), 1.2));
        Styles[c] = s;
        return s;
    }

    static Brush MakeGloss() => Vertical(
        (WithAlpha(Colors.White, 0.60), 0),
        (WithAlpha(Colors.White, 0.05), 1));

    static byte B(double v) => (byte)Math.Clamp(Math.Round(v), 0, 255);
}

public sealed record BrickStyle(Brush Glow1, Brush Glow2, Brush Body, Pen Edge);
