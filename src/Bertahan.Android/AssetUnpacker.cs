using Android.Content;
using Android.Content.Res;

namespace Bertahan.Android;

/// <summary>
/// The game reads models, sounds and pictures as plain files (ThreeNet and Avalonia want
/// paths), but on Android they sit inside the APK. The first start after an install or
/// update copies assets/Assets/** to files/game/Assets once; later starts reuse it.
/// </summary>
public static class AssetUnpacker
{
    public static string Unpack(Context context)
    {
        string root = Path.Combine(context.FilesDir!.AbsolutePath, "game");
        string stamp = Path.Combine(root, ".stamp");
        string version = Stamp(context);
        if (File.Exists(stamp) && File.ReadAllText(stamp) == version)
        {
            return root;
        }

        string target = Path.Combine(root, "Assets");
        if (Directory.Exists(target))
        {
            Directory.Delete(target, recursive: true);
        }

        Copy(context.Assets!, "Assets", target);
        File.WriteAllText(stamp, version);
        return root;
    }

    /// <summary>Changes with every install or update of the APK.</summary>
    private static string Stamp(Context context)
    {
        var info = context.PackageManager!.GetPackageInfo(context.PackageName!, 0)!;
        long code = OperatingSystem.IsAndroidVersionAtLeast(28) ? info.LongVersionCode : info.VersionCode;
        return $"{code}-{info.LastUpdateTime}";
    }

    private static void Copy(AssetManager assets, string from, string to)
    {
        string[] entries = assets.List(from) ?? [];
        Directory.CreateDirectory(to);
        foreach (string name in entries)
        {
            string src = from + "/" + name;
            string dst = Path.Combine(to, name);
            // a folder lists children; a file lists nothing
            if ((assets.List(src) ?? []).Length > 0)
            {
                Copy(assets, src, dst);
                continue;
            }

            using Stream input = assets.Open(src);
            using FileStream output = File.Create(dst);
            input.CopyTo(output);
        }
    }
}
