using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Bertahan.Game;
using Point = Avalonia.Point;

namespace Bertahan.UI;

/// <summary>
/// On-screen controls for phones and tablets, laid over the HUD while a level is played.
/// Left half: a floating stick to walk (push it all the way to run). Right side: the big
/// attack button (hold to attack; drag it to aim, otherwise it aims at the nearest zombie),
/// roll, molotov and reload buttons. Tapping a weapon slot of the HUD equips it, dragging an
/// empty spot on the right turns the camera, and the button at the top pauses.
/// Laid out on the HUD's 1280x720 design grid.
/// </summary>
public sealed class TouchControls : Control
{
    private enum Role
    {
        Move,
        Attack,
        Camera,
        Button,
    }

    private sealed class Touch
    {
        public Role Role;
        public Point Start;
        public Point Now;
        public Point Last;
    }

    private const double MoveRadius = 110;
    private const double AttackRadius = 92;
    private static readonly Typeface Face = new(Kit.Font, FontStyle.Normal, FontWeight.Black);
    private readonly Dictionary<long, Touch> _touches = [];
    private bool _dodge;
    private bool _throw;
    private bool _reload;
    private int _slot = -1;
    private double _cameraDrag;
    private string? _flash;
    private double _flashTime;

    public TouchControls()
    {
        ClipToBounds = true;
        IsVisible = false;
    }

    public event Action? PauseRequested;

    public GameSession? Session { get; set; }

    private double Scale => Math.Max(0.01, Math.Min(Bounds.Width / 1280, Bounds.Height / 720));

    private double W => Bounds.Width / Scale;

    private double H => Bounds.Height / Scale;

    private Point AttackCenter => new(W - 175, H - 165);

    private Point DodgeCenter => new(W - 345, H - 92);

    private Point ThrowCenter => new(W - 330, H - 250);

    private Point ReloadCenter => new(W - 110, H - 330);

    private Point PauseCenter => new(W - 290, 50);

    private Point MoveHome => new(200, H - 175);

    private bool HasGun => Session?.Player.Weapon.Weapon.Kind == WeaponKind.Gun;

    public void Reset()
    {
        _touches.Clear();
        _dodge = _throw = _reload = false;
        _slot = -1;
        _cameraDrag = 0;
    }

    // ------------------------------------------------------------------ input

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        e.Handled = true;
        Point p = Design(e.GetPosition(this));
        Touch t = new() { Start = p, Now = p, Last = p, Role = Classify(p) };
        if (t.Role == Role.Button)
        {
            return;
        }

