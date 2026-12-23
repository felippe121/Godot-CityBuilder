using System;
using System.Collections.Generic;
using Godot;

namespace SynthProcedural;

/// <summary>
/// The audio device of the synthesizer: a fixed pool of voices for short sounds plus a single
/// music lane for loops, so a game never owns an <see cref="AudioStreamPlayer"/> of its own.
/// </summary>
/// <remarks>
/// <see cref="Play"/> is meant to be called from a step, which is a hot path, so it allocates
/// nothing: the pool is a flat array of cached players plus two parallel arrays of priorities and
/// volumes. A free voice wins; otherwise the request steals the voice of the smallest priority,
/// and a request that is not more important than the whole pool is dropped instead of cutting a
/// sound the player is hearing. The music lane is separate on purpose: a loop that a stolen voice
/// would cut is not a loop.
/// </remarks>
public sealed class SynthAudioDevice
{
    // Synthesized banks are process-wide singletons keyed by a stable id: the streams are
    // immutable once baked, so re-baking the same content on re-mount only re-pays the boot
    // spike. Only resources are cached here, never nodes.
    private static readonly Dictionary<string, AudioStreamWav[]> BanksById = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, AudioStreamWav> LoopsById = new(StringComparer.Ordinal);

    private const int NoVoice = -1;

    private readonly Node _owner;
    private AudioStreamPlayer[] _voices = Array.Empty<AudioStreamPlayer>();
    private int[] _priorities = Array.Empty<int>();
    private AudioStreamPlayer? _music;
    private bool _prepared;

    /// <summary>Creates the device on the node that owns the pool; players become its children.</summary>
    /// <param name="owner">Node that parents the voices, usually the game node.</param>
    public SynthAudioDevice(Node owner)
    {
        _owner = owner;
    }

    /// <summary>How many voices the pool holds; zero means no audio was declared.</summary>
    public int VoiceCount => _voices.Length;

    /// <summary>Whether <see cref="Prepare"/> already built the pool.</summary>
    public bool IsPrepared => _prepared;

    /// <summary>Whether the music lane is sounding right now.</summary>
    public bool IsMusicPlaying => _music is not null && _music.IsPlaying();

    /// <summary>Whether the music lane is held by <see cref="SetMusicPaused"/>.</summary>
    public bool IsMusicPaused => _music is not null && _music.StreamPaused;

    /// <summary>Returns the synthesized SFX bank of an id, baking it once per process.</summary>
    /// <param name="id">Stable id of the bank (the game id).</param>
    /// <param name="build">Bakes the bank on a cache miss; must produce a non-null array.</param>
    /// <returns>The shared bank; callers must not mutate it.</returns>
    public static AudioStreamWav[] BankFor(string id, Func<AudioStreamWav[]> build)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(build);
        if (BanksById.TryGetValue(id, out AudioStreamWav[]? bank))
        {
            return bank;
        }

