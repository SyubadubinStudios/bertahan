using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Bertahan.Core;
using Bertahan.Game;
using Bertahan.UI;
using ThreeNet.Avalonia;

namespace Bertahan;

public enum ShellMode
{
    Boot,
    Opening,
    Menu,
    Loading,
    Playing,
}

/// <summary>
/// The game shell: one 3D view whose scene switches between the opening
/// story, the menu village and a level, with the HUD and a stack of UI
/// screens on top. Owns the run (campaign), the flow between levels and input.
/// </summary>
public partial class GameView : UserControl, IShell
{
    private readonly List<Screen> _screens = [];
    private readonly InputMap _input = new();
    private readonly Hud _hud = new();
    private readonly TouchControls? _touch;
    private readonly IGameHost _host;
    private readonly ShotOptions? _shot;
    private TopLevel? _topLevel;
    private readonly Autopilot? _autopilot;
    private readonly ThreeNet.Scene _bootScene;
    private readonly ThreeNet.Node _bootCamera;
    private ThreeNetView _view;
    private OpeningStage? _opening;
    private int _bootFrames;
    private int _loadFrames;
    private bool _paused;
    private bool _resultShown;
    private double _fps = 60;
    private int _perfFrames;
    private double _perfWork;
    private readonly System.Diagnostics.Stopwatch _perfWall = System.Diagnostics.Stopwatch.StartNew();
    private long _lastBack;
    private int _shotFrames;

    public GameView(string[] args, IGameHost host)
    {
        _host = host;
        Graphics.ParsePerf(args);
        _shot = ShotOptions.Parse(args);
        Settings = GameSettings.Load();
        if (_shot is not null)
        {
            Settings.Quality = _shot.Quality;
        }

        GpuBackend.Select(Settings);
        Log("backend " + GpuBackend.Active);
        InitializeComponent();
        Audio = new AudioManager(Settings);
        UiSound.Audio = Audio;
        HudHost.Content = _hud;
        if (_shot?.Autoplay == true)
        {
            _autopilot = new Autopilot();
        }

        // the view only starts its loop once it has something to draw
        _bootScene = new ThreeNet.Scene();
        _view = NewView();
        _bootCamera = _bootScene.AddCamera(ThreeNet.Camera.Perspective(1f), Vector3.UnitZ);
        SetScene(_bootScene, _bootCamera);
        ApplySettings();

        if (AppPaths.Touch)
        {
            _touch = new TouchControls();
            _touch.PauseRequested += () =>
            {
                if (Mode == ShellMode.Playing && !_paused && Session?.State == SessionState.Playing)
                {
                    Pause();
                }
            };
            TouchHost.Content = _touch;
            _hud.Touch = true;
        }

        Root.AddHandler(PointerMovedEvent, OnPointer, RoutingStrategies.Tunnel, handledEventsToo: true);
        Root.AddHandler(PointerPressedEvent, OnPointer, RoutingStrategies.Tunnel, handledEventsToo: true);
        Root.AddHandler(PointerReleasedEvent, OnPointer, RoutingStrategies.Tunnel, handledEventsToo: true);
        Root.AddHandler(PointerWheelChangedEvent, (_, e) => _input.Wheel(e.Delta.Y), RoutingStrategies.Tunnel, handledEventsToo: true);

        Show(new BootScreen(this));
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        // keys go to the top level when nothing inside the view has focus, so listen there
        _topLevel = TopLevel.GetTopLevel(this);
        if (_topLevel is not null)
        {
            _topLevel.AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
            _topLevel.AddHandler(KeyUpEvent, OnKeyUp, RoutingStrategies.Tunnel);
            _topLevel.BackRequested += OnBackRequested;
            if (AppPaths.Mobile && _topLevel.InsetsManager is { } insets)
            {
                // immersive: the game draws under the status and navigation bars
                insets.DisplayEdgeToEdgePreference = true;
                insets.IsSystemBarVisible = false;
            }
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_topLevel is not null)
        {
            _topLevel.RemoveHandler(KeyDownEvent, OnKeyDown);
            _topLevel.RemoveHandler(KeyUpEvent, OnKeyUp);
            _topLevel.BackRequested -= OnBackRequested;
            _topLevel = null;
        }

        base.OnDetachedFromVisualTree(e);
    }

