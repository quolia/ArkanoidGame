using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Arkanoid.Game;

/// <summary>Игровое поле: цикл, ввод, физика и состояние игры. Отрисовка — в GameView.Render.cs.</summary>
public sealed partial class GameView : FrameworkElement
{
    public const double W = 960, H = 720;
    const double Left = 14, Right = W - 14, Top = 66;
    const double PaddleY = H - 52, PaddleH = 16;
    const double PaddleBaseW = 120, PaddleWideW = 190;
    const double MaxBallSpeed = 780;
    const double BrickDeathTime = 0.22;
    const int MaxLives = 6, MaxBalls = 8;

    enum State { Title, Ready, Playing, Paused, LevelClear, GameOver }

    State _state = State.Title;
    State _pausedFrom;

    readonly List<Ball> _balls = new();
    List<Brick> _bricks = new();
    readonly List<PowerUp> _powerUps = new();
    readonly List<Particle> _particles = new();
    readonly List<Ring> _rings = new();
    readonly List<FloatText> _texts = new();
    readonly Random _rng = new();
    readonly SoundEngine _sound = new();

    double _paddleX = W / 2, _paddleW = PaddleBaseW, _paddleTargetW = PaddleBaseW;
    double _expandTimer, _paddleFlash;
    double _mouseX = W / 2;
    bool _useMouse;

    int _score, _highScore, _lives, _level = 1, _combo, _levelBonus;
    bool _newRecord;
    double _time, _stateTime, _levelTime, _shake, _fireworkTimer;

    TimeSpan _lastFrame;
    Window? _window;

    double BaseSpeed => Math.Min(600, 400 + 25 * (_level - 1));
    Rect PaddleRect => new(_paddleX - _paddleW / 2, PaddleY - PaddleH / 2, _paddleW, PaddleH);

