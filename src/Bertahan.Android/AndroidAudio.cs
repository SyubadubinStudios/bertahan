using System.Numerics;
using Android.Media;
using Bertahan.Core;

namespace Bertahan.Android;

/// <summary>
/// Sound on Android. ThreeNet's mixer cannot start there (its audio output needs an Android
/// context the native core never receives and aborts the process), so effects play through
/// <see cref="SoundPool"/> and the long music tracks stream through <see cref="MediaPlayer"/>.
/// The game computes distance gain and stereo pan itself (<see cref="Bertahan.Core.AudioManager"/>).
/// </summary>
public sealed class AndroidAudio : IAudioBackend
{
    private readonly SoundPool _pool;
    private readonly Dictionary<string, int> _effects = [];
    private readonly Dictionary<string, string> _streams = [];
    private readonly List<Music> _music = [];

    public AndroidAudio()
    {
        AudioAttributes attributes = new AudioAttributes.Builder()
            .SetUsage(AudioUsageKind.Game)!
            .SetContentType(AudioContentType.Sonification)!
            .Build()!;
        _pool = new SoundPool.Builder().SetMaxStreams(24)!.SetAudioAttributes(attributes)!.Build()!;
    }

    public bool Spatial => false;

    public void Load(string name, string path)
    {
        // music is long: stream it instead of decoding it all into memory
        if (name.StartsWith("music_", StringComparison.Ordinal))
        {
            _streams[name] = path;
            return;
        }

        _effects[name] = _pool.Load(path, 1);
    }

    public ISound? Play(string name, float gain, float pan, float pitch, bool loop, Vector3? position)
    {
        if (_streams.TryGetValue(name, out string? path))
        {
            Music music = new(this, path, loop);
            music.SetVolume(gain, pan);
            _music.Add(music);
            return music;
        }

        if (!_effects.TryGetValue(name, out int id))
        {
            return null;
        }

        (float l, float r) = Channels(gain, pan);
        int stream = _pool.Play(id, l, r, loop ? 2 : 1, loop ? -1 : 0, Math.Clamp(pitch, 0.5f, 2f));
        return stream == 0 ? null : loop ? new Effect(_pool, stream) : null;
    }

    private static (float Left, float Right) Channels(float gain, float pan)
    {
        float g = Math.Clamp(gain, 0f, 1f);
        return (g * MathF.Min(1f, 1f - pan), g * MathF.Min(1f, 1f + pan));
    }

    public void SetListener(Vector3 position, Vector3 forward)
    {
    }

    public void Pause()
    {
        _pool.AutoPause();
        foreach (Music m in _music)
        {
            m.Pause();
        }
    }

    public void Resume()
    {
        _pool.AutoResume();
        foreach (Music m in _music)
        {
            m.Resume();
        }
    }

    public void Dispose()
    {
        foreach (Music m in _music.ToArray())
        {
            m.Stop();
        }

        _pool.Release();
    }

    private sealed class Effect(SoundPool pool, int stream) : Bertahan.Core.AudioManager.FlatLoop
    {
        public override void SetVolume(float gain, float pan)
        {
            (float l, float r) = Channels(gain, pan);
            pool.SetVolume(stream, l, r);
        }

        protected override void OnStop() => pool.Stop(stream);
    }

    private sealed class Music : ISound
    {
        private readonly AndroidAudio _owner;
        private MediaPlayer? _player;

        public Music(AndroidAudio owner, string path, bool loop)
        {
            _owner = owner;
            try
            {
                _player = new MediaPlayer();
                _player.SetAudioAttributes(new AudioAttributes.Builder().SetUsage(AudioUsageKind.Game)!.SetContentType(AudioContentType.Music)!.Build()!);
                _player.SetDataSource(path);
                _player.Looping = loop;
                _player.Prepare();
                _player.SetVolume(0f, 0f);
                _player.Start();
            }
            catch (Exception)
            {
                _player?.Release();
                _player = null;
            }
        }

        public void SetVolume(float gain, float pan)
        {
            (float l, float r) = Channels(gain, pan);
            _player?.SetVolume(l, r);
        }

        public void Pause()
        {
            if (_player?.IsPlaying == true)
            {
                _player.Pause();
            }
        }

        public void Resume() => _player?.Start();

        public void Stop()
        {
            if (_player is null)
            {
                return;
            }

            _player.Stop();
            _player.Release();
            _player = null;
            _owner._music.Remove(this);
        }
    }
}