        _touches[e.Pointer.Id] = t;
        e.Pointer.Capture(this);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_touches.TryGetValue(e.Pointer.Id, out Touch? t))
        {
            t.Now = Design(e.GetPosition(this));
            if (t.Role == Role.Camera)
            {
                _cameraDrag += t.Now.X - t.Last.X;
            }

            t.Last = t.Now;
            e.Handled = true;
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_touches.Remove(e.Pointer.Id))
        {
            e.Pointer.Capture(null);
            e.Handled = true;
        }
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _touches.Remove(e.Pointer.Id);
    }

    private Point Design(Point p) => new(p.X / Scale, p.Y / Scale);

    private static bool Near(Point p, Point c, double r) => Distance(p, c) <= r;

    private static double Distance(Point a, Point b) => Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)));

    /// <summary>What a new finger at <paramref name="p"/> controls; one-shot buttons fire right here.</summary>
    private Role Classify(Point p)
    {
        if (Near(p, PauseCenter, 48))
        {
            PauseRequested?.Invoke();
            return Role.Button;
        }

        if (Near(p, AttackCenter, AttackRadius + 20))
        {
            return Role.Attack;
        }

        if (Near(p, DodgeCenter, 66))
        {
            _dodge = true;
            Flash("dodge");
            return Role.Button;
        }

        if (Near(p, ThrowCenter, 60))
        {
            _throw = true;
            Flash("throw");
            return Role.Button;
        }

        if (HasGun && Near(p, ReloadCenter, 54))
        {
            _reload = true;
            Flash("reload");
            return Role.Button;
        }

        if (WeaponSlotAt(p) is int slot)
        {
            _slot = slot;
            return Role.Button;
        }

        return p.X < W * 0.45 ? Role.Move : Role.Camera;
    }

    /// <summary>The HUD's weapon bar (see <c>Hud.Weapons</c>): same layout, so a tap on a slot equips it.</summary>
    private int? WeaponSlotAt(Point p)
    {
        if (Session is not { } s)
        {
            return null;
        }

        int n = s.Player.Inventory.Count;
        const double slot = 64, gap = 8;
        double total = (n * (slot + gap)) + 90;
        double x = (W - total) / 2, y = H - slot - 22;
        for (int i = 0; i < n; i++)
        {
            Rect r = new(x + (i * (slot + gap)) - 4, y - 14, slot + 8, slot + 22);
            if (r.Contains(p))
            {
                return i;
            }
        }

        return null;
    }

    private void Flash(string name)
    {
        _flash = name;
        _flashTime = 0.18;
    }

    /// <summary>Adds the touch state to this frame's input.</summary>
    public void Apply(ref InputState input, GameSession s, float cameraSpeed, float dt)
    {
        _flashTime -= dt;
        foreach (Touch t in _touches.Values)
        {
            switch (t.Role)
            {
                case Role.Move:
                    Vector2 m = Stick(t, MoveRadius);
                    input.Move = m;
                    input.Sprint |= m.Length() > 0.93f;
                    break;
                case Role.Attack:
                    input.Attack = true;
                    Vector2 a = Stick(t, AttackRadius);
                    input.AimStick = a.Length() > 0.3f ? Vector2.Normalize(a) : AutoAim(s);
                    break;
            }
        }

        input.Dodge |= _dodge;
        input.Throw |= _throw;
        input.Reload |= _reload;
        if (_slot >= 0)
        {
            input.WeaponSlot = _slot;
        }

        if (_cameraDrag != 0 && dt > 0)
        {
            // 0.005 rad per design pixel; GameSession turns by CameraTurn * dt * 2.2
            input.CameraTurn += (float)(_cameraDrag * 0.005 * cameraSpeed / (dt * 2.2));
        }

        _dodge = _throw = _reload = false;
        _slot = -1;
        _cameraDrag = 0;
    }

    /// <summary>Stick deflection, x right and y forward (screen up), length 0..1.</summary>
    private static Vector2 Stick(Touch t, double radius)
    {
        Vector2 d = new((float)(t.Now.X - t.Start.X), (float)(t.Start.Y - t.Now.Y));
        float len = d.Length();
        if (len < 6f)
        {
            return Vector2.Zero;
        }

        return d / MathF.Max(len, (float)radius);
    }

    /// <summary>Points the attack at the nearest zombie in reach, as a camera-relative stick.</summary>
    private static Vector2 AutoAim(GameSession s)
    {
        Player p = s.Player;
        float reach = p.Weapon.Weapon.Kind == WeaponKind.Gun ? 26f : 9f;
        Vector2 best = Vector2.Zero;
        float bestD = reach * reach;
        foreach (Zombie z in s.Zombies)
        {
            if (!z.Targetable)
            {
                continue;
            }

            Vector2 d = z.Position - p.Position;
            float d2 = d.LengthSquared();
            if (d2 < bestD)
            {
                bestD = d2;
                best = d;
            }
        }

        if (best == Vector2.Zero)
        {
            return Vector2.Zero;
        }

        best = Vector2.Normalize(best);
        return new Vector2(Vector2.Dot(best, s.Camera.GroundRight), Vector2.Dot(best, s.Camera.GroundForward));
    }

    // ------------------------------------------------------------------ drawing

    public override void Render(DrawingContext ctx)
    {
        base.Render(ctx);
        // a transparent fill makes the whole area hit-testable for fingers
        ctx.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        double k = Scale;
        using (ctx.PushTransform(Matrix.CreateScale(k, k)))
        {
            Touch? move = _touches.Values.FirstOrDefault(t => t.Role == Role.Move);
            Touch? attack = _touches.Values.FirstOrDefault(t => t.Role == Role.Attack);

            // walk stick: floats to where the thumb lands
            Point mc = move?.Start ?? MoveHome;
            Ring(ctx, mc, MoveRadius, move is null ? 0.35 : 0.6);
            Point knob = move is null ? mc : Clamp(mc, move.Now, MoveRadius);
            Disc(ctx, knob, 46, Color.FromArgb(move is null ? (byte)90 : (byte)170, 255, 240, 210));

            // attack: big red button, the knob shows the aim
            Disc(ctx, AttackCenter, AttackRadius, Color.FromArgb(attack is null ? (byte)120 : (byte)190, 200, 50, 40));
            if (attack is not null)
            {
                Disc(ctx, Clamp(AttackCenter, attack.Now, AttackRadius - 20), 30, Color.FromArgb(200, 255, 230, 200));
            }

            Label(ctx, HasGun ? "TEMBAK" : "SERANG", AttackCenter, 26);

            Button(ctx, DodgeCenter, 60, "GULING", "dodge", Color.FromArgb(130, 60, 120, 200));
            Button(ctx, ThrowCenter, 54, "MOLOTOV", "throw", Color.FromArgb(130, 220, 120, 30));
            if (HasGun)
            {
                Button(ctx, ReloadCenter, 48, "ISI", "reload", Color.FromArgb(130, 90, 90, 90));
            }

            // pause
            Disc(ctx, PauseCenter, 34, Color.FromArgb(140, 30, 20, 10));
            ctx.DrawRectangle(Brushes.White, null, new Rect(PauseCenter.X - 11, PauseCenter.Y - 13, 8, 26), 2, 2);
            ctx.DrawRectangle(Brushes.White, null, new Rect(PauseCenter.X + 3, PauseCenter.Y - 13, 8, 26), 2, 2);
        }
    }

    private void Button(DrawingContext ctx, Point c, double r, string text, string id, Color color)
    {
        bool lit = _flash == id && _flashTime > 0;
        Disc(ctx, c, lit ? r * 0.92 : r, lit ? Color.FromArgb(220, color.R, color.G, color.B) : color);
        Label(ctx, text, c, text.Length > 5 ? 15 : 18);
    }

    private static Point Clamp(Point center, Point p, double r)
    {
        double d = Distance(center, p);
        return d <= r ? p : new Point(center.X + ((p.X - center.X) * r / d), center.Y + ((p.Y - center.Y) * r / d));
    }

    private static void Disc(DrawingContext ctx, Point c, double r, Color fill) =>
        ctx.DrawEllipse(new SolidColorBrush(fill), new Pen(new SolidColorBrush(Color.FromArgb((byte)Math.Min(255, fill.A + 40), 255, 255, 255)), 3), c, r, r);

    private static void Ring(DrawingContext ctx, Point c, double r, double alpha) =>
        ctx.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)(alpha * 90), 0, 0, 0)), new Pen(new SolidColorBrush(Color.FromArgb((byte)(alpha * 255), 255, 255, 255)), 4), c, r, r);

    private static void Label(DrawingContext ctx, string text, Point c, double size)
    {
        FormattedText ft = new(text, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, size, Brushes.White);
        ctx.DrawText(ft, new Point(c.X - (ft.Width / 2), c.Y - (ft.Height / 2)));
    }
}