    private void OnKeyUp(object? sender, KeyEventArgs e) => _input.KeyUp(e.Key);

    /// <summary>Android's back button / gesture: pause the fight, or go back a screen.</summary>
    private void OnBackRequested(object? sender, RoutedEventArgs e)
    {
        if (SecondBack())
        {
            e.Handled = true;
            return;
        }

        if (Mode == ShellMode.Playing && !_paused && Top is null)
        {
            if (Session?.State == SessionState.Playing)
            {
                Pause();
            }

            e.Handled = true;
            return;
        }

        if (Top is { } top and not TitleScreen and not BootScreen)
        {
            top.OnBack();
            e.Handled = true;
        }
    }

    /// <summary>The window lost focus or the app went to the background.</summary>
    public void Suspend()
    {
        _input.Reset();
        _touch?.Reset();
        if (Mode == ShellMode.Playing && !_paused && Session?.State == SessionState.Playing && _shot is null)
        {
            Pause();
        }

        Settings.Save();
    }

    /// <summary>The app is back from the background (phones): sound on again. The game stays paused.</summary>
    public void Resume() => Audio.Resume();

    /// <summary>The app is going to the background (phones): silence the sound too.</summary>
    public void Background()
    {
        Suspend();
        Audio.Pause();
    }

    public void Shutdown()
    {
        Settings.Save();
        Session?.Dispose();
        Audio.Dispose();
    }

    /// <summary>The 3D view. Replaced whenever the scene changes (see <see cref="SetScene"/>).</summary>
    private ThreeNetView Viewport => _view;

    public GameSettings Settings { get; }

    public AudioManager Audio { get; }

    public MenuStage? Menu { get; private set; }

    public Campaign? Run { get; private set; }

    public GameSession? Session { get; private set; }

    public ShellMode Mode { get; private set; } = ShellMode.Boot;

    private Screen? Top => _screens.Count > 0 ? _screens[^1] : null;

    // ------------------------------------------------------------------ screens

    public void Show(Screen screen)
    {
        _screens.Add(screen);
        Present();
    }

    public void Replace(Screen screen)
    {
        if (_screens.Count > 0)
        {
            _screens.RemoveAt(_screens.Count - 1);
        }

        Show(screen);
    }

    public void Back()
    {
        if (_screens.Count > 0)
        {
            _screens.RemoveAt(_screens.Count - 1);
        }

        if (_screens.Count == 0)
        {
            if (Mode == ShellMode.Playing)
            {
                ResumeGame();
                return;
            }

            _screens.Add(new TitleScreen(this));
        }

        Present();
    }

    private void Present()
    {
        ScreenHost.Children.Clear();
        if (Top is not { } top)
        {
            _hud.Quiet = false;
            return;
        }

        ScreenHost.Children.Add(top);
        if (Menu is not null && top.StageView is { } view)
        {
            Menu.View = view;
            if (view == MenuView.Village || top is NameScreen or DifficultyScreen)
            {
                Menu.Select(-1);
            }
        }

        _hud.Quiet = Mode == ShellMode.Playing;
        Avalonia.Threading.Dispatcher.UIThread.Post(top.OnShown);
    }

    private void ClearScreens()
    {
        _screens.Clear();
        ScreenHost.Children.Clear();
    }

    public void ToTitle()
    {
        ClearScreens();
        Show(new TitleScreen(this));
    }

    // ------------------------------------------------------------------ flow

    private void EnterMenu()
    {
        Menu ??= new MenuStage(Audio);
        Mode = ShellMode.Menu;
        SetScene(Menu.Scene, Menu.Camera.Node);
        Audio.PlayMusic("music_menu");
        Cursor = Cursor.Default;
    }

    public void PlayOpening()
    {
        ClearScreens();
        _opening?.Dispose();
        _opening = new OpeningStage(Audio);
        Mode = ShellMode.Opening;
        SetScene(_opening.Scene, _opening.Camera.Node);
        Show(new OpeningScreen(this, _opening, FinishOpening));
    }

    private void FinishOpening()
    {
        if (Mode != ShellMode.Opening)
        {
            return;
        }

        Settings.SeenOpening = true;
        Settings.Save();
        EnterMenu();
        _opening?.Dispose();
        _opening = null;
        ToTitle();
    }

