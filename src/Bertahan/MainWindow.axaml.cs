using Avalonia.Controls;

namespace Bertahan;

/// <summary>The desktop window: hosts the <see cref="GameView"/> and gives it fullscreen and quit.</summary>
public partial class MainWindow : Window, IGameHost
{
    public MainWindow() : this([]) { }

    public MainWindow(string[] args)
    {
        InitializeComponent();
        string icon = Path.Combine(AppPaths.Root, "icon.png");
        if (File.Exists(icon))
        {
            Icon = new WindowIcon(icon);
        }

        GameView game = new(args, this);
        Content = game;
        Deactivated += (_, _) => game.Suspend();
        Closing += (_, _) => game.Shutdown();
    }

    public void SetFullscreen(bool on) =>
        WindowState = on ? WindowState.FullScreen : WindowState == WindowState.FullScreen ? WindowState.Normal : WindowState;

    public void Quit() => Close();
}
