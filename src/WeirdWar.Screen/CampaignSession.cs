using System;
using System.Linq;
using WeirdWar.Core.Maps;
using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen
{
    /// <summary>
    /// What the person at the screen has chosen: the selection, the scroll and the reveal key. It reads the game and
    /// never changes it (SCR-001, DLV-013). Pointer positions are layout points (<see cref="Letterbox.FromPointer"/>).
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

        public BrigadePanel? Panel =>
            Selected() is ViewOwnBrigade own ? BrigadePanel.For(own, State.SectionTypes!, State.BrigadeTitles!) : null;

        /// <summary>When the turn has passed, drops the selection and jumps to the new side (SCR-016). True if it did.</summary>
        public bool Sync()
        {
            if (State.ActiveFaction == _faction) return false;
            _faction = State.ActiveFaction!;
            _selected = null;
            _press = null;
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

        private static bool OnMap(float x, float y) =>
            x >= 0 && x < ScreenLayout.MapWidth && y >= ScreenLayout.PanelY && y < ScreenLayout.PanelY + ScreenLayout.PanelHeight;

        /// <summary>Selects the own Brigade under the point (SCR-003), or nothing.</summary>
        private void Click(float x, float y)
        {
            var hex = HexLayout.Pick(x + Scroll.X, y - ScreenLayout.PanelY + Scroll.Y, State.Map!.Width, State.Map.Height);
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
