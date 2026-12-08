using System.Numerics;
using ThreeNet;

namespace Bertahan.Core;

/// <summary>A playing sound the caller can stop or fade.</summary>
public interface ISound
{
    void SetVolume(float gain, float pan);

    void Stop();
}

/// <summary>Plays the game's WAV files. Spatial backends place sounds in the world; flat ones get gain and pan from <see cref="AudioManager"/>.</summary>
public interface IAudioBackend : IDisposable
{
    bool Spatial { get; }

    void Load(string name, string path);

    /// <param name="position">World position for spatial backends; null = flat.</param>
    ISound? Play(string name, float gain, float pan, float pitch, bool loop, Vector3? position);

    void SetListener(Vector3 position, Vector3 forward);

    /// <summary>The app went to the background (phones): silence everything until <see cref="Resume"/>.</summary>
    void Pause();

    void Resume();
}

/// <summary>
/// Loads every WAV in Assets/Audio and plays them through a backend: the ThreeNet spatial
/// mixer on desktop, the platform's own player on Android (see <see cref="BackendFactory"/>).
/// Music cross-fades between tracks; sound effects are rate limited so a crowd of zombies
/// cannot flood the mixer.
/// </summary>
public sealed class AudioManager : IDisposable
{
    private const float MinDistance = 3f;
    private const float MaxDistance = 45f;
    private readonly IAudioBackend? _backend;
    private readonly HashSet<string> _clips = [];
    private readonly Dictionary<string, double> _lastPlayed = [];
    private readonly List<(ISound Sound, Vector3 Position, float Gain, float Max)> _loops = [];
    private readonly GameSettings _settings;
    private ISound? _music;
    private ISound? _fadingOut;
    private string? _musicName;
    private float _musicFade = 1f;
    private float _fadeOutGain;
    private double _clock;
    private Vector3 _listener;
    private Vector3 _right = Vector3.UnitX;

    /// <summary>Set by a platform head (Android) whose sound comes from somewhere other than ThreeNet.</summary>
    public static Func<IAudioBackend>? BackendFactory { get; set; }

    public AudioManager(GameSettings settings)
    {
        _settings = settings;
        try
        {
            _backend = BackendFactory?.Invoke() ?? new ThreeNetAudio();
            string dir = Path.Combine(AppPaths.Root, "Assets", "Audio");
            foreach (string file in Directory.EnumerateFiles(dir, "*.wav"))
            {
                string name = Path.GetFileNameWithoutExtension(file);
                _backend.Load(name, file);
                _clips.Add(name);
            }
        }
        catch (Exception exception)
        {
            Unavailable = exception.Message;
            _backend?.Dispose();
            _backend = null;
        }
    }

    public string? Unavailable { get; }

    public bool Available => _backend is not null;

    public string? CurrentMusic => _musicName;

    public void PlayMusic(string name, bool restart = false)
    {
        if (_backend is null || (_musicName == name && !restart) || !_clips.Contains(name))
        {
            return;
        }

        _fadingOut?.Stop();
        _fadingOut = _music;
        _fadeOutGain = _settings.MusicVolume * _musicFade;
        _music = _backend.Play(name, 0f, 0f, 1f, loop: true, null);
        _musicName = name;
        _musicFade = 0f;
    }

    public void StopMusic()
    {
        _fadingOut?.Stop();
        _fadingOut = _music;
        _fadeOutGain = _settings.MusicVolume * _musicFade;
        _music = null;
        _musicName = null;
    }

    /// <summary>Plays a flat (non spatial) sound, e.g. UI and the player's own actions.</summary>
    public void Play(string name, float gain = 1f, float pitch = 1f, double minInterval = 0.03)
    {
        if (_backend is null || !_clips.Contains(name) || !Allow(name, minInterval))
        {
            return;
        }

        _backend.Play(name, gain * _settings.SfxVolume, 0f, pitch, loop: false, null);
    }

    /// <summary>Plays a positional sound in the world.</summary>
    public void PlayAt(string name, Vector3 position, float gain = 1f, float pitch = 1f, double minInterval = 0.05)
    {
        if (_backend is null || !_clips.Contains(name) || !Allow(name, minInterval))
        {
            return;
        }

        if (_backend.Spatial)
        {
            _backend.Play(name, gain * _settings.SfxVolume, 0f, pitch, loop: false, position);
            return;
        }

        (float g, float pan) = Place(position, MaxDistance);
        if (g * gain > 0.01f)
        {
            _backend.Play(name, g * gain * _settings.SfxVolume, pan, pitch, loop: false, null);
        }
    }

