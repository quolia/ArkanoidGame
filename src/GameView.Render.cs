using System.Globalization;
using System.Windows;
using System.Windows.Media;
using static Arkanoid.Game.Palette;

namespace Arkanoid.Game;

/// <summary>Отрисовка в стиле synthwave: закат, неоновая сетка, светящиеся кубики и частицы.</summary>
public sealed partial class GameView
{
    const double HorizonY = 560;

    static readonly Color CyanC = FromHex("#22E4FF");
    static readonly Color PinkC = FromHex("#FF2E88");
    static readonly Color GoldC = FromHex("#FFC531");
    static readonly Color GridC = FromHex("#FF3DD4");

    Drawing _background = null!;
    Geometry _wallGeometry = null!;
    readonly RectangleGeometry _clip = new(new Rect(0, 0, W, H));
    readonly List<Star> _stars = new();
    readonly Brush[] _trailBrushes = new Brush[12];
    Typeface _font = null!;
    double _ppd = 1;

    Brush _ballGlow = null!, _ballCore = null!, _paddleBody = null!, _paddleGlow = null!, _thruster = null!;
    Brush _hudBg = null!, _dim = null!, _titleFill = null!, _white = null!, _label = null!;
    Pen _paddleEdge = null!, _wallGlow = null!, _wallCore = null!, _armorPen = null!, _crackPen = null!, _capsuleEdge = null!;

