using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;
using SkyshardsQuestMarkers.Plugins;
using SkyshardsQuestMarkers.Skyshards;

namespace SkyshardsQuestMarkers.Mapping;

internal enum GeoMethod
{
    /// <summary>The exterior cell has a location (XLCN) whose parent chain reaches a hold.</summary>
    CellLocation,

    /// <summary>No usable cell location: holds of the surrounding cells and of the nearest map marker.</summary>
    Neighbourhood,

    None,
}

/// <param name="Location">Location (XLCN) of the exterior cell containing the position, if any.</param>
/// <param name="Votes">One hold for <see cref="GeoMethod.CellLocation"/>; up to two (surrounding cells, nearest place) otherwise.</param>
internal sealed record GeoLocation(P2Int Grid, FormKey? CellFormKey, LocationInfo? Location, string LocationChain, GeoMethod Method, IReadOnlyList<Hold> Votes);

internal sealed record LocationInfo(string? EditorId, string? Name, FormKey? Parent)
{
    public string Label => string.IsNullOrWhiteSpace(Name) ? PlaceNames.Humanize(EditorId ?? "?") : Name;
}

/// <summary>Named map marker: a place as the player knows it, with its in-game name and marker type.</summary>
internal sealed record MapPlace(string Name, MapMarker.MarkerType Type, P3Float Position, Hold? Hold);

internal sealed record NearbyPlace(MapPlace Place, float Distance);

/// <summary>
/// Geography of Tamriel from the official masters: exterior cell locations, location hierarchy up to the hold,
/// and named map markers (the "known places" riddles refer to).
/// </summary>
internal sealed class GeographyIndex
{
    public const string TamrielEditorId = "Tamriel";
    private const float CellSize = 4096f;
    private const int MaxNeighbourRing = 3;
    private const float NearestPlaceMaxDistance = 6 * CellSize;
    private const int MaxParentDepth = 16;
    private const float UnitScaleTolerance = 1e-4f;

    private readonly Dictionary<P2Int, (FormKey Cell, FormKey? Location)> _cells;
    private readonly Dictionary<FormKey, LocationInfo> _locations;
    private readonly Dictionary<FormKey, Hold> _holdLocations;
    private readonly List<MapPlace> _places = [];

    private GeographyIndex(
        Dictionary<P2Int, (FormKey Cell, FormKey? Location)> cells,
        Dictionary<FormKey, LocationInfo> locations,
        Dictionary<FormKey, Hold> holdLocations)
    {
        _cells = cells;
        _locations = locations;
        _holdLocations = holdLocations;
    }

    public int CellCount => _cells.Count;

    public int PlaceCount => _places.Count;

    public static GeographyIndex Build(PluginContext context)
    {
        var tamriel = context.Vanilla[0].Worldspaces.FirstOrDefault(w => w.EditorID == TamrielEditorId)?.FormKey
            ?? throw new PatcherException("Worldspace Tamriel introuvable dans Skyrim.esm.");

        var cells = new Dictionary<P2Int, (FormKey, FormKey?)>();
        var markers = new Dictionary<FormKey, (string Name, MapMarker.MarkerType Type, P3Float Position)>();
        foreach (var worldspace in context.Vanilla.SelectMany(m => m.Worldspaces))
        {
            if (TamrielOffset(worldspace, tamriel) is not { } offset)
            {
                continue;
            }

            foreach (var cell in worldspace.FormKey == tamriel ? worldspace.SubCells.SelectMany(b => b.Items).SelectMany(s => s.Items) : [])
            {
                if (cell.Grid is { } grid)
                {
                    cells[grid.Point] = (cell.FormKey, cell.Location.FormKeyNullable);
                }
            }

            // Map markers are persistent references: they live in the worldspace persistent cell. Later masters
            // override earlier ones, including by deleting the reference or stripping its marker.
            foreach (var placed in worldspace.TopCell?.Persistent.OfType<IPlacedObjectGetter>() ?? [])
            {
                if (!placed.IsDeleted && placed.MapMarker?.Name?.String is { Length: > 0 } name && placed.Placement is { } placement)
                {
                    var position = placement.Position;
                    markers[placed.FormKey] = (name, placed.MapMarker.Type, new P3Float(position.X + offset.X, position.Y + offset.Y, position.Z + offset.Z));
                }
                else
                {
                    markers.Remove(placed.FormKey);
                }
            }
        }

        var locations = new Dictionary<FormKey, LocationInfo>();
        foreach (var location in context.Vanilla.SelectMany(m => m.Locations))
        {
            locations[location.FormKey] = new LocationInfo(location.EditorID, location.Name?.String, location.ParentLocation.FormKeyNullable);
        }

        var holdLocations = new Dictionary<FormKey, Hold>();
        foreach (var hold in Holds.All)
        {
            var match = locations.FirstOrDefault(l => string.Equals(l.Value.EditorId, hold.LocationEditorId, StringComparison.OrdinalIgnoreCase));
            if (match.Key.IsNull)
            {
                throw new PatcherException($"Location vanilla {hold.LocationEditorId} introuvable (hold {hold.DisplayName}).");
            }

            holdLocations[match.Key] = hold.Hold;
        }

        // Place hold from the cells around the marker, not from the location pointing to it: a few vanilla
        // locations reference another place's marker (e.g. KnifepointRidgeLocation -> Robber's Gorge marker).
        var index = new GeographyIndex(cells, locations, holdLocations);
        index._places.AddRange(markers.Values.Select(m => new MapPlace(m.Name, m.Type, m.Position, index.HoldAt(GridOf(m.Position)))));
        return index;
    }

