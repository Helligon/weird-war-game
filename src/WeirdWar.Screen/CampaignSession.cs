using System;
using System.Collections.Generic;
using System.Linq;
using WeirdWar.Core.Commands;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen
{
    /// <summary>
    /// What the person at the screen has chosen: the selection, the scroll and the reveal key. It reads the game and
    /// changes it only by sending commands (SCR-001, DLV-013). Pointer positions are layout points (<see cref="Letterbox.FromPointer"/>).
    /// </summary>
    public sealed class CampaignSession
    {
        /// <summary>Arrow key scrolling, in layout pixels a second.</summary>
        public const int ArrowSpeed = 600;

        /// <summary>How far a press may wander, in layout pixels, and still be a click.</summary>
        private const int DragThreshold = 4;

        private string _faction = "";
        private int? _selected;
        private (float X, float Y)? _press;
        private (float X, float Y) _last;
        private bool _dragged;
        private string? _refusal;

        public CampaignSession(GameState state, bool reveal = false)
        {
            State = state;
            Reveal = reveal;
            var (width, height) = HexLayout.MapSize(state.Map!.Width, state.Map.Height);
            Scroll = new MapScroll(width, height, ScreenLayout.MapWidth, ScreenLayout.PanelHeight);
            Sync();
        }

        public GameState State { get; }
        public MapScroll Scroll { get; }

        /// <summary>The reveal key is on (SCR-014).</summary>
        public bool Reveal { get; private set; }

        public void ToggleReveal() => Reveal = !Reveal;

        public MapModel Map() => MapModel.For(State, Reveal);

        private FactionView View() => State.FogOfWar!.ViewFor(State, State.ActiveFaction!);

        private ViewOwnBrigade? Selected() =>
            _selected == null ? null : View().OwnBrigades.FirstOrDefault(b => b.Id == _selected);

        public (int Column, int Row)? SelectedHex => Selected()?.Position.ToOffset();

        /// <summary>The side's hand (SCR-011).</summary>
        public IReadOnlyList<ViewCard> Hand => View().Hand;

        /// <summary>True while the core lets a Card be discarded, which is when the hand is over the limit (CRD-020).</summary>
        public bool MustDiscard => Hand.Any(c => new DiscardCommand(State.ActiveFaction, c.Id).Validate(State) == null);

        /// <summary>Discards a Card from the hand (SCR-006).</summary>
        public bool Discard(string cardId) => Send(new DiscardCommand(State.ActiveFaction, cardId));

        /// <summary>Ends the turn; once the core accepts, the screen is the next side's (SCR-006, SCR-014).</summary>
        public bool EndTurn()
        {
            var accepted = Send(new EndTurnCommand(State.ActiveFaction));
            Sync();
            return accepted;
        }

        /// <summary>The side's log, newest first, wrapped to a width (SCR-013).</summary>
        public IReadOnlyList<string> Log(int maxWidth) =>
            LogText.Lines(View(), maxWidth, HandLayout.LogTextSize);

        /// <summary>The bottom bar's line broken to the width of the bar, which grows to hold it (SCR-012).</summary>
        public IReadOnlyList<string> BottomLines =>
            TextWrap.Lines(BottomLine, ScreenLayout.Width - 16, ScreenLayout.PanelTextSize);

        public int BottomBarHeight => ScreenLayout.BarHeight + (BottomLines.Count - 1) * ScreenLayout.BottomLineStep;

        public BrigadePanel? Panel =>
            Selected() is ViewOwnBrigade own ? BrigadePanel.For(own, State.SectionTypes!, State.BrigadeTitles!) : null;

        /// <summary>Goes up with every command sent, so that the screen knows to redraw.</summary>
        public int Revision { get; private set; }

        private IReadOnlyList<ReachedHex> Moves() =>
            // While over the hand limit the core refuses a move, so none is offered (CRD-020).
            Selected() is ViewOwnBrigade own && !MustDiscard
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
                if (_refusal != null) return _refusal;
                if (MustDiscard) return "TOO MANY CARDS: CLICK A CARD TO DISCARD IT";
                if (!(Panel is BrigadePanel panel)) return "CLICK ONE OF YOUR BRIGADES TO SELECT IT";
                return Moves().Count > 0
                    ? "GOLD OUTLINE: WHERE " + panel.Title + " CAN MOVE"
                    : panel.Title + " CANNOT MOVE NOW. CLICK ANOTHER BRIGADE";
            }
        }

        /// <summary>Sends a command to the core. A refusal goes to the bottom bar (SCR-012). True if accepted.</summary>
        public bool Send(ICommand command)
        {
            var result = State.ApplyCommand(command);
            _refusal = result.Accepted ? null : ScreenText.Refusal(State, State.ActiveFaction!, result.Reason!);
            Revision++;
            return result.Accepted;
        }

        /// <summary>When the turn has passed, drops the selection and jumps to the new side (SCR-016). True if it did.</summary>
        public bool Sync()
        {
            if (State.ActiveFaction == _faction) return false;
            _faction = State.ActiveFaction!;
            _selected = null;
            _press = null;
            _refusal = null;
            // The side's HQ, or its first Brigade should it have none in view.
            var view = View();
            var at = view.Locations.Where(l => l.Type == LocationType.Hq && l.Owner == _faction).Select(l => (HexCoord?)l.Position).FirstOrDefault()
                ?? view.OwnBrigades.Select(b => (HexCoord?)b.Position).FirstOrDefault();
            if (at is HexCoord hex) JumpTo(hex);
            return true;
        }

        public void PointerDown(float x, float y)
        {
            _press = OnMap(x, y) ? (x, y) : ((float, float)?)null;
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
        public void Arrows(int dx, int dy, float seconds) => Scroll.By(dx * ArrowSpeed * seconds, dy * ArrowSpeed * seconds);

        // A bottom bar grown to two lines covers the foot of the map.
        private bool OnMap(float x, float y) =>
            x >= 0 && x < ScreenLayout.MapWidth && y >= ScreenLayout.PanelY
            && y < Math.Min(ScreenLayout.PanelY + ScreenLayout.PanelHeight, ScreenLayout.Height - BottomBarHeight);

        /// <summary>
        /// Moves the selected Brigade to an outlined hex (SCR-006); otherwise selects the own Brigade under the point
        /// (SCR-003), or nothing. Attacks are never sent in CS1.
        /// </summary>
        private void Click(float x, float y)
        {
            var hex = HexLayout.Pick(x + Scroll.X, y - ScreenLayout.PanelY + Scroll.Y, State.Map!.Width, State.Map.Height);
            _refusal = null;
            var move = Moves().FirstOrDefault(m => hex == m.Hex.ToOffset());
            if (move != null)
            {
                Send(new MoveBrigadeCommand(State.ActiveFaction, _selected!.Value, move.Path));
                return;
            }
            var own = View().OwnBrigades.FirstOrDefault(b => hex == b.Position.ToOffset());
            _selected = own?.Id;
            if (own != null) JumpTo(own.Position);
        }

        private void JumpTo(HexCoord hex)
        {
            var (column, row) = hex.ToOffset();
            Scroll.CentreOn(HexLayout.Centre(column, row));
        }
    }
}