    /// <summary>A looping positional sound (fire) the caller stops later.</summary>
    public ISound? Loop(string name, Vector3 position, float gain = 1f)
    {
        if (_backend is null || !_clips.Contains(name))
        {
            return null;
        }

        if (_backend.Spatial)
        {
            return _backend.Play(name, gain * _settings.SfxVolume, 0f, 1f, loop: true, position);
        }

        (float g, float pan) = Place(position, 30f);
        ISound? sound = _backend.Play(name, g * gain * _settings.SfxVolume, pan, 1f, loop: true, null);
        if (sound is not null)
        {
            _loops.Add((sound, position, gain, 30f));
        }

        return sound;
    }

    /// <summary>Distance falloff (inverse, like the spatial mixer) and stereo pan from the listener.</summary>
    private (float Gain, float Pan) Place(Vector3 position, float max)
    {
        Vector3 d = position - _listener;
        float dist = d.Length();
        if (dist >= max)
        {
            return (0f, 0f);
        }

        float gain = MinDistance / MathF.Max(MinDistance, dist);
        float pan = dist > 0.5f ? Math.Clamp(Vector3.Dot(d / dist, _right), -1f, 1f) * 0.8f : 0f;
        return (gain, pan);
    }

    private bool Allow(string name, double minInterval)
    {
        if (_lastPlayed.TryGetValue(name, out double last) && _clock - last < minInterval)
        {
            return false;
        }

        _lastPlayed[name] = _clock;
        return true;
    }

    public void Update(float dt, Vector3 listener, Vector3 forward)
    {
        _clock += dt;
        if (_backend is null)
        {
            return;
        }

        _listener = listener;
        Vector3 flat = new(forward.X, 0f, forward.Z);
        if (flat.LengthSquared() > 1e-4f)
        {
            _right = Vector3.Normalize(Vector3.Cross(Vector3.Normalize(flat), Vector3.UnitY));
        }

        _backend.SetListener(listener, forward);
        for (int i = _loops.Count - 1; i >= 0; i--)
        {
            var (sound, position, gain, max) = _loops[i];
            if (sound is FlatLoop { Stopped: true })
            {
                _loops.RemoveAt(i);
                continue;
            }

            (float g, float pan) = Place(position, max);
            sound.SetVolume(g * gain * _settings.SfxVolume, pan);
        }

        _musicFade = MathF.Min(1f, _musicFade + (dt / 1.5f));
        _music?.SetVolume(_settings.MusicVolume * _musicFade, 0f);
        if (_fadingOut is not null)
        {
            _fadeOutGain -= dt * _settings.MusicVolume / 1.2f;
            if (_fadeOutGain <= 0f)
            {
                _fadingOut.Stop();
                _fadingOut = null;
            }
            else
            {
                _fadingOut.SetVolume(_fadeOutGain, 0f);
            }
        }
    }

    public void Pause() => _backend?.Pause();

    public void Resume() => _backend?.Resume();

    public void Dispose() => _backend?.Dispose();

    /// <summary>Base for flat backends' looping sounds, so finished loops drop out of the update list.</summary>
    public abstract class FlatLoop : ISound
    {
        public bool Stopped { get; private set; }

        public abstract void SetVolume(float gain, float pan);

        public void Stop()
        {
            if (!Stopped)
            {
                Stopped = true;
                OnStop();
            }
        }

        protected abstract void OnStop();
    }
}

/// <summary>The ThreeNet spatial mixer (desktop).</summary>
internal sealed class ThreeNetAudio : IAudioBackend
{
    private readonly AudioEngine _engine;
    private readonly Dictionary<string, AudioClip> _clips = [];

    public ThreeNetAudio()
    {
        _engine = AudioEngine.Open();
        _engine.DopplerFactor = 0f;
    }

    public bool Spatial => true;

    public void Load(string name, string path) => _clips[name] = _engine.LoadClip(path);

    public ISound? Play(string name, float gain, float pan, float pitch, bool loop, Vector3? position)
    {
        if (!_clips.TryGetValue(name, out AudioClip? clip))
        {
            return null;
        }

        SoundOptions options = position is { } at
            ? SoundOptions.At(at, gain, loop) with { MinDistance = 3f, MaxDistance = loop ? 30f : 45f, Rolloff = 1f }
            : SoundOptions.Flat(gain, loop);
        return new Instance(_engine.Play(clip, options with { Pitch = pitch }));
    }

    public void SetListener(Vector3 position, Vector3 forward) => _engine.SetListener(position, forward, Vector3.UnitY);

    public void Pause()
    {
    }

    public void Resume()
    {
    }

    public void Dispose() => _engine.Dispose();

    private sealed class Instance(SoundInstance sound) : ISound
    {
        public void SetVolume(float gain, float pan) => sound.Update(o => o with { Gain = gain });

        public void Stop() => sound.Stop();
    }
}
