namespace SynthProcedural;

/// <summary>
/// Ready-made song descriptions an agent can start from instead of filling a
/// <see cref="MusicSpec"/> by hand: an E-minor loop with a verse and a chorus, and a factory
/// that builds the same shape in any key. Changing keys is changing <see cref="MusicSpec.RootHz"/>
/// (Mi/E = 82.41 Hz); the timbre comes from the synthesizer, never from the preset.
/// </summary>
public static class MusicPresets
{
    /// <summary>
    /// An E-minor (Mi) loop: eight bars of verse (Em - C - G - D, soft arpeggio, no drums, no
    /// lead) followed by eight bars of chorus (full energy, kick and hats on, a lead line
    /// singing over the same progression), then the song loops back to the verse.
    /// </summary>
    /// <returns>The spec of the loop; bake it with <see cref="ProceduralSynth.BuildMusicLoop"/>.</returns>
    public static MusicSpec EmVerseChorusLoop() => InKey(MusicSpec.E2Hz, minor: true, bpm: 96f, seed: 33);

    /// <summary>Only the chorus of <see cref="EmVerseChorusLoop"/>, for menus that want full energy.</summary>
    /// <returns>The spec of the chorus-only loop.</returns>
    public static MusicSpec EmChorusLoop()
    {
        MusicSpec spec = EmVerseChorusLoop();
        spec.Sections = [spec.Sections[1]];
        return spec;
    }

    /// <summary>Only the verse of <see cref="EmVerseChorusLoop"/>, for calm exploration.</summary>
    /// <returns>The spec of the verse-only loop.</returns>
    public static MusicSpec EmVerseLoop()
    {
        MusicSpec spec = EmVerseChorusLoop();
        spec.Sections = [spec.Sections[0]];
        return spec;
    }

    /// <summary>
    /// Builds a verse/chorus loop in any key: root frequency, minor or major mode and tempo in,
    /// same two-section shape out. For Mi minor use 82.41 Hz (or <see cref="MusicSpec.HzForMidi"/>(40)).
    /// </summary>
    /// <param name="rootHz">Root note of the key in Hz.</param>
    /// <param name="minor">Whether the key is minor.</param>
    /// <param name="bpm">Tempo in beats per minute.</param>
    /// <param name="seed">Fixed seed of the pad detune and hat noise.</param>
    /// <returns>The spec of the loop.</returns>
    public static MusicSpec InKey(float rootHz, bool minor, float bpm, int seed = 33)
    {
        return new MusicSpec
        {
            RootHz = rootHz,
            Minor = minor,
            Bpm = bpm,
            Seed = seed,
            ChordDegrees = minor ? [0, 5, 2, 6] : [0, 4, 5, 3],
            Sections =
            [
                new MusicSection("Verse")
                {
                    Bars = 8,
                    Energy = 0.55f,
                    ArpSteps = 8,
                    KickOn = false,
                    HatOn = false,
                    LeadNotes = null,
                },
                new MusicSection("Chorus")
                {
                    Bars = 8,
                    Energy = 1f,
                    ArpSteps = 16,
                    KickOn = true,
                    HatOn = true,
                    // Chord-note indexes over one bar: octave, rest, fifth, octave, tenth, rest, octave, fifth.
                    LeadNotes = [3, -1, 2, 3, 4, -1, 3, 2],
                },
            ],
        };
    }
}