    void InitGraphics()
    {
        _clip.Freeze();
        _font = new Typeface(new FontFamily("Bahnschrift, Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

        _ballGlow = Radial((WithAlpha(Colors.White, 0.55), 0), (WithAlpha(CyanC, 0.25), 0.35), (WithAlpha(CyanC, 0), 1));
        var core = new RadialGradientBrush { GradientOrigin = new Point(0.35, 0.3) };
        core.GradientStops.Add(new GradientStop(Colors.White, 0));
        core.GradientStops.Add(new GradientStop(FromHex("#CFFAFF"), 0.45));
        core.GradientStops.Add(new GradientStop(FromHex("#2BC8FF"), 1));
        core.Freeze();
        _ballCore = core;
        for (int i = 0; i < _trailBrushes.Length; i++)
            _trailBrushes[i] = Solid(WithAlpha(FromHex("#8FF3FF"), (i + 1.0) / _trailBrushes.Length * 0.4));

        _paddleBody = Horizontal((PinkC, 0), (FromHex("#B44CFF"), 0.25), (CyanC, 0.5), (FromHex("#B44CFF"), 0.75), (PinkC, 1));
        _paddleGlow = Radial((WithAlpha(CyanC, 0.35), 0), (WithAlpha(FromHex("#B44CFF"), 0.12), 0.6), (WithAlpha(CyanC, 0), 1));
        _paddleEdge = Pen(WithAlpha(Colors.White, 0.7), 1.2);
        _thruster = Radial((Colors.White, 0), (WithAlpha(CyanC, 0.9), 0.5), (WithAlpha(CyanC, 0), 1));

        _wallGlow = Pen(WithAlpha(CyanC, 0.12), 9, true);
        _wallCore = Pen(WithAlpha(CyanC, 0.75), 2, true);
        _armorPen = Pen(WithAlpha(Colors.White, 0.45), 1.3);
        _crackPen = Pen(WithAlpha(FromHex("#120420"), 0.75), 1.6, true);
        _capsuleEdge = Pen(WithAlpha(Colors.White, 0.8), 1.2);

        _hudBg = Vertical((WithAlpha(FromHex("#05010F"), 0.85), 0), (WithAlpha(FromHex("#05010F"), 0.25), 1));
        _dim = Solid(WithAlpha(FromHex("#05010F"), 0.6));
        _titleFill = Vertical((FromHex("#FFF3A0"), 0), (FromHex("#FFB13D"), 0.45), (PinkC, 1));
        _white = Solid(Colors.White);
        _label = Solid(WithAlpha(FromHex("#C9B8FF"), 0.75));

        var wall = new StreamGeometry();
        using (var ctx = wall.Open())
        {
            ctx.BeginFigure(new Point(Left, H), false, false);
            ctx.LineTo(new Point(Left, Top), true, true);
            ctx.LineTo(new Point(Right, Top), true, true);
            ctx.LineTo(new Point(Right, H), true, true);
        }
        wall.Freeze();
        _wallGeometry = wall;

        var rnd = new Random(42);
        for (int i = 0; i < 150; i++)
        {
            _stars.Add(new Star
            {
                X = rnd.NextDouble() * W,
                Y = Top + rnd.NextDouble() * (HorizonY - Top - 90),
                Size = 0.5 + Math.Pow(rnd.NextDouble(), 3) * 1.8,
                Phase = rnd.NextDouble() * Math.PI * 2,
                Speed = 0.8 + rnd.NextDouble() * 2.5,
            });
        }

        _background = BuildBackground();
    }

    static Drawing BuildBackground()
    {
        var group = new DrawingGroup();
        using (var dc = group.Open())
        {
            // небо
            dc.DrawRectangle(Vertical(
                (FromHex("#05010F"), 0), (FromHex("#140634"), 0.42),
                (FromHex("#3B0D5E"), HorizonY / H), (FromHex("#05010F"), 1)), null, new Rect(0, 0, W, H));

            // туманности
            Blob(dc, 190, 190, 280, FromHex("#7B1FA2"), 0.22);
            Blob(dc, 790, 250, 320, FromHex("#283593"), 0.35);
            Blob(dc, 520, 100, 220, FromHex("#C2185B"), 0.14);

            // свечение солнца
            Blob(dc, W / 2, HorizonY - 30, 380, FromHex("#FF3D9A"), 0.35);

            // полосатое солнце
            double sunR = 165, sunCy = HorizonY - 25;
            Geometry sun = new EllipseGeometry(new Point(W / 2, sunCy), sunR, sunR);
            var stripes = new GeometryGroup();
            for (int i = 0; i < 8; i++)
            {
                double y = sunCy - 30 + i * 15;
                stripes.Children.Add(new RectangleGeometry(new Rect(W / 2 - sunR, y, sunR * 2, 2 + i * 1.6)));
            }
            sun = new CombinedGeometry(GeometryCombineMode.Exclude, sun, stripes);
            dc.PushOpacity(0.85);
            dc.DrawGeometry(Vertical((FromHex("#FFE066"), 0), (FromHex("#FF7A3D"), 0.5), (FromHex("#FF2E88"), 0.85)), null, sun);
            dc.Pop();

            // горы
            var rnd = new Random(7);
            var pts = new List<Point>();
            double prev = 30;
            for (double x = -20; x <= W + 40; x += 32)
            {
                double edge = 0.25 + 0.75 * Math.Min(1, Math.Abs(x - W / 2) / (W / 2));
                prev = prev * 0.5 + (15 + rnd.NextDouble() * 70) * 0.5;
                pts.Add(new Point(x, HorizonY - prev * edge));
            }
            var mountains = new StreamGeometry();
            using (var ctx = mountains.Open())
            {
                ctx.BeginFigure(new Point(-20, HorizonY), true, true);
                ctx.PolyLineTo(pts, true, true);
                ctx.LineTo(new Point(W + 40, HorizonY), true, true);
            }
            dc.DrawGeometry(Vertical((FromHex("#2A0B4A"), 0), (FromHex("#12042A"), 1)),
                Pen(WithAlpha(FromHex("#FF4FD8"), 0.55), 1.4, true), mountains);

            // земля
            dc.DrawRectangle(Vertical((FromHex("#1A0538"), 0), (FromHex("#05010F"), 1)), null,
                new Rect(0, HorizonY, W, H - HorizonY));

            // перспективная сетка (вертикальные линии)
            var gridPen = Pen(WithAlpha(GridC, 0.32), 1.2);
            for (int i = -18; i <= 18; i++)
                dc.DrawLine(gridPen, new Point(W / 2 + i * 24, HorizonY), new Point(W / 2 + i * 150, H));

            // линия горизонта
            dc.DrawRectangle(Vertical((WithAlpha(FromHex("#FF6AE6"), 0), 0), (WithAlpha(FromHex("#FF6AE6"), 0.4), 0.5),
                (WithAlpha(FromHex("#FF6AE6"), 0), 1)), null, new Rect(0, HorizonY - 10, W, 20));
            dc.DrawLine(Pen(FromHex("#FF8AEE"), 1.6), new Point(0, HorizonY), new Point(W, HorizonY));
        }
        group.Freeze();
        return group;
    }

    static void Blob(DrawingContext dc, double x, double y, double r, Color c, double a) =>
        dc.DrawEllipse(Radial((WithAlpha(c, a), 0), (WithAlpha(c, a * 0.4), 0.5), (WithAlpha(c, 0), 1)), null, new Point(x, y), r, r);

    // ───────────────────────────── кадр ─────────────────────────────

    protected override void OnRender(DrawingContext dc)
    {
        _ppd = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        dc.PushClip(_clip);

        dc.DrawDrawing(_background);
        DrawStars(dc);
        DrawGridScroll(dc);

        double sx = 0, sy = 0;
        if (_shake > 0.2)
        {
            sx = (_rng.NextDouble() * 2 - 1) * _shake;
            sy = (_rng.NextDouble() * 2 - 1) * _shake;
        }
        dc.PushTransform(new TranslateTransform(sx, sy));
        dc.DrawGeometry(null, _wallGlow, _wallGeometry);
        dc.DrawGeometry(null, _wallCore, _wallGeometry);
        DrawBricks(dc);
        DrawRings(dc);
        DrawPowerUps(dc);
        DrawPaddle(dc);
        DrawBalls(dc);
        DrawParticles(dc);
        DrawFloatTexts(dc);
        dc.Pop();

        DrawHud(dc);
        DrawOverlay(dc);
        dc.Pop();
    }

    void DrawStars(DrawingContext dc)
    {
        foreach (var s in _stars)
        {
            double a = 0.25 + 0.75 * (0.5 + 0.5 * Math.Sin(_time * s.Speed + s.Phase));
            var b = new SolidColorBrush(WithAlpha(Colors.White, a * 0.9));
            dc.DrawEllipse(b, null, new Point(s.X, s.Y), s.Size, s.Size);
            if (s.Size > 1.5)
            {
                var glow = new SolidColorBrush(WithAlpha(FromHex("#B9A6FF"), a * 0.15));
                dc.DrawEllipse(glow, null, new Point(s.X, s.Y), s.Size * 3.5, s.Size * 3.5);
            }
        }
    }

    void DrawGridScroll(DrawingContext dc)
    {
        double phase = _time * 0.5 % 1;
        const int n = 10;
        for (int k = 0; k < n; k++)
        {
            double p = (k + phase) / n;
            double y = HorizonY + (H - HorizonY) * p * p;
            var pen = new Pen(new SolidColorBrush(WithAlpha(GridC, 0.08 + 0.4 * p)), 0.8 + 1.2 * p);
            dc.DrawLine(pen, new Point(0, y), new Point(W, y));
        }
    }

    void DrawBricks(DrawingContext dc)
    {
        foreach (var br in _bricks)
        {
            double appear = EaseOutCubic(Math.Clamp((_levelTime - br.Delay) / 0.45, 0, 1));
            if (appear <= 0) continue;

            double death = br.Alive ? 0 : br.DeathT / BrickDeathTime;
            if (death >= 1) continue;

            var r = br.Rect;
            r.Offset(0, -(1 - appear) * 50);
            double opacity = appear * (1 - death);
            int pushes = 0;
            if (opacity < 1) { dc.PushOpacity(opacity); pushes++; }
            if (death > 0)
            {
                double s = 1 + 0.35 * death;
                dc.PushTransform(new ScaleTransform(s, s, r.X + r.Width / 2, r.Y + r.Height / 2));
                pushes++;
            }

            var st = Brick(br.Color);
            dc.DrawRoundedRectangle(st.Glow1, null, Rect.Inflate(r, 7, 7), 10, 10);
            dc.DrawRoundedRectangle(st.Glow2, null, Rect.Inflate(r, 3, 3), 7, 7);
            dc.DrawRoundedRectangle(st.Body, st.Edge, r, 5, 5);
            dc.DrawRoundedRectangle(Gloss, null, new Rect(r.X + 3, r.Y + 2, r.Width - 6, r.Height * 0.42), 3, 3);

            for (int k = 1; k < br.Hp; k++)
                dc.DrawRoundedRectangle(null, _armorPen, Rect.Inflate(r, -3.5 * k, -3.5 * k), 3, 3);

            if (br.Cracks.Count > 0)
            {
                dc.PushTransform(new TranslateTransform(0, r.Y - br.Rect.Y));
                foreach (var c in br.Cracks) dc.DrawGeometry(null, _crackPen, c);
                dc.Pop();
            }

            if (br.Flash > 0)
                dc.DrawRoundedRectangle(new SolidColorBrush(WithAlpha(Colors.White, br.Flash * 0.8)), null, r, 5, 5);

            for (int i = 0; i < pushes; i++) dc.Pop();
        }
    }

    void DrawPaddle(DrawingContext dc)
    {
        if (_state == State.GameOver) return;
        var r = PaddleRect;
        double cy = PaddleY;

        dc.DrawEllipse(_paddleGlow, null, new Point(_paddleX, cy + 4), _paddleW * 0.85, 36);

        // мигание перед окончанием бонуса
        bool blinkOff = _expandTimer is > 0 and < 2 && (int)(_time * 8) % 2 == 0;
        dc.PushOpacity(blinkOff ? 0.6 : 1);
        dc.DrawRoundedRectangle(_paddleBody, _paddleEdge, r, 8, 8);
        dc.DrawRoundedRectangle(Gloss, null, new Rect(r.X + 6, r.Y + 2, r.Width - 12, r.Height * 0.45), 4, 4);

        double pulse = 0.5 + 0.5 * Math.Sin(_time * 6);
        dc.DrawRoundedRectangle(new SolidColorBrush(WithAlpha(Colors.White, 0.35 + 0.3 * pulse)), null,
            new Rect(r.X + 16, cy + 1, r.Width - 32, 2.5), 1.2, 1.2);

        double tr = 5 + pulse * 2;
        dc.DrawEllipse(_thruster, null, new Point(r.Left + 8, cy), tr, tr);
        dc.DrawEllipse(_thruster, null, new Point(r.Right - 8, cy), tr, tr);

        if (_paddleFlash > 0)
            dc.DrawRoundedRectangle(new SolidColorBrush(WithAlpha(Colors.White, _paddleFlash * 0.6)), null, r, 8, 8);
        dc.Pop();
    }

    void DrawBalls(DrawingContext dc)
    {
        foreach (var b in _balls)
        {
            int n = b.Trail.Count;
            for (int i = 0; i < n; i++)
            {
                double t = (i + 1.0) / n;
                int bi = Math.Min(_trailBrushes.Length - 1, (int)(t * (_trailBrushes.Length - 1)));
                double rr = Ball.R * (0.3 + 0.65 * t);
                dc.DrawEllipse(_trailBrushes[bi], null, b.Trail[i], rr, rr);
            }
            var c = new Point(b.X, b.Y);
            dc.DrawEllipse(_ballGlow, null, c, Ball.R * 3.4, Ball.R * 3.4);
            dc.DrawEllipse(_ballCore, null, c, Ball.R, Ball.R);
        }
    }

    void DrawPowerUps(DrawingContext dc)
    {
        foreach (var p in _powerUps)
            DrawCapsule(dc, p.Kind, p.X + Math.Sin(p.T * 5) * 2, p.Y, 0.5 + 0.5 * Math.Sin(p.T * 8));
    }

    void DrawCapsule(DrawingContext dc, PowerKind kind, double x, double y, double pulse)
    {
        var st = Brick(PowerColor(kind));
        var r = new Rect(x - 24, y - 10, 48, 20);
        dc.DrawRoundedRectangle(st.Glow1, null, Rect.Inflate(r, 8 + pulse * 4, 8 + pulse * 4), 18, 18);
        dc.DrawRoundedRectangle(st.Glow2, null, Rect.Inflate(r, 4, 4), 14, 14);
        dc.DrawRoundedRectangle(st.Body, _capsuleEdge, r, 10, 10);
        dc.DrawRoundedRectangle(Gloss, null, new Rect(r.X + 6, r.Y + 2, r.Width - 12, r.Height * 0.42), 5, 5);
        var ft = Text(PowerLabel(kind), 14, _white);
        dc.DrawText(ft, new Point(x - ft.Width / 2, y - ft.Height / 2));
    }

    void DrawParticles(DrawingContext dc)
    {
        foreach (var p in _particles)
        {
            double a = p.Life / p.MaxLife;
            var brush = new SolidColorBrush(WithAlpha(p.Color, a));
            if (p.Spark)
            {
                var pen = new Pen(brush, p.Size) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                dc.DrawLine(pen, new Point(p.X, p.Y), new Point(p.X - p.Vx * 0.035, p.Y - p.Vy * 0.035));
            }
            else
            {
                double s = p.Size * (0.5 + 0.5 * a);
                dc.DrawRoundedRectangle(brush, null, new Rect(p.X - s / 2, p.Y - s / 2, s, s), 1, 1);
            }
        }
    }

    void DrawRings(DrawingContext dc)
    {
        foreach (var r in _rings)
        {
            double t = 1 - r.Life / r.MaxLife;
            double rad = 4 + (r.MaxR - 4) * EaseOutCubic(t);
            var pen = new Pen(new SolidColorBrush(WithAlpha(r.Color, (1 - t) * 0.9)), 3.5 * (1 - t) + 0.5);
            dc.DrawEllipse(null, pen, new Point(r.X, r.Y), rad, rad);
        }
    }

    void DrawFloatTexts(DrawingContext dc)
    {
        foreach (var t in _texts)
        {
            double a = Math.Min(1, t.Life / t.MaxLife * 1.6);
            var shadow = Text(t.Text, t.Size, new SolidColorBrush(WithAlpha(FromHex("#05010F"), a * 0.7)));
            var ft = Text(t.Text, t.Size, new SolidColorBrush(WithAlpha(t.Color, a)));
            var o = new Point(t.X - ft.Width / 2, t.Y - ft.Height / 2);
            dc.DrawText(shadow, new Point(o.X + 1.5, o.Y + 1.5));
            dc.DrawText(ft, o);
        }
    }

    // ───────────────────────────── HUD и экраны ─────────────────────────────

    void DrawHud(DrawingContext dc)
    {
        dc.DrawRectangle(_hudBg, null, new Rect(0, 0, W, Top - 2));

        dc.DrawText(Text("СЧЁТ", 12, _label), new Point(26, 10));
        dc.DrawText(Text(_score.ToString("D6"), 26, _white), new Point(24, 24));

        dc.DrawText(Text("РЕКОРД", 12, _label), new Point(190, 10));
        dc.DrawText(Text(_highScore.ToString("D6"), 26, Solid(GoldC)), new Point(188, 24));

        GlowText(dc, $"УРОВЕНЬ {_level}", 24, CyanC, _white, W / 2, 34, 0.7);
        if (_sound.Muted)
            CenterText(dc, "звук выкл · M", 12, _label, W / 2, 56);

        var livesLabel = Text("ЖИЗНИ", 12, _label);
        dc.DrawText(livesLabel, new Point(W - 26 - livesLabel.Width, 10));
        for (int i = 0; i < _lives; i++)
        {
            var c = new Point(W - 34 - i * 24, 42);
            dc.DrawEllipse(_ballGlow, null, c, 16, 16);
            dc.DrawEllipse(_ballCore, null, c, 7, 7);
        }
    }

    void DrawOverlay(DrawingContext dc)
    {
        double pulse = 0.5 + 0.5 * Math.Sin(_time * 4);
        var hint = new SolidColorBrush(WithAlpha(Colors.White, 0.45 + 0.55 * pulse));

        switch (_state)
        {
            case State.Title:
            {
                dc.DrawRectangle(_dim, null, new Rect(0, 0, W, H));
                double bob = Math.Sin(_time * 1.6) * 4;
                GlowText(dc, "NEON", 96, PinkC, _titleFill, W / 2, 190 + bob);
                GlowText(dc, "BREAKER", 96, PinkC, _titleFill, W / 2, 282 + bob);
                CenterText(dc, "синтвейв-арканоид", 20, _label, W / 2, 352);

                CenterText(dc, "Мышь  /  ← →  /  A D  —  движение платформы", 18, _white, W / 2, 410);
                CenterText(dc, "Пробел  /  клик  —  запуск      P  /  Esc  —  пауза      M  —  звук", 18, _white, W / 2, 440);

                string[] names = { "Шире", "Мульти-шар", "Замедление", "Жизнь" };
                for (int i = 0; i < 4; i++)
                {
                    double x = W / 2 + (i - 1.5) * 170;
                    DrawCapsule(dc, (PowerKind)i, x, 510, 0.5 + 0.5 * Math.Sin(_time * 3 + i));
                    CenterText(dc, names[i], 15, _label, x, 542);
                }

                CenterText(dc, "НАЖМИТЕ ПРОБЕЛ, ЧТОБЫ НАЧАТЬ", 24, hint, W / 2, 620);
                break;
            }
            case State.Ready:
                if (_levelTime < 2.2)
                {
                    double a = Math.Clamp(Math.Min(_levelTime * 3, (2.2 - _levelTime) * 2), 0, 1);
                    dc.PushOpacity(a);
                    GlowText(dc, $"УРОВЕНЬ {_level}", 64, CyanC, _white, W / 2, 420);
                    dc.Pop();
                }
                CenterText(dc, "ПРОБЕЛ или КЛИК — запуск", 18, hint, W / 2, PaddleY - 70);
                break;

            case State.Paused:
                dc.DrawRectangle(_dim, null, new Rect(0, 0, W, H));
                GlowText(dc, "ПАУЗА", 80, CyanC, _white, W / 2, 330);
                CenterText(dc, "Пробел / P — продолжить", 20, hint, W / 2, 410);
                break;

            case State.LevelClear:
            {
                double s = 0.6 + 0.4 * EaseOutBack(Math.Min(1, _stateTime * 2.5));
                dc.PushTransform(new ScaleTransform(s, s, W / 2, 360));
                GlowText(dc, "УРОВЕНЬ ПРОЙДЕН!", 62, GoldC, _titleFill, W / 2, 340);
                CenterText(dc, $"бонус  +{_levelBonus}", 26, Solid(GoldC), W / 2, 410);
                dc.Pop();
                break;
            }
            case State.GameOver:
            {
                dc.DrawRectangle(_dim, null, new Rect(0, 0, W, H));
                double s = 0.7 + 0.3 * EaseOutBack(Math.Min(1, _stateTime * 2));
                dc.PushTransform(new ScaleTransform(s, s, W / 2, 300));
                GlowText(dc, "ИГРА ОКОНЧЕНА", 76, PinkC, _titleFill, W / 2, 280);
                dc.Pop();
                CenterText(dc, $"Счёт: {_score}", 30, _white, W / 2, 370);
                if (_newRecord)
                {
                    var gold = new SolidColorBrush(WithAlpha(GoldC, 0.6 + 0.4 * pulse));
                    CenterText(dc, "★ НОВЫЙ РЕКОРД! ★", 26, gold, W / 2, 415);
                }
                if (_stateTime > 0.8)
                    CenterText(dc, "Пробел — в главное меню", 20, hint, W / 2, 490);
                break;
            }
        }
    }

    // ───────────────────────────── утилиты ─────────────────────────────

    FormattedText Text(string s, double size, Brush brush) =>
        new(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, _font, size, brush, _ppd);

    void CenterText(DrawingContext dc, string s, double size, Brush brush, double cx, double cy)
    {
        var ft = Text(s, size, brush);
        dc.DrawText(ft, new Point(cx - ft.Width / 2, cy - ft.Height / 2));
    }

    void GlowText(DrawingContext dc, string s, double size, Color glow, Brush fill, double cx, double cy, double intensity = 1)
    {
        var ft = Text(s, size, fill);
        var geo = ft.BuildGeometry(new Point(cx - ft.Width / 2, cy - ft.Height / 2));
        var outer = new Pen(new SolidColorBrush(WithAlpha(glow, 0.16 * intensity)), size * 0.28) { LineJoin = PenLineJoin.Round };
        var inner = new Pen(new SolidColorBrush(WithAlpha(glow, 0.35 * intensity)), size * 0.11) { LineJoin = PenLineJoin.Round };
        dc.DrawGeometry(null, outer, geo);
        dc.DrawGeometry(null, inner, geo);
        dc.DrawGeometry(fill, null, geo);
    }

    static double EaseOutCubic(double t) => 1 - Math.Pow(1 - t, 3);

    static double EaseOutBack(double t)
    {
        const double c1 = 1.70158, c3 = c1 + 1;
        return 1 + c3 * Math.Pow(t - 1, 3) + c1 * Math.Pow(t - 1, 2);
    }
}
