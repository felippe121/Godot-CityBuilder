using System;
using System.IO;
using System.Text;
using Godot;

namespace SynthProcedural;

/// <summary>
/// Trilhas do jogo compostas com <see cref="MusicSpec"/> sobre os instrumentos do sintetizador.
/// Cada compasso é uma seção de 1 compasso, para que o acorde e as camadas mudem a cada compasso.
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
    /// Tema de selva tensa: Mi menor natural, 128 BPM, em 56 compassos (cerca de 105 s), com sete
    /// frases de 8 compassos e progressões diferentes, para o loop não soar repetitivo.
    /// </summary>
    /// <returns>A especificação completa, pronta para <see cref="ProceduralSynth.BuildMusicLoop"/>.</returns>
    public static MusicSpec VillageSpec(HandDrum handDrum = HandDrum.Bongo)
    {
        int[] main = [0, 5, 6, 4, 0, 5, 6, 4];
        int[] ambush = [0, 5, 4, 6, 0, 5, 4, 6];
        int[] tense = [0, 6, 5, 4, 0, 6, 5, 3];
        int[] dark = [0, 3, 5, 4, 0, 3, 6, 4];
        int[] pad = [0, 0, 5, 4, 0, 0, 6, 4];

        var sections = new System.Collections.Generic.List<MusicSection>();
        AddPhrase(sections, "Stalk", main, energy: 0.75f, bongo: true, tamborim: true, guitar: true);
        AddPhrase(sections, "Stalk B", tense, energy: 0.8f, bongo: true, guitar: true);
        AddPhrase(sections, "Alarm", main, energy: 1f, bongo: true, tamborim: true, guitar: true);
        AddPhrase(sections, "Alarm B", dark, energy: 1f, bongo: true, tamborim: true);
        AddPhrase(sections, "Ambush", ambush, energy: 0.6f, bongo: true, guitar: true);
        AddPhrase(sections, "Breakdown", pad, energy: 0.45f);
        AddPhrase(sections, "Ambush B", [0, 4, 5, 6, 0, 4, 5, 6], energy: 0.7f, bongo: true, tamborim: true, guitar: true);

        return new MusicSpec
        {
            RootHz = MusicSpec.E2Hz,
            Minor = true,
            Bpm = 128f,
            ChordDegrees = main,
            Sections = sections.ToArray(),
            PadVolume = 0.20f,
            BassVolume = 0.26f,
            ArpVolume = 0f,
            KickVolume = 0.16f,
            HatVolume = 0.09f,
            LeadVolume = 0f,
            BongoVolume = 0.32f,
            HandDrumKind = handDrum,
            TamborimVolume = 0.12f,
            GuitarVolume = 0.30f,
            FluteVolume = 0.128f,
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

    /// <summary>Uma frase de 8 compassos: cada compasso é uma seção, seguindo a progressão em ciclo.</summary>
    private static void AddPhrase(System.Collections.Generic.List<MusicSection> sections, string name, int[] progression,
        float energy, bool bongo = false, bool tamborim = false, bool guitar = false)
    {
        for (int bar = 0; bar < 8; bar++)
        {
            sections.Add(new MusicSection($"{name} {bar + 1}")
            {
                Bars = 1,
                ChordDegrees = [progression[bar % progression.Length]],
                Energy = energy,
                ArpSteps = 0,
                KickOn = true,
                HatOn = true,
                BongoOn = bongo,
                TamborimOn = tamborim,
                GuitarOn = guitar,
            });
        }
    }
}
