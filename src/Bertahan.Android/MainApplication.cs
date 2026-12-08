using Android.App;
using Android.Runtime;
using Avalonia;
using Avalonia.Android;

namespace Bertahan.Android;

/// <summary>Starts Avalonia with the shared <see cref="App"/>, after the game files are unpacked.</summary>
[Application(Name = "com.subadubinstudios.bertahan.MainApplication", Label = "Bertahan!", Icon = "@mipmap/ic_launcher", RoundIcon = "@mipmap/ic_launcher_round", AllowBackup = true)]
public sealed class MainApplication : AvaloniaAndroidApplication<App>
{
    public MainApplication(IntPtr javaReference, JniHandleOwnership transfer) : base(javaReference, transfer)
    {
    }

    public override void OnCreate()
    {
        AppPaths.Root = AssetUnpacker.Unpack(this);
        Bertahan.Core.AudioManager.BackendFactory = () => new AndroidAudio();
        // test runs: adb push a one-line args.txt (desktop-style arguments, e.g. a --shot run) to the
        // app's external files folder; it is used once and deleted
        string? external = GetExternalFilesDir(null)?.AbsolutePath;
        string argsFile = Path.Combine(external ?? "", "args.txt");
        if (external is not null && File.Exists(argsFile))
        {
            App.MobileArgs = File.ReadAllText(argsFile).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            File.Delete(argsFile);
        }

        base.OnCreate();
    }

    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder) =>
        base.CustomizeAppBuilder(builder).WithInterFont().LogToTrace();
}
