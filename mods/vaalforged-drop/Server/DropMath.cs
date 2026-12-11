/// <summary>The arithmetic of the mod, free of game types.</summary>
public static class DropMath
{
    /// <summary>Factors that turn stock weights into the wanted shares while the listed entries keep their total weight, so
    /// the entries that are not listed (scrolls, Stacked Decks...) drop exactly as often as before.</summary>
    public static Dictionary<string, double> Factors(IReadOnlyDictionary<string, double> stock, IReadOnlyDictionary<string, double> shares)
    {
        double stockTotal = 0, shareTotal = 0;
        foreach (var (id, share) in shares)
            if (stock.TryGetValue(id, out double w) && w > 0) { stockTotal += w; shareTotal += share; }
        var factors = new Dictionary<string, double>(StringComparer.Ordinal);
        if (shareTotal <= 0) return factors;
        foreach (var (id, share) in shares)
            if (stock.TryGetValue(id, out double w) && w > 0) factors[id] = share / shareTotal * stockTotal / w;
        return factors;
    }

    /// <summary>One of the candidates by weight, or null when none has any.</summary>
    public static T? Pick<T>(IReadOnlyList<(T Value, double Weight)> from, Func<T, bool> allowed, Random rng) where T : class
    {
        double total = 0;
        foreach (var (value, weight) in from) if (weight > 0 && allowed(value)) total += weight;
        if (total <= 0) return null;
        double at = rng.NextDouble() * total;
        T? last = null;
        foreach (var (value, weight) in from)
        {
            if (weight <= 0 || !allowed(value)) continue;
            last = value;
            if ((at -= weight) < 0) break;
        }
        return last;
    }

    /// <summary>Whether a drop the server rolls with chance <paramref name="stock"/> is there after correcting it to
    /// <paramref name="wanted"/>: a rarer one is thinned, a more common one is topped up.</summary>
    public static bool Corrected(bool dropped, double stock, double wanted, Random rng)
    {
        if (dropped) return stock <= wanted || rng.NextDouble() < wanted / stock;
        return wanted > stock && rng.NextDouble() < (wanted - stock) / (1 - stock);
    }
}
