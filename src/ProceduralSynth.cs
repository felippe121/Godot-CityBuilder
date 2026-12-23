using System;
using Godot;

namespace SynthProcedural;

/// <summary>
/// Procedural audio synthesized in code: a PCM16 bank
/// of menu, engine, flight, pickup, hazard and jingle effects, a dedicated held engine loop whose
/// volume follows thrust, and seamless ambient electronic music loops composed from a
/// <see cref="MusicSpec"/> (key, tempo, chord progression and verse/chorus sections) over the
/// original pad, bass, arpeggio, kick, hat and lead instruments. No external audio asset is
/// loaded; the same code always bakes the same bytes (every noise source is a fixed seed).
/// </summary>
/// <remarks>
/// The mixing core is engine-agnostic C# over <c>float[]</c> buffers; only <see cref="Wav"/>
/// touches the Godot API (it wraps the buffer in an <see cref="AudioStreamWav"/>). Porting to a
/// different audio backend means replacing that one method and keeping everything else.
/// </remarks>
public static class ProceduralSynth
{
    /// <summary>Sample rate of every stream this class generates (PCM16 mono).</summary>
    public const int SampleRate = 22050;

    /// <summary>Number of entries in the sound-effect bank returned by <see cref="BakeSfxBank"/>.</summary>
    public const int SfxCount = 20;

    /// <summary>Sound effects of the bank, in bank index order.</summary>
    public enum Sfx
    {
        UiMenu = 0,
        UiConfirm = 1,
        UiBack = 2,
        Launch = 3,
        Scrape = 4,
        Impact = 5,
        Crystal = 6,
        Artifact = 7,
        Fuel = 8,
        Repair = 9,
        StarMap = 10,
        LowFuel = 11,
        Deny = 12,
        Respawn = 13,
        Checkpoint = 14,
        Alien = 15,
        Hazard = 16,
        Explosion = 17,
        SectorClear = 18,
        Treasure = 19,
    }