    public void StartRun(Campaign run)
    {
        Run = run;
        Settings.SavedRun = run;
        Settings.Save();
        if (Top is TitleScreen)
        {
            // "Lanjutkan": show where the run stands first
            Show(new LevelMapScreen(this));
            return;
        }

        PlayLevel();
    }

    public void PlayLevel()
    {
        if (Run is null)
        {
            return;
        }

        _paused = false;
        _resultShown = false;
        Hud(null);
        EndSession();
        Mode = ShellMode.Loading;
        _loadFrames = 0;
        ClearScreens();
        Show(new LoadingScreen(this, Run.LevelDef));
        Audio.StopMusic();
    }

    private void BuildSession()
    {
        Campaign run = Run!;
        Session = new GameSession(run.LevelDef, run.CharacterDef, run.DifficultyDef, Audio, Settings);
        Settings.SavedRun = run;
        Settings.Save();
        Mode = ShellMode.Playing;
        SetScene(Session.Scene, Session.Camera.Node);
        ClearScreens();
        Hud(Session);
        _input.Reset();
        Cursor = new Cursor(StandardCursorType.None);
    }

    private void Hud(GameSession? session)
    {
        _hud.Session = session;
        _hud.Run = Run;
        _hud.Quiet = false;
        _hud.Refresh();
    }

    private void Pause()
    {
        _paused = true;
        _input.Reset();
        Cursor = Cursor.Default;
        Audio.Play("sfx_ui_click", 0.7f, 0.8f);
        Show(new PauseScreen(this));
    }

    public void ResumeGame()
    {
        ClearScreens();
        _paused = false;
        _hud.Quiet = false;
        _input.Reset();
        Cursor = new Cursor(StandardCursorType.None);
    }

    public void RestartLevel() => PlayLevel();

    public void QuitToTitle()
    {
        Hud(null);
        EndSession();
        _paused = false;
        EnterMenu();
        ToTitle();
    }

    public void Exit() => _host.Quit();

    /// <summary>
    /// Drops the current level. The view still draws its scene, and disposing a scene
    /// under a live renderer stops the frame loop (or crashes), so the view moves to the
    /// empty boot scene first and the old scene is freed once the old view is gone.
    /// </summary>
    private void EndSession()
    {
        if (Session is not { } old)
        {
            return;
        }

        Session = null;
        SetScene(_bootScene, _bootCamera);
        Avalonia.Threading.Dispatcher.UIThread.Post(old.Dispose, Avalonia.Threading.DispatcherPriority.Background);
    }

    private void LevelFinished(GameSession s)
    {
        _resultShown = true;
        Campaign run = Run!;
        Cursor = Cursor.Default;
        ScoreEntry entry = new()
        {
            Name = run.PlayerName,
            Score = s.Score,
            Character = run.Character,
            Difficulty = run.Difficulty,
            Cleared = s.State == SessionState.Won,
            Date = DateTime.Now,
        };
        int rank = Settings.RecordScore(s.Level.Def.Id, entry);
        if (s.State == SessionState.Won)
        {
            int stars = 1 + (s.Lives == s.Difficulty.Lives ? 1 : 0) + (s.Player.Health / s.Player.MaxHealth > 0.5f ? 1 : 0);
            bool last = run.IsLastLevel;
            run.LevelWon(s.Score, s.Kills);
            Settings.SavedRun = last ? null : run;
            Settings.Save();
            Show(new ResultScreen(this, ResultKind.Won, s, rank, stars));
        }
        else
        {
            LevelOutcome outcome = run.LevelLost();
            Settings.SavedRun = run;
            Settings.Save();
            Show(new ResultScreen(this, outcome == LevelOutcome.Retry ? ResultKind.Retry : ResultKind.GameOver, s, rank, 0));
        }
    }

    // ------------------------------------------------------------------ settings

    public void ApplySettings()
    {
        Viewport.RendererOptions = Graphics.Tuned(Settings.Quality);
        Viewport.RenderScale = Graphics.Scale(Settings.Quality) * (_shot?.RenderScale ?? 1.0);
        _hud.ShowFps = Settings.ShowFps;
        if (_shot is null)
        {
            _host.SetFullscreen(Settings.Fullscreen);
        }
    }

