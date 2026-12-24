using Mutagen.Bethesda.Skyrim;

namespace GameWorld;

/// <summary>
/// Landscape of Tamriel. Writes land.bin, per cell: x, y, water height (float, NaN: none), four base textures (index in
/// bases.json, -1: none; quadrants south-west, south-east, north-west, north-east), 33x33 RGB vertex colours (rows south to
/// north), number of layers, then per layer: quadrant, texture, 17x17 opacities as bytes.
/// </summary>
internal sealed class Land(IReadOnlyList<ISkyrimModDisposableGetter> mods, Bases bases)
{
    private const int Side = 33, QuadSide = 17;

    public void Write(string output)
    {
        var cells = new Dictionary<(int X, int Y), (ILandscapeGetter? Land, float Water)>();
        foreach (var world in mods.SelectMany(m => m.Worldspaces).Where(w => w.FormKey.ID == 0x3C && w.FormKey.ModKey == mods[0].ModKey))
        {
            foreach (var cell in world.SubCells.SelectMany(b => b.Items).SelectMany(s => s.Items).Where(c => c.Grid is not null))
            {
                var at = (cell.Grid!.Point.X, cell.Grid.Point.Y);
                var before = cells.GetValueOrDefault(at, (null, float.NaN));
                cells[at] = (cell.Landscape ?? before.Item1, cell.WaterHeight is { } h && Math.Abs(h) < 1e9f ? h : before.Item2);
            }
        }

        using var file = new BinaryWriter(File.Create(Path.Combine(output, "land.bin")));
        file.Write(cells.Count);
        foreach (var ((x, y), (land, water)) in cells)
        {
            file.Write(x);
            file.Write(y);
            file.Write(water);
            var layers = land?.Layers ?? [];
            var ground = new[] { -1, -1, -1, -1 };
            foreach (var layer in layers.Where(l => l is not IAlphaLayerGetter && !l.Header!.Texture.IsNull))
            {
                ground[(int)layer.Header!.Quadrant] = bases.LandTexture(layer.Header.Texture.FormKey);
            }
            Array.ForEach(ground, file.Write);
            for (var i = 0; i < Side * Side; i++)
            {
                var c = land?.VertexColors?[i % Side, i / Side];
                file.Write(c?.X ?? 255);
                file.Write(c?.Y ?? 255);
                file.Write(c?.Z ?? 255);
            }
            var above = layers.OfType<IAlphaLayerGetter>().Where(l => l.AlphaLayerData is not null && !l.Header!.Texture.IsNull)
                .OrderBy(l => l.Header!.LayerNumber).ToList();
            file.Write(above.Count);
            foreach (var layer in above)
            {
                file.Write((int)layer.Header!.Quadrant);
                file.Write(bases.LandTexture(layer.Header.Texture.FormKey));
                var opacity = new byte[QuadSide * QuadSide];
                foreach (var point in layer.AlphaLayerData!)
                {
                    opacity[point.Position] = (byte)Math.Clamp(MathF.Round(point.Opacity * 255), 0, 255);
                }
                file.Write(opacity);
            }
        }
        Console.WriteLine($"{cells.Count} landscape cells");
    }
}
