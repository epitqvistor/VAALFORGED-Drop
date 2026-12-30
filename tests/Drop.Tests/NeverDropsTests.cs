using Vaalytics.Mods.VaalforgedDrop;

namespace Drop.Tests;

public sealed class NeverDropsTests
{
    static readonly NeverDrops Cards = new(new Dictionary<string, double> { ["Hubris"] = 0, ["Rain of Chaos"] = 801, ["The Doctor"] = 0.1 },
        new Dictionary<string, double> { ["T0"] = 0, ["T4"] = 39, ["T5"] = 55 });

    [Theory]
    [InlineData("Hubris", "T4", true)]          // off by itself
    [InlineData("Hubris", null, true)]          // also when the tier table cannot be read
    [InlineData("The Doctor", "T0", true)]      // off with its tier
    [InlineData("The Doctor", null, false)]
    [InlineData("Rain of Chaos", "T5", false)]
    [InlineData("Another Mod's Card", "T0", false)]
    public void TellsWhatIsTurnedOff(string name, string? tier, bool never) => Assert.Equal(never, Cards.Is(name, tier));

    [Fact]
    public void ListsOnlyWhatTheSettingsName()
    {
        Assert.True(Cards.Lists("Hubris"));
        Assert.False(Cards.Lists("Another Mod's Card"));
    }

    [Fact]
    public void CurrencyAtZero_IsOff_AndAGroupOnlyWithAllOfIt()
    {
        var off = NeverDrops.Currency([("Chaos Orb", 0), ("Vaal Orb", 0), ("Divine Orb", 0.1)],
            [("Tainted Chaos Orb", 0), ("Tainted Exalted Orb", 5)], [("Maven's Chisel of Avarice", 0), ("Maven's Chisel of Scarabs", 0)]);
        Assert.Equal(["Chaos Orb", "Maven's Chisel of Avarice", "Maven's Chisel of Scarabs", "Vaal Orb"], off.Order(StringComparer.Ordinal));
    }
}
