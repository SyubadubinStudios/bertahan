using ThreeNet;

namespace Bertahan.Core;

/// <summary>Maps the Rendah / Sedang / Tinggi quality setting onto renderer options.</summary>
public static class Graphics
{
    public static readonly string[] Names = ["Rendah", "Sedang", "Tinggi"];

    public static RendererOptions Options(int quality) => quality switch
    {
        0 => RendererOptions.Default with
        {
            BgraOutput = true,
            MsaaSamples = 1,
            Shadows = true,
            ShadowMapSize = 1024,
            ShadowCascades = 1,
            ShadowDistance = 35,
            ShadowSoftness = 0,
            Bloom = false,
        },
        2 => RendererOptions.Default with
        {
            BgraOutput = true,
            MsaaSamples = 4,
            Shadows = true,
            ShadowMapSize = 4096,
            ShadowCascades = 3,
            ShadowDistance = 70,
            ShadowSoftness = 2,
            Ssao = true,
            Bloom = true,
            BloomIntensity = 0.35f,
            BloomThreshold = 1.2f,
        },
        _ => RendererOptions.Default with
        {
            BgraOutput = true,
            MsaaSamples = 4,
            Shadows = true,
            ShadowMapSize = 2048,
            ShadowCascades = 2,
            ShadowDistance = 55,
            ShadowSoftness = 1,
            Bloom = true,
            BloomIntensity = 0.3f,
            BloomThreshold = 1.3f,
        },
    };

    /// <summary>Resolution multiplier of the 3D view.</summary>
    public static double Scale(int quality) => ScaleOverride ?? (quality == 0 ? (AppPaths.Mobile ? 0.5 : 0.7) : 1.0);

    // Profiling switches (--perf-* arguments), used to find the expensive part of a frame on a device.
    public static bool GpuSkinning;
    public static bool NoShadows;
    public static bool Deferred;
    public static bool NoVsync;
    public static bool NoLights;
    public static double? ScaleOverride;

    public static void ParsePerf(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--perf-gpuskin": GpuSkinning = true; break;
                case "--perf-noshadows": NoShadows = true; break;
                case "--perf-deferred": Deferred = true; break;
                case "--perf-novsync": NoVsync = true; break;
                case "--perf-nolights": NoLights = true; break;
                case "--perf-scale" when i + 1 < args.Length: ScaleOverride = double.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture); break;
            }
        }
    }

    public static RendererOptions Tuned(int quality)
    {
        RendererOptions o = Options(quality);
        if (AppPaths.Mobile)
        {
            // Measured on a Mali-G51: the forward path costs ~6x the deferred one per pixel,
            // and shadows another ~25%. Rendah drops them, every level renders deferred.
            o = o with { RenderPath = RenderPath.Deferred, Shadows = quality > 0 };
        }
        if (NoShadows)
        {
            o = o with { Shadows = false };
        }

        if (Deferred)
        {
            o = o with { RenderPath = RenderPath.Deferred };
        }

        if (NoVsync)
        {
            o = o with { VSync = false };
        }

        return o;
    }
}
