using Chronicle;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Experiment;

/// <summary>Versioned checkpoints for the experiment. Saves include the exact generator state and history.</summary>
public static class Archive
{
    private sealed record Save(int Format, int Rules, World State);
    internal static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        IgnoreReadOnlyProperties = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter<EventKind>(allowIntegerValues: false) }
    };

    /// <summary>Encodes a year boundary as UTF-8 JSON.</summary>
    public static byte[] Encode(World state) =>
        JsonSerializer.SerializeToUtf8Bytes(new Save(1, state.Diplomacy == null ? 1 : World.Rules, state), Json);

    /// <summary>Restores an experiment checkpoint. Rejects unknown versions or inconsistent state.</summary>
    public static Simulation Resume(byte[] data)
    {
        if (data.Length is 0 or > 4_000_000) throw new InvalidDataException("Invalid checkpoint size.");
        var saved = JsonSerializer.Deserialize<Save>(data, Json);
        if (saved is not { Format: 1, State: not null } ||
            saved.Rules != (saved.State.Diplomacy == null ? 1 : World.Rules))
            throw new InvalidDataException("Unsupported checkpoint.");
        return new Simulation(saved.State);
    }
}