    /// <summary>
    /// Shows another scene. Three.Net's renderer caches GPU resources by handle and
    /// mixes up meshes and materials when it later draws a different scene, so every
    /// scene change gets a fresh view (and with it a fresh renderer).
    /// </summary>
    private void SetScene(ThreeNet.Scene scene, ThreeNet.Node camera)
    {
        if (_view.Scene is { } current && current != scene)
        {
            _view = NewView();
            ApplySettings();
        }

        _view.Scene = scene;
        _view.Camera = camera;
    }

    private ThreeNetView NewView()
    {
        ThreeNetView view = new() { Focusable = false, MaxFramesPerSecond = AppPaths.Mobile ? 30 : 120 };
        view.Frame += OnFrame;
        view.RendererCreated += (_, _) => Log("renderer created " + view.Renderer?.AdapterName);
        view.RenderFailed += (_, msg) =>
        {
            Console.Error.WriteLine("Render failed: " + msg);
            Log("render failed: " + msg);
            if (_shot is not null)
            {
                File.WriteAllText(_shot.Path + ".txt", "RENDER FAILED: " + msg);
                _host.Quit();
            }
        };
        if (_view is { } old)
        {
            old.Frame -= OnFrame;
            old.IsRendering = false;
            Root.Children.Remove(old);
        }

        Root.Children.Insert(0, view);
        return view;
    }

    // ------------------------------------------------------------------ input

    /// <summary>
    /// Android reports one press of Back both as BackRequested and as an Escape key; whichever
    /// arrives second is dropped, so one press does not skip a screen and then open the next dialog.
    /// </summary>
    private bool SecondBack()
    {
        long now = Environment.TickCount64;
        bool second = now - _lastBack < 400;
        _lastBack = now;
        return second;
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (AppPaths.Mobile && e.Key == Key.Escape && SecondBack())
        {
            e.Handled = true;
            return;
        }

        if (e.Key == Key.F11)
        {
            Settings.Fullscreen = !Settings.Fullscreen;
            ApplySettings();
            Settings.Save();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.F12)
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Bertahan");
            Directory.CreateDirectory(dir);
            Capture(Path.Combine(dir, $"bertahan_{DateTime.Now:yyyyMMdd_HHmmss}.png"));
            e.Handled = true;
            return;
        }

        bool playing = Mode == ShellMode.Playing && !_paused && Top is null;
        if (playing)
        {
            if (e.Key is Key.Escape or Key.P)
            {
                if (Session?.State == SessionState.Playing)
                {
                    Pause();
                }

                e.Handled = true;
                return;
            }

            _input.KeyDown(e.Key);
            e.Handled = true;
            return;
        }