    /// <summary>
    /// Bakes the 20 sound effects once: short, non-looping PCM16 streams with envelopes and
    /// sine, triangle, soft square and filtered-noise waves.
    /// </summary>
    /// <returns>A new bank in <see cref="Sfx"/> index order; the caller owns it.</returns>
    public static AudioStreamWav[] BakeSfxBank()
    {
        var bank = new AudioStreamWav[SfxCount];
        bank[(int)Sfx.UiMenu] = ShortFx(0.08f, mix => AddSweep(mix, 0, 0.07f, 880f, 1040f, 0.22f, 0));
        bank[(int)Sfx.UiConfirm] = ShortFx(0.27f, mix => AddSequence(mix, 0, [659.25f, 987.77f, 1318.5f], 0.065f, 0.3f, 0));
        bank[(int)Sfx.UiBack] = ShortFx(0.15f, mix => AddSweep(mix, 0, 0.13f, 540f, 330f, 0.24f, 0));
        bank[(int)Sfx.Launch] = ShortFx(0.72f, mix =>
        {
            AddSweep(mix, 0, 0.55f, 80f, 260f, 0.34f, 0);
            AddSweep(mix, 0, 0.55f, 120f, 390f, 0.16f, 1);
            AddNoise(mix, 0, 0.6f, 0.22f, 0xA11CEu, 0.86f);
            AddBell(mix, (int)(0.12f * SampleRate), 0.5f, 587.33f, 0.16f);
            AddBell(mix, (int)(0.22f * SampleRate), 0.5f, 880f, 0.14f);
        });
        bank[(int)Sfx.Scrape] = ShortFx(0.11f, mix =>
        {
            AddNoise(mix, 0, 0.1f, 0.28f, 0x5C4A9Eu, 0.35f);
            AddSweep(mix, 0, 0.1f, 300f, 220f, 0.16f, 1);
        });
        bank[(int)Sfx.Impact] = ShortFx(0.4f, mix =>
        {
            AddSweep(mix, 0, 0.32f, 150f, 44f, 0.55f, 0);
            AddNoise(mix, 0, 0.22f, 0.42f, 0x1A9C7u, 0.72f);
            AddBell(mix, 0, 0.22f, 196f, 0.2f);
        });
        bank[(int)Sfx.Crystal] = ShortFx(0.36f, mix => AddSequence(mix, 0, [1046.5f, 1568f], 0.065f, 0.28f, 0));
        bank[(int)Sfx.Artifact] = ShortFx(0.48f, mix => AddSequence(mix, 0, [739.99f, 987.77f, 1318.5f], 0.075f, 0.3f, 0));
        bank[(int)Sfx.Fuel] = ShortFx(0.42f, mix =>
        {
            AddSequence(mix, 0, [329.63f, 659.25f, 987.77f], 0.07f, 0.28f, 1);
            AddNoise(mix, 0, 0.2f, 0.07f, 0xF0E1u, 0.9f);
        });
        bank[(int)Sfx.Repair] = ShortFx(0.42f, mix => AddSequence(mix, 0, [523.25f, 659.25f, 783.99f], 0.085f, 0.27f, 0));
        bank[(int)Sfx.StarMap] = ShortFx(1.05f, mix =>
        {
            AddSequence(mix, 0, [523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f, 1568f], 0.08f, 0.27f, 0);
            AddBell(mix, (int)(0.28f * SampleRate), 0.7f, 1046.5f, 0.2f);
            AddBell(mix, (int)(0.38f * SampleRate), 0.65f, 1318.5f, 0.18f);
            AddNoise(mix, (int)(0.05f * SampleRate), 0.6f, 0.05f, 0x57A4u, 0.95f);
        });
        bank[(int)Sfx.LowFuel] = ShortFx(0.34f, mix =>
        {
            AddSweep(mix, 0, 0.1f, 880f, 880f, 0.22f, 2);
            AddSweep(mix, (int)(0.14f * SampleRate), 0.1f, 880f, 880f, 0.2f, 2);
        });
        bank[(int)Sfx.Deny] = ShortFx(0.24f, mix =>
        {
            AddSweep(mix, 0, 0.11f, 196f, 155f, 0.26f, 2);
            AddSweep(mix, (int)(0.12f * SampleRate), 0.11f, 155f, 110f, 0.24f, 2);
        });
        bank[(int)Sfx.Respawn] = ShortFx(0.44f, mix => AddSequence(mix, 0, [329.63f, 440f, 659.25f], 0.1f, 0.27f, 1));
        bank[(int)Sfx.Checkpoint] = ShortFx(0.55f, mix =>
        {
            AddSequence(mix, 0, [440f, 659.25f, 880f], 0.1f, 0.28f, 0);
            AddBell(mix, (int)(0.2f * SampleRate), 0.34f, 1318.5f, 0.16f);
        });
        bank[(int)Sfx.Alien] = ShortFx(0.35f, mix =>
        {
            AddSweep(mix, 0, 0.16f, 460f, 220f, 0.26f, 1);
            AddSweep(mix, (int)(0.13f * SampleRate), 0.18f, 340f, 150f, 0.22f, 2);
        });
        bank[(int)Sfx.Hazard] = ShortFx(0.42f, mix =>
        {
            AddNoise(mix, 0, 0.34f, 0.34f, 0x7A2Du, 0.55f);
            AddSweep(mix, 0, 0.3f, 170f, 70f, 0.3f, 2);
        });
        bank[(int)Sfx.Explosion] = ShortFx(1.1f, mix =>
        {
            AddNoise(mix, 0, 0.92f, 0.62f, 0xB00Bu, 0.68f);
            AddNoise(mix, 0, 0.6f, 0.3f, 0xB00Cu, 0.2f);
            AddSweep(mix, 0, 0.8f, 110f, 28f, 0.5f, 0);
        });
        bank[(int)Sfx.SectorClear] = ShortFx(1.3f, mix =>
        {
            AddSequence(mix, 0, [523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f, 1568f], 0.09f, 0.27f, 0);
            AddBell(mix, (int)(0.5f * SampleRate), 0.7f, 1046.5f, 0.16f);
        });
        bank[(int)Sfx.Treasure] = ShortFx(1.9f, mix =>
        {
            AddSequence(mix, 0, [392f, 523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f, 1568f], 0.1f, 0.27f, 0);
            AddBell(mix, (int)(0.7f * SampleRate), 0.9f, 783.99f, 0.2f);
            AddBell(mix, (int)(0.82f * SampleRate), 0.9f, 1046.5f, 0.18f);
            AddBell(mix, (int)(0.94f * SampleRate), 0.85f, 1318.5f, 0.16f);
            AddNoise(mix, (int)(0.6f * SampleRate), 0.9f, 0.05f, 0x7EA5u, 0.96f);
        });
        return bank;
    }

