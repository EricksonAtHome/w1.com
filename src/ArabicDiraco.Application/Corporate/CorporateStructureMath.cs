namespace ArabicDiraco.Application.Corporate;

/// <summary>A holding in time: who holds how much of what, from and until when (the end date is the first day it no longer applies).</summary>
public readonly record struct HoldingSpan(Guid Id, Guid Held, Guid? OwnerEntity, decimal Shares, DateOnly From, DateOnly? To)
{
    public bool ActiveOn(DateOnly day) => From <= day && (To is null || To > day);
    public bool Overlaps(DateOnly from, DateOnly? to) => (To is null || To > from) && (to is null || From < to);
}

/// <summary>The rules of a group structure, without the database: totals, cycles and look-through interest.</summary>
public static class CorporateStructureMath
{
    /// <summary>
    /// The highest total of shares of <paramref name="held"/> on any day of the period, counting <paramref name="candidate"/>
    /// instead of the stored holding with the same id. Totals only change when a holding starts, so checking the period's
    /// first day and every start inside it is enough.
    /// </summary>
    public static decimal MaxTotal(IEnumerable<HoldingSpan> holdings, HoldingSpan candidate)
    {
        var relevant = holdings.Where(h => h.Held == candidate.Held && h.Id != candidate.Id && h.Overlaps(candidate.From, candidate.To))
            .Append(candidate).ToList();
        var days = relevant.Select(h => h.From).Where(d => d >= candidate.From && (candidate.To is null || d < candidate.To))
            .Append(candidate.From).Distinct();
        return days.Max(day => relevant.Where(h => h.ActiveOn(day)).Sum(h => h.Shares));
    }

    /// <summary>
    /// Whether <paramref name="owner"/> holding shares in <paramref name="held"/> closes a circle: <paramref name="held"/>
    /// already holds, directly or through others, shares in <paramref name="owner"/>. Holdings that ended before the new
    /// one starts don't count.
    /// </summary>
    public static bool WouldCreateCycle(IEnumerable<HoldingSpan> holdings, Guid owner, Guid held, DateOnly from, DateOnly? to, Guid? ignoreId = null)
    {
        if (owner == held) return true;
        var edges = holdings.Where(h => h.OwnerEntity is not null && h.Id != ignoreId && h.Overlaps(from, to))
            .GroupBy(h => h.OwnerEntity!.Value).ToDictionary(g => g.Key, g => g.Select(h => h.Held).ToList());
        var seen = new HashSet<Guid>();
        var stack = new Stack<Guid>();
        stack.Push(held);
        while (stack.Count > 0)
        {
            var current = stack.Pop();
            if (current == owner) return true;
            if (!seen.Add(current) || !edges.TryGetValue(current, out var next)) continue;
            foreach (var n in next) stack.Push(n);
        }
        return false;
    }

    /// <summary>
    /// Look-through interest on <paramref name="day"/>: for every entity, how much of it each top parent (an entity with no
    /// owner among the group's entities) holds through every chain, as a percentage rounded to 4 decimals.
    /// </summary>
    public static Dictionary<Guid, Dictionary<Guid, decimal>> GroupInterest(IReadOnlyCollection<Guid> entities, IEnumerable<HoldingSpan> holdings, DateOnly day)
    {
        var active = holdings.Where(h => h.OwnerEntity is not null && h.ActiveOn(day)).ToList();
        var ownersOf = active.GroupBy(h => h.Held).ToDictionary(g => g.Key, g => g.Select(h => (Owner: h.OwnerEntity!.Value, Share: h.Shares / 100m)).ToList());
        var tops = entities.Where(e => !ownersOf.ContainsKey(e)).ToHashSet();
        var memo = new Dictionary<Guid, Dictionary<Guid, decimal>>();

        Dictionary<Guid, decimal> Of(Guid entity, HashSet<Guid> path)
        {
            if (memo.TryGetValue(entity, out var known)) return known;
            var result = new Dictionary<Guid, decimal>();
            if (tops.Contains(entity)) result[entity] = 1m;
            else if (ownersOf.TryGetValue(entity, out var owners) && path.Add(entity))
            {
                foreach (var (owner, share) in owners)
                foreach (var (top, interest) in Of(owner, path))
                    result[top] = result.GetValueOrDefault(top) + interest * share;
                path.Remove(entity);
            }
            memo[entity] = result;
            return result;
        }

        return entities.ToDictionary(e => e, e => Of(e, new HashSet<Guid>())
            .Where(kv => kv.Value > 0)
            .ToDictionary(kv => kv.Key, kv => Math.Round(kv.Value * 100m, 4, MidpointRounding.ToEven)));
    }
}
