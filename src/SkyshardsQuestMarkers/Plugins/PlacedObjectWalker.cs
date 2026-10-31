using Mutagen.Bethesda.Skyrim;

namespace SkyshardsQuestMarkers.Plugins;

/// <summary>A placed object together with the cell (and worldspace, for exteriors) that contains it.</summary>
internal sealed record PlacedObjectInCell(IPlacedObjectGetter Placed, ICellGetter Cell, IWorldspaceGetter? Worldspace, bool InWorldPersistentCell)
{
    public bool IsInterior => Worldspace is null;
}

/// <summary>Walks interior cell blocks and worldspace blocks of a plugin, yielding every placed object with its parent cell.</summary>
internal static class PlacedObjectWalker
{
    public static IEnumerable<PlacedObjectInCell> Enumerate(ISkyrimModGetter mod)
    {
        foreach (var block in mod.Cells.Records)
        {
            foreach (var subBlock in block.SubBlocks)
            {
                foreach (var cell in subBlock.Cells)
                {
                    foreach (var placed in PlacedObjects(cell))
                    {
                        yield return new PlacedObjectInCell(placed, cell, null, false);
                    }
                }
            }
        }

        foreach (var worldspace in mod.Worldspaces)
        {
            if (worldspace.TopCell is { } persistentCell)
            {
                foreach (var placed in PlacedObjects(persistentCell))
                {
                    yield return new PlacedObjectInCell(placed, persistentCell, worldspace, true);
                }
            }

            foreach (var block in worldspace.SubCells)
            {
                foreach (var subBlock in block.Items)
                {
                    foreach (var cell in subBlock.Items)
                    {
                        foreach (var placed in PlacedObjects(cell))
                        {
                            yield return new PlacedObjectInCell(placed, cell, worldspace, false);
                        }
                    }
                }
            }
        }
    }

    private static IEnumerable<IPlacedObjectGetter> PlacedObjects(ICellGetter cell) =>
        cell.Persistent.Concat(cell.Temporary).OfType<IPlacedObjectGetter>();
}
