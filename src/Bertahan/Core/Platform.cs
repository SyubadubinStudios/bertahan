namespace Bertahan;

/// <summary>What the game needs from whatever hosts it (desktop window or Android activity).</summary>
public interface IGameHost
{
    void SetFullscreen(bool on);

    void Quit();
}

/// <summary>Where the game's read-only files (Assets/, icon.png) live.</summary>
public static class AppPaths
{
    /// <summary>The app folder on desktop; on Android the folder the APK's assets are unpacked to.</summary>
    public static string Root { get; set; } = AppContext.BaseDirectory;

    /// <summary>Phones and tablets: touch controls, Vulkan, lower default quality.</summary>
    public static bool Mobile => OperatingSystem.IsAndroid() || OperatingSystem.IsIOS();

    /// <summary>Show the on-screen touch controls: on phones, or on desktop with BERTAHAN_TOUCH=1 (for testing and store screenshots).</summary>
    public static bool Touch => Mobile || Environment.GetEnvironmentVariable("BERTAHAN_TOUCH") == "1";
}