    /// <summary>
    /// Translation from the worldspace coordinates to Tamriel's: zero for Tamriel, the world-map offset (ONAM) for
    /// child worldspaces drawn on Tamriel's map at unit scale (walled cities, Japhet's Folly, Sky Haven Temple...).
    /// Null for the others, whose markers belong to separate maps.
    /// </summary>
    private static P3Float? TamrielOffset(IWorldspaceGetter worldspace, FormKey tamriel) =>
        worldspace.FormKey == tamriel ? new P3Float(0, 0, 0)
        : worldspace.Parent?.Worldspace.FormKey == tamriel && Math.Abs(worldspace.WorldMapOffsetScale - 1f) < UnitScaleTolerance ? worldspace.WorldMapCellOffset
        : null;

    public static P2Int GridOf(P3Float position) =>
        new((int)MathF.Floor(position.X / CellSize), (int)MathF.Floor(position.Y / CellSize));

    public GeoLocation Locate(P3Float position)
    {
        var grid = GridOf(position);
        var hasCell = _cells.TryGetValue(grid, out var cell);
        var chain = "cellule sans location";
        LocationInfo? location = null;
        if (hasCell && cell.Location is { } locationKey)
        {
            (var hold, chain) = ResolveHold(locationKey);
            location = _locations.GetValueOrDefault(locationKey);
            if (hold is { } cellHold)
            {
                return new GeoLocation(grid, cell.Cell, location, chain, GeoMethod.CellLocation, [cellHold]);
            }
        }

        var nearestPlace = NearestPlaces(position, 1).FirstOrDefault(p => p.Distance <= NearestPlaceMaxDistance);
        var votes = new[] { NeighbourHold(grid), nearestPlace?.Place.Hold }.OfType<Hold>().ToList();
        return new GeoLocation(grid, hasCell ? cell.Cell : null, location, chain, votes.Count > 0 ? GeoMethod.Neighbourhood : GeoMethod.None, votes);
    }

    public IReadOnlyList<NearbyPlace> NearestPlaces(P3Float position, int count) =>
        _places
            .Select(p => new NearbyPlace(p, Distance2D(position, p.Position)))
            .OrderBy(p => p.Distance)
            .Take(count)
            .ToList();

    private Hold? HoldAt(P2Int grid) =>
        (_cells.TryGetValue(grid, out var cell) && cell.Location is { } location ? ResolveHold(location).Hold : null)
        ?? NeighbourHold(grid);

    /// <summary>Majority hold of the nearest ring of cells whose location resolves to a hold.</summary>
    private Hold? NeighbourHold(P2Int grid) =>
        Enumerable.Range(1, MaxNeighbourRing)
            .Select(ring => Ring(grid, ring)
                .Select(p => _cells.TryGetValue(p, out var c) && c.Location is { } l ? ResolveHold(l).Hold : null)
                .OfType<Hold>()
                .ToList())
            .FirstOrDefault(holds => holds.Count > 0)?
            .GroupBy(h => h)
            .OrderByDescending(g => g.Count())
            .First()
            .Key;

    private (Hold? Hold, string Chain) ResolveHold(FormKey location)
    {
        var chain = new List<string>();
        FormKey? current = location;
        for (var depth = 0; current is { } key && depth < MaxParentDepth; depth++)
        {
            var info = _locations.GetValueOrDefault(key);
            chain.Add(info?.EditorId ?? key.ToString());
            if (_holdLocations.TryGetValue(key, out var hold))
            {
                return (hold, string.Join(" > ", chain));
            }

            current = info?.Parent;
        }

        return (null, string.Join(" > ", chain));
    }

    private static IEnumerable<P2Int> Ring(P2Int center, int radius)
    {
        for (var dx = -radius; dx <= radius; dx++)
        {
            for (var dy = -radius; dy <= radius; dy++)
            {
                if (Math.Max(Math.Abs(dx), Math.Abs(dy)) == radius)
                {
                    yield return new P2Int(center.X + dx, center.Y + dy);
                }
            }
        }
    }

    private static float Distance2D(P3Float a, P3Float b) => MathF.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)));
}