        // screens: let focused controls act first, then the screen's own keys
        if (Top is { } top && e.Source is not TextBox)
        {
            if (e.Key is Key.Escape or Key.Up or Key.Down or Key.Left or Key.Right or Key.W or Key.S || top is OpeningScreen)
            {
                top.HandleKey(e);
            }
        }
        else if (Top is { } t && e.Key == Key.Escape)
        {
            t.HandleKey(e);
        }
    }

    private void OnPointer(object? sender, PointerEventArgs e)
    {
        if (e.Pointer.Type != PointerType.Mouse)
        {
            // fingers and pens drive the on-screen sticks, never the mouse aim or click-to-attack
            _input.MouseValid = false;
            return;
        }

        Point p = e.GetPosition(Viewport);
        _input.Mouse = new Vector2((float)p.X, (float)p.Y);
        _input.MouseValid = true;
        PointerPointProperties props = e.GetCurrentPoint(Viewport).Properties;
        if (Mode == ShellMode.Playing && !_paused && Top is null)
        {
            _input.Pointer(props.IsLeftButtonPressed, props.IsRightButtonPressed);
        }
    }

    // ------------------------------------------------------------------ frame

    private static readonly string? LogPath = Environment.GetEnvironmentVariable("BERTAHAN_LOG");

    public static void Log(string message)
    {
        if (LogPath is not null)
        {
            File.AppendAllText(LogPath, $"{DateTime.Now:HH:mm:ss.fff} {message}{Environment.NewLine}");
        }

        if (AppPaths.Mobile)
        {
            // logcat (tag DOTNET)
            Console.WriteLine("Bertahan: " + message);
        }
    }

    private void OnFrame(object? sender, FrameEventArgs e)
    {

        long perfStart = System.Diagnostics.Stopwatch.GetTimestamp();
        float dt = Math.Clamp(e.DeltaSeconds, 0.001f, 0.05f);
        _fps = (_fps * 0.95) + (0.05 / Math.Max(e.DeltaSeconds, 0.001));
        _perfFrames++;
        if (AppPaths.Mobile && _perfWall.Elapsed.TotalSeconds > 5)
        {
            double wall = _perfWall.Elapsed.TotalSeconds;
            Log($"perf frames/s={_perfFrames / wall:0.0} update={_perfWork * 1000 / Math.Max(1, _perfFrames):0.0}ms dt={e.DeltaSeconds * 1000:0}ms gpu={Viewport.Stats.GpuTimeMs:0.0}ms draws={Viewport.Stats.DrawCalls} tris={Viewport.Stats.Triangles} px={Viewport.Bounds.Width:0}x{Viewport.Bounds.Height:0}*{Viewport.RenderScale:0.00} mode={Mode} mem={GC.GetTotalMemory(false) / 1048576}MB gc={GC.CollectionCount(0)}/{GC.CollectionCount(2)}");
            _perfWall.Restart();
            _perfFrames = 0;
            _perfWork = 0;
        }
        Vector2 size = new((float)Math.Max(1, Viewport.Bounds.Width), (float)Math.Max(1, Viewport.Bounds.Height));

        switch (Mode)
        {
            case ShellMode.Boot:
                // let the boot screen show for a couple of frames before the heavy loading
                if (++_bootFrames == 3)
                {
                    Boot();
                }

                break;
            case ShellMode.Opening when _opening is not null:
                _opening.Camera.ViewportSize = size;
                _opening.Update(dt);
                if (_opening.Finished && _shot is null)
                {
                    FinishOpening();
                }

                break;
            case ShellMode.Menu when Menu is not null:
                Menu.Camera.ViewportSize = size;
                Menu.PanelOffset = Top is TitleScreen or NameScreen or CharacterScreen ? 1f : 0f;
                Menu.Update(dt);
                break;
            case ShellMode.Loading:
                if (++_loadFrames == 3)
                {
                    BuildSession();
                }

                break;
            case ShellMode.Playing when Session is not null:
                Session.Camera.ViewportSize = size;
                if (!_paused)
                {
                    InputState input = _autopilot is not null ? _autopilot.Next(Session, dt) : _input.Build(Settings.CameraSpeed);
                    _touch?.Apply(ref input, Session, Settings.CameraSpeed, dt);
                    Session.Update(dt, input);
                    if (Session.Finished && !_resultShown)
                    {
                        LevelFinished(Session);
                    }
                }

                break;
        }

        Top?.Tick(dt);
        if (_touch is not null)
        {
            bool active = Mode == ShellMode.Playing && !_paused && Top is null && Session is { State: SessionState.Playing };
            if (_touch.IsVisible != active)
            {
                _touch.IsVisible = active;
                _touch.Reset();
            }

            _touch.Session = Session;
            _touch.InvalidateVisual();
        }

        _hud.Mouse = _input.Mouse;
        _hud.MouseValid = _input.MouseValid && _autopilot is null;
        _hud.Fps = _fps;
        _hud.Refresh();
        _perfWork += System.Diagnostics.Stopwatch.GetElapsedTime(perfStart).TotalSeconds;
        if (_shot is not null)
        {
            ShotFrame();
        }
    }

    private void Boot()
    {
        if (_shot is not null)
        {
            _shot.Setup(this);
            return;
        }

        if (!Settings.SeenOpening)
        {
            PlayOpening();
            return;
        }

        EnterMenu();
        ToTitle();
    }

    // ------------------------------------------------------------------ screenshots

    private void Capture(string path)
    {
        try
        {
            if (Viewport.Renderer is { } renderer)
            {
                // the UI layer is rendered without the 3D view and laid over the raw frame
                var background = Root.Background;
                double opacity = Viewport.Opacity;
                Root.Background = null;
                Viewport.Opacity = 0;
                try
                {
                    Screenshot.Save(renderer, path, Root);
                }
                finally
                {
                    Root.Background = background;
                    Viewport.Opacity = opacity;
                }
            }

            Audio.Play("sfx_pickup", 0.6f, 1.4f);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("Screenshot failed: " + ex.Message);
        }
    }

    private void ShotFrame()
    {
        if (Mode is ShellMode.Boot or ShellMode.Loading)
        {
            return;
        }

        _shotFrames++;
        if (_shotFrames == 2)
        {
            _shot!.AfterSetup(this);
        }

        if (_shotFrames == _shot!.Frames)
        {
            Capture(_shot.Path);
            string state = Session is { } gs ? $" wave={gs.Waves.Wave + 1}/{gs.Waves.WaveCount} phase={gs.Waves.Phase} score={gs.Score} kills={gs.Kills} hp={gs.Player.Health:0} lives={gs.Lives} state={gs.State} swayers={gs.Atmosphere.Swayers.Count}" : "";
            File.WriteAllText(_shot.Path + ".txt", state + $" mode={Mode} scene={_shot.Scene} fps={_fps:0} draws={Viewport.Stats.DrawCalls} tris={Viewport.Stats.Triangles} backend={GpuBackend.Active}");
            _host.Quit();
        }
    }

    /// <summary>Headless runs for the docs: <c>Bertahan.exe --shot out.png --scene title [--level 2] [--warp 30] [--autoplay] [--time 12] [--frames 30]</c>.</summary>
    private sealed class ShotOptions
    {
        public string Path = "shot.png";
        public string Scene = "title";
        public int Frames = 30;
        public int Level = 1;
        public float Warp;
        public float Time;
        public bool Autoplay;
        public int Quality = 2;
        public double RenderScale = 1.0;
        public string Character = "bapak";
        public string Overlay = "";
        public string? Name;
        public int Retries = Campaign.MaxRetries;
        public (Vector3, Vector3)? Cam;
        public int StartWave = -1;
        public Difficulty Difficulty = Difficulty.Pemberani;

        public static ShotOptions? Parse(string[] args)
        {
            int i = Array.IndexOf(args, "--shot");
            if (i < 0 || i + 1 >= args.Length)
            {
                return null;
            }

            ShotOptions o = new() { Path = System.IO.Path.GetFullPath(args[i + 1]) };
            for (int k = 0; k < args.Length - 1; k++)
            {
                string v = args[k + 1];
                switch (args[k])
                {
                    case "--scene": o.Scene = v; break;
                    case "--frames": o.Frames = int.Parse(v); break;
                    case "--level": o.Level = int.Parse(v); break;
                    case "--warp": o.Warp = float.Parse(v, System.Globalization.CultureInfo.InvariantCulture); break;
                    case "--time": o.Time = float.Parse(v, System.Globalization.CultureInfo.InvariantCulture); break;
                    case "--quality": o.Quality = int.Parse(v); break;
                    case "--render-scale": o.RenderScale = double.Parse(v, System.Globalization.CultureInfo.InvariantCulture); break;
                    case "--char": o.Character = v; break;
                    case "--overlay": o.Overlay = v; break;
                    case "--name": o.Name = v; break;
                    case "--retries": o.Retries = int.Parse(v); break;
                    case "--wave": o.StartWave = int.Parse(v) - 1; break;
                    case "--cam":
                        float[] c = v.Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                        o.Cam = (new Vector3(c[0], c[1], c[2]), new Vector3(c[3], c[4], c[5]));
                        break;
                    case "--difficulty": o.Difficulty = Enum.Parse<Difficulty>(v, true); break;
                }
            }

            o.Autoplay = args.Contains("--autoplay");
            return o;
        }

        private Campaign MakeRun(GameView w) => new()
        {
            PlayerName = Name ?? w.Settings.LastName,
            Character = Character,
            Difficulty = Difficulty,
            Level = Level,
            TotalScore = Level > 1 ? 2150 * (Level - 1) : 0,
            RetriesLeft = Retries,
        };

        public void Setup(GameView w)
        {
            switch (Scene)
            {
                case "opening":
                    w.PlayOpening();
                    for (float t = 0; t < Time; t += 1f / 30f)
                    {
                        w._opening!.Update(1f / 30f);
                        w.Top?.Tick(1f / 30f);
                    }

                    return;
                case "level":
                    w.EnterMenu();
                    w.Run = MakeRun(w);
                    w.PlayLevel();
                    return;
            }

            w.EnterMenu();
            w.Menu!.FixedCamera = Cam;
            for (float t = 0; t < Warp; t += 1f / 30f)
            {
                w.Menu!.Update(1f / 30f);
            }

            w.ToTitle();
            Campaign run = MakeRun(w);
            switch (Scene)
            {
                case "name": w.Show(new NameScreen(w)); break;
                case "difficulty": w.Show(new DifficultyScreen(w, run)); break;
                case "chars": w.Show(new CharacterScreen(w, run)); break;
                case "map":
                    w.Run = run;
                    w.Show(new LevelMapScreen(w));
                    break;
                case "scores": w.Show(new TopScoreScreen(w)); break;
                case "options": w.Show(new OptionsScreen(w)); break;
                case "controls": w.Show(new ControlsScreen(w)); break;
                case "about":
                    AboutScreen about = new(w);
                    w.Show(about);
                    for (float t = 0; t < Time; t += 1f / 30f)
                    {
                        about.Tick(1f / 30f);
                    }

                    break;
                case "village":
                    // just the 3D backdrop, no menu
                    w.ClearScreens();
                    break;
                case "ending":
                    run.TotalScore = 17650;
                    run.TotalKills = 176;
                    w.Run = run;
                    w.Show(new EndingScreen(w));
                    break;
                case "loading":
                    w.Run = run;
                    w.ClearScreens();
                    w.Show(new LoadingScreen(w, run.LevelDef));
                    break;
            }
        }

        /// <summary>Runs once the level exists: fast-forward the fight, then open an overlay.</summary>
        public void AfterSetup(GameView w)
        {
            if (Scene != "level" || w.Session is not { } s)
            {
                return;
            }

            if (StartWave >= 0)
            {
                s.Waves.SkipTo(StartWave);
            }

            for (float t = 0; t < Warp && !s.Finished; t += 1f / 30f)
            {
                InputState input = w._autopilot?.Next(s, 1f / 30f) ?? new InputState { WeaponSlot = -1 };
                s.Update(1f / 30f, input);
            }

            switch (Overlay)
            {
                case "pause": w.Pause(); break;
                case "result" when s.Finished: w.LevelFinished(s); break;
                case "next" when s.Finished:
                    // the result screen's "next level": load another level from a finished one
                    w.LevelFinished(s);
                    w.PlayLevel();
                    break;
                case "preview":
                    // a clean cinematic view for loading screens and docs: no HUD, low camera
                    w._paused = true;
                    w.Hud(null);
                    w.Cursor = Cursor.Default;
                    Vector3 p = s.Player.World;
                    Vector3 back = new(MathF.Sin(s.Camera.Yaw), 0, MathF.Cos(s.Camera.Yaw));
                    s.Camera.Place(p + (back * 9f) + new Vector3(2.5f, 4.5f, 0), p + new Vector3(0, 1.2f, 0) - (back * 4f));
                    break;
            }
        }
    }
}

/// <summary>Shown while the menu village loads at start up.</summary>
public sealed class BootScreen : Screen
{
    public BootScreen(IShell shell) : base(shell)
    {
        Background = Avalonia.Media.Brushes.Black;
        Children.Add(new Image { Source = UI.Assets.Image("loading"), Stretch = Avalonia.Media.Stretch.UniformToFill, Opacity = 0.9 });
        Avalonia.Controls.Image logo = UI.Kit.Picture("logo", 640);
        logo.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
        Children.Add(logo);
        TextBlock t = UI.Kit.Text("Memuat Kampung Damai...", 22, UI.Kit.SunBrush, Avalonia.Media.FontWeight.Black);
        t.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center;
        t.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Bottom;
        t.Margin = new Thickness(0, 0, 0, 60);
        Children.Add(t);
        Opacity = 1;
    }

    public override MenuView? StageView => null;

    public override void OnBack()
    {
    }
}
