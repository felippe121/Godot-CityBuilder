using System;
using System.IO;
using System.Text;
using Godot;

namespace SynthProcedural;

/// <summary>
/// Trilhas do jogo compostas com <see cref="MusicSpec"/> sobre os instrumentos do sintetizador.
/// Cada compasso de melodia é uma seção própria de 1 compasso, porque o sintetizador repete o
/// padrão de melodia de uma seção em todos os compassos dela; assim a melodia muda a cada acorde
/// sem tocar em osciladores nem envelopes.
/// </summary>
public static class Songs
{
    /// <summary>Id do cache de música: "nome_do_jogo:tema". Único por trilha.</summary>
    public const string VillageId = "citybuilder:tema_vila";

    /// <summary>Seed fixa da trilha: o mesmo spec sempre gera os mesmos bytes.</summary>
    public const int VillageSeed = 77;

    /// <summary>Volume de música recomendado ao tocar: abaixo dos efeitos de construção.</summary>
    public const float VillageVolume = 0.25f;

    /// <summary>
    /// Tema de selva tensa: Mi menor natural, 128 BPM, progressão Mi–Dó–Ré–Si menor (i–VI–VII–v),
    /// em 24 compassos: uma caçada com melodia em staccato (Stalk), um alarme em tensão máxima
    /// (Alarm) e uma emboscada mais contida, mas sempre com percussão e arpejo (Ambush).
    /// </summary>
    /// <returns>A especificação completa, pronta para <see cref="ProceduralSynth.BuildMusicLoop"/>.</returns>
    public static MusicSpec VillageSpec(HandDrum handDrum = HandDrum.Bongo)
    {
        int[] progression = [0, 5, 6, 4, 0, 5, 6, 4];
        int[] ambushProgression = [0, 5, 4, 6, 0, 5, 4, 6];

        // Melodia por compasso: índice de nota do acorde (0 = fundamental, 1 = terça, 2 = quinta,
        // 4 = oitava alta), -1 = pausa. Oito passos por compasso.
        int[][] stalkLead =
        [
            [0, -1, -1, 2, -1, 1, -1, -1],
            [-1, 0, -1, -1, 2, -1, -1, 1],
            [2, -1, 1, -1, -1, 0, -1, -1],
            [-1, -1, 0, -1, 2, -1, 1, -1],
            [-1, 2, -1, 0, -1, -1, 1, -1],
            [0, -1, 1, -1, -1, 2, -1, -1],
            [-1, 1, -1, 2, -1, 0, -1, -1],
            [1, -1, -1, 0, 2, -1, -1, -1],
        ];
        int[][] alarmLead =
        [
            [0, -1, 1, 2, 0, -1, 1, 2],
            [2, 1, 0, -1, 2, 1, 0, -1],
            [0, 2, -1, 1, 0, 2, -1, 1],
            [1, 0, 2, -1, 1, 0, 2, -1],
            [2, -1, 0, 1, 2, -1, 4, -1],
            [0, 2, 1, -1, 0, 2, 1, -1],
            [1, -1, 2, 0, 1, -1, 2, 0],
            [2, 0, -1, 1, 4, -1, 0, -1],
        ];
        int[][] ambushLead =
        [
            [-1, -1, -1, -1, 1, -1, -1, -1],
            [-1, -1, 0, -1, -1, -1, 1, -1],
            [-1, -1, -1, 2, -1, -1, -1, -1],
            [-1, 1, -1, -1, -1, 0, -1, -1],
            [-1, -1, -1, -1, 2, -1, -1, -1],
            [-1, 0, -1, -1, -1, -1, 1, -1],
            [-1, -1, 1, -1, -1, -1, -1, -1],
            [-1, -1, -1, 0, -1, -1, 2, -1],
        ];

        var sections = new System.Collections.Generic.List<MusicSection>();
        for (int bar = 0; bar < progression.Length; bar++)
        {
            sections.Add(Bar($"Stalk {bar + 1}", progression[bar], energy: 0.75f, arpSteps: 16, lead: stalkLead[bar],
                bongo: true, tamborim: true, guitar: true));
        }

        for (int bar = 0; bar < progression.Length; bar++)
        {
            sections.Add(Bar($"Alarm {bar + 1}", progression[bar], energy: 1f, arpSteps: 16, lead: alarmLead[bar],
                bongo: true, tamborim: true, guitar: true, flute: true));
        }

        for (int bar = 0; bar < ambushProgression.Length; bar++)
        {
            sections.Add(Bar($"Ambush {bar + 1}", ambushProgression[bar], energy: 0.6f, arpSteps: 8, lead: ambushLead[bar],
                bongo: true, guitar: true, flute: true));
        }

        return new MusicSpec
        {
            RootHz = MusicSpec.E2Hz,
            Minor = true,
            Bpm = 128f,
            ChordDegrees = progression,
            Sections = sections.ToArray(),
            PadVolume = 0.20f,
            BassVolume = 0.26f,
            ArpVolume = 0.20f,
            KickVolume = 0.14f,
            HatVolume = 0.08f,
            LeadVolume = 0.22f,
            BongoVolume = 0.28f,
            HandDrumKind = handDrum,
            TamborimVolume = 0.10f,
            GuitarVolume = 0.30f,
            FluteVolume = 0.16f,
            Seed = VillageSeed,
        };
    }

    /// <summary>
    /// Stream em loop da trilha, bakeado uma vez por processo (cache de
    /// <see cref="SynthAudioDevice.MusicFor"/>).
    /// </summary>
    /// <returns>O loop PCM16 mono de 22050 Hz.</returns>
    public static AudioStreamWav VillageLoop() =>
        SynthAudioDevice.MusicFor(VillageId, () => ProceduralSynth.BuildMusicLoop(VillageSpec()));

    /// <summary>
    /// Grava uma amostra WAV da trilha fora do jogo, só para ouvir. Não é um asset do jogo.
    /// </summary>
    /// <param name="path">Caminho do arquivo .wav de saída.</param>
    public static void ExportSampleWav(string path, HandDrum handDrum = HandDrum.Bongo)
    {
        byte[] pcm = ProceduralSynth.BuildMusicLoop(VillageSpec(handDrum)).Data;
        int rate = ProceduralSynth.SampleRate;
        using var file = new FileStream(path, FileMode.Create, System.IO.FileAccess.Write);
        using var writer = new BinaryWriter(file);
        writer.Write(Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(36 + pcm.Length);
        writer.Write(Encoding.ASCII.GetBytes("WAVE"));
        writer.Write(Encoding.ASCII.GetBytes("fmt "));
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(rate);
        writer.Write(rate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write(Encoding.ASCII.GetBytes("data"));
        writer.Write(pcm.Length);
        writer.Write(pcm);
    }

    private static MusicSection Bar(string name, int degree, float energy, int arpSteps, int[] lead,
        bool bongo = false, bool tamborim = false, bool guitar = false, bool flute = false) => new(name)
    {
        Bars = 1,
        ChordDegrees = [degree],
        Energy = energy,
        ArpSteps = arpSteps,
        KickOn = true,
        HatOn = true,
        LeadNotes = lead,
        BongoOn = bongo,
        TamborimOn = tamborim,
        GuitarOn = guitar,
        FluteOn = flute,
    };
}