    public GameView()
    {
        Width = W;
        Height = H;
        Focusable = true;
        ClipToBounds = true;
        _highScore = LoadHighScore();
        InitGraphics();
        LoadLevel(1);
        SetState(State.Title);
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    // ───────────────────────────── цикл и ввод ─────────────────────────────

    void OnLoaded(object sender, RoutedEventArgs e)
    {
        CompositionTarget.Rendering += OnFrame;
        _window = Window.GetWindow(this);
        if (_window != null)
        {
            _window.KeyDown += OnWindowKeyDown;
            _window.Deactivated += OnDeactivated;
        }
        Focus();
    }

    void OnUnloaded(object sender, RoutedEventArgs e)
    {
        CompositionTarget.Rendering -= OnFrame;
        if (_window != null)
        {
            _window.KeyDown -= OnWindowKeyDown;
            _window.Deactivated -= OnDeactivated;
        }
        _sound.Dispose();
    }

    void OnFrame(object? sender, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime;
        if (now == _lastFrame) return;
        double dt = _lastFrame == TimeSpan.Zero ? 0 : (now - _lastFrame).TotalSeconds;
        _lastFrame = now;
        Update(Math.Min(dt, 1 / 30.0));
        InvalidateVisual();
    }

    void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Space:
            case Key.Enter:
                PrimaryAction();
                e.Handled = true;
                break;
            case Key.P:
            case Key.Escape:
                TogglePause();
                e.Handled = true;
                break;
            case Key.M:
                _sound.Muted = !_sound.Muted;
                _sound.Play(Sfx.Pause);
                e.Handled = true;
                break;
        }
    }

    void OnDeactivated(object? sender, EventArgs e)
    {
        if (_state is State.Playing or State.Ready) TogglePause();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        _mouseX = e.GetPosition(this).X;
        _useMouse = true;
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        Focus();
        if (e.ChangedButton == MouseButton.Left) PrimaryAction();
        else if (e.ChangedButton == MouseButton.Right) TogglePause();
    }

    void PrimaryAction()
    {
        switch (_state)
        {
            case State.Title: StartNewGame(); break;
            case State.Ready: Launch(); break;
            case State.Paused: SetState(_pausedFrom); break;
            case State.GameOver when _stateTime > 0.8: SetState(State.Title); break;
        }
    }

    void TogglePause()
    {
        if (_state is State.Playing or State.Ready)
        {
            _pausedFrom = _state;
            SetState(State.Paused);
            _sound.Play(Sfx.Pause, 0.8, 0.8);
        }
        else if (_state == State.Paused)
        {
            SetState(_pausedFrom);
            _sound.Play(Sfx.Pause, 0.8, 1.2);
        }
    }

    void SetState(State s)
    {
        _state = s;
        _stateTime = 0;
        Cursor = s is State.Ready or State.Playing ? Cursors.None : null;
    }

    // ───────────────────────────── ход игры ─────────────────────────────

    void StartNewGame()
    {
        _score = 0;
        _lives = 3;
        _newRecord = false;
        _particles.Clear();
        _texts.Clear();
        LoadLevel(1);
    }

    void LoadLevel(int level)
    {
        _level = level;
        _bricks = Levels.Build(level, Left, Right, 110);
        _powerUps.Clear();
        _paddleTargetW = PaddleBaseW;
        _expandTimer = 0;
        _combo = 0;
        _levelTime = 0;
        ResetBall();
        SetState(State.Ready);
    }

    void ResetBall()
    {
        _balls.Clear();
        _balls.Add(new Ball { Stuck = true, Speed = BaseSpeed, X = _paddleX, Y = PaddleY - PaddleH / 2 - Ball.R - 0.5 });
    }

    void Launch()
    {
        foreach (var b in _balls.Where(b => b.Stuck))
        {
            double a = (_rng.NextDouble() * 2 - 1) * 0.35;
            b.Vx = b.Speed * Math.Sin(a);
            b.Vy = -b.Speed * Math.Cos(a);
            b.Stuck = false;
            AddRing(b.X, b.Y, Palette.Rows[4], 34);
        }
        _sound.Play(Sfx.Launch);
        SetState(State.Playing);
    }

    void Update(double dt)
    {
        _time += dt;
        if (_state == State.Paused) return;

        _stateTime += dt;
        _levelTime += dt;
        _shake *= Math.Exp(-9 * dt);
        _paddleFlash = Math.Max(0, _paddleFlash - dt * 4);

        UpdatePaddle(dt);

        foreach (var br in _bricks)
        {
            if (br.Flash > 0) br.Flash = Math.Max(0, br.Flash - dt * 5);
            if (!br.Alive) br.DeathT += dt;
        }

        switch (_state)
        {
            case State.Title:
            case State.Ready:
                StickBalls();
                break;
            case State.Playing:
                UpdateBalls(dt);
                UpdatePowerUps(dt);
                if (_state == State.Playing) CheckLevelClear();
                break;
            case State.LevelClear:
                _fireworkTimer -= dt;
                if (_fireworkTimer <= 0 && _stateTime < 2.0)
                {
                    _fireworkTimer = 0.16;
                    var c = Palette.Rows[_rng.Next(Palette.Rows.Length)];
                    double x = 100 + _rng.NextDouble() * (W - 200), y = 120 + _rng.NextDouble() * 300;
                    Burst(x, y, c, 40, 120, 420, false);
                    AddRing(x, y, c, 70);
                    _sound.Play(Sfx.Firework, 0.5, 0.8 + _rng.NextDouble() * 0.5);
                }
                if (_stateTime > 2.6) LoadLevel(_level + 1);
                break;
        }

        UpdateEffects(dt);
    }

    void UpdatePaddle(double dt)
    {
        if (_state is State.Ready or State.Playing)
        {
            int dir = 0;
            if (Keyboard.IsKeyDown(Key.Left) || Keyboard.IsKeyDown(Key.A)) dir--;
            if (Keyboard.IsKeyDown(Key.Right) || Keyboard.IsKeyDown(Key.D)) dir++;
            if (dir != 0)
            {
                _useMouse = false;
                _paddleX += dir * 860 * dt;
            }
            else if (_useMouse)
            {
                _paddleX += (_mouseX - _paddleX) * Math.Min(1, dt * 30);
            }
        }
        else if (_state == State.Title)
        {
            _paddleX = W / 2 + Math.Sin(_time * 1.3) * 260;
        }

        if (_expandTimer > 0)
        {
            _expandTimer -= dt;
            if (_expandTimer <= 0) _paddleTargetW = PaddleBaseW;
        }

        _paddleW += (_paddleTargetW - _paddleW) * Math.Min(1, dt * 10);
        double half = _paddleW / 2;
        _paddleX = Math.Clamp(_paddleX, Left + half, Right - half);
    }

    void StickBalls()
    {
        foreach (var b in _balls.Where(b => b.Stuck))
        {
            b.X = _paddleX + b.StuckOffset;
            b.Y = PaddleY - PaddleH / 2 - Ball.R - 0.5;
            b.Trail.Clear();
        }
    }

    void UpdateBalls(double dt)
    {
        for (int i = _balls.Count - 1; i >= 0; i--)
        {
            var b = _balls[i];
            StepBall(b, dt);
            b.Trail.Add(new Point(b.X, b.Y));
            if (b.Trail.Count > 12) b.Trail.RemoveAt(0);
            if (b.Y - Ball.R > H + 10) _balls.RemoveAt(i);
        }
        if (_balls.Count == 0) LoseLife();
    }

    void StepBall(Ball b, double dt)
    {
        const double r = Ball.R;
        int steps = Math.Max(1, (int)Math.Ceiling(b.Speed * dt / (r * 0.5)));
        double h = dt / steps;

        for (int s = 0; s < steps; s++)
        {
            b.X += b.Vx * h;
            b.Y += b.Vy * h;

            // стены
            if (b.X - r < Left) { b.X = Left + r; b.Vx = Math.Abs(b.Vx); WallSpark(b.X - r, b.Y); }
            else if (b.X + r > Right) { b.X = Right - r; b.Vx = -Math.Abs(b.Vx); WallSpark(b.X + r, b.Y); }
            if (b.Y - r < Top) { b.Y = Top + r; b.Vy = Math.Abs(b.Vy); WallSpark(b.X, b.Y - r); }

            // платформа
            var pr = PaddleRect;
            if (b.Vy > 0 && Collide(b, pr, out var pn))
            {
                if (pn.Y < -0.2)
                {
                    double t = Math.Clamp((b.X - _paddleX) / (_paddleW / 2 + r * 0.5), -1, 1);
                    double a = t * 1.08; // до ~62° от вертикали
                    b.Vx = b.Speed * Math.Sin(a);
                    b.Vy = -b.Speed * Math.Cos(a);
                    b.Y = Math.Min(b.Y, pr.Top - r - 0.1);
                    _combo = 0;
                    _paddleFlash = 1;
                    _sound.Play(Sfx.Paddle, 1, 1.15 - 0.3 * Math.Abs(t));
                    AddRing(b.X, pr.Top, Palette.Rows[4], 28);
                    Burst(b.X, pr.Top, Palette.Lighten(Palette.Rows[4], 0.4), 8, 80, 220, false, upward: true);
                }
                else
                {
                    b.Vx = Math.Sign(pn.X) * Math.Abs(b.Vx);
                    Normalize(b);
                }
            }

            // кубики
            foreach (var br in _bricks)
            {
                if (!br.Alive) continue;
                if (!Collide(b, br.Rect, out var n)) continue;
                Reflect(b, n);
                Normalize(b);
                HitBrick(br, b, new Point(b.X - n.X * r, b.Y - n.Y * r));
                break;
            }

            if (b.Y - r > H + 10) return;
        }
    }

    static bool Collide(Ball b, Rect rect, out Vector n)
    {
        const double r = Ball.R;
        double cx = Math.Clamp(b.X, rect.Left, rect.Right);
        double cy = Math.Clamp(b.Y, rect.Top, rect.Bottom);
        double dx = b.X - cx, dy = b.Y - cy, d2 = dx * dx + dy * dy;
        if (d2 > r * r) { n = default; return false; }

        if (d2 < 1e-9)
        {
            // центр внутри прямоугольника — выталкиваем по кратчайшей оси
            double l = b.X - rect.Left, rr = rect.Right - b.X, t = b.Y - rect.Top, bo = rect.Bottom - b.Y;
            double m = Math.Min(Math.Min(l, rr), Math.Min(t, bo));
            if (m == l) { n = new Vector(-1, 0); b.X = rect.Left - r; }
            else if (m == rr) { n = new Vector(1, 0); b.X = rect.Right + r; }
            else if (m == t) { n = new Vector(0, -1); b.Y = rect.Top - r; }
            else { n = new Vector(0, 1); b.Y = rect.Bottom + r; }
            return true;
        }

        double d = Math.Sqrt(d2);
        n = new Vector(dx / d, dy / d);
        b.X = cx + n.X * r;
        b.Y = cy + n.Y * r;
        return true;
    }

    static void Reflect(Ball b, Vector n)
    {
        double dot = b.Vx * n.X + b.Vy * n.Y;
        if (dot >= 0) return;
        b.Vx -= 2 * dot * n.X;
        b.Vy -= 2 * dot * n.Y;
    }

    static void Normalize(Ball b)
    {
        double len = Math.Sqrt(b.Vx * b.Vx + b.Vy * b.Vy);
        if (len < 1e-6) { b.Vx = 0; b.Vy = -1; len = 1; }
        double nx = b.Vx / len, ny = b.Vy / len;
        const double minY = 0.3; // не даём шарику лететь почти горизонтально
        if (Math.Abs(ny) < minY)
        {
            ny = (ny < 0 ? -1 : 1) * minY;
            nx = (nx < 0 ? -1 : 1) * Math.Sqrt(1 - minY * minY);
        }
        b.Vx = nx * b.Speed;
        b.Vy = ny * b.Speed;
    }

    void HitBrick(Brick br, Ball b, Point contact)
    {
        br.Hp--;
        br.Flash = 1;
        _combo++;
        b.Speed = Math.Min(MaxBallSpeed, b.Speed + 3);
        Normalize(b);

        if (br.Hp <= 0)
        {
            br.Alive = false;
            br.DeathT = 0;
            int pts = 10 * br.MaxHp + 5 * (_combo - 1);
            AddScore(pts);
            var c = br.Center;
            AddText(c.X, c.Y, _combo > 2 ? $"+{pts}  x{_combo}" : $"+{pts}", Palette.Lighten(br.Color, 0.5), _combo > 2 ? 20 : 16);
            Burst(c.X, c.Y, br.Color, 26, 80, 380, true);
            AddRing(c.X, c.Y, br.Color, 48);
            _shake = Math.Min(10, _shake + 3);
            MaybeDropPowerUp(c);
            _sound.Play(Sfx.BrickBreak, 0.9, ComboPitch(_combo));
        }
        else
        {
            AddCrack(br);
            AddScore(5);
            Burst(contact.X, contact.Y, Palette.Lighten(br.Color, 0.3), 10, 60, 220, false);
            _shake = Math.Min(10, _shake + 1);
            _sound.Play(Sfx.BrickHit, 0.9, 0.95 + _rng.NextDouble() * 0.1);
        }
    }

    // Каждый следующий кубик в серии звучит на ступень выше (пентатоника).
    static readonly int[] ComboSteps = { 0, 2, 4, 7, 9, 12, 14, 16, 19, 21, 24 };

    static double ComboPitch(int combo) =>
        Math.Pow(2, ComboSteps[Math.Clamp(combo - 1, 0, ComboSteps.Length - 1)] / 12.0);

    void AddCrack(Brick br)
    {
        var r = br.Rect;
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            double x = r.X + r.Width * (0.2 + 0.6 * _rng.NextDouble());
            ctx.BeginFigure(new Point(x, r.Y), false, false);
            for (int i = 1; i <= 4; i++)
            {
                x = Math.Clamp(x + (_rng.NextDouble() * 2 - 1) * 11, r.X + 3, r.Right - 3);
                ctx.LineTo(new Point(x, r.Y + r.Height * i / 4), true, false);
            }
        }
        g.Freeze();
        br.Cracks.Add(g);
    }

    void MaybeDropPowerUp(Point at)
    {
        if (_rng.NextDouble() > 0.16) return;
        int roll = _rng.Next(100);
        var kind = roll < 32 ? PowerKind.Expand : roll < 64 ? PowerKind.Multi : roll < 90 ? PowerKind.Slow : PowerKind.Life;
        _powerUps.Add(new PowerUp { X = at.X, Y = at.Y, Kind = kind });
    }

    void UpdatePowerUps(double dt)
    {
        var pr = PaddleRect;
        for (int i = _powerUps.Count - 1; i >= 0; i--)
        {
            var p = _powerUps[i];
            p.Y += 150 * dt;
            p.T += dt;
            var rect = new Rect(p.X - 24, p.Y - 10, 48, 20);
            if (rect.IntersectsWith(pr))
            {
                ApplyPowerUp(p.Kind);
                _powerUps.RemoveAt(i);
            }
            else if (p.Y > H + 20)
            {
                _powerUps.RemoveAt(i);
            }
        }
    }

    void ApplyPowerUp(PowerKind kind)
    {
        var color = PowerColor(kind);
        string label;
        switch (kind)
        {
            case PowerKind.Expand:
                _paddleTargetW = PaddleWideW;
                _expandTimer = 12;
                label = "ШИРОКАЯ ПЛАТФОРМА";
                break;
            case PowerKind.Multi:
                foreach (var b in _balls.ToList())
                {
                    if (_balls.Count >= MaxBalls) break;
                    if (b.Stuck) continue;
                    foreach (double rot in new[] { -0.45, 0.45 })
                    {
                        double cos = Math.Cos(rot), sin = Math.Sin(rot);
                        var nb = new Ball { X = b.X, Y = b.Y, Speed = b.Speed, Vx = b.Vx * cos - b.Vy * sin, Vy = b.Vx * sin + b.Vy * cos };
                        Normalize(nb);
                        _balls.Add(nb);
                    }
                }
                label = "МУЛЬТИ-ШАР";
                break;
            case PowerKind.Slow:
                foreach (var b in _balls)
                {
                    b.Speed = Math.Max(320, b.Speed * 0.7);
                    Normalize(b);
                }
                label = "ЗАМЕДЛЕНИЕ";
                break;
            default:
                _lives = Math.Min(MaxLives, _lives + 1);
                label = "+1 ЖИЗНЬ";
                break;
        }
        AddScore(50);
        _sound.Play(Sfx.PowerUp);
        AddText(_paddleX, PaddleY - 40, label, Palette.Lighten(color, 0.4), 20);
        AddRing(_paddleX, PaddleY, color, 90);
        Burst(_paddleX, PaddleY, color, 30, 100, 360, false, upward: true);
    }

    void LoseLife()
    {
        _lives--;
        _shake = 16;
        _combo = 0;
        _powerUps.Clear();
        _expandTimer = 0;
        _paddleTargetW = PaddleBaseW;
        var red = Palette.Rows[0];
        Burst(_paddleX, PaddleY, red, 50, 120, 480, true);
        AddRing(_paddleX, PaddleY, red, 120);

        _sound.Play(Sfx.LoseLife);
        if (_lives <= 0)
        {
            _sound.Play(Sfx.GameOver);
            SaveHighScore();
            SetState(State.GameOver);
        }
        else
        {
            ResetBall();
            SetState(State.Ready);
        }
    }

    void CheckLevelClear()
    {
        if (_bricks.Any(b => b.Alive)) return;
        _levelBonus = 500 * _level;
        AddScore(_levelBonus);
        foreach (var b in _balls) Burst(b.X, b.Y, Palette.Rows[4], 20, 60, 260, false);
        _balls.Clear();
        _powerUps.Clear();
        _fireworkTimer = 0.35;
        _sound.Play(Sfx.LevelClear);
        SaveHighScore();
        SetState(State.LevelClear);
    }

    void AddScore(int pts)
    {
        _score += pts;
        if (_score > _highScore)
        {
            _highScore = _score;
            _newRecord = true;
        }
    }

    // ───────────────────────────── эффекты ─────────────────────────────

    void WallSpark(double x, double y)
    {
        _sound.Play(Sfx.Wall, 0.7, 0.95 + _rng.NextDouble() * 0.1);
        Burst(x, y, Palette.Lighten(Palette.Rows[4], 0.5), 4, 40, 140, false);
    }

    void Burst(double x, double y, Color c, int count, double vMin, double vMax, bool chunks, bool upward = false)
    {
        if (_particles.Count > 1000) return;
        for (int i = 0; i < count; i++)
        {
            double a = upward ? -Math.PI * (0.1 + 0.8 * _rng.NextDouble()) : _rng.NextDouble() * Math.PI * 2;
            double v = vMin + (vMax - vMin) * _rng.NextDouble();
            double life = 0.35 + _rng.NextDouble() * 0.55;
            _particles.Add(new Particle
            {
                X = x, Y = y,
                Vx = Math.Cos(a) * v, Vy = Math.Sin(a) * v,
                Life = life, MaxLife = life,
                Size = 1.5 + _rng.NextDouble() * 2.2,
                Gravity = 260,
                Color = _rng.NextDouble() < 0.3 ? Palette.Lighten(c, 0.7) : c,
                Spark = true,
            });
        }
        if (!chunks) return;
        for (int i = 0; i < 7; i++)
        {
            double a = -Math.PI * _rng.NextDouble();
            double v = 60 + 200 * _rng.NextDouble();
            double life = 0.6 + _rng.NextDouble() * 0.5;
            _particles.Add(new Particle
            {
                X = x + (_rng.NextDouble() * 2 - 1) * 20, Y = y,
                Vx = Math.Cos(a) * v, Vy = Math.Sin(a) * v,
                Life = life, MaxLife = life,
                Size = 3 + _rng.NextDouble() * 4,
                Gravity = 900,
                Color = Palette.Lighten(c, 0.15),
            });
        }
    }

    void AddRing(double x, double y, Color c, double maxR) =>
        _rings.Add(new Ring { X = x, Y = y, Color = c, MaxR = maxR, Life = 0.45, MaxLife = 0.45 });

    void AddText(double x, double y, string text, Color c, double size) =>
        _texts.Add(new FloatText { X = x, Y = y, Text = text, Color = c, Size = size, Life = 1.0, MaxLife = 1.0 });

    void UpdateEffects(double dt)
    {
        double drag = Math.Exp(-1.6 * dt);
        foreach (var p in _particles)
        {
            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;
            p.Vy += p.Gravity * dt;
            p.Vx *= drag;
            p.Life -= dt;
        }
        _particles.RemoveAll(p => p.Life <= 0);

        foreach (var r in _rings) r.Life -= dt;
        _rings.RemoveAll(r => r.Life <= 0);

        foreach (var t in _texts)
        {
            t.Y -= 45 * dt;
            t.Life -= dt;
        }
        _texts.RemoveAll(t => t.Life <= 0);
    }

    static Color PowerColor(PowerKind k) => k switch
    {
        PowerKind.Expand => Palette.Rows[3],
        PowerKind.Multi => Palette.Rows[4],
        PowerKind.Slow => Palette.Rows[2],
        _ => Palette.Rows[0],
    };

    static string PowerLabel(PowerKind k) => k switch
    {
        PowerKind.Expand => "E",
        PowerKind.Multi => "M",
        PowerKind.Slow => "S",
        _ => "+1",
    };

    // ───────────────────────────── рекорд ─────────────────────────────

    static string HighScorePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NeonBreaker", "highscore.txt");

    static int LoadHighScore()
    {
        try { return int.TryParse(File.ReadAllText(HighScorePath), out var v) ? v : 0; }
        catch { return 0; }
    }

    void SaveHighScore()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(HighScorePath)!);
            File.WriteAllText(HighScorePath, _highScore.ToString());
        }
        catch
        {
            // не критично
        }
    }
}