    /// <summary>A noisy low rumble that loops without a silent gap; play it held and fade its volume.</summary>
    /// <returns>A one-second looping PCM16 stream.</returns>
    public static AudioStreamWav BuildEngineLoop()
    {
        int loopSamples = SampleRate;
        int fade = (int)(0.06f * SampleRate);
        int generated = loopSamples + fade;
        var raw = new float[generated];
        uint state = 0xE4614E5u;
        float low = 0f;
        float band = 0f;
        float phaseA = 0f;
        float phaseB = 0f;
        for (int index = 0; index < generated; index++)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            float white = ((state & 0xFFFF) / 32768f) - 1f;
            low += (white - low) * 0.035f;
            band += (white - band) * 0.22f;
            phaseA += 54f / SampleRate;
            phaseB += 81f / SampleRate;
            float pulse = 0.45f + (0.55f * (0.5f + (0.5f * MathF.Sin(index / (float)SampleRate * MathF.Tau * 2f))));
            float value = (low * 1.6f) + ((band - low) * 0.16f) + (MathF.Sin(phaseA * MathF.Tau) * 0.22f) + (MathF.Sin(phaseB * MathF.Tau) * 0.08f);
            raw[index] = value * pulse * 0.5f;
        }

        // Wrap the extra fade window into the head: the loop point then continues the signal that
        // was playing at loopSamples-1 instead of jumping back to a cold start.
        for (int index = 0; index < fade; index++)
        {
            float t = index / (float)fade;
            float a = raw[index];
            float b = raw[loopSamples + index];
            raw[index] = (a * t) + (b * (1f - t));
        }

        var mix = new float[loopSamples];
        Array.Copy(raw, mix, loopSamples);
        float peak = 0.001f;
        for (int index = 0; index < loopSamples; index++)
        {
            peak = MathF.Max(peak, MathF.Abs(mix[index]));
        }

        float gain = 0.72f / peak;
        for (int index = 0; index < loopSamples; index++)
        {
            mix[index] *= gain;
        }

