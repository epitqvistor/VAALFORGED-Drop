namespace Vaalytics.Mods.VaalforgedDrop;

/// <summary>The arithmetic of an equipment drop's rarity and quality, free of game types.</summary>
public static class ItemMath
{
    public enum Kind { Equipment, Jewel, Flask }

    /// <summary>The chances of a drop being unique, rare, magic and normal (they add up to 1) as the server rolls it: one
    /// roll after the other, a jewel at least magic, a flask never rare.</summary>
    public static double[] Stock(double unique, double rare, double magic, Kind kind)
    {
        (unique, rare, magic) = (Math.Clamp(unique, 0, 1), Math.Clamp(rare, 0, 1), Math.Clamp(magic, 0, 1));
        double r = kind == Kind.Flask ? 0 : (1 - unique) * rare, rest = 1 - unique - r;
        double m = kind == Kind.Jewel ? rest : rest * magic;
        return [unique, r, m, rest - m];
    }

    /// <summary>The same with each chance being that of all drops: what does not fit goes, the most common first. A flask's
    /// share of rare is magic.</summary>
    public static double[] Wanted(double unique, double rare, double magic, Kind kind)
    {
        double u = Math.Clamp(unique, 0, 1), r = Math.Clamp(rare, 0, 1 - u), m = Math.Clamp(magic, 0, 1 - u - r);
        if (kind == Kind.Flask) (r, m) = (0, r + m);
        if (kind == Kind.Jewel) m = 1 - u - r;
        return [u, r, m, Math.Max(0, 1 - u - r - m)];
    }

    /// <summary>The rarity (0 unique to 3 normal) a drop of rarity <paramref name="rolled"/> gets so that drops rolled with
    /// the stock chances come out with the wanted ones, changing as few as can be: where the wanted chances are the higher
    /// ones, nothing gets worse.</summary>
    public static int Correct(int rolled, double[] stock, double[] wanted, Random rng)
    {
        double at = 0;
        for (int i = 0; i < rolled; i++) at += stock[i];
        at += rng.NextDouble() * stock[rolled];
        for (int i = 0; i < wanted.Length; i++)
            if ((at -= wanted[i]) < 0) return i;
        return wanted.Length - 1;
    }

    /// <summary>An amount (a quality, a stack) by chances in percent, 0 when none of them comes up; within a range all are as likely.</summary>
    public static int Amount(IReadOnlyList<(int From, int To, double Percent)> chances, double outOf, Random rng)
    {
        double at = rng.NextDouble() * Math.Max(outOf, chances.Sum(c => c.Percent));
        foreach (var (from, to, percent) in chances)
            if ((at -= percent) < 0) return rng.Next(from, to + 1);
        return 0;
    }

    /// <summary>The "1-10" or "21" at the end of a setting's name.</summary>
    public static (int From, int To)? Range(string name)
    {
        string[] parts = name[(name.LastIndexOf(' ') + 1)..].Split('-');
        return int.TryParse(parts[0], out int from) && int.TryParse(parts[^1], out int to) && from is >= 1 && to >= from && to <= 30 ? (from, to) : null;
    }
}
