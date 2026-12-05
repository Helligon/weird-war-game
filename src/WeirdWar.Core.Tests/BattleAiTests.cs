using WeirdWar.Core.Battle;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Core.Tests;

public class BattleAiTests
{
    // 10 steps a second: riflemen walk 1 m a step.
    private static readonly string Json = "{" + TestWeapons.Json("riflemen") +
        "\"stepsPerSecond\":10,\"P-CMD-01\":2,\"P-CMD-04\":3,\"P-DAI-01\":25," +
        "\"P-CMD-09\":{\"riflemen\":2000,\"officer\":2000},\"P-CMD-10\":{\"riflemen\":1000,\"officer\":1000}}";

    // Red's side of the AI. Cover is far past P-DAI-01, so only an order takes a Section there.
    private const int Red = 0;

    private static FixedVector2 At(int x, int y) => new(Fixed.FromInt(x), Fixed.FromInt(y));

    private static SectionSetup Riflemen(int x, int y) => new("riflemen", 10, At(x, y), default);

    private static readonly CoverObject Near = new(At(-60, -2), At(-58, 2));
    private static readonly CoverObject Far = new(At(-150, -2), At(-148, 2));

    private static BattleSetup Setup(CoverObject[]? cover = null, DefenceArea[]? defences = null) => new(
        new SideSetup("red", new[] { new BrigadeSetup(new[] { Riflemen(-20, 0), Riflemen(-20, 30) },
            new BattleOfficerSetup("generic", At(-400, -400), default)) }),
        new SideSetup("blue", new[] { new BrigadeSetup(new[] { Riflemen(200, 0) },
            new BattleOfficerSetup("generic", At(400, 400), default, true)) }),
        new BattleMap(At(-500, -500), At(500, 500), BattleEdge.West, BattleEdge.East,
            defences ?? Array.Empty<DefenceArea>(), cover ?? new[] { Far, Near }));

    private static BattleState Battle(BattleSetup setup) =>
        new BattleState(BattleSettings.Parse(Json), 1, setup, SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);

    private static IReadOnlyList<BattleSection> Sections(BattleState state) => state.Sides[Red].Brigades[0].Sections;

    private static void Run(BattleState state, BattleAi ai, int steps)
    {
        for (var i = 0; i < steps; i++)
        {
            ai.Command(state);
            state.Advance();
        }
    }

    private static string[] Orders(BattleState state) => state.Log.Select(e => e.Command.Canonical).ToArray();

    [Fact]
    public void AIO_003_AIO_008_a_defending_ai_moves_each_section_to_the_nearest_cover_and_holds()
    {
        var state = Battle(Setup()).HoldFire();

        Run(state, new BattleAi(Red, attacking: false), 100);

        Assert.All(Sections(state), s =>
        {
            Assert.Same(state.Map.Cover[1], s.Cover);
            Assert.Equal(SectionOrder.Holding, s.Order);
        });
        Assert.Equal(At(-58, 0), Sections(state)[0].Position);
    }

    [Fact]
    public void AIO_008_a_defending_ai_gives_each_order_once()
    {
        var state = Battle(Setup()).HoldFire();

        Run(state, new BattleAi(Red, attacking: false), 100);

        Assert.Equal(4, state.Log.Count);
        Assert.All(state.Log, e => Assert.Equal(0, e.Step));
    }

    [Fact]
    public void AIO_008_a_defending_ai_holds_where_it_is_with_no_cover_or_in_defences()
    {
        foreach (var setup in new[]
        {
            Setup(cover: Array.Empty<CoverObject>()),
            Setup(defences: new[] { new DefenceArea(At(-30, -10), At(-10, 40)) }),
        })
        {
            var state = Battle(setup).HoldFire();

            Run(state, new BattleAi(Red, attacking: false), 20);

            Assert.Equal(new[] { "stop 0", "stop 1" }, Orders(state));
            Assert.Equal(At(-20, 0), Sections(state)[0].Position);
        }
    }

    [Fact]
    public void AIO_008_an_attacking_ai_leaves_its_sections_on_default_behaviour_towards_the_nearest_enemy()
    {
        var state = Battle(Setup()).HoldFire().HoldStill(2);

        Run(state, new BattleAi(Red, attacking: true), 20);

        Assert.Empty(state.Log);
        Assert.Equal(SectionOrder.DefaultBehaviour, Sections(state)[0].Order);
        Assert.True(Sections(state)[0].Position.X > Fixed.FromInt(-20));
    }

    [Fact]
    public void AIO_003_the_ai_orders_only_its_own_sides_sections()
    {
        var state = Battle(Setup()).HoldFire();

        Run(state, new BattleAi(Red, attacking: false), 5);

        Assert.All(state.Log, e => Assert.InRange(Assert.IsAssignableFrom<SectionCommand>(e.Command).SectionId, 0, 1));
        Assert.Equal(SectionOrder.DefaultBehaviour, state.Sides[1].Brigades[0].Sections[0].Order);
    }

    [Fact]
    public void AIO_007_the_ai_cannot_order_what_a_player_could_not()
    {
        var state = Battle(Setup()).HoldFire();
        var sections = Sections(state);
        sections[0].Rout();
        sections[1].Damage(sections[1].Health);

        new BattleAi(Red, attacking: false).Command(state);

        Assert.Empty(state.Log);
        Assert.False(state.ApplyCommand(new StopCommand(0)).Accepted);
        Assert.False(state.ApplyCommand(new StopCommand(1)).Accepted);
    }

    [Fact]
    public void AIO_007_DLV_013_the_log_of_an_ai_battle_replays_without_the_ai_to_the_same_hash()
    {
        var setup = Setup();
        var played = Battle(setup);
        Run(played, new BattleAi(Red, attacking: false), 150);
        Assert.NotEmpty(played.Log);

        var replayed = BattleLogFile.Replay(BattleLogFile.Write(played), BattleSettings.Parse(Json),
            SectionTypeTable.LoadShipped(), TestHits.Shipped, TestHits.Rules);

        Assert.Equal(played.ComputeHash(), replayed.ComputeHash());
    }
}