        return Wav(mix, loop: true);
    }

    /// <summary>
    /// Converts a mono float buffer (-1..1) into a PCM16 stream. This is the only method that
    /// touches the Godot API: a port to another audio backend replaces it and keeps the rest.
    /// </summary>
    /// <param name="buffer">Mono samples in -1..1; out-of-range values are clamped.</param>
    /// <param name="loop">Whether the stream loops forward over the whole buffer.</param>
    /// <returns>The playable stream.</returns>
    public static AudioStreamWav Wav(float[] buffer, bool loop)
    {
        int samples = buffer.Length;
        var data = new byte[samples * 2];
        for (int index = 0; index < samples; index++)
        {
            short value = (short)(Math.Clamp(buffer[index], -1f, 1f) * short.MaxValue);
            data[index * 2] = (byte)(value & 0xFF);
            data[(index * 2) + 1] = (byte)((value >> 8) & 0xFF);
        }

        var wav = new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = SampleRate,
            Stereo = false,
            Data = data,
        };
        if (loop)
        {
            wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            wav.LoopBegin = 0;
            wav.LoopEnd = samples;
        }
        else
        {
            wav.LoopMode = AudioStreamWav.LoopModeEnum.Disabled;
        }

        return wav;
    }

    // ------------------------------------------------------------
    // PCM helpers
    // ------------------------------------------------------------

    private static float Wave(int wave, float phase)
    {
        float cycle = phase - MathF.Floor(phase);
        return wave switch
        {
            0 => MathF.Sin(cycle * MathF.Tau),
            1 => (2f * MathF.Abs((2f * (cycle - MathF.Floor(cycle + 0.5f))))) - 1f,
            2 => MathF.Tanh(MathF.Sin(cycle * MathF.Tau) * 2.6f) * 0.8f,
            _ => (2f * cycle) - 1f,
        };
    }

    private static void AddSweep(float[] mix, int start, float duration, float fromHz, float toHz, float volume, int wave, float attack = 0.004f, bool decay = true)
    {
        int offset = Math.Max(0, start);
        int samples = Math.Min((int)(duration * SampleRate), mix.Length - offset);
        if (samples <= 0)
        {
            return;
        }

        float phase = 0f;
        float frequency = fromHz;
        for (int index = 0; index < samples; index++)
        {
            float t = index / (float)samples;
            frequency = fromHz + ((toHz - fromHz) * t);
            phase += frequency / SampleRate;
            float fadeIn = attack > 0f ? MathF.Min(1f, (index / (float)SampleRate) / attack) : 1f;
            float fadeOut = decay ? MathF.Pow(1f - t, 1.5f) : MathF.Min(1f, (samples - index) / (SampleRate * 0.02f));
            mix[offset + index] += Wave(wave, phase) * volume * fadeIn * fadeOut;
        }
    }

    private static void AddBell(float[] mix, int start, float duration, float hz, float volume)
    {
        int offset = Math.Max(0, start);
        int samples = Math.Min((int)(duration * SampleRate), mix.Length - offset);
        for (int index = 0; index < samples; index++)
        {
            float time = index / (float)SampleRate;
            float t = index / (float)samples;
            float attack = MathF.Min(1f, time / 0.004f);
            float envelope = attack * MathF.Pow(1f - t, 2.2f);
            float phase = hz * time;
            float value = MathF.Sin(phase * MathF.Tau)
                + (0.34f * MathF.Sin(phase * 2f * MathF.Tau) * MathF.Exp(-time * 10f))
                + (0.14f * MathF.Sin(phase * 3.01f * MathF.Tau) * MathF.Exp(-time * 14f));
            mix[offset + index] += value * volume * envelope;
        }
    }

    private static void AddNoise(float[] mix, int start, float duration, float volume, uint seed, float smoothing)
    {
        int offset = Math.Max(0, start);
        int samples = Math.Min((int)(duration * SampleRate), mix.Length - offset);
        if (samples <= 0)
        {
            return;
        }

        uint state = seed | 1u;
        float low = 0f;
        for (int index = 0; index < samples; index++)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            float white = ((state & 0xFFFF) / 32768f) - 1f;
            low += (white - low) * (1f - smoothing);
            float t = index / (float)samples;
            float envelope = MathF.Min(1f, index / (SampleRate * 0.003f)) * MathF.Pow(1f - t, 1.6f);
            mix[offset + index] += low * volume * envelope;
        }
    }

    private static void AddSequence(float[] mix, int start, float[] notes, float step, float volume, int wave)
    {
        int position = start;
        for (int index = 0; index < notes.Length; index++)
        {
            AddBell(mix, position, step * 1.9f, notes[index], volume);
            position += (int)(step * SampleRate);
        }
    }

    private static AudioStreamWav ShortFx(float seconds, Action<float[]> compose)
    {
        var buffer = new float[Math.Max(1, (int)(seconds * SampleRate))];
        compose(buffer);
        return Wav(buffer, loop: false);
    }

    // ------------------------------------------------------------
    // MUSIC: loops composed from a MusicSpec over the original instruments
    // ------------------------------------------------------------

    /// <summary>
    /// Builds the seamless music loop described by <paramref name="spec"/>: pad, bass, arpeggio,
    /// kick, hats and an optional lead line per section, edge-faded and peak-normalized so the
    /// loop seam is silent-free. Compose a new song by filling the spec (root note, minor/major,
    /// BPM, chord degrees, verse/chorus sections); never rewrite the instruments below, they are
    /// the timbre of the synthesizer.
    /// </summary>
    /// <param name="spec">Key, tempo, volumes, chord progression and sections of the loop.</param>
    /// <returns>A looping PCM16 stream of the whole song.</returns>
    public static AudioStreamWav BuildMusicLoop(MusicSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        float beat = 60f / Math.Max(1f, spec.Bpm);
        float barSeconds = beat * 4f;
        int totalBars = Math.Max(1, spec.TotalBars);
        int total = (int)MathF.Round(totalBars * barSeconds * SampleRate);
        var mix = new float[total];
        int[] scale = spec.Minor ? [0, 2, 3, 5, 7, 8, 10] : [0, 2, 4, 5, 7, 9, 11];
        uint noise = (uint)(0x1234 + (spec.Seed * 7919));
        int barIndex = 0;
        for (int sectionIndex = 0; sectionIndex < spec.Sections.Length; sectionIndex++)
        {
            MusicSection section = spec.Sections[sectionIndex];
            int[] progression = section.ChordDegrees ?? spec.ChordDegrees;
            if (progression.Length == 0)
            {
                progression = [0];
            }

            float energy = Math.Clamp(section.Energy, 0f, 1f);
            for (int barInSection = 0; barInSection < Math.Max(1, section.Bars); barInSection++, barIndex++)
            {
                int start = (int)MathF.Round(barIndex * barSeconds * SampleRate);
                int length = Math.Min((int)MathF.Round(barSeconds * SampleRate), total - start);
                int degree = progression[barInSection % progression.Length];
                int[] chordSemitones = new int[3];
                for (int note = 0; note < 3; note++)
                {
                    int stepped = degree + (note * 2);
                    chordSemitones[note] = scale[stepped % 7] + (12 * (stepped / 7));
                }

                float[] chordHz =
                [
                    spec.RootHz * MathF.Pow(2f, chordSemitones[0] / 12f),
                    spec.RootHz * MathF.Pow(2f, chordSemitones[1] / 12f),
                    spec.RootHz * MathF.Pow(2f, chordSemitones[2] / 12f),
                    spec.RootHz * MathF.Pow(2f, (chordSemitones[0] + 12) / 12f),
                ];
                AddPad(mix, start, length, chordHz, spec.PadVolume, spec.Seed + barIndex);

                int bassSemitone = chordSemitones[0];
                while (bassSemitone > 7)
                {
                    bassSemitone -= 12;
                }

                float bassHz = spec.RootHz * MathF.Pow(2f, bassSemitone / 12f);
                if (section.HatOn)
                {
                    // Seções com percussão: o baixo anda em colcheias, como os chimbais, com acento
                    // nos tempos do kick (1 e 3) e uma oitava acima nos contratempos. Mesmo AddBass.
                    int eighthSamples = (int)(beat * 0.5f * SampleRate);
                    for (int step = 0; step < 8; step++)
                    {
                        float accent = step is 0 or 4 ? 1f : step is 2 or 6 ? 0.8f : 0.55f;
                        float hz = step % 4 == 2 ? bassHz * 2f : bassHz;
                        AddBass(mix, start + (step * eighthSamples), (int)(eighthSamples * 1.4f), hz, spec.BassVolume, accent);
                    }
                }
                else
                {
                    AddBass(mix, start, (int)(beat * SampleRate), bassHz, spec.BassVolume, 1);
                    AddBass(mix, start + (int)(beat * 2f * SampleRate), (int)(beat * SampleRate), bassHz, spec.BassVolume, 0.82f);
                    if (barIndex % 2 == 1)
                    {
                        AddBass(mix, start + (int)(beat * 3.5f * SampleRate), (int)(beat * 0.5f * SampleRate), bassHz * 1.5f, spec.BassVolume * 0.55f, 1);
                    }
                }

                float[] arpNotes =
                [
                    chordHz[0] * 2f,
                    chordHz[1] * 2f,
                    chordHz[2] * 2f,
                    chordHz[0] * 4f,
                    chordHz[1] * 4f,
                    chordHz[2] * 4f,
                ];
                int stepCount = Math.Clamp(section.ArpSteps, 0, 16);
                if (stepCount > 0)
                {
                    int[] pattern = ArpPatternFor(sectionIndex);
                    float stepSeconds = barSeconds / stepCount;
                    for (int step = 0; step < stepCount; step++)
                    {
                        int patternIndex = pattern[(step + (barInSection * (barInSection % 2 == 0 ? 0 : 3))) % pattern.Length];
                        float hz = arpNotes[patternIndex % arpNotes.Length];
                        int noteStart = start + (int)MathF.Round(step * stepSeconds * SampleRate);
                        int noteLength = Math.Min((int)(stepSeconds * 1.65f * SampleRate), total - noteStart);
                        if (noteLength > 8 && step % (stepCount == 8 ? 1 : 2) == 0 || step % 4 == 1)
                        {
                            AddPluck(mix, noteStart, noteLength, hz, spec.ArpVolume * energy * (step % 2 == 0 ? 1f : 0.72f));
                        }
                    }
                }

                AddLead(mix, start, length, barSeconds, chordHz, section, spec, energy, total);
                AddExtraLayers(mix, start, barSeconds, chordHz, section, spec, energy, total);

                float kickVolume = spec.KickVolume * energy;
                if (section.KickOn && kickVolume > 0f)
                {
                    AddKick(mix, start, 0.17f, kickVolume);
                    AddKick(mix, start + (int)(beat * 2f * SampleRate), 0.15f, kickVolume * 0.76f);
                    if (barIndex % 4 == 3)
                    {
                        AddKick(mix, start + (int)(beat * 3.5f * SampleRate), 0.12f, kickVolume * 0.55f);
                    }
                }

                float hatVolume = spec.HatVolume * energy;
                if (section.HatOn && hatVolume > 0f)
                {
                    int eighth = (int)(beat * 0.5f * SampleRate);
                    for (int step = 0; step < 8; step++)
                    {
                        noise = (noise * 1664525u) + 1013904223u;
                        AddHat(mix, start + (step * eighth), 0.035f, hatVolume * ((step % 2 == 0) ? 0.7f : 1f), noise);
                    }
                }
            }
        }

        // A short edge fade removes any residual tail at the loop seam while keeping the pad
        // attack and release envelopes of every bar inside their own bar.
        int seam = (int)(0.02f * SampleRate);
        for (int index = 0; index < seam; index++)
        {
            float fadeGain = index / (float)seam;
            mix[index] *= fadeGain;
            mix[total - 1 - index] *= fadeGain;
        }

        float peak = 0.001f;
        for (int index = 0; index < total; index++)
        {
            peak = MathF.Max(peak, MathF.Abs(mix[index]));
        }

        float gain = 0.86f / peak;
        for (int index = 0; index < total; index++)
        {
            mix[index] *= gain;
        }

        return Wav(mix, loop: true);
    }

    private static int[] ArpPatternFor(int sectionIndex)
    {
        int[] result;
        switch (sectionIndex % 5)
        {
            case 0:
                result = [0, 1, 2, 3, 2, 1, 0, 2, 1, 2, 3, 4, 3, 2, 1, 0];
                break;
            case 1:
                result = [0, 2, 1, 3, 0, 2, 4, 3, 1, 3, 2, 4, 1, 2, 3, 2];
                break;
            case 2:
                result = [0, 1, 2, 3, 4, 3, 2, 1];
                break;
            case 3:
                result = [0, 3, 2, 4, 1, 3, 2, 5, 0, 3, 4, 2, 1, 4, 3, 2];
                break;
            default:
                result = [0, 2, 1, 4, 2, 3, 1, 4, 0, 2, 3, 5, 4, 2, 1, 0];
                break;
        }

        return result;
    }

    private static void AddLead(float[] mix, int start, int length, float barSeconds, float[] chordHz, MusicSection section, MusicSpec spec, float energy, int total)
    {
        if (section.LeadNotes is null || section.LeadNotes.Length == 0 || energy <= 0f)
        {
            return;
        }

        int steps = section.LeadNotes.Length;
        float stepSeconds = barSeconds / steps;
        float[] leadNotes =
        [
            chordHz[0] * 4f,
            chordHz[1] * 4f,
            chordHz[2] * 4f,
            chordHz[0] * 4f,
            chordHz[1] * 8f,
        ];
        for (int step = 0; step < steps; step++)
        {
            int note = section.LeadNotes[step];
            if (note < 0)
            {
                continue;
            }

            int noteStart = start + (int)MathF.Round(step * stepSeconds * SampleRate);
            int noteLength = Math.Min(Math.Min((int)(stepSeconds * 1.9f * SampleRate), total - noteStart), length - (noteStart - start));
            if (noteLength > 8)
            {
                float leadHz = leadNotes[Math.Clamp(note, 0, leadNotes.Length - 1)];
                if (section.FluteOn)
                {
                    // A flauta é senoidal pura: acima de ~900 Hz soa como vidro vibrando. Notas
                    // mais agudas que isso tocam uma oitava abaixo.
                    float fluteHz = leadHz > 900f ? leadHz * 0.5f : leadHz;
                    AddFlute(mix, noteStart, noteLength, fluteHz, spec.FluteVolume * energy);
                }
                else
                {
                    AddPluck(mix, noteStart, noteLength, leadHz, spec.LeadVolume * energy);
                }
            }
        }
    }

    private static void AddPad(float[] mix, int start, int length, float[] chordHz, float volume, int seed)
    {
        double detuneA = 1.0 + ((seed % 5) * 0.0009);
        double detuneB = 1.0 - (((seed + 2) % 4) * 0.0011);
        int fadeIn = (int)(0.36f * SampleRate);
        int fadeOut = (int)(0.55f * SampleRate);
        int end = Math.Min(mix.Length, start + length);
        for (int index = 0; index < length && start + index < end; index++)
        {
            float t = (index / (float)length) * (4f * 60f / 84f);
            float attack = MathF.Min(1f, index / (float)fadeIn);
            float release = MathF.Min(1f, (length - index) / (float)fadeOut);
            float envelope = attack * release;
            float time = index / (float)SampleRate;
            float sum = 0f;
            for (int note = 0; note < chordHz.Length; note++)
            {
                float hz = chordHz[note];
                float weight = note == 3 ? 0.45f : 1f;
                sum += MathF.Sin((float)(time * hz * MathF.Tau * detuneA)) * weight;
                sum += (MathF.Abs((2f * (float)((time * hz * detuneB) % 1d)) - 1f) - 0.5f) * 0.3f * weight;
            }

            float slow = 0.84f + (0.16f * MathF.Sin((t * 0.4f) + seed));
            mix[start + index] += sum * envelope * slow * volume * 0.25f;
        }
    }

    private static void AddBass(float[] mix, int start, int length, float hz, float volume, float accent)
    {
        int end = Math.Min(mix.Length, start + length);
        double phase = 0.0;
        for (int index = 0; start + index < end; index++)
        {
            float t = index / (float)length;
            phase += hz / SampleRate;
            float envelope = MathF.Min(1f, index / (SampleRate * 0.012f)) * MathF.Pow(1f - t, 1.8f);
            float value = MathF.Sin((float)(phase * MathF.Tau)) + (0.3f * MathF.Sin((float)(phase * MathF.Tau * 2.0)));
            mix[start + index] += value * envelope * volume * accent * 0.5f;
        }
    }

    private static void AddPluck(float[] mix, int start, int length, float hz, float volume)
    {
        int end = Math.Min(mix.Length, start + length);
        double phase = 0.0;
        for (int index = 0; start + index < end; index++)
        {
            float time = index / (float)SampleRate;
            phase += hz / SampleRate;
            float envelope = MathF.Min(1f, index / (SampleRate * 0.005f)) * MathF.Exp(-time * 4.6f);
            float value = MathF.Sin((float)(phase * MathF.Tau)) + (0.22f * MathF.Sin((float)(phase * MathF.Tau * 2.0)));
            mix[start + index] += value * envelope * volume * 0.32f;
        }
    }

    private static void AddKick(float[] mix, int start, float duration, float volume)
    {
        int samples = Math.Min((int)(duration * SampleRate), mix.Length - start);
        double phase = 0.0;
        for (int index = 0; index < samples; index++)
        {
            if (samples <= 0)
            {
                break;
            }

            float t = index / (float)samples;
            float hz = 82f * MathF.Pow(0.42f, t);
            phase += hz / SampleRate;
            float envelope = MathF.Min(1f, index / (SampleRate * 0.004f)) * MathF.Pow(1f - t, 1.9f);
            mix[start + index] += MathF.Sin((float)(phase * MathF.Tau)) * envelope * volume * 0.9f;
        }
    }

    /// <summary>
    /// Camadas opcionais de uma seção: bongô, tamborim e guitarra. Cada uma só toca quando a seção
    /// liga a sua flag, então as trilhas que não as usam ficam exatamente como antes.
    /// </summary>
    private static void AddExtraLayers(float[] mix, int start, float barSeconds, float[] chordHz, MusicSection section, MusicSpec spec, float energy, int total)
    {
        if (energy <= 0f || (!section.BongoOn && !section.TamborimOn && !section.GuitarOn))
        {
            return;
        }

        float beat = barSeconds / 4f;
        float stepSeconds = barSeconds / 16f;
        if (section.BongoOn)
        {
            // Bongô em síncope: tapa agudo quando o passo cai na segunda metade do compasso, grave antes.
            int[] hits = [2, 5, 6, 10, 13, 14];
            foreach (int hit in hits)
            {
                int position = start + (int)MathF.Round(hit * stepSeconds * SampleRate);
                AddHandDrum(mix, position, spec.BongoVolume * energy, hit % 8 >= 4, spec.HandDrumKind, total);
            }
        }

        if (section.TamborimOn)
        {
            // Tamborim em semicolcheias, com acento nos tempos 1 e 3.
            int[] hits = [0, 3, 4, 7, 8, 11, 12, 15];
            foreach (int hit in hits)
            {
                int position = start + (int)MathF.Round(hit * stepSeconds * SampleRate);
                float accent = hit == 0 || hit == 8 ? 1f : 0.6f;
                AddTamborim(mix, position, spec.TamborimVolume * energy * accent, (uint)(position + 1) * 2654435761u, total);
            }
        }

        if (section.GuitarOn)
        {
            // Guitarra: rasgueado do acorde em todos os tempos, mais forte nos tempos 1 e 3.
            int length = (int)(beat * 1.2f * SampleRate);
            for (int strum = 0; strum < 4; strum++)
            {
                float weight = strum % 2 == 0 ? 1f : 0.6f;
                AddGuitar(mix, start + (int)(beat * strum * SampleRate), length, chordHz, spec.GuitarVolume * energy * weight, total);
            }
        }
    }

    /// <summary>
    /// Tambor de mão da camada de bongô: bongô, atabaque, djembe ou conga, com afinação, queda de
    /// tom, decaimento e tapa próprios. Todos usam o mesmo corpo senoidal.
    /// </summary>
    private static void AddHandDrum(float[] mix, int start, float volume, bool high, HandDrum kind, int total)
    {
        if (start < 0 || start >= total)
        {
            return;
        }

        float baseHz;
        float pitchDrop;
        float decay;
        float seconds;
        float slap;
        float partialRatio = 1.5f;
        float partialLevel = 0.25f;
        switch (kind)
        {
            case HandDrum.Atabaque:
                baseHz = high ? 196f : 150f;
                pitchDrop = 0.2f;
                decay = 13f;
                seconds = 0.26f;
                slap = 0.05f;
                break;
            case HandDrum.Djembe:
                baseHz = high ? 262f : 185f;
                pitchDrop = 0.55f;
                decay = 17f;
                seconds = 0.2f;
                slap = 0.18f;
                break;
            case HandDrum.Conga:
                // Referência (espectrograma de conga real): fundamental em ~220-260 Hz, queda de tom
                // curta, parcial inarmônica em ~1,7x com força média e ataque com tapa de banda larga.
                baseHz = high ? 262f : 220f;
                pitchDrop = 0.12f;
                decay = 14f;
                seconds = 0.26f;
                slap = 0.10f;
                partialRatio = 1.7f;
                partialLevel = 0.5f;
                break;
            default:
                baseHz = high ? 360f : 232f;
                pitchDrop = 0.35f;
                decay = 26f;
                seconds = 0.12f;
                slap = 0.02f;
                break;
        }

        int samples = Math.Min((int)(seconds * SampleRate), total - start);
        double phase = 0.0;
        uint state = 0x9A11u ^ (uint)start;
        for (int index = 0; index < samples; index++)
        {
            float time = index / (float)SampleRate;
            float hz = baseHz * (1f + (pitchDrop * MathF.Exp(-time * 45f)));
            phase += hz / SampleRate;
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            float white = ((state & 0xFFFF) / 32768f) - 1f;
            float envelope = MathF.Min(1f, index / (SampleRate * 0.002f)) * MathF.Exp(-time * decay);
            float value = MathF.Sin((float)(phase * MathF.Tau)) + (partialLevel * MathF.Sin((float)(phase * MathF.Tau * partialRatio)));
            value += slap * white * MathF.Exp(-time * 220f);
            mix[start + index] += value * envelope * volume * 0.5f;
        }
    }

    private static void AddTamborim(float[] mix, int start, float volume, uint seed, int total)
    {
        if (start < 0 || start >= total)
        {
            return;
        }

        int samples = Math.Min((int)(0.07f * SampleRate), total - start);
        uint state = seed | 1u;
        double phase = 0.0;
        for (int index = 0; index < samples; index++)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            float white = ((state & 0xFFFF) / 32768f) - 1f;
            float time = index / (float)SampleRate;
            phase += 1150.0 / SampleRate;
            float envelope = MathF.Min(1f, index / (SampleRate * 0.001f)) * MathF.Exp(-time * 70f);
            float value = (0.6f * MathF.Sin((float)(phase * MathF.Tau))) + (0.4f * white);
            mix[start + index] += value * envelope * volume * 0.45f;
        }
    }

    private static void AddFlute(float[] mix, int start, int length, float hz, float volume)
    {
        int end = Math.Min(mix.Length, start + length);
        double phase = 0.0;
        uint state = 0xF1u ^ (uint)start;
        for (int index = 0; start + index < end; index++)
        {
            float time = index / (float)SampleRate;
            float vibrato = 1f + (0.006f * MathF.Sin(time * MathF.Tau * 5.2f));
            phase += hz * vibrato / SampleRate;
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            float white = ((state & 0xFFFF) / 32768f) - 1f;
            float attack = MathF.Min(1f, time / 0.09f);
            float release = MathF.Min(1f, (length - index) / (0.12f * SampleRate));
            float value = MathF.Sin((float)(phase * MathF.Tau)) + (0.18f * MathF.Sin((float)(phase * MathF.Tau * 2.0))) + (0.03f * white);
            mix[start + index] += value * attack * release * volume * 0.45f;
        }
    }

    private static void AddGuitar(float[] mix, int start, int length, float[] chordHz, float volume, int total)
    {
        for (int note = 0; note < chordHz.Length; note++)
        {
            int offset = (int)(note * 0.011f * SampleRate);
            int limit = Math.Min(length - offset, total - start - offset);
            float weight = note == 3 ? 0.5f : 1f;
            float hz = chordHz[note];
            for (int index = 0; index < limit; index++)
            {
                float time = index / (float)SampleRate;
                float phase = hz * time;
                float envelope = MathF.Min(1f, index / (SampleRate * 0.002f)) * MathF.Exp(-time * 3.2f);
                float value = MathF.Sin(phase * MathF.Tau)
                    + (0.5f * MathF.Sin(phase * 2f * MathF.Tau) * MathF.Exp(-time * 5f))
                    + (0.25f * MathF.Sin(phase * 3f * MathF.Tau) * MathF.Exp(-time * 9f));
                mix[start + offset + index] += value * envelope * volume * weight * 0.3f;
            }
        }
    }

    private static void AddHat(float[] mix, int start, float duration, float volume, uint seed)
    {
        int samples = Math.Min((int)(duration * SampleRate), mix.Length - start);
        uint state = seed | 1u;
        float previous = 0f;
        for (int index = 0; index < samples; index++)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            float white = ((state & 0xFFFF) / 32768f) - 1f;
            float high = white - previous;
            previous = white;
            float t = index / (float)Math.Max(1, samples);
            mix[start + index] += high * (1f - t) * volume * 0.34f;
        }
    }
}
