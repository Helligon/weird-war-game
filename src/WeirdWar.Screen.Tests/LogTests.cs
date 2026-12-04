using System.Reflection;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen.Tests;

public class LogTests
{
    private static FactionView View(GameState s, string faction) => s.FogOfWar!.ViewFor(s, faction);

    // Entries are made only by the core, so the words are tried on ones built by reflection.
    private static T Make<T>(params object?[] args) =>
        (T)Activator.CreateInstance(typeof(T), BindingFlags.Instance | BindingFlags.NonPublic, null, args, null)!;

    private static void Set(object target, string property, object? value) =>
        target.GetType().GetProperty(property)!.SetValue(target, value);

    private static EventResult Result(EventResultKind kind)
    {
        var r = Make<EventResult>(kind);
        Set(r, "Brigade", Make<EventBrigade>(7, 2, BrigadeTitle.Artillery));
        Set(r, "SectionTypeId", "field-gun");
        Set(r, "LocationId", "nowhere");
        Set(r, "Amount", -3);
        return r;
    }

    private static List<string> Words(EventAction action, string? command, params EventResult[] results)
    {
        var entry = Make<EventEntry>(1, action, results);
        Set(entry, "CommandType", command);
        Set(entry, "Brigade", Make<EventBrigade>(7, 2, BrigadeTitle.Artillery));
        var state = DemoGame.Start();
        return LogText.For(entry, View(state, "east")).ToList();
    }

    [Theory]
    [InlineData(EventResultKind.BrigadeFormed, "2ND ART FORMED")]
    [InlineData(EventResultKind.BrigadeLost, "2ND ART WAS LOST")]
    [InlineData(EventResultKind.BrigadeMoved, "2ND ART MOVED")]
    [InlineData(EventResultKind.SpChanged, "2ND ART SP -3")]
    [InlineData(EventResultKind.MoraleChanged, "2ND ART MORALE -3")]
    [InlineData(EventResultKind.SectionAdded, "2ND ART GAINED FIELD GUN")]
    [InlineData(EventResultKind.SectionRemoved, "2ND ART LOST FIELD GUN")]
    [InlineData(EventResultKind.SectionHealthChanged, "2ND ART FIELD GUN HEALTH -3")]
    [InlineData(EventResultKind.LocationGained, "YOU TOOK A LOCATION")]
    [InlineData(EventResultKind.LocationLost, "YOU LOST A LOCATION")]
    [InlineData(EventResultKind.BaseHealthChanged, "LOCATION HEALTH -3")]
    [InlineData(EventResultKind.IncomeSabotaged, "LOCATION INCOME PAUSED")]
    [InlineData(EventResultKind.ReserveChanged, "RESERVE SP -3")]
    [InlineData(EventResultKind.CpChanged, "CP -3")]
    [InlineData(EventResultKind.BattleStarted, "2ND ART IS IN A BATTLE")]
    [InlineData(EventResultKind.BattleWon, "2ND ART WON THE BATTLE")]
    [InlineData(EventResultKind.BattleLost, "2ND ART LOST THE BATTLE")]
    [InlineData(EventResultKind.BattleDrawn, "2ND ART DREW THE BATTLE")]
    public void SCR_013_each_kind_of_result_has_its_line(EventResultKind kind, string line)
    {
        Assert.Equal(new[] { line }, Words(EventAction.Other, null, Result(kind)));
    }

    [Fact]
    public void SCR_013_every_result_kind_and_action_has_words()
    {
        foreach (var kind in Enum.GetValues<EventResultKind>())
            Assert.Single(Words(EventAction.Other, null, Result(kind)));
        foreach (var action in Enum.GetValues<EventAction>())
            Assert.Equal(action == EventAction.Other ? 0 : 1, Words(action, EndTurnCommand.TypeName).Count);
    }

    [Theory]
    [InlineData(EventAction.EnemyShelling, "THE ENEMY SHELLED YOU")]
    [InlineData(EventAction.EnemyBaseAttack, "AN ENEMY BASE FIRED ON 2ND ART")]
    [InlineData(EventAction.EnemySabotage, "THE ENEMY SABOTAGED YOUR LOCATION")]
    [InlineData(EventAction.EnemyAttack, "THE ENEMY ATTACKED YOU")]
    public void SCR_013_what_the_enemy_did_is_said_without_naming_any_enemy_brigade(EventAction action, string line)
    {
        Assert.Equal(new[] { line }, Words(action, null));
    }

