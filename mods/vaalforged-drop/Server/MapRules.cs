/// <summary>The map drop tables, free of game types.</summary>
public static class MapRules
{
    /// <summary>The tiers a dropped map has in a map of each tier (from 1), in percent: each row starts at tier First.</summary>
    public static readonly (int First, double[] Percent)[] Tiers =
    [
        (1, [75, 20, 5]),
        (1, [20, 55, 20, 5]),
        (1, [12, 18, 45, 19, 6]),
        (1, [8, 12, 18, 42, 15, 5]),
        (1, [3, 7, 12, 18, 42, 13, 5]),
        (2, [3, 6, 11, 17, 43, 15, 5]),
        (3, [3, 6, 10, 16, 42, 17, 6]),
        (4, [2, 5, 9, 15, 43, 19, 7]),
        (5, [2, 4, 8, 14, 44, 21, 7]),
        (6, [2, 4, 8, 14, 44, 21, 7]),
        (7, [2, 4, 8, 14, 42, 22, 8]),
        (8, [2, 4, 8, 14, 40, 23, 9]),
        (9, [2, 4, 8, 14, 38, 24, 10]),
        (10, [2, 4, 8, 14, 34, 25, 13]),
        (11, [2, 5, 10, 20, 43, 20]),
        (12, [3, 7, 15, 30, 45]),
    ];

    /// <summary>A tier from the row of the map it drops in.</summary>
    public static int PickTier(int areaTier, Random rng)
    {
        var (first, percent) = Tiers[Math.Clamp(areaTier, 1, Tiers.Length) - 1];
        double at = rng.NextDouble() * percent.Sum();
        for (int i = 0; i < percent.Length; i++)
            if ((at -= percent[i]) < 0) return first + i;
        return first + percent.Length - 1;
    }

    /// <summary>The chance a tier 16 map drops as a Nightmare map: by Voidstones, halved for each one the area already dropped.</summary>
    public static double NightmareChance(IReadOnlyList<double> byVoidstones, int voidstones, int dropped) =>
        voidstones < 1 || byVoidstones.Count == 0 ? 0
            : byVoidstones[Math.Min(voidstones, byVoidstones.Count) - 1] * Math.Pow(0.5, Math.Max(0, dropped));

    /// <summary>The server's own map chance per kill before its multipliers (ItemDrops.Map), by MonsterRarity.</summary>
    public static double StockChance(GameServer.Core.Protocol.Instance.MonsterRarity rarity) => rarity switch
    {
        GameServer.Core.Protocol.Instance.MonsterRarity.Normal => 0.004,
        GameServer.Core.Protocol.Instance.MonsterRarity.Magic => 0.012,
        GameServer.Core.Protocol.Instance.MonsterRarity.Rare => 0.05,
        _ => 0.20,
    };
}
