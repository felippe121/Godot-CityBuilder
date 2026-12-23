namespace SynthProcedural;

/// <summary>
/// One named section of a looping song (a verse, a chorus, a bridge): how many bars it lasts,
/// which chord progression it follows and how much energy it carries. The chorus of a song is
/// simply a section with full energy, drums on and a lead line; the verse is the same chords
/// with the energy turned down.
/// </summary>
public sealed class MusicSection
{
    /// <summary>Name of the section ("Verse", "Chorus", ...), shown by demos and logs.</summary>
    public string Name { get; set; } = "Verse";

    /// <summary>How many bars the section lasts. The whole song loops after the last section.</summary>
    public int Bars { get; set; } = 8;

    /// <summary>
    /// Chord progression as scale degrees over the song root (0 = tonic chord, 5 = sixth degree,
    /// 2 = third degree, 6 = seventh degree). <see langword="null"/> falls back to the
    /// <see cref="MusicSpec.ChordDegrees"/> of the song.
    /// </summary>
    public int[]? ChordDegrees { get; set; }

    /// <summary>
    /// Section energy in 0..1: it scales the arpeggio, kick, hat and lead volumes. A verse sits
    /// around 0.5-0.7; a chorus sits at 1.
    /// </summary>
    public float Energy { get; set; } = 0.7f;

    /// <summary>Arpeggio density in steps per bar: 0 = no arpeggio, 8 = eighth notes, 16 = sixteenths.</summary>
    public int ArpSteps { get; set; } = 16;

    /// <summary>Whether the kick drum plays in this section.</summary>
    public bool KickOn { get; set; } = true;

    /// <summary>Whether the hats play in this section.</summary>
    public bool HatOn { get; set; } = true;

    /// <summary>
    /// Lead melody as chord-note indexes, one entry per step (0 = chord root, 1 = third,
    /// 2 = fifth, 3 = octave, 4 = tenth), with -1 = rest. <see langword="null"/> means the
    /// section has no lead line. This is what makes a chorus sing over the same progression.
    /// </summary>
    public int[]? LeadNotes { get; set; }

    /// <summary>Whether the bongo layer (syncopated high and low hits) plays in this section.</summary>
    public bool BongoOn { get; set; }

    /// <summary>Whether the tamborim layer (fast sharp sixteenth-note hits) plays in this section.</summary>
    public bool TamborimOn { get; set; }

    /// <summary>Whether the guitar layer (strummed chord on beats 1 and 3) plays in this section.</summary>
    public bool GuitarOn { get; set; }

    /// <summary>Whether the lead line is played by the flute instead of the pluck.</summary>
    public bool FluteOn { get; set; }

    /// <summary>Creates a section with the given name; every other setting keeps its default.</summary>
    /// <param name="name">Section name, usually "Verse" or "Chorus".</param>
    public MusicSection(string name)
    {
        Name = name;
    }

    /// <summary>Creates a section.</summary>
    public MusicSection()
    {
    }
}
