using Godot;

namespace SynthProcedural;

/// <summary>
/// The single place that names the audio buses of the synthesizer. Short sounds route to the one
/// <see cref="Activities"/> bus and music loops to the <see cref="Music"/> bus; both send to
/// <see cref="Master"/>, so a game sound menu mixes music and effects with separate faders.
/// <see cref="Sfx"/> stays defined in the layout for a host game to adopt.
/// </summary>
/// <remarks>
/// The layout can also be authored in <c>res://default_bus_layout.tres</c> so the editor mixer
/// shows it; <see cref="EnsureLayout"/> rebuilds it at runtime when the loaded layout does not
/// carry the buses (a stale import, a headless run), so a player never silently falls back to
/// Master.
/// </remarks>
public static class SynthBuses
{
    /// <summary>Name of the terminal bus every other bus sends to.</summary>
    public const string Master = "Master";

    /// <summary>Name of the bus of the short procedural sound effects.</summary>
    public const string Sfx = "SFX";

    /// <summary>Name of the bus of the looping music lanes.</summary>
    public const string Music = "Music";

    /// <summary>Name of the bus the synthesizer routes short sounds and engine loops to.</summary>
    public const string Activities = "Activities";

    /// <summary>Bus names in layout order, after Master.</summary>
    private static readonly string[] OrderedBuses = [Sfx, Music, Activities];

    /// <summary>
    /// Guarantees the SFX, Music and Activities buses exist and send to Master. Idempotent and
    /// allocation-free on the already-correct path beyond the name lookups at setup time.
    /// </summary>
    public static void EnsureLayout()
    {
        for (int index = 0; index < OrderedBuses.Length; index++)
        {
            string bus = OrderedBuses[index];
            int busIndex = AudioServer.GetBusIndex(new StringName(bus));
            if (busIndex < 0)
            {
                AudioServer.AddBus();
                busIndex = AudioServer.GetBusCount() - 1;
                AudioServer.SetBusName(busIndex, bus);
            }

            AudioServer.SetBusSend(busIndex, new StringName(Master));
        }
    }

    /// <summary>Returns the linear volume (0..1) stored on a bus; 1 when the bus is missing.</summary>
    /// <param name="bus">Bus name in <see cref="AudioServer"/> terms.</param>
    /// <returns>Linear volume clamped to 0..1.</returns>
    public static float GetVolumeLinear(StringName bus)
    {
        int busIndex = AudioServer.GetBusIndex(bus);
        if (busIndex < 0)
        {
            return 1f;
        }

        return Mathf.Clamp(Mathf.DbToLinear(AudioServer.GetBusVolumeDb(busIndex)), 0f, 1f);
    }

    /// <summary>Sets a bus volume from a linear 0..1 value; 0 is silence.</summary>
    /// <param name="bus">Bus name in <see cref="AudioServer"/> terms.</param>
    /// <param name="linearVolume">Linear volume in 0..1.</param>
    /// <returns>Whether the bus exists and was set.</returns>
    public static bool SetVolumeLinear(StringName bus, float linearVolume)
    {
        int busIndex = AudioServer.GetBusIndex(bus);
        if (busIndex < 0)
        {
            return false;
        }

        float clamped = Mathf.Clamp(linearVolume, 0f, 1f);
        AudioServer.SetBusVolumeDb(busIndex, clamped <= 0f ? -80f : Mathf.LinearToDb(clamped));
        AudioServer.SetBusMute(busIndex, clamped <= 0f);
        return true;
    }
}
