using System.Text.Json;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace GameWorld;

/// <summary>
/// References placed in Tamriel and in the walled cities. Writes references.bin, one record of ten 32-bit little-endian fields
/// each: base index (int), worldspace index (int), FormID with the plugin's rank (uint), position, rotation (radians), scale.
/// Left out: deleted and initially disabled references, those whose enable parent hides them, editor markers.
/// </summary>
internal sealed class References(IReadOnlyList<ISkyrimModDisposableGetter> mods, Bases bases)
{
    public static readonly string[] Worlds =
        ["Tamriel", "WhiterunWorld", "SolitudeWorld", "RiftenWorld", "MarkarthWorld", "WindhelmWorld"];

    private const int DisabledFlag = 0x800, DeletedFlag = 0x20;

    private readonly Dictionary<FormKey, State> _states = [];

    public void Write(string output)
    {
        var placed = new Dictionary<FormKey, (IPlacedObjectGetter Reference, int World)>();
        var hidden = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var mod in mods)  // a later plugin overrides an earlier one
        {
            foreach (var world in mod.Worldspaces)
            {
                var index = Array.IndexOf(Worlds, world.EditorID ?? Name(world.FormKey));
                foreach (var cell in Cells(world))
                {
                    Read(cell, index, placed);
                }
            }
            foreach (var cell in mod.Cells.SelectMany(b => b.SubBlocks).SelectMany(s => s.Cells))
            {
                Read(cell, -1, placed);  // interiors: only the state of enable parents
            }
        }

        using var file = new BinaryWriter(File.Create(Path.Combine(output, "references.bin")));
        var count = 0;
        foreach (var (key, (r, world)) in placed)
        {
            var reason = _states[key].Deleted ? "deleted" : !Shown(key) ? "disabled" : r.Placement is null ? "no placement" : null;
            var index = reason is null ? bases.Object(r.Base.FormKey) : -1;
            if (index < 0)
            {
                hidden[reason ?? "nothing to draw"] = hidden.GetValueOrDefault(reason ?? "nothing to draw") + 1;
                continue;
            }
            file.Write(index);
            file.Write(world);
            file.Write(((uint)mods.Select(m => m.ModKey).ToList().IndexOf(key.ModKey) << 24) | key.ID);
            var (p, a) = (r.Placement!.Position, r.Placement.Rotation);
            foreach (var value in new[] { p.X, p.Y, p.Z, a.X, a.Y, a.Z, r.Scale ?? 1f })
            {
                file.Write(value);
            }
            count++;
        }
        Console.WriteLine($"{count} references; left out: {string.Join(", ", hidden.Select(h => $"{h.Value} {h.Key}"))}");
        File.WriteAllText(Path.Combine(output, "worlds.json"), JsonSerializer.Serialize(Worlds));
    }

    private static IEnumerable<ICellGetter> Cells(IWorldspaceGetter world) =>
        world.SubCells.SelectMany(b => b.Items).SelectMany(s => s.Items).Concat(world.TopCell is { } top ? [top] : []);

    private string? Name(FormKey world) => mods.SelectMany(m => m.Worldspaces).First(w => w.FormKey == world && w.EditorID is not null).EditorID;

    private void Read(ICellGetter cell, int world, Dictionary<FormKey, (IPlacedObjectGetter, int)> placed)
    {
        foreach (var any in cell.Persistent.Concat(cell.Temporary))
        {
            var parent = any.EnableParent;
            _states[any.FormKey] = new State((any.MajorRecordFlagsRaw & DisabledFlag) != 0, (any.MajorRecordFlagsRaw & DeletedFlag) != 0,
                parent?.Reference.FormKey, parent?.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent) == true);
            if (world >= 0 && any is IPlacedObjectGetter r)
            {
                placed[any.FormKey] = (r, world);
            }
        }
    }

    /// <summary>State at the start of a game: a reference with an enable parent follows it, or does the opposite.</summary>
    private bool Shown(FormKey key, int depth = 0)
    {
        if (!_states.TryGetValue(key, out var s) || depth > 20)
        {
            return true;
        }
        return s.Parent is { } parent && _states.ContainsKey(parent) ? Shown(parent, depth + 1) != s.Opposite : !s.Disabled;
    }

    private readonly record struct State(bool Disabled, bool Deleted, FormKey? Parent, bool Opposite);
}
