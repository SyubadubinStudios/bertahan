using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace Bertahan;

public partial class App : Avalonia.Application
{
    /// <summary>Set by the Android activity before Avalonia starts (fullscreen and quit go through it).</summary>
    public static IGameHost? MobileHost { get; set; }

    /// <summary>The single view on phones, so the activity can pause and save it.</summary>
    public static GameView? MobileView { get; private set; }

    /// <summary>Debug arguments for phones (same as the desktop command line, e.g. a screenshot run), from the launch intent.</summary>
    public static string[] MobileArgs { get; set; } = [];

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow(desktop.Args ?? []);
        }
        else if (ApplicationLifetime is ISingleViewApplicationLifetime single)
        {
            MobileView = new GameView(MobileArgs, MobileHost ?? new NoHost());
            single.MainView = MobileView;
        }

        base.OnFrameworkInitializationCompleted();
    }

    private sealed class NoHost : IGameHost
    {
        public void SetFullscreen(bool on)
        {
        }

        public void Quit()
        {
        }
    }
}
