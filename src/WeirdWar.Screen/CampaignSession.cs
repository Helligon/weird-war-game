using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core;
using WeirdWar.Core.Battle;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen
{
    /// <summary>
    /// What the person at the screen has chosen: the selection, the scroll and the reveal key. It reads the game and
    /// changes it only by sending commands (SCR-001, DLV-013). Pointer positions are layout points (<see cref="ScreenSize.FromPointer"/>).
    /// </summary>
    public sealed class CampaignSession
    {
        /// <summary>Arrow key scrolling, in layout pixels a second.</summary>
        public const int ArrowSpeed = 600;

        /// <summary>How far a press may wander, in layout pixels, and still be a click.</summary>
        private const int DragThreshold = 4;

        private string _faction = "";
        private int? _selected;
        private string? _base;
        private Aim _aim;
        private (float X, float Y)? _press;
        private (float X, float Y) _last;
        private bool _dragged;
        private string? _refusal;
        // The form for a new Brigade (SCR-006): what is picked in it. The roll itself is the core's.
        private bool _form;
        private int _count;
        private readonly HashSet<int> _held = new HashSet<int>();
        private int _officer;
        // The Card being played, its chosen target or the targets sharing a clicked hex, and the SP picked (SCR-006).
        private string? _card;
        private CardTarget? _picked;
        private IReadOnlyList<CardTarget> _choices = Array.Empty<CardTarget>();
        private int _amount;
        // The HQ or FOB picked for a Brigade a Card makes, and the Sections picked for Call In The Big Guns.
        private int _place;
        private readonly List<string> _guns = new List<string>();
        // The Brigade picked to march by the Card being played (CRD-022).
        private int? _marcher;

        // What is picked in the battle result form (SCR-007). A loss is keyed by Brigade and Section place.
        private BattleOutcome? _outcome;
        private readonly Dictionary<(int Brigade, int Section), int> _losses = new Dictionary<(int, int), int>();

        // The auto-resolve summary both players have read (BIN-023).
        private AutoResolveSummary? _read;

        // The view is the other side's (SCR-008), or has just come back from it.
        private bool _away;
        private bool _back;

        /// <summary>Which action is under way.</summary>
        private enum Aim { None, Bombard, Attack, Card, Resupply, March, BigGuns, Retreat }

        // The real-time battle being played, and what turns its end into the campaign's result.
        private CampaignBattle? _campaignBattle;
        private readonly bool _typedResult;

        /// <param name="typedResult">Scripted runs and tests only: a fought battle's result is typed into
        /// <see cref="ResultForm"/> instead of being played.</param>
        public CampaignSession(GameState state, bool reveal = false, ScreenSize? size = null, bool typedResult = false)
        {
            _typedResult = typedResult;
            Size = size ?? ScreenLayout.Fit(ScreenLayout.Width, ScreenLayout.Height);
            State = state;
            Reveal = reveal;
            var (width, height) = HexLayout.MapSize(state.Map!.Width, state.Map.Height);
            Scroll = new MapScroll(width, height, Size.MapWidth, Size.PanelHeight);
            Sync();
        }

        public GameState State { get; }
        public MapScroll Scroll { get; }

        /// <summary>The layout as it fills the window (SCR-017).</summary>
        public ScreenSize Size { get; private set; }

        /// <summary>Lays the screen out for a window of this size. True if it changed.</summary>
        public bool Resize(int windowWidth, int windowHeight)
        {
            if (windowWidth <= 0 || windowHeight <= 0
                || (windowWidth == Size.WindowWidth && windowHeight == Size.WindowHeight)) return false;
            Size = ScreenLayout.Fit(windowWidth, windowHeight);
            Scroll.Resize(Size.MapWidth, Size.PanelHeight);
            Revision++;
            return true;
        }

        /// <summary>The reveal key is on (SCR-014).</summary>
        public bool Reveal { get; private set; }

        // SCR-012: once the game is won, restart is the only step offered, so R and the arrows do nothing.
        public void ToggleReveal() => Reveal ^= GameOver == null;

        /// <summary>The winner screen's words once the core says the game has ended, otherwise null (SCR-009).</summary>
        public string? GameOver => GameOverText.For(View().Winner, View().IsDraw);

        /// <summary>
        /// A new session on the demo's starting position, so that nothing of this one is left for the next person
        /// (SCR-009).
        /// </summary>
        public CampaignSession Restart() => new CampaignSession(DemoGame.Start(), size: Size, typedResult: _typedResult);

        public MapModel Map() => MapModel.For(State, Reveal, Viewer);

        private BattleChoice? Choice() => BattleChoices.Next(State);

        /// <summary>
        /// Whose view the screen shows: the side that must make a battle choice, otherwise the side whose turn it is
        /// (SCR-008, SCR-014).
        /// </summary>
        public string Viewer => Choice()?.Faction ?? State.ActiveFaction!;

        private FactionView View() => State.FogOfWar!.ViewFor(State, Viewer);

        /// <summary>The banner over the map while the view is the other side's, and when it comes back (SCR-008).</summary>
        public string? Banner =>
            GameOver != null ? null
            : Viewer != State.ActiveFaction ? "SWITCHED TO " + Viewer.ToUpperInvariant() + ": " + Viewer.ToUpperInvariant() + " MUST CHOOSE"
            : _back ? "BACK TO " + Viewer.ToUpperInvariant() + ": " + TurnText.ForFaction(Viewer)
            : null;

        /// <summary>The pending battle's panel, otherwise null (SCR-007).</summary>
        public BattlePanel? Battle
        {
            get
            {
                if (GameOver != null || !(Choice() is BattleChoice choice)) return null;
                var battle = View().Battles[0];
                var lines = new List<string>
                {
                    battle.AttackerFaction.ToUpperInvariant() + " ATTACKS " + battle.DefenderFaction.ToUpperInvariant(),
                };
                // FOW-016 (DEC-143, DEC-145): what each side is told of the other. No outcome is predicted (BIN-023).
                if (battle.DefenderChoice == DefenderChoice.Fight)
                    lines.Add(battle.DefenderFaction.ToUpperInvariant() + " CHOSE TO FIGHT");
                if (battle.DefenderChoice == DefenderChoice.OfferAutoResolve)
                    lines.Add(battle.DefenderFaction.ToUpperInvariant() + " OFFERED AUTO-RESOLVE");
                if (battle.AttackerAccepted is bool accepted)
                    lines.Add(battle.AttackerFaction.ToUpperInvariant() + (accepted ? " ACCEPTED" : " INSISTS ON FIGHTING"));
                if (battle.EnemyReinforcementPosition != null) lines.Add("AN ENEMY BRIGADE JOINED");
                // <see cref="SideChoice"/> or <see cref="ResultForm"/> covers this panel.
                if (choice.Faction == null)
                    return new BattlePanel(lines, null, null, Array.Empty<string>(),
                        resolve: choice.Resolve == null ? null : "RESOLVE THE BATTLE");
                lines.Add("YOUR BRIGADE: " + Title(battle.OwnBrigadeId));
                if (choice.Step == BattleStep.AnswerOffer)
                    return new BattlePanel(lines, null, null, Array.Empty<string>(),
                        accept: "ACCEPT AUTO-RESOLVE", insist: "INSIST ON FIGHTING");
                if (choice.Step != BattleStep.DefenderChoice)
                {
                    lines.Add("NAME A REINFORCING BRIGADE?");
                    return new BattlePanel(lines, null, null,
                        choice.Reinforcements.Select(r => Title(r.BrigadeId)).Append("NO REINFORCEMENT").ToList());
                }
                var rules = State.BattleRules!;
                if (choice.Retreats.Count > 0)
                    lines.Add("RETREAT COSTS " + rules.RetreatSpCost + " SP AND " + rules.MoraleChange + " MORALE");
                else
                {
                    lines.Add("NO RETREAT:");
                    lines.Add(ScreenText.Refusal(State, choice.Faction, choice.RetreatRefusal!));
                }
                return new BattlePanel(lines, "FIGHT",
                    choice.Retreats.Count == 0 ? null : _aim == Aim.Retreat ? "CANCEL" : "RETREAT",
                    Array.Empty<string>(), offer: "OFFER AUTO-RESOLVE");
            }
        }

        /// <summary>
        /// Which side to play, once every choice of a fought battle is made and until it opens (SCR-007, BIN-029).
        /// </summary>
        public SideChoicePanel? SideChoice =>
            !_typedResult && Fighting == null && GameOver == null && BattleChoices.Result(State) is BattleResultQuery battle
                ? SideChoicePanel.For(battle) : null;

        /// <summary>The real-time battle in play, or null. The campaign takes no input while it is (CMP-010).</summary>
        public SkirmishSession? Fighting { get; private set; }

        // A screen over the map, which the map must not answer through.
        private bool Covered => Fighting != null || SideChoice != null || ResultForm != null;

        /// <summary>
        /// Opens the battle with the players on the attacker (0) or the defender (1), as in
        /// <see cref="SideChoicePanel.Sides"/>; the AI commands the other (BIN-029). True if it opened.
        /// </summary>
        public bool PlaySide(int index)
        {
            if (SideChoice == null || index < 0 || index > 1) return false;
            var query = BattleChoices.Result(State)!;
            var faction = query.Brigades.First(b => b.Attacking == (index == 0)).Faction;
            _campaignBattle = CampaignBattle.From(State, query.AttackerBrigadeId, faction, BattleMapPieces.LoadShipped());
            var pending = State.Battles[0];
            var hex = State.Brigades.First(b => b.Id == pending.DefenderId).Position;
            // BMP-007: an ST on the defender's hex is shown beside the battlefield.
            var station = State.Locations.FirstOrDefault(l => l.Position == hex
                && l.Type != LocationType.Hq && l.Type != LocationType.Fob);
            var battle = new BattleState(BattleSettings.LoadShipped(), _campaignBattle.Seed, _campaignBattle.Setup,
                State.SectionTypes!, new HitRules(ParameterTable.LoadShipped()), State.BattleRules!);
            Fighting = new SkirmishSession(
                new BattleRunner(battle, new BattleAi(_campaignBattle.AiSide, _campaignBattle.AiAttacking)),
                1 - _campaignBattle.AiSide, station == null ? null : MapModel.ShortName(station.Type) + " ST");
            // DEP-001: there is no deployment screen yet (#618), so the players' side is finished as it opens.
            battle.ApplyCommand(new FinishDeployingCommand(1 - _campaignBattle.AiSide));
            _refusal = null;
            Revision++;
            return true;
        }

        /// <summary>
        /// Once the battle has ended, sends its result to the campaign and closes it (SCR-007). True if accepted.
        /// </summary>
        public bool FinishBattle()
        {
            if (Fighting?.State.Report == null) return false;
            // BIN-017: either side may send it; the side whose turn it is does.
            if (!Send(_campaignBattle!.Result(State.ActiveFaction!, Fighting.State))) return false;
            Fighting = null;
            _campaignBattle = null;
            return true;
        }

        /// <summary>
        /// The neutral result form both players look at, once every choice is made, otherwise null (SCR-007). It names every
        /// Section on both sides, whatever the view's fog hides (DEC-159).
        /// </summary>
        public ResultPanel? ResultForm
        {
            get
            {
                if (!_typedResult || GameOver != null || !(BattleChoices.Result(State) is BattleResultQuery result)) return null;
                return ResultPanel.For(result, _outcome, _losses);
            }
        }

        // Never with a battle pending (BIN-023). The core drops it once a later battle ends, however it ends.
        private AutoResolveSummary? Unread() =>
            Choice() == null && AutoResolveSummary.For(State, State.ActiveFaction!) is AutoResolveSummary last && last != _read
                ? last : null;

        /// <summary>The last auto-resolve's summary until it is dismissed, otherwise null (SCR-007, BIN-023).</summary>
        public SummaryPanel? Summary => Unread() is AutoResolveSummary last ? SummaryPanel.For(last) : null;

        /// <summary>Puts the summary away.</summary>
        public void DismissSummary()
        {
            if (!(Unread() is AutoResolveSummary last)) return;
            _read = last;
            _refusal = null;
            Revision++;
        }

        /// <summary>Picks the outcome at this place in <see cref="ResultPanel.Outcomes"/>.</summary>
        public void PickOutcome(int index)
        {
            if (ResultForm == null || index < 0 || index > (int)BattleOutcome.Draw) return;
            _outcome = (BattleOutcome)index;
            _refusal = null;
            Revision++;
        }

        /// <summary>Raises or lowers a Section's loss, from 0 to the health it has.</summary>
        public void ChangeLoss(int brigadeId, int sectionIndex, int by)
        {
            var section = ResultForm?.Columns.Where(c => c.BrigadeId == brigadeId)
                .SelectMany(c => c.Sections).FirstOrDefault(s => s.Index == sectionIndex);
            if (section == null) return;
            _losses[(brigadeId, sectionIndex)] = Math.Max(0, Math.Min(section.Health, section.Loss + by));
            _refusal = null;
            Revision++;
        }

        /// <summary>
        /// Sends the result as typed (SCR-007). A refusal keeps the form and says why (SCR-012). True if accepted.
        /// </summary>
        public bool ConfirmResult()
        {
            if (_outcome is not BattleOutcome outcome || !(BattleChoices.Result(State) is BattleResultQuery result)) return false;
            // BIN-017: either side may send it; the side whose turn it is does.
            var accepted = Send(new BattleResultCommand(State.ActiveFaction, result.AttackerBrigadeId, outcome,
                _losses.Where(l => l.Value > 0).OrderBy(l => l.Key)
                    .Select(l => new SectionLoss(l.Key.Brigade, l.Key.Section, l.Value))));
            if (accepted)
            {
                _outcome = null;
                _losses.Clear();
            }
            return accepted;
        }

        /// <summary>
        /// The hexes of a pending battle to mark besides the attacked one: the attacker's, and the other side's
        /// reinforcement's once it has joined (FOW-016).
        /// </summary>
        // Not while a retreat hex is picked: the brackets would look like a choice.
        public IReadOnlyList<(int Column, int Row)> BattleHexes => Choice() == null || _aim == Aim.Retreat
            ? Array.Empty<(int, int)>()
            : View().Battles.SelectMany(b => new[] { b.AttackerPosition, b.EnemyReinforcementPosition })
                .OfType<HexCoord>().Select(h => h.ToOffset()).ToList();

        /// <summary>The defender picks Fight (BIN-005). True if accepted.</summary>
        public bool Fight() => Choice()?.Fight is ChooseBattleCommand fight && Send(fight);

        /// <summary>The defender picks Offer auto-resolve (BIN-005). True if accepted.</summary>
        public bool OfferAutoResolve() => Choice()?.OfferAutoResolve is ChooseBattleCommand offer && Send(offer);

        /// <summary>The attacker accepts the offer, or insists on fighting (BIN-004). True if accepted.</summary>
        public bool AnswerOffer(bool accept) =>
            (accept ? Choice()?.Accept : Choice()?.Insist) is AnswerAutoResolveCommand answer && Send(answer);

        /// <summary>
        /// Sends the core's resolve command for an agreed battle (BIN-004). <see cref="Send"/> does this itself, so the
        /// button is only seen if that was refused. True if accepted.
        /// </summary>
        public bool Resolve() => Choice()?.Resolve is AutoResolveCommand resolve && Send(resolve);

        /// <summary>The Retreat button: starts picking the hex, or backs out of it (BIN-005, TRN-019).</summary>
        public void PickRetreat()
        {
            if (!(Choice()?.Retreats.Count > 0)) return;
            _aim = _aim == Aim.Retreat ? Aim.None : Aim.Retreat;
            _refusal = null;
            Revision++;
        }

        /// <summary>
        /// Names the reinforcing Brigade at this place in <see cref="BattlePanel.Reinforcements"/>; the last one is none
        /// (BIN-009, BIN-010). True if accepted.
        /// </summary>
        public bool Reinforce(int index)
        {
            if (!(Choice() is BattleChoice choice) || choice.Decline == null || index < 0 || index > choice.Reinforcements.Count)
                return false;
            return Send(index == choice.Reinforcements.Count ? choice.Decline : choice.Reinforcements[index].Command);
        }

        private ViewOwnBrigade? Selected() =>
            _selected == null ? null : View().OwnBrigades.FirstOrDefault(b => b.Id == _selected);

        // Any HQ or FOB the side's view holds, its own or a seen enemy's (SCR-004).
        private ViewLocation? SelectedBase() => _base == null ? null : View().Locations.FirstOrDefault(l => l.Id == _base && IsBase(l));

        private static bool IsBase(ViewLocation l) => l.Type == LocationType.Hq || l.Type == LocationType.Fob;

        private bool IsOwn(ViewLocation l) => l.Owner == State.ActiveFaction;

        /// <summary>The hex marked as selected: during a battle, the attacked one.</summary>
        public (int Column, int Row)? SelectedHex => (Choice() != null
            ? View().Battles[0].DefenderPosition
            : Selected()?.Position ?? SelectedBase()?.Position)?.ToOffset();

        /// <summary>The side's own HQ is selected.</summary>
        public bool HqSelected => SelectedBase() is ViewLocation l && IsOwn(l) && l.Type == LocationType.Hq;

        /// <summary>The panel of a selected HQ or FOB, otherwise null (SCR-004).</summary>
        public BasePanel? Base => SelectedBase() is ViewLocation l ? BasePanel.For(l, IsOwn(l)) : null;

        /// <summary>The Bombard button shows: the side's HQ, or a Brigade with an Artillery Section (SCR-005).</summary>
        public bool CanBombard => HqSelected || Selected() is ViewOwnBrigade own
            && own.Sections.Any(s => State.SectionTypes!.Get(s.TypeId).Class == SectionClass.Artillery);

        /// <summary>Bombard has been pressed and a target is awaited.</summary>
        public bool Targeting => _aim == Aim.Bombard && CanBombard;

        // The core's attacks for the selected base; none for another side's (SCR-004, SCR-001).
        private IReadOnlyList<BaseAttackTarget> BaseAttacks() => SelectedBase() is ViewLocation l && IsOwn(l)
            ? Targets.BaseAttack(State, State.ActiveFaction!, l.Id)
            : (IReadOnlyList<BaseAttackTarget>)Array.Empty<BaseAttackTarget>();

        /// <summary>The Attack button shows: the core has an attack for the selected base (SCR-004).</summary>
        public bool CanAttack => BaseAttacks().Count > 0;

        /// <summary>Attack has been pressed and a target is awaited.</summary>
        public bool Attacking => _aim == Aim.Attack && CanAttack;

        /// <summary>The hexes to mark while targeting: the core's valid targets (SCR-004, SCR-005, SCR-001).</summary>
        public IReadOnlyList<(int Column, int Row)> TargetHexes =>
            Targeting ? Bombardable().Select(h => h.ToOffset()).ToList()
            : Attacking ? BaseAttacks().Select(t => t.Hex.ToOffset()).ToList()
            : PlayingCard && _picked == null ? Aimed().Select(a => a.Hex.ToOffset()).Distinct().ToList()
            : Marching ? FurtherOrders().Select(o => o.Hex.ToOffset()).Distinct().ToList()
            : _aim == Aim.Retreat ? Choice()!.Retreats.Select(r => r.Hex.ToOffset()).ToList()
            : _aim == Aim.None ? Attacks().Select(a => a.Hex.ToOffset()).ToList()
            : (IReadOnlyList<(int Column, int Row)>)Array.Empty<(int, int)>();

        // The core's attacks by move for the selected Brigade (SCR-007, TRN-008).
        private IReadOnlyList<ReachedHex> Attacks() => GameOver == null && Selected() is ViewOwnBrigade own
            ? Reach.Of(State, State.ActiveFaction!, own.Id).Attacks
            : (IReadOnlyList<ReachedHex>)Array.Empty<ReachedHex>();

        private IReadOnlyList<HexCoord> Bombardable() => HqSelected
            ? Targets.Bombardment(State, State.ActiveFaction!, _base!)
            : Targets.Bombardment(State, State.ActiveFaction!, _selected!.Value);

        private BombardCommand BombardAt(HexCoord target) => HqSelected
            ? new BombardCommand(State.ActiveFaction, _base, target)
            : new BombardCommand(State.ActiveFaction, null, target, _selected);

        /// <summary>
        /// The Bombard button: starts targeting, or backs out of it. With no target, the bottom bar says why
        /// the shooter cannot fire, or what a target needs (SCR-012).
        /// </summary>
        public void Bombard()
        {
            if (!CanBombard) return;
            var cancel = Targeting;
            _aim = Aim.None;
            _refusal = null;
            Revision++;
            if (cancel) return;
            if (Bombardable().Count > 0)
            {
                _aim = Aim.Bombard;
                return;
            }
            // The target does not matter to this query.
            var reason = BombardAt(default).ShooterRefusal(State);
            _refusal = reason != null
                ? ScreenText.Refusal(State, State.ActiveFaction!, reason)
                // Worded to stay true when an enemy in range stands on the side's own base or ST (BOM-029).
                : "NO TARGET: NO ENEMY IN SIGHT THAT " + (Panel?.Title ?? "YOUR HQ") + " CAN SHELL";
        }

        /// <summary>
        /// The Attack button: starts picking the enemy for a base attack, or backs out of it. Nothing is sent until
        /// a marked hex is clicked (MAP-043).
        /// </summary>
        public void Attack()
        {
            if (!CanAttack) return;
            _aim = Attacking ? Aim.None : Aim.Attack;
            _refusal = null;
            Revision++;
        }

        /// <summary>A Card has been clicked and is being played.</summary>
        public bool PlayingCard => _aim == Aim.Card;

        private CardOptions CardOptionsNow() => CardTargets.Of(State, State.ActiveFaction!, _card!);

        /// <summary>
        /// A click on a Card in hand: discards it while the hand is over the limit (CRD-020), otherwise starts playing
        /// it, or says why it cannot be played (SCR-006, SCR-012). Nothing is sent until it is confirmed or a target chosen.
        /// </summary>
        public void ClickCard(string cardId)
        {
            // BIN-014: no Card is played or discarded until the battle is settled.
            if (GameOver != null || Choice() != null) return;
            if (MustDiscard)
            {
                Discard(cardId);
                return;
            }
            _aim = Aim.None;
            _refusal = null;
            _form = false;
            Revision++;
            // BRG-043: the Card of a waiting draw goes back to it.
            if (Draw()?.CardId == cardId)
            {
                OpenForm();
                return;
            }
            if (CardTargets.Refusal(State, State.ActiveFaction!, cardId) is string reason)
            {
                _refusal = ScreenText.Refusal(State, State.ActiveFaction!, reason);
                return;
            }
            var options = CardTargets.Of(State, State.ActiveFaction!, cardId);
            if (options.BigGuns is BigGunsChoices guns)
            {
                _card = cardId;
                _aim = Aim.BigGuns;
                _guns.Clear();
                _count = _officer = 0;
                SelectPlace(guns.Locations, Math.Max(0, IndexOf(guns.Locations, _base)));
                return;
            }
            _card = cardId;
            _aim = Aim.Card;
            _choices = Array.Empty<CardTarget>();
            _marcher = null;
            // A Card with no target needs only to be confirmed.
            var first = options.Targets[0];
            _picked = first.Hex == null && first.BrigadeId == null && first.LocationId == null ? first : null;
        }

        private HexCoord PositionOf(int brigadeId) => View().OwnBrigades.First(b => b.Id == brigadeId).Position;

        // The hexes that can be clicked for the Card now, each with the core's target for it. A march is picked in two
        // steps: the Brigade, then where it goes, taking the core's first (shortest) path there (CRD-022).
        private IEnumerable<(HexCoord Hex, CardTarget Target)> Aimed()
        {
            var targets = CardOptionsNow().Targets;
            if (!targets.Any(t => t.Path != null))
                return targets.Select(t => (t.Hex ?? (t.BrigadeId is int b ? PositionOf(b)
                    : View().Locations.First(l => l.Id == t.LocationId).Position), t));
            var marchers = targets.GroupBy(t => t.BrigadeId!.Value)
                .Select(g => (Hex: PositionOf(g.Key), Target: g.First()));
            if (_marcher is not int id) return marchers;
            var from = PositionOf(id);
            // An out-and-back march ends on the own hex, which is not a move (SCR-015).
            return marchers.Where(m => m.Target.BrigadeId != id).Concat(targets
                .Where(t => t.BrigadeId == id && t.Hex != from)
                .GroupBy(t => t.Hex!.Value).Select(g => (Hex: g.Key, Target: g.First())));
        }

        // The core's further orders for the selected Brigade after a halted march, if any (CRD-031).
        private MarchFollowUp? FollowUp() => GameOver != null || _selected == null ? null
            : CardTargets.ForcedMarch(State, State.ActiveFaction!).FirstOrDefault(f => f.BrigadeId == _selected);

        // One order for each hex that can be ended on: the core's first (shortest) there.
        private IEnumerable<(HexCoord Hex, MarchOrder Order)> FurtherOrders()
        {
            if (FollowUp() is not MarchFollowUp up) return Array.Empty<(HexCoord, MarchOrder)>();
            var from = PositionOf(up.BrigadeId);
            return up.Orders.GroupBy(o => o.Command.Path[o.Command.Path.Count - 1])
                .Where(g => g.Key != from).Select(g => (g.Key, g.First()));
        }

        /// <summary>The March button shows: the selected Brigade has unspent Forced march hexes it can use (CRD-031).</summary>
        public bool CanMarch => FollowUp() != null;

        /// <summary>March has been pressed and a destination is awaited.</summary>
        public bool Marching => _aim == Aim.March && CanMarch;

        /// <summary>The March button: starts picking where the further order goes, or backs out of it (CRD-031).</summary>
        public void March()
        {
            if (!CanMarch) return;
            _aim = Marching ? Aim.None : Aim.March;
            _form = false;
            _refusal = null;
            Revision++;
        }

        // Sends a march and leaves the marching Brigade selected, so a halt can be followed up at once (CRD-031).
        private void SendMarch(ICommand command, int brigadeId)
        {
            if (!Send(command) || GameOver != null || Choice() != null) return;
            (_selected, _base) = (brigadeId, null);
            if (Selected() is ViewOwnBrigade marched) JumpTo(marched.Position);
        }

        private string TargetName(CardTarget target)
        {
            if (target.BrigadeId is int id) return Title(id);
            return MapModel.ShortName(View().Locations.First(l => l.Id == target.LocationId).Type);
        }

        private string Title(int brigadeId)
        {
            var b = View().OwnBrigades.First(x => x.Id == brigadeId);
            return ScreenText.Label(b.Number, State.BrigadeTitles!.TitleOf(b.Sections.Select(s => s.TypeId).ToList()));
        }

        private int MostResupply() => _selected is int id ? Targets.Resupply(State, State.ActiveFaction!, id) : 0;

        /// <summary>The Resupply button shows: the core would resupply the selected Brigade (SCR-006).</summary>
        public bool CanResupply => GameOver == null && MostResupply() > 0;

        /// <summary>The Resupply button: opens the amount picker, at the most the core would move (SUP-028).</summary>
        public void OpenResupply()
        {
            if (!CanResupply) return;
            _aim = Aim.Resupply;
            _amount = MostResupply();
            _form = false;
            _refusal = null;
            Revision++;
        }

        /// <summary>Raises or lowers the SP asked for, from 1 to the most the core would move.</summary>
        public void ChangeAmount(int by)
        {
            int? max = _aim == Aim.Resupply ? MostResupply() : PlayingCard ? _picked?.MaxAmount : null;
            if (max == null) return;
            _amount = Math.Max(1, Math.Min(max.Value, _amount + by));
            _refusal = null;
            Revision++;
        }

        /// <summary>The open Card or resupply panel, otherwise null (SCR-006).</summary>
        public CardPanel? CardAction
        {
            get
            {
                if (_aim == Aim.Resupply && Selected() is ViewOwnBrigade brigade)
                    return new CardPanel("RESUPPLY " + Panel!.Title,
                        new[] { "SP " + brigade.SP, "RESERVE " + View().Reserve + " SP" },
                        Array.Empty<string>(), _amount, "RESUPPLY");
                if (!PlayingCard) return null;
                var card = Hand.First(c => c.Id == _card);
                var lines = new List<string> { "COSTS " + card.CpCost + " CP" };
                if (_picked?.BrigadeId != null || _picked?.LocationId != null) lines.Add("ON " + TargetName(_picked));
                if (_marcher is int marcher) lines.Add("ON " + Title(marcher));
                var amount = _picked?.MaxAmount == null ? (int?)null : _amount;
                if (amount != null) lines.Add("RESERVE " + View().Reserve + " SP");
                return new CardPanel(card.Name.ToUpperInvariant(), lines, _choices.Select(TargetName).ToList(), amount,
                    _picked == null ? null : "PLAY");
            }
        }

        /// <summary>Picks one of the targets that share a hex.</summary>
        public void Choose(int index)
        {
            if (PlayingCard && index >= 0 && index < _choices.Count) Pick(_choices[index]);
        }

        // Choosing a target plays the Card, unless an amount is still to be picked.
        private void Pick(CardTarget target)
        {
            _choices = Array.Empty<CardTarget>();
            _refusal = null;
            if (target.MaxAmount is int max)
            {
                _picked = target;
                _amount = max;
                Revision++;
            }
            else Send(target.Command);
        }

        /// <summary>Sends the open Card or resupply (SCR-006). True if accepted.</summary>
        public bool ConfirmAction()
        {
            if (_aim == Aim.Resupply)
                return Send(new DistributeSpCommand(State.ActiveFaction, _selected!.Value, _amount));
            if (!PlayingCard || _picked == null) return false;
            var accepted = Send(_picked.MaxAmount != null ? _picked.WithAmount(_amount) : _picked.Command);
            // A Card that draws a Brigade shows its draw at once (BRG-042).
            if (accepted && Draw()?.CardId == _card)
            {
                ResetForm();
                OpenForm();
            }
            return accepted;
        }

        private CardRoll? Draw() => CardTargets.PendingRoll(State, State.ActiveFaction!);

        private BigGunsChoices? Guns() => _aim == Aim.BigGuns ? CardOptionsNow().BigGuns : null;

        private static int IndexOf(IReadOnlyList<string> ids, string? id) => ids.ToList().IndexOf(id!);

        // The picked location is selected, so the map shows which it is.
        private void SelectPlace(IReadOnlyList<string> locations, int index)
        {
            if (locations.Count == 0) return;
            _place = index % locations.Count;
            (_selected, _base) = (null, locations[_place]);
            if (SelectedBase() is ViewLocation at) JumpTo(at.Position);
        }

        private string PlaceText(IReadOnlyList<string> locations)
        {
            if (locations.Count == 0) return "";
            var i = _place % locations.Count;
            var name = MapModel.ShortName(View().Locations.First(l => l.Id == locations[i]).Type);
            return "AT: " + name + (locations.Count > 1 ? " (" + (i + 1) + " OF " + locations.Count + ")" : "");
        }

        /// <summary>Goes to the next HQ or FOB the new Brigade can form at (BRG-008, BRG-032).</summary>
        public void NextPlace()
        {
            var locations = Guns()?.Locations ?? Draw()?.Locations;
            if (locations == null) return;
            SelectPlace(locations, _place + 1);
            _refusal = null;
            Revision++;
        }

        /// <summary>The open Call In The Big Guns form, otherwise null (SCR-006).</summary>
        public BigGunsPanel? BigGuns
        {
            get
            {
                if (!(Guns() is BigGunsChoices choices)) return null;
                var card = Hand.First(c => c.Id == _card);
                var count = GunCount(choices);
                var next = CardTargets.BigGunsNext(State, State.ActiveFaction!, count, _guns);
                return new BigGunsPanel(card.Name.ToUpperInvariant(), PlaceText(choices.Locations), choices.Counts, count,
                    choices.Sections.Select(s => new GunSection(s.TypeId, FormPanel.Name(s.TypeId), s.SpCost, next.Contains(s.TypeId))).ToList(),
                    _guns.Select(FormPanel.Name).ToList(),
                    "COST " + _guns.Sum(id => choices.Sections.First(s => s.TypeId == id).SpCost) + " OF " + choices.Reserve + " SP",
                    "OFFICER: " + FormPanel.Name(choices.Officers[_officer % choices.Officers.Count]));
            }
        }

        private int GunCount(BigGunsChoices choices) => choices.Counts.Contains(_count) ? _count : choices.Counts[0];

        /// <summary>Adds a Section to the Brigade being called in, if the core accepts it (BRG-032).</summary>
        public void AddSection(string typeId)
        {
            if (!(Guns() is BigGunsChoices choices)
                || !CardTargets.BigGunsNext(State, State.ActiveFaction!, GunCount(choices), _guns).Contains(typeId)) return;
            _guns.Add(typeId);
            _refusal = null;
            Revision++;
        }

        /// <summary>Takes a picked Section out again.</summary>
        public void RemoveSection(int index)
        {
            if (index < 0 || index >= _guns.Count) return;
            _guns.RemoveAt(index);
            _refusal = null;
            Revision++;
        }

        /// <summary>Plays Call In The Big Guns with what is picked (BRG-032). True if accepted.</summary>
        public bool PlayBigGuns()
        {
            if (!(Guns() is BigGunsChoices choices) || _guns.Count != GunCount(choices)) return false;
            return Send(choices.Command(choices.Locations[_place % choices.Locations.Count], _guns,
                choices.Officers[_officer % choices.Officers.Count]));
        }

        /// <summary>Backs out of targeting, a Card or a resupply, if on.</summary>
        public void CancelTargeting()
        {
            if (!Targeting && !Attacking && !PlayingCard && !Marching && _aim != Aim.Resupply && _aim != Aim.BigGuns && _aim != Aim.Retreat) return;
            _aim = Aim.None;
            _refusal = null;
            Revision++;
        }

        private RolledBrigade? Rolled() => Forming.Pending(State, State.ActiveFaction!);

        // The Section counts the core takes a roll for at the selected base; none for another side's.
        private IReadOnlyList<int> FormCounts() => SelectedBase() is ViewLocation l && IsOwn(l)
            ? Forming.Counts(State, State.ActiveFaction!, l.Id)
            : (IReadOnlyList<int>)Array.Empty<int>();

        /// <summary>
        /// The words of the button that opens the form, or null when there is none: "FORMING" goes back to a waiting roll or draw
        /// from anywhere, "FORM" starts one at the selected HQ or FOB (SCR-006).
        /// </summary>
        public string? FormButton =>
            GameOver != null || Choice() != null || Form != null || MustDiscard ? null
            : Rolled() != null || Draw() != null ? "FORMING"
            : FormCounts().Count > 0 ? "FORM" : null;

        /// <summary>The open form, otherwise null (SCR-006).</summary>
        public FormPanel? Form
        {
            get
            {
                // A hand over the limit must be seen to be discarded.
                if (!_form || MustDiscard) return null;
                // A draw has no location of its own (BRG-008).
                if (Draw() is CardRoll draw)
                    return FormPanel.Draw(draw, _held, DrawOfficer(draw), PlaceText(draw.Locations));
                if (!(SelectedBase() is ViewLocation l) || !IsOwn(l)) return null;
                var place = MapModel.ShortName(l.Type);
                if (Rolled() is RolledBrigade roll)
                    return roll.LocationId == l.Id
                        ? FormPanel.After(place, roll, _held, roll.Officers[_officer % roll.Officers.Count])
                        : null;
                var counts = FormCounts();
                return counts.Count > 0 ? FormPanel.Before(place, counts, counts.Contains(_count) ? _count : counts[0]) : null;
            }
        }

        /// <summary>Opens the form, going to the waiting roll's HQ or FOB if there is one (SCR-006).</summary>
        public void OpenForm()
        {
            if (FormButton == null) return;
            if (Rolled() is RolledBrigade roll)
            {
                (_selected, _base) = (null, roll.LocationId);
                if (SelectedBase() is ViewLocation at) JumpTo(at.Position);
            }
            else if (Draw() is CardRoll draw) SelectPlace(draw.Locations, Math.Max(0, IndexOf(draw.Locations, _base)));
            _form = true;
            _aim = Aim.None;
            _refusal = null;
            Revision++;
        }

        /// <summary>Puts the form away. A roll stays waiting: there is no cancel (BRG-039).</summary>
        public void CloseForm()
        {
            if (!_form) return;
            _form = false;
            _refusal = null;
            Revision++;
        }

        public void PickCount(int count)
        {
            // The count already picked keeps the Sections chosen for it.
            if (Guns() is BigGunsChoices choices && count == GunCount(choices)) return;
            _count = count;
            _guns.Clear();
            _refusal = null;
            Revision++;
        }

        /// <summary>Rolls the picked number of Sections at the selected HQ or FOB (BRG-035, BRG-037).</summary>
        public bool Roll()
        {
            if (!(Form is FormPanel form) || form.Rolled) return false;
            _held.Clear();
            _officer = 0;
            return Send(new RollBrigadeCommand(State.ActiveFaction, _base!, form.Count));
        }

        /// <summary>Holds a rolled Section through a re-roll, or lets it go (BRG-037).</summary>
        public void ToggleHold(int index)
        {
            if (!_held.Remove(index)) _held.Add(index);
            _refusal = null;
            Revision++;
        }

        /// <summary>Re-rolls the Sections not held (BRG-003, BRG-037).</summary>
        public bool Reroll() => Send(new RerollBrigadeCommand(State.ActiveFaction, _held));

        /// <summary>Goes to the next officer who can be picked (BRG-007).</summary>
        public void NextOfficer()
        {
            _officer++;
            _refusal = null;
            Revision++;
        }

        private string DrawOfficer(CardRoll draw) =>
            draw.Officers.Count == 0 ? Officer.Generic : draw.Officers[_officer % draw.Officers.Count];

        // The picked location; if the core offers none, the one it names, so that the refusal says why.
        private string DrawPlace(CardRoll draw) => draw.Locations.Count > 0
            ? draw.Locations[_place % draw.Locations.Count]
            : draw.RefusalLocation ?? "";

        /// <summary>
        /// Makes the rolled or drawn Brigade with the picked officer, a draw at the picked HQ or FOB, and closes the form
        /// (BRG-037, BRG-008).
        /// </summary>
        public bool Confirm()
        {
            ConfirmBrigadeCommand command;
            if (Draw() is CardRoll draw)
                command = new ConfirmBrigadeCommand(State.ActiveFaction, DrawOfficer(draw), DrawPlace(draw));
            else if (Rolled() is RolledBrigade roll)
                command = new ConfirmBrigadeCommand(State.ActiveFaction, roll.Officers[_officer % roll.Officers.Count]);
            else return false;
            var accepted = Send(command);
            if (accepted) ResetForm();
            return accepted;
        }

        private void ResetForm()
        {
            _form = false;
            _held.Clear();
            _count = 0;
            _officer = 0;
        }

        /// <summary>The side's hand (SCR-011).</summary>
        public IReadOnlyList<ViewCard> Hand => View().Hand;
        public int HandLimit => View().HandLimit;

        /// <summary>True while the core lets a Card be discarded, which is when the hand is over the limit (CRD-020).</summary>
        // BIN-014: a discard waits for the battle.
        public bool MustDiscard => Choice() == null
            && Hand.Any(c => new DiscardCommand(State.ActiveFaction, c.Id).Validate(State) == null);

        /// <summary>Discards a Card from the hand (SCR-006).</summary>
        public bool Discard(string cardId) => Send(new DiscardCommand(State.ActiveFaction, cardId));

        /// <summary>Ends the turn; once the core accepts, the screen is the next side's (SCR-006, SCR-014).</summary>
        public bool EndTurn() => Send(new EndTurnCommand(State.ActiveFaction));

        /// <summary>The side's log, newest first, wrapped to a width (SCR-013).</summary>
        public IReadOnlyList<string> Log(int maxWidth) =>
            LogText.Lines(View(), maxWidth, HandLayout.LogTextSize);

        /// <summary>The bottom bar's line broken to the width of the bar, which grows to hold it (SCR-012).</summary>
        public IReadOnlyList<string> BottomLines =>
            TextWrap.Lines(BottomLine, Size.Width - 16, ScreenLayout.PanelTextSize);

        public int BottomBarHeight => ScreenLayout.BarHeight + (BottomLines.Count - 1) * ScreenLayout.BottomLineStep;

        public BrigadePanel? Panel =>
            Selected() is ViewOwnBrigade own ? BrigadePanel.For(own, State.SectionTypes!, State.BrigadeTitles!) : null;

        /// <summary>Goes up with every command sent, so that the screen knows to redraw.</summary>
        public int Revision { get; private set; }

        private IReadOnlyList<ReachedHex> Moves() =>
            Selected() is ViewOwnBrigade own && (_aim == Aim.None || _aim == Aim.Attack)
                // An out-and-back order ends on the own hex, which is not a move (SCR-015).
                ? Reach.Of(State, State.ActiveFaction!, own.Id).Moves.Where(m => m.Hex != own.Position).ToList()
                : (IReadOnlyList<ReachedHex>)Array.Empty<ReachedHex>();

        /// <summary>The hexes to outline: where the core says the selected Brigade can move (SCR-015, SCR-001).</summary>
        public IReadOnlyList<(int Column, int Row)> MoveHexes => Moves().Select(m => m.Hex.ToOffset()).ToList();

        /// <summary>The bottom bar's one line: why a command was refused, or what to do now (SCR-012).</summary>
        public string BottomLine
        {
            get
            {
                // The summary comes before the winner screen (SCR-009).
                if (Unread() != null) return "BOTH PLAYERS: READ THE RESULT, THEN PRESS CONTINUE";
                if (GameOver != null) return "THE GAME IS OVER: PRESS RESTART";
                if (_refusal != null) return _refusal;
                if (Choice() is BattleChoice battle)
                    return battle.Step switch
                    {
                        BattleStep.DefenderChoice => _aim == Aim.Retreat
                            ? "CLICK A RED HEX TO RETREAT THERE, OR PRESS CANCEL"
                            : battle.Retreats.Count > 0 ? "YOU ARE ATTACKED: FIGHT, RETREAT OR OFFER AUTO-RESOLVE"
                            : "YOU ARE ATTACKED: FIGHT OR OFFER AUTO-RESOLVE",
                        BattleStep.AnswerOffer => "ACCEPT AUTO-RESOLVE, OR INSIST ON FIGHTING",
                        BattleStep.DefenderReinforcement or BattleStep.AttackerReinforcement =>
                            "PICK A REINFORCEMENT IN THE SIDE PANEL, OR NONE",
                        BattleStep.AwaitingResult when !_typedResult => "BOTH PLAYERS: PICK THE SIDE TO PLAY",
                        BattleStep.AwaitingResult => _outcome == null
                            ? "BOTH PLAYERS: SET THE LOSSES AND PICK WHO WON"
                            : "BOTH PLAYERS: CHECK THE LOSSES AND PRESS CONFIRM",
                        // Settled as soon as it is agreed (<see cref="Send"/>), so seen only if that did not happen.
                        _ => "PRESS RESOLVE THE BATTLE IN THE SIDE PANEL",
                    };
                if (Targeting) return "CLICK A RED HEX TO SHELL IT, OR PRESS CANCEL";
                if (Attacking) return "CLICK A RED HEX TO ATTACK IT, OR PRESS CANCEL";
                if (Marching) return "CLICK A RED HEX TO MARCH THERE, OR PRESS CANCEL";
                if (BigGuns is BigGunsPanel guns) return guns.Ready
                    ? "PRESS PLAY TO CALL IN THE BRIGADE, OR CANCEL"
                    : "PICK THE SECTIONS: GREY ONES CANNOT BE ADDED. OR CANCEL";
                if (PlayingCard && _marcher is int who)
                    return "CLICK A RED HEX TO MARCH " + Title(who) + " THERE, OR CANCEL";
                if (PlayingCard && _picked == null && CardOptionsNow().Targets.Any(t => t.Path != null))
                    return "CLICK A RED HEX TO PICK WHO MARCHES, OR CANCEL";
                if (CardAction is CardPanel card)
                    return _aim == Aim.Resupply ? "PICK HOW MUCH SP AND PRESS RESUPPLY, OR CANCEL"
                        : card.Choices.Count > 0 ? "PICK ONE IN THE SIDE PANEL, OR CANCEL"
                        : card.Amount != null ? "PICK HOW MUCH SP AND PRESS PLAY, OR CANCEL"
                        : card.ConfirmText != null ? "PRESS PLAY TO PLAY " + card.Title + ", OR CANCEL"
                        : "CLICK A RED HEX TO PLAY " + card.Title + " THERE, OR CANCEL";
                if (MustDiscard) return "TOO MANY CARDS: CLICK A CARD TO DISCARD IT";
                if (Form is FormPanel form) return form.Rolled
                    ? "CLICK A SECTION TO HOLD IT, THEN RE-ROLL, OR CONFIRM"
                    : "PICK HOW MANY SECTIONS AND PRESS ROLL, OR CLOSE";
                // CRD-031: a halted march is said where its Brigade is selected, or when nothing is.
                var halted = _selected != null ? FollowUp()
                    : _base == null ? CardTargets.ForcedMarch(State, State.ActiveFaction!).FirstOrDefault() : null;
                if (halted != null)
                    return Title(halted.BrigadeId) + " HAS " + halted.HexesLeft + " FORCED MARCH HEX" + (halted.HexesLeft == 1 ? "" : "ES")
                        + " LEFT: " + (_selected != null ? "PRESS MARCH" : "SELECT IT AND PRESS MARCH");
                // It must not hide an HQ's or FOB's hints, nor ask for a confirm the core would refuse.
                if (_selected == null && _base == null && CanConfirmWaiting())
                    return "A ROLLED BRIGADE IS WAITING: PRESS FORMING TO CONFIRM IT";
                if (HqSelected) return CanAttack
                    ? "YOUR HQ: PRESS BOMBARD OR ATTACK, OR CLICK A BRIGADE"
                    : "YOUR HQ: PRESS BOMBARD, OR CLICK A BRIGADE";
                if (Base is BasePanel at)
                    return !at.Own ? at.Title + ": CLICK ONE OF YOUR BRIGADES TO SELECT IT"
                        : CanAttack ? "YOUR " + at.Title + ": PRESS ATTACK, OR CLICK A BRIGADE"
                        : "YOUR " + at.Title + ": CLICK A BRIGADE";
                if (!(Panel is BrigadePanel panel)) return "CLICK ONE OF YOUR BRIGADES TO SELECT IT";
                var attacks = Attacks().Count > 0;
                return Moves().Count > 0
                    ? "GOLD OUTLINE: WHERE " + panel.Title + " CAN MOVE" + (attacks ? ". RED: CLICK TO ATTACK" : "")
                    : attacks ? "RED HEX: CLICK TO ATTACK WITH " + panel.Title
                    : panel.Title + " CANNOT MOVE NOW. CLICK ANOTHER BRIGADE";
            }
        }

        private bool CanConfirmWaiting()
        {
            var command = Draw() is CardRoll draw
                ? new ConfirmBrigadeCommand(State.ActiveFaction, DrawOfficer(draw), DrawPlace(draw))
                : Rolled() != null ? new ConfirmBrigadeCommand(State.ActiveFaction) : null;
            return command != null && command.Validate(State) == null;
        }

        /// <summary>Sends a command to the core. A refusal goes to the bottom bar (SCR-012). True if accepted.</summary>
        public bool Send(ICommand command)
        {
            var viewer = Viewer;
            var result = State.ApplyCommand(command);
            _aim = Aim.None;
            _refusal = result.Accepted ? null : ScreenText.Refusal(State, viewer, result.Reason!);
            Revision++;
            if (result.Accepted)
            {
                _back = false;
                Sync();
            }
            // The finished map is left with nothing selected and nothing to do on it (SCR-009).
            if (GameOver != null) (_selected, _base) = (null, null);
            // BIN-004, BIN-005: the last choice of an agreed battle settles it.
            if (result.Accepted && Choice()?.Resolve is AutoResolveCommand resolve) Send(resolve);
            return result.Accepted;
        }

        /// <summary>
        /// When the view has passed to the other side, by the turn or a battle choice, drops the selection and jumps to the
        /// new side or the battle (SCR-008, SCR-016). True if it did.
        /// </summary>
        public bool Sync()
        {
            if (Viewer == _faction) return false;
            _faction = Viewer;
            var away = _faction != State.ActiveFaction;
            _back = _away && !away;
            _away = away;
            _selected = null;
            _base = null;
            _aim = Aim.None;
            _press = null;
            _refusal = null;
            ResetForm();
            // The battle, else the side's HQ, or its first Brigade should it have none in view.
            var view = View();
            var at = view.Battles.Select(b => (HexCoord?)b.DefenderPosition).FirstOrDefault()
                ?? view.Locations.Where(l => l.Type == LocationType.Hq && l.Owner == _faction).Select(l => (HexCoord?)l.Position).FirstOrDefault()
                ?? view.OwnBrigades.Select(b => (HexCoord?)b.Position).FirstOrDefault();
            if (at is HexCoord hex) JumpTo(hex);
            return true;
        }

        public void PointerDown(float x, float y)
        {
            // The side choice or result form covers the map: a click on it must not redraw the screen under its buttons.
            _press = GameOver == null && !Covered && Summary == null && OnMap(x, y) ? (x, y) : ((float, float)?)null;
            _last = (x, y);
            _dragged = false;
        }

        /// <summary>Drags the map under a held press.</summary>
        public void PointerMove(float x, float y)
        {
            if (!(_press is (float X, float Y) from)) return;
            _dragged |= Math.Abs(x - from.X) > DragThreshold || Math.Abs(y - from.Y) > DragThreshold;
            if (!_dragged) return;
            Scroll.By(_last.X - x, _last.Y - y);
            _last = (x, y);
        }

        /// <summary>Ends a press. A press that did not drag is a click; true if it was one on the map.</summary>
        public bool PointerUp(float x, float y)
        {
            PointerMove(x, y);
            var click = _press != null && !_dragged;
            _press = null;
            if (click) Click(x, y);
            return click;
        }

        /// <summary>Held arrow keys: dx and dy are -1, 0 or 1, y downwards.</summary>
        public void Arrows(int dx, int dy, float seconds)
        {
            if (GameOver == null) Scroll.By(dx * ArrowSpeed * seconds, dy * ArrowSpeed * seconds);
        }

        /// <summary>Steps the map's zoom (SCR-016). Like dragging, not once the game is won or under the result form.</summary>
        public void ZoomTo(int zoom)
        {
            if (GameOver != null || Covered || Summary != null) return;
            var before = Scroll.Zoom;
            Scroll.ZoomTo(zoom);
            if (Scroll.Zoom != before) Revision++;
        }

        /// <summary>The Esc key: backs out of targeting and puts the form away (SCR-006).</summary>
        public void Escape()
        {
            CancelTargeting();
            CloseForm();
        }

        /// <summary>
        /// The full name of the Brigade whose hex is under the pointer, or null (SCR-022). The name is the one the map
        /// model holds, so it says no more than fog allows (SCR-021).
        /// </summary>
        public NameHover? HoverAt(float x, float y)
        {
            if (GameOver != null || Covered || Summary != null || !OnMap(x, y)) return null;
            var hex = HexLayout.Pick((x + Scroll.X) / Scroll.Zoom, (y - ScreenLayout.PanelY + Scroll.Y) / Scroll.Zoom,
                State.Map!.Width, State.Map.Height);
            // The last drawn is the one on top.
            var brigade = Map().Brigades.LastOrDefault(b => hex == (b.Column, b.Row));
            if (brigade == null) return null;
            var (cx, cy) = HexLayout.Centre(brigade.Column, brigade.Row);
            return NameHover.Over(brigade.FullName, cx * Scroll.Zoom - Scroll.X,
                ScreenLayout.PanelY + cy * Scroll.Zoom - Scroll.Y, Scroll.Zoom, Size);
        }

        // A bottom bar grown to two lines covers the foot of the map.
        private bool OnMap(float x, float y) =>
            x >= 0 && x < Size.MapWidth && y >= ScreenLayout.PanelY
            && y < Math.Min(ScreenLayout.PanelY + Size.PanelHeight, Size.Height - BottomBarHeight);

        /// <summary>
        /// While targeting, shells or attacks a marked hex or else backs out (SCR-004, SCR-005). Otherwise moves the
        /// selected Brigade to an outlined hex (SCR-006), or selects the own Brigade (SCR-003) or the HQ or FOB (SCR-004)
        /// under the point, or nothing. A second click reaches a base under a Brigade.
        /// </summary>
        private void Click(float x, float y)
        {
            var hex = HexLayout.Pick((x + Scroll.X) / Scroll.Zoom, (y - ScreenLayout.PanelY + Scroll.Y) / Scroll.Zoom,
                State.Map!.Width, State.Map.Height);
            _refusal = null;
            if (_back)
            {
                _back = false;
                Revision++;
            }
            // BIN-014: during a battle the map is only for picking a retreat hex.
            if (Choice() is BattleChoice battle)
            {
                if (_aim != Aim.Retreat) return;
                var retreat = battle.Retreats.FirstOrDefault(r => hex == r.Hex.ToOffset());
                if (retreat != null) Send(retreat.Command);
                else CancelTargeting();
                return;
            }
            // A click on the map puts the form away; a waiting roll stays (BRG-039).
            if (_form)
            {
                _form = false;
                Revision++;
            }
            // A map click puts the resupply picker away and then acts as usual.
            if (_aim == Aim.Resupply || _aim == Aim.BigGuns) CancelTargeting();
            if (PlayingCard)
            {
                var here = _picked == null
                    ? Aimed().Where(a => hex == a.Hex.ToOffset()).Select(a => a.Target).ToList()
                    : new List<CardTarget>();
                if (here.Count == 0) CancelTargeting();
                else if (here[0].Path != null)
                {
                    // The Brigade first; a march never ends on a hex another of the side's Brigades stands on.
                    var target = here[0];
                    var id = target.BrigadeId!.Value;
                    if (_marcher == id && hex != PositionOf(id).ToOffset()) SendMarch(target.Command, id);
                    else
                    {
                        _marcher = id;
                        Revision++;
                    }
                }
                else if (here.Count == 1) Pick(here[0]);
                else
                {
                    _choices = here;
                    Revision++;
                }
                return;
            }
            if (Marching)
            {
                var order = FurtherOrders().Where(o => hex == o.Hex.ToOffset()).Select(o => o.Order).FirstOrDefault();
                if (order != null) SendMarch(order.Command, order.Command.BrigadeId);
                else CancelTargeting();
                return;
            }
            if (Targeting)
            {
                var targets = Bombardable().Where(h => hex == h.ToOffset()).ToList();
                if (targets.Count > 0) Send(BombardAt(targets[0]));
                else CancelTargeting();
                return;
            }
            if (Attacking)
            {
                var attack = BaseAttacks().FirstOrDefault(t => hex == t.Hex.ToOffset());
                if (attack != null) Send(attack.Command);
                else CancelTargeting();
                return;
            }
            var move = Moves().Concat(Attacks()).FirstOrDefault(m => hex == m.Hex.ToOffset());
            if (move != null)
            {
                Send(new MoveBrigadeCommand(State.ActiveFaction, _selected!.Value, move.Path));
                return;
            }
            var own = View().OwnBrigades.FirstOrDefault(b => hex == b.Position.ToOffset());
            var location = View().Locations.FirstOrDefault(l => IsBase(l) && hex == l.Position.ToOffset());
            if (location != null && (own == null || own.Id == _selected)) own = null;
            else location = null;
            _selected = own?.Id;
            _base = location?.Id;
            if ((own?.Position ?? location?.Position) is HexCoord at) JumpTo(at);
        }

        private void JumpTo(HexCoord hex)
        {
            var (column, row) = hex.ToOffset();
            Scroll.CentreOn(HexLayout.Centre(column, row));
        }
    }
}
