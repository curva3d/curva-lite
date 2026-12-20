using System.Text.Json;

namespace CurvaLite;

/// <summary>One solid that an object carries, as its record says.</summary>
internal sealed record CarriedSolid(Guid Id, string Way, string Solid, double Volume, Guid? Cutter, double[]? Size);

/// <summary>
/// The solids that belong to an object but are not its own shape: what the core keeps in the <c>solids</c> of its record.
/// </summary>
/// <param name="Items">In the order that they were attached.</param>
/// <param name="Frame">Where the object stands, which the solids that cut from outside are measured against.</param>
/// <param name="Stretch">For a wall with a solid of its own: how much longer and higher it is than when it took it.</param>
internal sealed record CarriedSolids(CarriedSolid[] Items, Core.Frame Frame, double[]? Stretch)
{
    public const string Add = "add", Subtract = "subtract", Interfere = "interfere", Base = "base";

    /// <summary>Whether a solid is in the model, so that a move of the object changes what it cuts.</summary>
    public bool HasWorld => Items.Any(i => i.Way == Interfere);

    public CarriedSolid? OwnShape => Items.FirstOrDefault(i => i.Way == Base);

    /// <summary>What the record carries, or null when there is nothing.</summary>
    public static CarriedSolids? Of(JsonElement record, Core.Frame frame, double[]? stretch = null)
    {
        if (!record.TryGetProperty("solids", out JsonElement solids) || !solids.TryGetProperty("items", out JsonElement items)
            || items.GetArrayLength() == 0)
        {
            return null;
        }
        CarriedSolid[] all = [.. items.EnumerateArray().Select(i => new CarriedSolid(
            i.GetProperty("id").GetGuid(), i.GetProperty("way").GetString()!, i.GetProperty("solid").GetString()!,
            i.TryGetProperty("volume", out JsonElement v) ? v.GetDouble() : 0,
            i.TryGetProperty("cutter", out JsonElement c) ? c.GetGuid() : null,
            i.TryGetProperty("size", out JsonElement s) ? [.. s.EnumerateArray().Select(x => x.GetDouble())] : null))];
        return new CarriedSolids(all, frame, stretch);
    }

    /// <summary>What the record says was measured of the object with these solids, in cubic metres.</summary>
    public static double? Measured(JsonElement record) =>
        record.TryGetProperty("solids", out JsonElement s) && s.TryGetProperty("measured", out JsonElement m) && m.ValueKind == JsonValueKind.Number
            ? m.GetDouble() : null;

    /// <summary>Whether a record carries a solid that cuts from outside, so that moving the object changes its shape.</summary>
    public static bool HasCutters(JsonElement record) =>
        record.TryGetProperty("solids", out JsonElement s) && s.TryGetProperty("items", out JsonElement i)
        && i.EnumerateArray().Any(x => x.GetProperty("way").GetString() == Interfere);

    /// <summary>Whether a record carries any solid.</summary>
    public static bool Has(JsonElement record) =>
        record.TryGetProperty("solids", out JsonElement s) && s.TryGetProperty("items", out JsonElement i) && i.GetArrayLength() > 0;

    /// <summary>The text that says what shape these solids give, to name a definition after.</summary>
    public string Key() => string.Concat(Items.Select(i => $"{i.Way}{i.Solid}"))
        + (HasWorld ? JsonSerializer.Serialize(Frame) : "") + (Stretch is null ? "" : JsonSerializer.Serialize(Stretch));
}
