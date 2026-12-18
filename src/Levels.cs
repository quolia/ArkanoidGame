using System.Windows;

namespace Arkanoid.Game;

/// <summary>Карты уровней: '.' — пусто, '1'..'3' — прочность кубика.</summary>
public static class Levels
{
    public const int Cols = 12;
    const double BrickH = 24, GapX = 6, GapY = 8;

    static readonly string[][] Maps =
    {
        new[]
        {
            "222222222222",
            "111111111111",
            "111111111111",
            "111111111111",
            "111111111111",
        },
        new[]
        {
            ".....11.....",
            "....1221....",
            "...112211...",
            "..11122111..",
            ".1111111111.",
            "111111111111",
        },
        new[]
        {
            "3.3.3..3.3.3",
            ".2.2.22.2.2.",
            "1.1.1..1.1.1",
            "111111111111",
            ".2222222222.",
            "..33333333..",
        },
        new[]
        {
            ".....33.....",
            "....3223....",
            "...322223...",
            "..32211223..",
            "...322223...",
            "....3223....",
            ".....33.....",
        },
        new[]
        {
            "11........11",
            "221......122",
            ".3221..1223.",
            "..33222233..",
            "...111111...",
        },
        new[]
        {
            "333333333333",
            "1..........1",
            "1.22222222.1",
            "1.2......2.1",
            "1.2.1111.2.1",
            "1.22222222.1",
            "111111111111",
        },
    };

    public static List<Brick> Build(int level, double left, double right, double top)
    {
        var map = Maps[(level - 1) % Maps.Length];
        int extraHp = (level - 1) / Maps.Length; // каждый новый круг — крепче
        double x0 = left + 20, width = right - left - 40;
        double bw = (width - GapX * (Cols - 1)) / Cols;

        var list = new List<Brick>();
        for (int r = 0; r < map.Length; r++)
        {
            for (int c = 0; c < Cols; c++)
            {
                char ch = map[r][c];
                if (ch == '.') continue;
                int hp = Math.Min(3, ch - '0' + extraHp);
                list.Add(new Brick
                {
                    Rect = new Rect(x0 + c * (bw + GapX), top + r * (BrickH + GapY), bw, BrickH),
                    Hp = hp,
                    MaxHp = hp,
                    Color = Palette.Rows[(r + level - 1) % Palette.Rows.Length],
                    Delay = r * 0.06 + Math.Abs(c - (Cols - 1) / 2.0) * 0.035,
                });
            }
        }
        return list;
    }
}
