using Android.App;
using Android.Content.PM;
using Avalonia.Android;

namespace Bertahan.Android;

/// <summary>
/// The only activity: landscape, keeps itself on rotation and keyboard changes (recreating
/// it would drop the GPU renderer), pauses the fight and saves when the app goes away.
/// </summary>
[Activity(
    Name = "com.subadubinstudios.bertahan.MainActivity",
    Label = "Bertahan!",
    Theme = "@style/BertahanTheme",
    Icon = "@mipmap/ic_launcher",
    RoundIcon = "@mipmap/ic_launcher_round",
    MainLauncher = true,
    Exported = true,
    LaunchMode = LaunchMode.SingleTask,
    ScreenOrientation = ScreenOrientation.SensorLandscape,
    ResizeableActivity = true,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.SmallestScreenSize |
                           ConfigChanges.ScreenLayout | ConfigChanges.UiMode | ConfigChanges.Density |
                           ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden | ConfigChanges.Navigation)]
public sealed class MainActivity : AvaloniaMainActivity, IGameHost
{
    protected override void OnCreate(global::Android.OS.Bundle? savedInstanceState)
    {
        App.MobileHost = this;

        Window?.AddFlags(global::Android.Views.WindowManagerFlags.KeepScreenOn);
        base.OnCreate(savedInstanceState);
    }

    protected override void OnPause()
    {
        App.MobileView?.Background();
        base.OnPause();
    }

    protected override void OnResume()
    {
        base.OnResume();
        App.MobileView?.Resume();
    }

    // always fullscreen on a phone
    public void SetFullscreen(bool on)
    {
    }

    public void Quit()
    {
        App.MobileView?.Shutdown();
        FinishAndRemoveTask();
        Java.Lang.JavaSystem.Exit(0);
    }
}