        bank = build();
        BanksById[id] = bank;
        return bank;
    }

    /// <summary>Returns the synthesized looping stream of an id, baking it once per process.</summary>
    /// <param name="id">Stable id of the loop, unique per stream.</param>
    /// <param name="build">Bakes the loop on a cache miss.</param>
    /// <returns>The shared loop stream.</returns>
    public static AudioStreamWav LoopFor(string id, Func<AudioStreamWav> build)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(build);
        if (LoopsById.TryGetValue(id, out AudioStreamWav? stream))
        {
            return stream;
        }

        stream = build();
        LoopsById[id] = stream;
        return stream;
    }

    /// <summary>Returns the music loop of an id from the same process cache as <see cref="LoopFor"/>.</summary>
    /// <param name="id">Stable id of the loop, unique per song.</param>
    /// <param name="build">Bakes the loop on a cache miss.</param>
    /// <returns>The shared loop stream.</returns>
    public static AudioStreamWav MusicFor(string id, Func<AudioStreamWav> build) => LoopFor(id, build);

    /// <summary>
    /// Builds the pool once, from the requested voice count, plus the single music lane.
    /// Idempotent: preparing the same device twice does not double the voices.
    /// </summary>
    /// <param name="voices">Number of voices to build; negative is treated as zero.</param>
    public void Prepare(int voices)
    {
        if (_prepared)
        {
            return;
        }

        _prepared = true;
        SynthBuses.EnsureLayout();
        int count = voices < 0 ? 0 : voices;
        _voices = new AudioStreamPlayer[count];
        _priorities = new int[count];
        for (int index = 0; index < count; index++)
        {
            var player = new AudioStreamPlayer
            {
                Name = $"SynthVoice{index}",
                Bus = SynthBuses.Activities,
                ProcessMode = Node.ProcessModeEnum.Always,
            };
            _owner.AddChild(player);
            _voices[index] = player;
            _priorities[index] = int.MinValue;
        }

        _music = new AudioStreamPlayer
        {
            Name = "SynthMusic",
            Bus = SynthBuses.Music,
            ProcessMode = Node.ProcessModeEnum.Always,
        };
        _owner.AddChild(_music);
    }

    /// <summary>
    /// Plays a stream on a free voice, or steals the least important one. Bigger numbers are more
    /// important, which is how a game says "this jingle outranks the background beep".
    /// </summary>
    /// <param name="stream">Stream to play; <see langword="null"/> plays nothing.</param>
    /// <param name="priority">Importance of the request; the pool must be able to lose it.</param>
    /// <param name="volume">Linear volume in 0..1.</param>
    /// <returns>Whether the stream started.</returns>
    public bool Play(AudioStream? stream, int priority, float volume)
    {
        if (stream is null || _voices.Length == 0)
        {
            return false;
        }

        int slot = FindFreeVoice();
        if (slot == NoVoice)
        {
            slot = FindLeastPriorityVoice();
            if (slot == NoVoice || priority <= _priorities[slot])
            {
                return false;
            }
        }

        AudioStreamPlayer player = _voices[slot];
        player.Stream = stream;
        player.VolumeLinear = volume < 0f ? 0f : (volume > 1f ? 1f : volume);
        player.PitchScale = 1f;
        player.Play();
        _priorities[slot] = priority;
        return true;
    }

    /// <summary>Stops every voice and clears the bookkeeping.</summary>
    public void StopAll()
    {
        for (int index = 0; index < _voices.Length; index++)
        {
            AudioStreamPlayer player = _voices[index];
            if (player.IsPlaying())
            {
                player.Stop();
            }

            player.Stream = null;
            _priorities[index] = int.MinValue;
        }

        StopMusic();
    }

    /// <summary>
    /// Starts the looping music. The stream carries its own loop points, so nothing here is
    /// scheduled per frame; a second call with the same stream is a no-op, which lets a game ask
    /// on every transition without cutting the phrase.
    /// </summary>
    /// <param name="stream">Looping stream; <see langword="null"/> stops music.</param>
    /// <param name="volume">Linear volume in 0..1.</param>
    /// <returns>Whether music is sounding after the call.</returns>
    public bool PlayMusic(AudioStream? stream, float volume)
    {
        if (stream is null)
        {
            StopMusic();
            return false;
        }

        if (_music is null)
        {
            return false;
        }

        _music.VolumeLinear = volume < 0f ? 0f : (volume > 1f ? 1f : volume);
        if (ReferenceEquals(_music.Stream, stream) && (_music.IsPlaying() || _music.StreamPaused))
        {
            _music.StreamPaused = false;
            return true;
        }

        _music.Stream = stream;
        _music.StreamPaused = false;
        _music.Play();
        return true;
    }

    /// <summary>Pauses or resumes the music lane in place, freezing its playback position.</summary>
    /// <param name="paused">Whether to hold the lane.</param>
    public void SetMusicPaused(bool paused)
    {
        if (_music is not null)
        {
            _music.StreamPaused = paused;
        }
    }

    /// <summary>Sets the music lane pitch (and so its playback speed); 1 is the baked tempo.</summary>
    /// <param name="scale">Pitch multiplier, clamped to 0.25..4.</param>
    public void SetMusicPitch(float scale)
    {
        if (_music is not null)
        {
            _music.PitchScale = Math.Clamp(scale, 0.25f, 4f);
        }
    }

    /// <summary>Sets the music lane volume without restarting playback (failure fade-out).</summary>
    /// <param name="volume">Linear volume in 0..1.</param>
    public void SetMusicVolumeLinear(float volume)
    {
        if (_music is not null)
        {
            _music.VolumeLinear = volume < 0f ? 0f : (volume > 1f ? 1f : volume);
        }
    }

    /// <summary>Stops the music lane, keeping the stream assigned so a later call resumes from the top.</summary>
    public void StopMusic()
    {
        if (_music is null || !_music.IsPlaying() && !_music.StreamPaused)
        {
            return;
        }

        _music.Stop();
    }

    /// <summary>
    /// Releases everything before the owner leaves the tree: stops the pool and the music lane
    /// and drops the stream references so no playback outlives the node.
    /// </summary>
    public void Shutdown()
    {
        StopAll();
        if (_music is not null)
        {
            _music.Stream = null;
        }
    }

    private int FindFreeVoice()
    {
        for (int index = 0; index < _voices.Length; index++)
        {
            if (!_voices[index].IsPlaying())
            {
                return index;
            }
        }

        return NoVoice;
    }

    private int FindLeastPriorityVoice()
    {
        if (_voices.Length == 0)
        {
            return NoVoice;
        }

        int least = 0;
        for (int index = 1; index < _voices.Length; index++)
        {
            if (_priorities[index] < _priorities[least])
            {
                least = index;
            }
        }

        return least;
    }
}
