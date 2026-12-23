using System;

namespace SynthProcedural;

/// <summary>
/// The description of a synthesizer music loop: its key (root note and minor/major mode), tempo,
/// instrument volumes and section structure (verse, chorus, bridge...). An agent composes a new
/// loop by filling one of these in and calling
/// <see cref="ProceduralSynth.BuildMusicLoop(MusicSpec)"/>; the instruments, waves and envelopes
/// underneath stay exactly the ones of the original synthesizer, so the timbre never changes.
/// </summary>
/// <remarks>
/// Notes are addressed by root frequency in Hz or by MIDI number: Mi (E) is MIDI 40 at the
/// second octave, 82.41 Hz (<see cref="E2Hz"/>). Chord progressions are scale degrees over the
/// root: in E minor, [0, 5, 2, 6] is Em - C - G - D.
/// </remarks>
public sealed class MusicSpec
{
    /// <summary>Frequency of Mi (E) in the second octave, MIDI 40: the root of an E-minor loop.</summary>
    public const float E2Hz = 82.41f;

    /// <summary>Frequency of Mi (E) in the first octave, MIDI 28.</summary>
    public const float E1Hz = 41.20f;

    /// <summary>Frequency of Mi (E) in the third octave, MIDI 52.</summary>
    public const float E3Hz = 164.81f;

    /// <summary>Root note of the key in Hz (82.41 = Mi2, the root of an E-minor song).</summary>
    public float RootHz { get; set; } = E2Hz;

    /// <summary>Whether the key is minor (natural minor scale) or major.</summary>
    public bool Minor { get; set; } = true;

    /// <summary>Tempo in beats per minute (76-92 in the original loops; a chorus wants more).</summary>
    public float Bpm { get; set; } = 92f;

    /// <summary>Default chord progression as scale degrees, used by sections without their own.</summary>
    public int[] ChordDegrees { get; set; } = [0, 5, 2, 6];

    /// <summary>Sections of the song in order; the loop repeats the whole song.</summary>
    public MusicSection[] Sections { get; set; } = [new MusicSection("Verse"), new MusicSection("Chorus") { Energy = 1f }];

    /// <summary>Pad volume (the slow detuned chord bed).</summary>
    public float PadVolume { get; set; } = 0.21f;

    /// <summary>Bass volume (the root pulse under every bar).</summary>
    public float BassVolume { get; set; } = 0.23f;

    /// <summary>Arpeggio volume (the plucked chord notes).</summary>
    public float ArpVolume { get; set; } = 0.18f;

    /// <summary>Kick volume, before the section energy is applied.</summary>
    public float KickVolume { get; set; } = 0.13f;

    /// <summary>Hat volume, before the section energy is applied.</summary>
    public float HatVolume { get; set; } = 0.075f;

    /// <summary>Lead volume, before the section energy is applied. Only sections with a lead line use it.</summary>
    public float LeadVolume { get; set; } = 0.22f;

    /// <summary>Which hand drum plays the bongo-layer hits (the bongo by default).</summary>
    public HandDrum HandDrumKind { get; set; } = HandDrum.Bongo;

    /// <summary>Bongo volume, before the section energy is applied.</summary>
    public float BongoVolume { get; set; } = 0.16f;

    /// <summary>Tamborim volume, before the section energy is applied.</summary>
    public float TamborimVolume { get; set; } = 0.10f;

    /// <summary>Guitar strum volume, before the section energy is applied.</summary>
    public float GuitarVolume { get; set; } = 0.16f;

    /// <summary>Flute volume for sections whose lead is played by the flute.</summary>
    public float FluteVolume { get; set; } = 0.16f;

    /// <summary>Fixed seed of the pad detune and hat noise; the same spec always bakes the same bytes.</summary>
    public int Seed { get; set; } = 33;

    /// <summary>Converts a MIDI note number to a frequency in Hz (A4 = 69 = 440 Hz).</summary>
    /// <param name="midi">MIDI note number, for example 40 for Mi2 (E2).</param>
    /// <returns>The note frequency in Hz.</returns>
    public static float HzForMidi(int midi) => 440f * MathF.Pow(2f, (midi - 69) / 12f);

    /// <summary>Total number of bars of the song (the sum of every section).</summary>
    public int TotalBars
    {
        get
        {
            int total = 0;
            for (int index = 0; index < Sections.Length; index++)
            {
                total += Math.Max(1, Sections[index].Bars);
            }

            return total;
        }
    }
}
