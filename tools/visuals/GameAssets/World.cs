using System.Text.Json;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Binary.Parameters;
using Mutagen.Bethesda.Skyrim;
using Mutagen.Bethesda.Strings;

namespace GameAssets;

/// <summary>
/// Tamriel worldspace of Skyrim.esm: landscape heights (VHGT), per-cell water levels and named map markers.
/// Writes heights.f32 (float32 little-endian, rows north to south, columns west to east, <see cref="Samples"/> per cell)
/// and world.json describing it.
/// </summary>
internal static class World
{
    public const int CellUnits = 4096;
    private const int Samples = 32;
    private static readonly ModKey SkyrimEsm = ModKey.FromNameAndExtension("Skyrim.esm");
    private static readonly FormKey Tamriel = new(SkyrimEsm, 0x00003C);
    private static readonly FormKey MapMarkerBase = new(SkyrimEsm, 0x000010);
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static int Export(string data, string output)
    {
        var path = Path.Combine(data, SkyrimEsm.FileName);
        var parameters = new BinaryReadParameters { StringsParam = new StringsReadParameters { TargetLanguage = Language.English } };
        using var mod = SkyrimMod.CreateFromBinaryOverlay(new ModPath(SkyrimEsm, path), SkyrimRelease.SkyrimSE, parameters);
        var world = mod.Worldspaces.First(w => w.FormKey == Tamriel);
        var cells = world.SubCells.SelectMany(b => b.Items).SelectMany(s => s.Items).Where(c => c.Grid is not null).ToList();

        var heights = new Dictionary<(int X, int Y), float[,]>();
        var water = new SortedDictionary<string, float>(StringComparer.Ordinal);
        foreach (var cell in cells)
        {
            var p = cell.Grid!.Point;
            if (cell.Landscape?.VertexHeightMap is { } vhgt)
            {
                heights[(p.X, p.Y)] = Decode(vhgt);
            }
            if (cell.WaterHeight is { } h && Math.Abs(h) < 1e9f)
            {
                water[$"{p.X},{p.Y}"] = h;
            }
        }
        CheckSeams(heights);

        int minX = heights.Keys.Min(k => k.X), maxX = heights.Keys.Max(k => k.X);
        int minY = heights.Keys.Min(k => k.Y), maxY = heights.Keys.Max(k => k.Y);
        int w = (maxX - minX + 1) * Samples, hgt = (maxY - minY + 1) * Samples;
        var defaults = world.LandDefaults;
        var grid = new float[w * hgt];
        Array.Fill(grid, defaults?.DefaultLandHeight ?? -2048f);
        foreach (var ((cx, cy), cell) in heights)
        {
            for (var y = 0; y < Samples; y++)
            {
                var row = (maxY - cy) * Samples + (Samples - 1 - y);
                for (var x = 0; x < Samples; x++)
                {
                    grid[row * w + (cx - minX) * Samples + x] = cell[x, y];
                }
            }
        }

        Directory.CreateDirectory(output);
        using (var fs = File.Create(Path.Combine(output, "heights.f32")))
        {
            var bytes = new byte[grid.Length * sizeof(float)];
            Buffer.BlockCopy(grid, 0, bytes, 0, bytes.Length);
            fs.Write(bytes);
        }

        // Walled cities (Whiterun, Solitude...) are child worldspaces sharing Tamriel's coordinates.
        var children = mod.Worldspaces.Where(c => c.Parent?.Worldspace.FormKey == Tamriel).ToList();
        var markers = new[] { world }.Concat(children).SelectMany(MapMarkers)
            .OrderBy(m => m.FormKey, StringComparer.Ordinal).ToList();
        var map = world.MapData;
        var json = new
        {
            worldspace = world.EditorID,
            cellUnits = CellUnits,
            samplesPerCell = Samples,
            cellMin = new { x = minX, y = minY },
            cellMax = new { x = maxX, y = maxY },
            width = w,
            height = hgt,
            defaultLandHeight = defaults?.DefaultLandHeight,
            defaultWaterHeight = defaults?.DefaultWaterHeight,
            worldMap = map is null ? null : new
            {
                northwestCell = new { x = map.NorthwestCellCoords.X, y = map.NorthwestCellCoords.Y },
                southeastCell = new { x = map.SoutheastCellCoords.X, y = map.SoutheastCellCoords.Y },
                usableDimensions = new { x = map.UsableDimensions.X, y = map.UsableDimensions.Y },
            },
            cellWaterHeights = water,
            mapMarkers = markers,
        };
        File.WriteAllText(Path.Combine(output, "world.json"),
            JsonSerializer.Serialize(json, Indented) + "\n");
        Console.WriteLine($"{world.EditorID}: {heights.Count} landscapes, cells x {minX}..{maxX} y {minY}..{maxY}, "
            + $"{water.Count} water levels, {markers.Count} map markers -> {output}");
        return 0;
    }

    // VHGT: an offset, then 33x33 signed deltas; the first delta of a row continues the previous row's first height.
    // Heights are in units of 8 game units. Index [x, y], y = 0 on the south edge.
    private static float[,] Decode(ILandscapeVertexHeightMapGetter vhgt)
    {
        var map = vhgt.HeightMap;
        var result = new float[33, 33];
        var rowStart = vhgt.Offset;
        for (var y = 0; y < 33; y++)
        {
            rowStart += unchecked((sbyte)map[0, y]);
            var h = rowStart;
            result[0, y] = h * 8;
            for (var x = 1; x < 33; x++)
            {
                h += unchecked((sbyte)map[x, y]);
                result[x, y] = h * 8;
            }
        }
        return result;
    }

    // Neighbouring cells share their edge vertices: a decoding or orientation error shows up as seams.
    private static void CheckSeams(Dictionary<(int X, int Y), float[,]> heights)
    {
        int pairs = 0, bad = 0;
        foreach (var ((x, y), cell) in heights)
        {
            if (heights.TryGetValue((x + 1, y), out var east))
            {
                pairs++;
                bad += Enumerable.Range(0, 33).Any(i => Math.Abs(cell[32, i] - east[0, i]) > 0.01f) ? 1 : 0;
            }
            if (heights.TryGetValue((x, y + 1), out var north))
            {
                pairs++;
                bad += Enumerable.Range(0, 33).Any(i => Math.Abs(cell[i, 32] - north[i, 0]) > 0.01f) ? 1 : 0;
            }
        }
        Console.WriteLine($"seam check: {pairs - bad}/{pairs} neighbouring edges match");
        if (bad * 100 > pairs)
        {
            throw new InvalidOperationException($"{bad} of {pairs} cell edges do not match: VHGT decoding is wrong");
        }
    }

    private static IEnumerable<Marker> MapMarkers(IWorldspaceGetter world)
    {
        var cells = world.SubCells.SelectMany(b => b.Items).SelectMany(s => s.Items);
        var refs = (world.TopCell?.Persistent ?? []).Concat(cells.SelectMany(c => c.Persistent.Concat(c.Temporary)));
        return refs.OfType<IPlacedObjectGetter>()
            .Where(r => r.Base.FormKey == MapMarkerBase && r.MapMarker?.Name?.String is { Length: > 0 } && r.Placement is not null)
            .Select(r => new Marker(
                r.FormKey.ToString(),
                world.EditorID ?? "",
                r.MapMarker!.Name!.String!,
                r.MapMarker.Type.ToString(),
                Math.Round(r.Placement!.Position.X, 1),
                Math.Round(r.Placement.Position.Y, 1)));
    }

    private sealed record Marker(string FormKey, string Worldspace, string Name, string Type, double X, double Y);
}
