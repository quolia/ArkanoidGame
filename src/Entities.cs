using System.Windows;
using System.Windows.Media;

namespace Arkanoid.Game;

public sealed class Ball
{
    public const double R = 8;
    public double X, Y, Vx, Vy, Speed;
    public bool Stuck;
    public double StuckOffset;
    public readonly List<Point> Trail = new();
}

public sealed class Brick
{
    public Rect Rect;
    public int Hp, MaxHp;
    public Color Color;
    public bool Alive = true;
    public double DeathT;
    public double Flash;
    public double Delay;
    public readonly List<Geometry> Cracks = new();
    public Point Center => new(Rect.X + Rect.Width / 2, Rect.Y + Rect.Height / 2);
}

public enum PowerKind { Expand, Multi, Slow, Life }

public sealed class PowerUp
{
    public double X, Y, T;
    public PowerKind Kind;
}

public sealed class Particle
{
    public double X, Y, Vx, Vy, Life, MaxLife, Size, Gravity;
    public Color Color;
    public bool Spark;
}

public sealed class Ring
{
    public double X, Y, Life, MaxLife, MaxR;
    public Color Color;
}

public sealed class FloatText
{
    public double X, Y, Life, MaxLife, Size;
    public string Text = "";
    public Color Color;
}

public sealed class Star
{
    public double X, Y, Size, Phase, Speed;
}
