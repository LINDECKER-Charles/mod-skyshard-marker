namespace SkyshardsQuestMarkers.Verification;

/// <summary>Objective target (QSTA) added at the end of an objective.</summary>
/// <param name="ObjectivePosition">Position of the objective in the record (indexes are not guaranteed unique).</param>
internal sealed record AddedTarget(int ObjectivePosition, ushort ObjectiveIndex, int AliasId);

/// <summary>Alias block (ALST or ALLS up to ALED) added after the existing aliases.</summary>
internal sealed record AddedAlias(uint Id, IReadOnlyList<RawSubrecord> Subrecords)
{
    public IReadOnlyList<string> Layout => [.. Subrecords.Select(s => s.Type)];
}

internal sealed record QuestRecordChanges(
    uint? OriginalNextAliasId,
    uint? PatchedNextAliasId,
    IReadOnlyList<AddedTarget> AddedTargets,
    IReadOnlyList<AddedAlias> AddedAliases,
    IReadOnlyList<string> Violations);

/// <summary>
/// Byte-level comparison of a QUST override with its original record. Allowed changes: the ANAM value, targets
/// (QSTA) appended at the end of an objective, alias blocks appended after the existing aliases. Any other
/// difference — record header, subrecord content, order, insertion or removal — is a violation.
/// </summary>
internal static class QuestRecordDiff
{
    private const string Objective = "QOBJ";
    private const string Target = "QSTA";
    private const string NextAliasId = "ANAM";
    private const string ReferenceAlias = "ALST";
    private const string LocationAlias = "ALLS";
    private const string AliasEnd = "ALED";

    public static QuestRecordChanges Compare(RawRecord original, RawRecord patched)
    {
        var violations = HeaderViolations(original, patched).ToList();
        var targets = new List<AddedTarget>();
        var aliases = new List<AddedAlias>();
        uint? originalAnam = null;
        uint? patchedAnam = null;

        IReadOnlyList<RawSubrecord> o = original.Subrecords;
        IReadOnlyList<RawSubrecord> p = patched.Subrecords;
        int i = 0, j = 0, objectivePosition = -1;
        ushort objectiveIndex = 0;
        bool afterAnam = false, inOriginalAlias = false;

        while (j < p.Count && violations.Count == 0)
        {
            var current = p[j];
            var expected = i < o.Count ? o[i] : null;

            if (current.Type == NextAliasId && HasSize(current, 4, violations))
            {
                // The value may change; the subrecord itself replaces the original ANAM or ends the objectives.
                patchedAnam = current.UInt32;
                afterAnam = true;
                if (expected?.Type == NextAliasId && HasSize(expected, 4, violations))
                {
                    originalAnam = expected.UInt32;
                    i++;
                }
                else if (!AtObjectiveBoundary(expected))
                {
                    violations.Add($"ANAM ajouté hors fin d'objectifs, avant {expected}");
                }

                j++;
            }
            else if (expected is not null && expected.SameAs(current))
            {
                if (current.Type == Objective && HasSize(current, 2, violations))
                {
                    objectivePosition++;
                    objectiveIndex = current.UInt16;
                }

                inOriginalAlias = current.Type is ReferenceAlias or LocationAlias || (inOriginalAlias && current.Type != AliasEnd);
                i++;
                j++;
            }
            else if (current.Type == Target && objectivePosition >= 0 && !afterAnam && AtObjectiveBoundary(expected) && HasSize(current, 8, violations))
            {
                targets.Add(new AddedTarget(objectivePosition, objectiveIndex, current.Int32));
                j++;
            }
            else if (current.Type is ReferenceAlias or LocationAlias && afterAnam && !inOriginalAlias
                && expected?.Type is not (ReferenceAlias or LocationAlias) && HasSize(current, 4, violations))
            {
                var end = IndexOf(p, AliasEnd, j);
                if (end < 0)
                {
                    violations.Add($"bloc d'alias {current.UInt32} sans {AliasEnd}");
                    break;
                }

                aliases.Add(new AddedAlias(current.UInt32, [.. p.Skip(j).Take(end - j + 1)]));
                j = end + 1;
            }
            else if (violations.Count == 0)
            {
                violations.Add($"subrecord {j} : {current} au lieu de {expected?.ToString() ?? "fin du record"}");
            }
        }

        if (violations.Count == 0 && i < o.Count)
        {
            violations.Add($"{o.Count - i} subrecord(s) d'origine absents du patch, à partir de {o[i]}");
        }

        return new QuestRecordChanges(originalAnam, patchedAnam, targets, aliases, violations);
    }

    private static IEnumerable<string> HeaderViolations(RawRecord original, RawRecord patched)
    {
        if (original.Type != patched.Type)
        {
            yield return $"type {patched.Type} au lieu de {original.Type}";
        }

        if (original.FormId != patched.FormId)
        {
            yield return $"FormID {patched.FormId:X8} au lieu de {original.FormId:X8}";
        }

        if (original.Flags != patched.Flags)
        {
            yield return $"flags du record 0x{patched.Flags:X} au lieu de 0x{original.Flags:X}";
        }

        if (!original.HeaderTail.Span.SequenceEqual(patched.HeaderTail.Span))
        {
            yield return $"en-tête du record (version control, form version) {Convert.ToHexString(patched.HeaderTail.Span)} au lieu de {Convert.ToHexString(original.HeaderTail.Span)}";
        }
    }

    /// <summary>The original stream is between two objectives or right after the last one.</summary>
    private static bool AtObjectiveBoundary(RawSubrecord? next) => next is null || next.Type is Objective or NextAliasId;

    private static bool HasSize(RawSubrecord subrecord, int size, List<string> violations)
    {
        if (subrecord.Data.Length == size)
        {
            return true;
        }

        violations.Add($"{subrecord.Type} de {subrecord.Data.Length} octets, {size} attendus");
        return false;
    }

    private static int IndexOf(IReadOnlyList<RawSubrecord> subrecords, string type, int start)
    {
        for (var k = start; k < subrecords.Count; k++)
        {
            if (subrecords[k].Type == type)
            {
                return k;
            }
        }

        return -1;
    }
}
