using System;
using Godot;

namespace SynthProcedural;

/// <summary>
/// Small interactive demo of the procedural synthesizer: an E-minor music loop with a verse and
/// a chorus plays on boot, Space cycles the 20 sound effects, M switches the music loop, E
/// toggles the held engine loop and S mutes everything.
/// </summary>
public partial class SynthDemo : Control
{
    private const float MusicVolume = 0.34f;
    private const float EngineVolume = 0.42f;
    private const float SfxVolume = 0.86f;
    private const int Voices = 6;

    private static readonly string[] MusicNames = ["Em verse+chorus", "Em chorus only", "Em verse only"];

    private SynthAudioDevice _device = null!;
    private AudioStreamWav[] _sfx = Array.Empty<AudioStreamWav>();
    private AudioStreamWav? _engineLoop;
    private AudioStreamPlayer? _enginePlayer;
    private Label? _status;
    private int _sfxIndex = -1;
    private int _musicIndex = -1;
    private bool _musicOn;
    private bool _engineOn;
    private bool _soundOn = true;

    public override void _Ready()
    {
        SynthBuses.EnsureLayout();
        _device = new SynthAudioDevice(this);
        _device.Prepare(Voices);
        _sfx = SynthAudioDevice.BankFor("synth_demo", ProceduralSynth.BakeSfxBank);
        _engineLoop = SynthAudioDevice.LoopFor("synth_demo:engine_loop", ProceduralSynth.BuildEngineLoop);
        _enginePlayer = new AudioStreamPlayer
        {
            Name = "EngineLoop",
            Bus = SynthBuses.Activities,
            ProcessMode = Node.ProcessModeEnum.Always,
        };
        AddChild(_enginePlayer);
        _status = GetNodeOrNull<Label>("%Status");
        PlayNextMusic();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
        {
            return;
        }

        switch (key.Keycode)
        {
            case Key.Space:
                PlayNextSfx();
                break;
            case Key.M:
                ToggleMusic();
                break;
            case Key.E:
                ToggleEngine();
                break;
            case Key.S:
                ToggleSound();
                break;
            default:
                return;
        }

        GetViewport().SetInputAsHandled();
    }

    public override void _ExitTree()
    {
        _device?.Shutdown();
        if (_enginePlayer is not null)
        {
            _enginePlayer.Stop();
            _enginePlayer.Stream = null;
            _enginePlayer.QueueFree();
            _enginePlayer = null;
        }
    }

    private void PlayNextSfx()
    {
        if (!_soundOn || _sfx.Length == 0)
        {
            UpdateStatus("sound is off (S)");
            return;
        }

        _sfxIndex = (_sfxIndex + 1) % _sfx.Length;
        var name = (ProceduralSynth.Sfx)_sfxIndex;
        _device.Play(_sfx[_sfxIndex], 8, SfxVolume);
        UpdateStatus($"sfx {(int)name} {name}");
    }

    private void ToggleMusic()
    {
        if (_musicOn)
        {
            _device.StopMusic();
            _musicOn = false;
            UpdateStatus("music off");
            return;
        }

        PlayNextMusic();
    }

    private void PlayNextMusic()
    {
        if (!_soundOn)
        {
            _device.StopMusic();
            _musicOn = false;
            UpdateStatus("sound is off (S)");
            return;
        }

        _musicIndex = (_musicIndex + 1) % MusicNames.Length;
        MusicSpec spec = _musicIndex switch
        {
            1 => MusicPresets.EmChorusLoop(),
            2 => MusicPresets.EmVerseLoop(),
            _ => MusicPresets.EmVerseChorusLoop(),
        };
        int index = _musicIndex;
        AudioStreamWav stream = SynthAudioDevice.MusicFor($"synth_demo:music{index}", () => ProceduralSynth.BuildMusicLoop(spec));
        _device.PlayMusic(stream, MusicVolume);
        _musicOn = true;
        UpdateStatus($"music {MusicNames[index]}");
    }

    private void ToggleEngine()
    {
        _engineOn = !_engineOn;
        if (_enginePlayer is null || _engineLoop is null)
        {
            return;
        }

        if (_engineOn && _soundOn)
        {
            _enginePlayer.Stream = _engineLoop;
            _enginePlayer.VolumeLinear = EngineVolume;
            _enginePlayer.Play();
        }
        else
        {
            _enginePlayer.Stop();
        }

        UpdateStatus(_engineOn ? "engine loop on (held)" : "engine loop off");
    }

    private void ToggleSound()
    {
        _soundOn = !_soundOn;
        if (!_soundOn)
        {
            _device.StopAll();
            _enginePlayer?.Stop();
            _musicOn = false;
            UpdateStatus("sound off");
            return;
        }

        PlayNextMusic();
    }

    private void UpdateStatus(string last)
    {
        if (_status is null)
        {
            return;
        }

        _status.Text =
            "PROCEDURAL SYNTH DEMO\n\n" +
            "Space  next sound effect (20)\n" +
            "M      next music loop (E minor)\n" +
            "E      toggle engine loop\n" +
            "S      toggle sound\n\n" +
            $"last: {last}\n" +
            $"sound: {(_soundOn ? "on" : "off")}   music: {(_musicOn && _musicIndex >= 0 ? MusicNames[_musicIndex] : "off")}   engine: {(_engineOn ? "on" : "off")}";
    }
}
