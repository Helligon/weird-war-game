using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class DefenderBonusTests
{
    private static DefenderBonusRules Rules(string value = "morale=10 defence=10") =>
        new(ParameterTable.Parse("P-MAP-08 = " + value + " # placeholder (open)"));

    private static readonly DefenderBonus Bonus = new(10, 10);

    // The demo game with an east Brigade attacking an adjacent west one, the defender first placed by <paramref name="place"/>.
    private static GameState Battle(Func<GameState, HexCoord>? place = null)
    {
        var game = DemoGame.Start();
        var attacker = game.Brigades.First(b => b.Faction == "east");
        var defender = game.Brigades.First(b => b.Faction == "west");
        bool Free(HexCoord h) => game.TerrainCostFactor(h) != null && game.Brigades.All(b => b.Position != h);
        if (place == null) defender.Position = attacker.Position.Neighbours().First(h => Free(h) && game.Locations.All(l => l.Position != h));
        else
        {
            defender.Position = place(game);
            attacker.Position = defender.Position.Neighbours().First(Free);
        }
        var result = game.ApplyCommand(new MoveBrigadeCommand("east", attacker.Id, new[] { defender.Position }));
        Assert.True(result.Accepted, result.Reason);
        return game;
    }

    private static DefenderBonus Defender(GameState game) => Rules().For(game, game.Battles[0], game.Battles[0].DefenderId);

    [Theory]
    [InlineData(LocationType.Major)]
    [InlineData(LocationType.Supply)]
    [InlineData(LocationType.Command)]
    public void MAP_030_a_defender_on_any_ST_gets_the_same_P_MAP_08_points(LocationType type)
        => Assert.Equal(Bonus, Rules().For(type, trenches: false));

    [Theory]
    [InlineData(LocationType.Hq)]
    [InlineData(LocationType.Fob)]
    public void CRD_028_a_defender_in_a_base_gets_the_P_MAP_08_points(LocationType type)
        => Assert.Equal(Bonus, Rules().For(type, trenches: false));

    [Fact]
    public void MAP_030_defence_points_are_added_not_taken_as_a_share()
    {
        var type = SectionTypeTable.LoadShipped().Get("riflemen");
        var hit = new HitRules(ParameterTable.LoadShipped());
        var bonus = Rules().For(LocationType.Major, trenches: false);

        Assert.Equal(0.10m, bonus.Defence);
        Assert.Equal(100m * (1m - (type.Defence + 0.10m)), hit.Damage(100m, WeaponKind.Ordinary, type, bonus.Defence));
    }

    [Fact]
    public void MAP_030_the_points_come_from_P_MAP_08()
        => Assert.Equal(new DefenderBonus(7, 12), Rules("morale=7 defence=12").For(LocationType.Major, trenches: false));

    [Fact]
    public void MAP_030_the_shipped_P_MAP_08_is_a_placeholder_of_10_and_10()
    {
        var shipped = ParameterTable.LoadShipped();

        Assert.True(shipped.IsPlaceholder("P-MAP-08"));
        Assert.Equal(Bonus, new DefenderBonusRules(shipped).For(LocationType.Major, trenches: false));
    }

    [Fact]
    public void MAP_030_a_missing_or_negative_P_MAP_08_is_an_error()
    {
        Assert.Throws<MissingParameterException>(() => new DefenderBonusRules(ParameterTable.Parse("")));
        Assert.Throws<ParameterFormatException>(() => Rules("morale=-1 defence=10"));
        Assert.Throws<ParameterFormatException>(() => Rules("morale=10 defence=-1"));
    }

    [Fact]
    public void CRD_028_trenches_give_the_base_bonus_and_plain_ground_none()
    {
        Assert.Equal(Rules().For(LocationType.Hq, trenches: false), Rules().For(null, trenches: true));
        Assert.Equal(default, Rules().For(null, trenches: false));
    }

    [Theory]
    [InlineData(LocationType.Major)]
    [InlineData(LocationType.Hq)]
    public void CRD_028_trenches_with_an_ST_or_base_are_counted_once(LocationType type)
        => Assert.Equal(Bonus, Rules().For(type, trenches: true));

    [Fact]
    public void CRD_028_a_defender_on_a_trenched_hex_of_any_Faction_gets_the_bonus_and_the_attacker_none()
    {
        var game = Battle();
        Assert.Equal(default, Defender(game));
        var battle = game.Battles[0];
        game.AddTrenches(game.Brigades.First(b => b.Id == battle.DefenderId).Position);
        game.AddTrenches(game.Brigades.First(b => b.Id == battle.AttackerId).Position);

        // Trenches belong to no Faction, so there is no owner to compare.
        Assert.Equal(Bonus, Defender(game));
        Assert.Equal(default, Rules().For(game, battle, battle.AttackerId));
    }

    [Fact]
    public void CRD_028_an_attacker_off_trenches_gets_none_against_a_defender_in_a_base()
    {
        var game = Battle(g => g.Locations.First(l => l.Type == LocationType.Hq && l.Owner == "west").Position);

        Assert.Equal(Bonus, Defender(game));
        Assert.Equal(default, Rules().For(game, game.Battles[0], game.Battles[0].AttackerId));
    }

    [Fact]
    public void MAP_030_the_query_reads_the_ST_the_defender_stands_on()
        => Assert.Equal(Bonus, Defender(Battle(g => g.Locations.First(l => l.Type == LocationType.Major).Position)));

    [Fact]
    public void CRD_028_BIN_009_BIN_010_a_reinforcing_Brigade_gets_no_trench_bonus()
    {
        var game = Battle();
        var battle = game.Battles[0];
        Assert.True(game.ApplyCommand(BattleChoices.Next(game)!.Fight!).Accepted);
        // Placed directly, one for each side next to the attacked hex: no command places a Brigade.
        var at = game.Brigades.First(x => x.Id == battle.DefenderId).Position;
        var joined = new List<int>();
        foreach (var faction in new[] { "west", "east" })
        {
            var hex = at.Neighbours().First(h => game.TerrainCostFactor(h) != null && game.Brigades.All(x => x.Position != h) && game.Locations.All(l => l.Position != h));
            var friend = new Brigade(100 + joined.Count, faction, 90, hex, new List<Section> { new Section("riflemen", 10) });
            ((List<Brigade>)game.Brigades).Add(friend);
            var join = new ReinforceCommand(faction, battle.AttackerId, friend.Id);
            var result = game.ApplyCommand(join);
            Assert.True(result.Accepted, result.Reason);
            joined.Add(friend.Id);
        }

        foreach (var id in joined)
        {
            game.AddTrenches(game.Brigades.First(b => b.Id == id).Position);
            Assert.Equal(default, Rules().For(game, game.Battles[0], id));
        }
    }
}
