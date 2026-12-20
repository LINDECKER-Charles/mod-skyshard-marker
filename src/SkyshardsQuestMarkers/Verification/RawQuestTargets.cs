namespace SkyshardsQuestMarkers.Verification;

/// <summary>Objective target (QSTA) of a QUST record, with the reference its alias is forced to.</summary>
/// <param name="AliasId">Alias the target points to, as stored in the QSTA.</param>
/// <param name="ForcedReference">Raw FormID of the alias's Specific Reference (ALFR); null when the alias has none.</param>
internal sealed record RawQuestTarget(ushort ObjectiveIndex, int AliasId, uint? ForcedReference);

/// <summary>Reads the objective targets of a QUST record from its raw subrecords, without its masters.</summary>
internal static class RawQuestTargets
{
    private const string ForcedReference = "ALFR";

    /// <exception cref="InvalidDataException">A QOBJ, QSTA, alias header or ALFR has an unexpected size.</exception>
    public static IReadOnlyList<RawQuestTarget> Read(RawRecord quest)
    {
        var targets = new List<(ushort ObjectiveIndex, int AliasId)>();
        var forced = new Dictionary<uint, uint>();
        ushort? objective = null;
        uint? alias = null;
        foreach (var subrecord in quest.Subrecords)
        {
            switch (subrecord.Type)
            {
                case QuestRecordDiff.Objective:
                    objective = Sized(subrecord, 2).UInt16;
                    break;
                case QuestRecordDiff.Target when objective is { } index:
                    targets.Add((index, Sized(subrecord, 8).Int32));
                    break;
                case QuestRecordDiff.NextAliasId:
                    objective = null;
                    break;
                case QuestRecordDiff.ReferenceAlias or QuestRecordDiff.LocationAlias:
                    objective = null;
                    alias = Sized(subrecord, 4).UInt32;
                    break;
                case ForcedReference when alias is { } id:
                    forced[id] = Sized(subrecord, 4).UInt32;
                    break;
                case QuestRecordDiff.AliasEnd:
                    alias = null;
                    break;
                default:
                    break;
            }
        }

        return
        [
            .. targets.Select(t => new RawQuestTarget(
                t.ObjectiveIndex,
                t.AliasId,
                t.AliasId >= 0 && forced.TryGetValue((uint)t.AliasId, out var reference) ? reference : null)),
        ];
    }

    private static RawSubrecord Sized(RawSubrecord subrecord, int size) =>
        subrecord.Data.Length >= size
            ? subrecord
            : throw new InvalidDataException($"{subrecord.Type} de {subrecord.Data.Length} octets, {size} attendus au moins.");
}