    [Theory]
    [InlineData(EndTurnCommand.TypeName, "YOU ENDED YOUR TURN")]
    [InlineData(DiscardCommand.TypeName, "YOU DISCARDED A CARD")]
    [InlineData(MoveBrigadeCommand.TypeName, "2ND ART DID NOT MOVE")]
    [InlineData(BombardCommand.TypeName, "2ND ART BOMBARDED")]
    [InlineData(BaseAttackCommand.TypeName, "YOUR LOCATION ATTACKED")]
    [InlineData(PlayCardCommand.TypeName, "YOU PLAYED A CARD")]
    public void SCR_013_the_sides_own_actions_have_words(string command, string line)
    {
        Assert.Equal(new[] { line }, Words(EventAction.Own, command));
    }

    [Fact]
    public void SCR_013_a_command_with_no_words_of_its_own_has_no_heading()
    {
        Assert.Empty(Words(EventAction.Own, "somethingElse"));
        Assert.Equal(new[] { "2ND ART FORMED" }, Words(EventAction.Own, "somethingElse", Result(EventResultKind.BrigadeFormed)));
    }

    [Theory]
    [InlineData("east")]
    [InlineData("west")]
    public void SCR_013_the_demo_games_opening_log_reads_as_what_happened(string faction)
    {
        var state = DemoGame.Start();

        var lines = LogText.Lines(View(state, faction), 284, HandLayout.LogTextSize);

        Assert.Contains("1ST INF FORMED", lines);
        Assert.All(lines, l => Assert.DoesNotContain("ORDER", l));
    }

    [Theory]
    [InlineData(LocationType.Hq, "YOU LOST AN HQ")]
    [InlineData(LocationType.Supply, "YOU LOST A SUPPLY TERRITORY")]
    [InlineData(LocationType.Command, "YOU LOST A COMMAND TERRITORY")]
    [InlineData(LocationType.Major, "YOU LOST A MAJOR TERRITORY")]
    public void SCR_013_a_location_is_named_as_a_sentence_names_it(LocationType type, string line)
    {
        var state = Situations.Build("few-turns");
        // Either side's record of a location of this type will do.
        var view = new[] { View(state, "east"), View(state, "west") }.First(v => v.Locations.Any(l => l.Type == type));
        var result = Result(EventResultKind.LocationLost);
        Set(result, "LocationId", view.Locations.First(l => l.Type == type).Id);

        var entry = Make<EventEntry>(1, EventAction.Other, new[] { result });

        Assert.Equal(new[] { line }, LogText.For(entry, view));
    }

    [Fact]
    public void SCR_013_the_log_shows_own_actions_newest_first_and_not_the_others_quiet_ones()
    {
        var s = new CampaignSession(DemoGame.Start());
        var from = s.State.Brigades.Single(b => b.Id == 1).Position;
        var move = Reach.Of(s.State, "east", 1).Moves.First(m => m.Hex != from);
        Assert.True(s.Send(new MoveBrigadeCommand("east", 1, move.Path)));
        Assert.Contains("1ST INF MOVED", s.Log(284));

        s.EndTurn();
        // West sees nothing of east's move.
        Assert.DoesNotContain(s.Log(284), l => l.Contains("MOVED"));

        s.EndTurn();
        var later = s.Log(284).ToList();
        Assert.True(later.IndexOf("YOU ENDED YOUR TURN") < later.IndexOf("1ST INF MOVED"));
        // West's turn ending is not told to east.
        Assert.Single(later, "YOU ENDED YOUR TURN");
    }

    [Fact]
    public void SCR_013_every_log_line_fits_the_panel()
    {
        var state = Situations.Build("few-turns");

        var lines = LogText.Lines(View(state, "east"), 284, HandLayout.LogTextSize);

        Assert.NotEmpty(lines);
        Assert.All(lines, l => Assert.True(TextWrap.WidthOf(l, HandLayout.LogTextSize) <= 284, l));
    }
}
