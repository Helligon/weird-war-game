using System;
using System.Collections;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using WeirdWar.Core.Simulation;
using WeirdWar.Screen;

namespace WeirdWar.Unity
{
    /// <summary>The campaign screen. It reads the game from the core and holds no rules (SCR-001, DLV-012).</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class CampaignScreen : MonoBehaviour
    {
        public const string TopBarName = "top-bar";
        public const string TurnLabelName = "turn";
        public const string SpLabelName = "sp";
        public const string UpkeepLabelName = "upkeep";
        public const string CpLabelName = "cp";
        public const string SpPictureName = "sp-picture";
        public const string NameHoverName = "name-hover";
        public const string EndTurnName = "end-turn";
        public const string EndTurnTextName = "end-turn-text";
        public const string MapName = "map";
        public const string MapPictureName = "map-picture";
        public const string FlagLabelClass = "flag-name";
        public const string BrigadeLabelClass = "brigade-name";
        public const string SidePanelName = "side-panel";
        public const string SelectionName = "selection";
        public const string ActionsName = "actions";
        public const string BombardName = "bombard";
        public const string AttackName = "attack";
        public const string BaseTitleName = "base-title";
        public const string BaseHealthName = "base-health";
        public const string FormButtonName = "form";
        public const string FormName = "form-panel";
        public const string FormTitleName = "form-title";
        public const string FormCountName = "form-count";
        public const string FormRollName = "form-roll";
        public const string FormHoldName = "form-hold";
        public const string FormCostName = "form-cost";
        public const string FormRerollName = "form-reroll";
        public const string FormOfficerName = "form-officer";
        public const string FormConfirmName = "form-confirm";
        public const string FormCloseName = "form-close";
        public const string FormPlaceName = "form-place";
        public const string BigGunsName = "big-guns";
        public const string GunPlaceName = "gun-place";
        public const string GunCountName = "gun-count";
        public const string GunSectionName = "gun-section";
        public const string GunPickedName = "gun-picked";
        public const string GunCostName = "gun-cost";
        public const string GunOfficerName = "gun-officer";
        public const string HandName = "hand";
        public const string ResupplyName = "resupply";
        public const string MarchName = "march";
        public const string CardPanelName = "card-panel";
        public const string CardPanelTitleName = "card-panel-title";
        public const string CardChoiceName = "card-choice";
        public const string AmountName = "amount";
        public const string AmountLessName = "amount-less";
        public const string AmountMoreName = "amount-more";
        public const string PlayName = "play";
        public const string CancelName = "cancel";
        public const string BottomBarName = "bottom-bar";
        public const string BottomLineName = "bottom-line";
        public const string GameOverName = "game-over";
        public const string GameOverTitleName = "game-over-title";
        public const string RestartName = "restart";
        public const string BannerName = "banner";
        public const string BattleName = "battle";
        public const string ResultName = "result-form";
        public const string SideChoiceName = "side-choice";
        public const string SideName = "side";
        /// <summary>A scripted run's press that decides the battle in play, in place of playing it.</summary>
        public const string ChargePress = "charge";
        private const string PlacePress = "deploy-place";
        private const string ClickPlacePress = "deploy-click";
        private const string TapPlacePress = "deploy-tap";
        private const string LabelPress = "deploy-label";
        public const string ResultOutcomeName = "result-outcome";
        public const string ResultLessName = "result-less";
        public const string ResultMoreName = "result-more";
        public const string ResultConfirmName = "result-confirm";
        public const string FightName = "fight";
        public const string RetreatName = "retreat";
        public const string ReinforceName = "reinforce";
        public const string OfferName = "offer";
        public const string AcceptName = "accept";
        public const string InsistName = "insist";
        public const string ResolveName = "resolve";
        public const string SummaryName = "auto-resolve-summary";
        public const string SummaryContinueName = "summary-continue";

        public const string DesertionName = "desertion";
        public const string CardName = "card";
        public const string CardClass = "card";
        public const string CardHeadingName = "cards-heading";
        public const string LogName = "log";
        public const string LogLineClass = "log-line";
        public const string BrigadeTitleName = "brigade-title";
        public const string SupplyLineName = "supply";
        public const string SectionNameClass = "section-name";
        public const string SectionHealthClass = "section-health";
        public const string HealthSegmentClass = "health-segment";
        public const string MissingSegmentClass = "health-missing";

        private CampaignSession session;
        private int drawn;
        private SkirmishScreen fight;
        // A scripted run draws a battle but lets no time pass.
        private bool scriptedRun;
        private (float, float, int, int, int) hovered;

        private IEnumerator Start()
        {
            LaunchOptions options = null;
            GameState state = null;
            try
            {
                options = LaunchOptions.Parse(Environment.GetCommandLineArgs());
                // A skirmish's situation is a battle position, which the battle scene reads itself.
                if (!options.Skirmish) state = Situations.Build(options.Situation);
            }
            catch (Exception e)
            {
                Fail(e);
                yield break;
            }

            // The window takes its size before the screen is laid out, so the first jump is made for it (SCR-016,
            // SCR-017). It changes at the end of a frame, so give it and the panel a few to settle.
            if (options.ScreenshotPath == null)
            {
                // Set every time: Unity remembers the last window mode, including a screenshot run's (SCR-002).
                var display = Display.main;
                UnityEngine.Screen.SetResolution(display.systemWidth, display.systemHeight, FullScreenMode.FullScreenWindow);
            }
            else
            {
                // A scripted run's clicks must land whether or not the app has macOS focus. Set before anything can take
                // it: losing focus disables the mouse, and setting this afterwards does not enable it again.
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                UnityEngine.Screen.SetResolution(options.Window.Width, options.Window.Height, FullScreenMode.Windowed);
            }
            for (var i = 0; i < 10; i++) yield return null;

            // The battle scene takes over; this screen draws nothing.
            if (options.Skirmish)
            {
                var battle = gameObject.AddComponent<SkirmishScreen>();
                battle.StartCoroutine(battle.Run(options));
                yield break;
            }

            try
            {
                var started = new CampaignSession(state, options.Reveal,
                    ScreenLayout.Fit(UnityEngine.Screen.width, UnityEngine.Screen.height), options.TypedResult);
                scriptedRun = options.ScreenshotPath != null;
                if (options.Zoom) started.ZoomTo(MapScroll.MaxZoom);
                Show(GetComponent<UIDocument>().rootVisualElement, started, Replace);
                session = started;
            }
            catch (Exception e)
            {
                Fail(e);
                yield break;
            }

            if (options.ScreenshotPath == null)
            {
                Debug.Log("Campaign screen started: " + TurnText.For(state));
                yield break;
            }

            yield return Capture(options);
        }

        internal static void Fail(Exception e)
        {
            Debug.LogException(e);
            // A scripted run must fail loudly, not sit on an empty screen.
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-screenshot") >= 0)
                Application.Quit(1);
        }

        private void Update()
        {
            if (session == null) return;
            // The battle scene takes the screen over until its result has been sent (SCR-007).
            if (session.Fighting is SkirmishSession battle)
            {
                if (fight == null)
                {
                    fight = gameObject.AddComponent<SkirmishScreen>();
                    fight.Fight(battle, FindAnyObjectByType<Camera>(), GetComponent<UIDocument>().rootVisualElement,
                        !scriptedRun, EndFight);
                }
                return;
            }
            var redraw = session.Sync();
            redraw |= session.Resize(UnityEngine.Screen.width, UnityEngine.Screen.height);

            var keys = Keyboard.current;
            if (keys != null)
            {
                // SCR-014: R shows the whole map, and R again the side's own view.
                if (keys.rKey.wasPressedThisFrame)
                {
                    session.ToggleReveal();
                    redraw = true;
                }
                // SCR-016: Z steps between the zoom sizes.
                if (keys.zKey.wasPressedThisFrame) session.ZoomTo(session.Scroll.Zoom % MapScroll.MaxZoom + 1);
                // SCR-004, SCR-005: a second way out of targeting, besides the button.
                // SCR-006: and a way out of the form.
                if (keys.escapeKey.wasPressedThisFrame) session.Escape();
                // SCR-016
                session.Arrows(Axis(keys.leftArrowKey, keys.rightArrowKey), Axis(keys.upArrowKey, keys.downArrowKey),
                    Time.unscaledDeltaTime);
            }

            var mouse = Mouse.current;
            if (mouse != null)
            {
                var pointer = mouse.position.ReadValue();
                var (x, y) = session.Size.FromPointer(pointer.x, pointer.y, UnityEngine.Screen.height);
                // SCR-016: and the wheel steps in and out.
                var wheel = mouse.scroll.ReadValue().y;
                if (wheel != 0) session.ZoomTo(session.Scroll.Zoom + Math.Sign(wheel));
                var button = mouse.leftButton;
                if (button.wasPressedThisFrame) session.PointerDown(x, y);
                if (button.isPressed) session.PointerMove(x, y);
                if (button.wasReleasedThisFrame) redraw |= session.PointerUp(x, y);
            }

            // A command sent from anywhere changes what is shown.
            redraw |= session.Revision != drawn;
            drawn = session.Revision;

            var root = GetComponent<UIDocument>().rootVisualElement;
            if (redraw) Show(root, session, Replace);
            else Scroll(root.Q(MapPictureName), session);

            // SCR-022: looked up again only when the pointer, the scroll or the screen has changed.
            if (mouse == null) return;
            var at = mouse.position.ReadValue();
            var now = (at.x, at.y, session.Scroll.X, session.Scroll.Y, session.Revision);
            if (!redraw && now == hovered) return;
            hovered = now;
            var (px, py) = session.Size.FromPointer(at.x, at.y, UnityEngine.Screen.height);
            ShowNameHover(root, session, px, py);
        }

        private void EndFight()
        {
            if (!session.FinishBattle()) return;
            fight.Close();
            fight = null;
            drawn = -1;
        }

        /// <summary>The next game takes this one's place, and is drawn on the next update (SCR-009).</summary>
        private void Replace(CampaignSession next)
        {
            session = next;
            drawn = -1;
        }

        private static int Axis(ButtonControl back, ButtonControl forward) =>
            (forward.isPressed ? 1 : 0) - (back.isPressed ? 1 : 0);

        /// <summary>Only the picture and what is on it moves; the bars and side panel stay put (SCR-016).</summary>
        public static void Scroll(VisualElement picture, CampaignSession session)
        {
            picture.style.left = -session.Size.PixelX(session.Scroll.X);
            picture.style.top = -session.Size.PixelY(session.Scroll.Y);
        }

        /// <summary>The bars, the map's place and the side panel (SCR-010, SCR-011), laid out as in the mockup.</summary>
        public static void Show(VisualElement root, CampaignSession session, Action<CampaignSession> restarted = null)
        {
            var state = session.State;
            var size = session.Size;
            var view = state.FogOfWar.ViewFor(state, session.Viewer);
            var text = TopBarText.For(view);

            root.Clear();
            root.style.width = size.Width;
            root.style.height = size.Height;
            root.style.backgroundColor = (Color)PixelStyle.Background;
            root.style.unityFontDefinition = FontDefinition.FromSDFFont(PixelStyle.Font);
            root.style.fontSize = PixelStyle.FontSize;
            root.style.color = (Color)PixelStyle.Text;

            var top = Frame(root, TopBarName, 0, 0, size.Width, ScreenLayout.BarHeight);
            var turnColour = view.Faction == "west" ? PixelStyle.West : PixelStyle.East;
            // Positions inside a frame are measured from inside its 2px border.
            // SCR-008: a side choosing out of turn is not told it is its turn.
            var turn = session.Viewer == state.ActiveFaction ? text.Turn : session.Viewer.ToUpperInvariant() + " CHOOSES";
            Write(top, TurnLabelName, turn, 4, TextTop, turnColour);
            Write(top, SpLabelName, text.Sp, 194, TextTop, PixelStyle.Text);
            Write(top, UpkeepLabelName, text.Upkeep, 290, TextTop, PixelStyle.Text);
            // SCR-025: the SP picture shows only while the pointer is over the upkeep figure.
            var figure = top.Q<Label>(UpkeepLabelName);
            figure.RegisterCallback<PointerEnterEvent>(_ => ShowSpPicture(root, true));
            figure.RegisterCallback<PointerLeaveEvent>(_ => ShowSpPicture(root, false));
            // SCR-010: the warning goes right after the upkeep figure and pushes CP along.
            var cpX = 446;
            if (TopBarText.Desertion(view, state.BrigadeTitles) is string deserting)
            {
                var x = 290 + (int)TextWrap.WidthOf(text.Upkeep, PixelStyle.FontSize) + 16;
                var width = (int)Math.Ceiling(TextWrap.WidthOf(deserting, PixelStyle.FontSize));
                Place(top, null, x - 4, 1, width + 8, 18).style.backgroundColor = (Color)PixelStyle.Warning;
                Write(top, DesertionName, deserting, x, TextTop, PixelStyle.Text);
                cpX = Math.Max(cpX, x + width + 20);
            }
            Write(top, CpLabelName, text.Cp, cpX, TextTop, PixelStyle.Text);

            var endTurn = ButtonBox(root, EndTurnName, size.Width - EndTurnWidth, 0, EndTurnWidth, ScreenLayout.BarHeight,
                PixelStyle.ButtonFill, () => session.EndTurn());
            // SCR-012: once the game is won it is not live, and does not look it.
            var live = session.GameOver == null;
            if (!live) Border(endTurn, 2, PixelStyle.FrameInner);
            Write(endTurn, EndTurnTextName, "END TURN", 7, TextTop - 2, live ? PixelStyle.Text : PixelStyle.MutedText);

            var map = Place(root, MapName, 0, ScreenLayout.PanelY, size.MapWidth, size.PanelHeight);
            map.style.overflow = Overflow.Hidden;
            DrawMap(map, session);

            var side = Frame(root, SidePanelName, size.PanelX, ScreenLayout.PanelY,
                ScreenLayout.PanelWidth, size.PanelHeight);
            // The form takes the whole side panel while it is open (SCR-006).
            if (session.Battle is BattlePanel battle) DrawBattle(side, session, battle);
            else if (session.Form is FormPanel form) DrawForm(side, session, form);
            else if (session.BigGuns is BigGunsPanel guns) DrawBigGuns(side, session, guns);
            else if (session.CardAction is CardPanel action) DrawCardPanel(side, session, action);
            else DrawSelection(side, session);

            var height = session.BottomBarHeight;
            var bottom = Frame(root, BottomBarName, 0, size.Height - height, size.Width, height);
            Write(bottom, BottomLineName, string.Join("\n", session.BottomLines), 4, TextTop,
                (Color)ToColour(MapPainter.ReachGold));

            if (session.Banner is string banner) DrawBanner(map, banner, turnColour, size);
            DrawSpPicture(root, SpPictureText.Lines(view, state.BrigadeTitles));
            DrawNameHover(root);
            // Over everything but the bottom bar, so that neither side's own things show to both players (SCR-007).
            if (session.SideChoice is SideChoicePanel choice) DrawSideChoice(root, session, choice, size.Height - height);
            if (session.ResultForm is ResultPanel result) DrawResult(root, session, result, size.Height - height);
            var summary = session.Summary;
            if (summary != null) DrawSummary(root, session, summary, size.Height - height);

            // After the summary, if the battle that ended the game was auto-resolved (SCR-009).
            if (summary == null && session.GameOver is string over)
            {
                var winner = view.Winner == "east" ? PixelStyle.East : view.Winner == "west" ? PixelStyle.West : PixelStyle.Text;
                DrawGameOver(map, over, winner, size, () => restarted?.Invoke(session.Restart()));
            }

            ToPixels(root, size, 0, 0);
            Scroll(root.Q(MapPictureName), session);
        }

        /// <summary>
        /// Turns the tree, laid out in layout pixels, into window pixels (SCR-017). Boxes, lines and the picture are
        /// scaled with their edges on whole pixels. Text is not stretched: it takes its own sharp size, centred in the
        /// height the layout gave it, with its start on a whole pixel.
        /// </summary>
        private static void ToPixels(VisualElement element, ScreenSize size, float originX, float originY)
        {
            var style = element.style;
            var set = StyleKeyword.Undefined;
            var x = originX;
            var y = originY;
            var shadow = element.userData as int? ?? 0;
            if (style.left.keyword == set) x += style.left.value.value - shadow;
            if (style.top.keyword == set) y += style.top.value.value - shadow;
            var width = style.width.keyword == set ? style.width.value.value : (float?)null;
            var height = style.height.keyword == set ? style.height.value.value : (float?)null;

            if (style.left.keyword == set) style.left = size.PixelX(x) - size.PixelX(originX);
            if (style.top.keyword == set) style.top = size.PixelY(y) - size.PixelY(originY);
            if (width is float w) style.width = size.PixelX(x + w) - size.PixelX(x);
            if (height is float h) style.height = size.PixelY(y + h) - size.PixelY(y);
            if (style.borderTopWidth.keyword == set)
                style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth =
                    Math.Max(1, Mathf.RoundToInt(style.borderTopWidth.value * size.Scale));
            if (style.fontSize.keyword == set) style.fontSize = size.TextPixels;

            // Labels only: a Button is a TextElement too, but it is a box.
            if (element is Label text)
            {
                var below = Mathf.RoundToInt((PixelStyle.FontSize * size.Scale - size.TextPixels) / 2);
                var drop = Mathf.RoundToInt(shadow * size.TextPixels / (float)PixelStyle.FontSize);
                style.top = style.top.value.value + below + drop;
                style.left = style.left.value.value + drop;
                if (width != null && style.unityTextAlign.value == TextAnchor.UpperCenter) CentreEvenly(text, size);
            }

            foreach (var child in element.Children()) ToPixels(child, size, x, y);
        }

        // Half a pixel to the side would make the letters uneven, so the space left of the text is made whole.
        private static void CentreEvenly(Label text, ScreenSize size)
        {
            var spare = (int)text.style.width.value.value - Mathf.RoundToInt(TextWrap.WidthOf(text.text, size.TextPixels));
            if ((spare & 1) != 0) text.style.width = text.style.width.value.value + 1;
        }

        /// <summary>The side's SP picture, hidden until asked for (SCR-025). It never takes the pointer.</summary>
        private static void DrawSpPicture(VisualElement root, IReadOnlyList<string> lines)
        {
            const int step = HandLayout.LogLineHeight;
            var width = (int)Math.Ceiling(lines.Max(line => TextWrap.WidthOf(line, PixelStyle.FontSize))) + 24;
            var box = Frame(root, SpPictureName, 286, ScreenLayout.PanelY, width, lines.Count * step + 16);
            box.pickingMode = PickingMode.Ignore;
            for (var i = 0; i < lines.Count; i++) Write(box, null, lines[i], 8, 6 + i * step, PixelStyle.Text);
            box.style.display = DisplayStyle.None;
        }

        public static void ShowSpPicture(VisualElement root, bool shown) =>
            root.Q(SpPictureName).style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;

        private static void DrawNameHover(VisualElement root)
        {
            var box = Frame(root, NameHoverName, 0, 0, 0, NameHover.Height);
            box.pickingMode = PickingMode.Ignore;
            var label = Text(null, "", 0, 1, PixelStyle.Text);
            label.pickingMode = PickingMode.Ignore;
            label.style.right = 0;
            label.style.fontSize = MapLabels.TextSize;
            label.style.unityTextAlign = TextAnchor.UpperCenter;
            box.Add(label);
            box.style.display = DisplayStyle.None;
        }

        /// <summary>The full name of the Brigade under a layout point, or nothing (SCR-022).</summary>
        public static void ShowNameHover(VisualElement root, CampaignSession session, float x, float y)
        {
            var box = root.Q(NameHoverName);
            var hover = session.HoverAt(x, y);
            box.style.display = hover == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (hover == null) return;
            var size = session.Size;
            box.style.left = size.PixelX(hover.X);
            box.style.top = size.PixelY(hover.Y);
            box.style.width = size.PixelX(hover.Width);
            box.style.height = size.PixelY(NameHover.Height);
            var label = box.Q<Label>();
            label.text = hover.Name;
            // The label spans the box inside its border.
            var spare = size.PixelX(hover.Width) - 2 * Mathf.RoundToInt(box.style.borderLeftWidth.value)
                - Mathf.RoundToInt(TextWrap.WidthOf(hover.Name, size.TextPixels));
            label.style.right = spare & 1;
        }

        /// <summary>
        /// A side's battle choice (SCR-007), over its own hand and log: the defender's choice, the attacker's answer to
        /// an offer, a reinforcement, or an agreed battle still to be resolved.
        /// </summary>
        private static void DrawBattle(VisualElement side, CampaignSession session, BattlePanel battle)
        {
            var parent = Place(side, BattleName, 14, 12, PanelContentWidth, HandLayout.HeadingTop - 16);
            Write(parent, CardPanelTitleName, "BATTLE", 0, 1, PixelStyle.Selection);
            var y = 29;
            foreach (var line in battle.Lines)
                foreach (var part in TextWrap.Lines(line, PanelContentWidth, PixelStyle.FontSize))
                {
                    Write(parent, null, part, 0, y, PixelStyle.Text);
                    y += 20;
                }
            y += 8;

            void Wide(string name, string text, Action pressed)
            {
                var button = ButtonBox(parent, name, 0, y, PanelContentWidth, 24, PixelStyle.ButtonFill, pressed);
                Write(button, null, text, 7, TextTop, PixelStyle.Text);
                y += 28;
            }

            if (battle.FightText != null) Wide(FightName, battle.FightText, () => session.Fight());
            if (battle.RetreatText != null) Wide(RetreatName, battle.RetreatText, session.PickRetreat);
            if (battle.OfferText != null) Wide(OfferName, battle.OfferText, () => session.OfferAutoResolve());
            if (battle.AcceptText != null) Wide(AcceptName, battle.AcceptText, () => session.AnswerOffer(true));
            if (battle.InsistText != null) Wide(InsistName, battle.InsistText, () => session.AnswerOffer(false));
            if (battle.ResolveText != null) Wide(ResolveName, battle.ResolveText, () => session.Resolve());
            var places = BattleLayout.Reinforcements(battle.Reinforcements.Count, y);
            for (var i = 0; i < places.Count; i++)
            {
                var index = i;
                var (px, py, width) = places[i];
                var button = ButtonBox(parent, ReinforceName + "-" + i, px, py, width, 24, PixelStyle.ButtonFill,
                    () => session.Reinforce(index));
                Write(button, null, battle.Reinforcements[i], width < PanelContentWidth ? 3 : 7, TextTop, PixelStyle.Text);
                y = py + 28;
            }
            DrawHandAndLog(side, session);
        }

        /// <summary>
        /// The neutral battle result form (SCR-007): a column for each Brigade, the outcomes and Confirm. The buttons of
        /// a Section are named by its Brigade's column and its place: "result-more-0-1".
        /// </summary>
        private static void DrawResult(VisualElement root, CampaignSession session, ResultPanel form, int height)
        {
            const int column = 314, row = 30, button = 26;
            var screen = session.Size.Width;
            var parent = Frame(root, ResultName, 0, 0, screen, height);
            var inner = screen - 4;
            // The columns keep their places in the middle of a wider screen.
            var margin = (screen - ScreenLayout.Width) / 2;
            Centred(parent, null, "BATTLE RESULT", 14, inner, PixelStyle.Selection);
            Centred(parent, null, form.Subtitle, 40, inner, PixelStyle.Text);

            VisualElement Press(VisualElement on, string name, string text, int x, int y, int width, Action pressed)
            {
                var made = ButtonBox(on, name, x, y, width, 24, PixelStyle.ButtonFill, pressed);
                Write(made, null, text, 7, TextTop, PixelStyle.Text);
                return made;
            }

            foreach (var brigade in form.Columns)
            {
                var x = margin + 14 + brigade.Slot * column;
                Write(parent, null, brigade.Heading, x, 80, PixelStyle.MutedText);
                Write(parent, null, brigade.Name, x, 102, PixelStyle.Selection);
                Write(parent, null, "HEALTH", x + 160, 128, PixelStyle.MutedText);
                Write(parent, null, "LOSS", x + 238, 128, PixelStyle.MutedText);
                var y = 152;
                foreach (var section in brigade.Sections)
                {
                    int id = brigade.BrigadeId, index = section.Index;
                    var suffix = "-" + brigade.Slot + "-" + index;
                    Write(parent, null, section.Name, x, y + TextTop, PixelStyle.Text);
                    Write(parent, null, section.Health.ToString(), x + 190, y + TextTop, PixelStyle.Text);
                    Press(parent, ResultLessName + suffix, "-", x + 222, y, button, () => session.ChangeLoss(id, index, -1));
                    Write(parent, null, section.Loss.ToString(), x + 256, y + TextTop, PixelStyle.Text);
                    Press(parent, ResultMoreName + suffix, "+", x + 278, y, button, () => session.ChangeLoss(id, index, 1));
                    y += row;
                }
            }

            const int wide = 220, gap = 12;
            var left = (inner - (form.Outcomes.Count * (wide + gap) - gap)) / 2;
            for (var i = 0; i < form.Outcomes.Count; i++)
            {
                var index = i;
                var made = Press(parent, ResultOutcomeName + "-" + i, form.Outcomes[i], left + i * (wide + gap), height - 90, wide,
                    () => session.PickOutcome(index));
                if (form.Outcome == i) Border(made, 2, PixelStyle.Selection);
            }
            if (form.Ready) Press(parent, ResultConfirmName, "CONFIRM", (inner - wide) / 2, height - 48, wide, () => session.ConfirmResult());
        }

        /// <summary>The neutral screen asking which side is played (BIN-029); the AI takes the other.</summary>
        private static void DrawSideChoice(VisualElement root, CampaignSession session, SideChoicePanel choice, int height)
        {
            const int wide = 260, gap = 12;
            var parent = Frame(root, SideChoiceName, 0, 0, session.Size.Width, height);
            var inner = session.Size.Width - 4;
            Centred(parent, null, "FIGHT THE BATTLE", 14, inner, PixelStyle.Selection);
            Centred(parent, null, choice.Subtitle, 40, inner, PixelStyle.Text);
            Centred(parent, null, "PICK THE SIDE TO PLAY. THE AI PLAYS THE OTHER.", height / 2 - 40, inner, PixelStyle.Text);
            var left = (inner - (choice.Sides.Count * (wide + gap) - gap)) / 2;
            for (var i = 0; i < choice.Sides.Count; i++)
            {
                var index = i;
                var made = ButtonBox(parent, SideName + "-" + i, left + i * (wide + gap), height / 2, wide, 24,
                    PixelStyle.ButtonFill, () => session.PlaySide(index));
                Write(made, null, choice.Sides[i], 7, TextTop, PixelStyle.Text);
            }
        }

        /// <summary>
        /// The auto-resolve's result for both players to read (SCR-007, BIN-023), a column for each Brigade as in the
        /// result form, until Continue is pressed.
        /// </summary>
        private static void DrawSummary(VisualElement root, CampaignSession session, SummaryPanel summary, int height)
        {
            const int column = 314, row = 30, wide = 220;
            var screen = session.Size.Width;
            var parent = Frame(root, SummaryName, 0, 0, screen, height);
            var inner = screen - 4;
            var margin = (screen - ScreenLayout.Width) / 2;
            Centred(parent, null, "AUTO-RESOLVE RESULT", 14, inner, PixelStyle.MutedText);
            Centred(parent, null, summary.Subtitle, 40, inner, PixelStyle.Text);
            Centred(parent, null, summary.Outcome, 66, inner, PixelStyle.Selection);

            foreach (var brigade in summary.Columns)
            {
                var x = margin + 14 + brigade.Slot * column;
                Write(parent, null, brigade.Heading, x, 106, PixelStyle.MutedText);
                Write(parent, null, brigade.Name, x, 128, PixelStyle.Selection);
                Write(parent, null, "LOSS", x + 170, 154, PixelStyle.MutedText);
                var y = 178;
                foreach (var section in brigade.Sections)
                {
                    Write(parent, null, section.Name, x, y, PixelStyle.Text);
                    Write(parent, null, section.Loss, x + 170, y, PixelStyle.Text);
                    Write(parent, null, section.Fate, x + 206, y, PixelStyle.Selection);
                    y += row;
                }
            }

            var next = ButtonBox(parent, SummaryContinueName, (inner - wide) / 2, height - 48, wide, 24, PixelStyle.ButtonFill,
                session.DismissSummary);
            Write(next, null, "CONTINUE", 7, TextTop, PixelStyle.Text);
        }

        /// <summary>Whose view the screen has switched to, across the top of the map (SCR-008).</summary>
        private static void DrawBanner(VisualElement map, string text, Color colour, ScreenSize size)
        {
            const int width = 520, height = 36;
            var box = Frame(map, BannerName, (size.MapWidth - width) / 2, 8, width, height);
            Centred(box, null, text, 6, width - 4, colour);
        }

        /// <summary>The selection, its buttons, the hand and the log (SCR-011).</summary>
        private static void DrawSelection(VisualElement side, CampaignSession session)
        {
            var selection = Place(side, SelectionName, 14, 12, PanelContentWidth, PanelLayout.SelectionHeight);
            if (session.Panel is BrigadePanel brigade) DrawBrigade(selection, brigade);
            else if (session.Base is BasePanel baseAt) DrawBase(selection, baseAt);
            var actions = Place(side, ActionsName, 14, 240, PanelContentWidth, 24);
            // Three buttons are narrower, to fit the one row.
            var formText = session.FormButton;
            var buttons = (session.CanBombard ? 1 : 0) + (session.CanAttack ? 1 : 0) + (formText != null ? 1 : 0)
                + (session.CanResupply ? 1 : 0) + (session.CanMarch ? 1 : 0);
            var buttonWidth = buttons > 2 ? 90 : 120;
            var buttonX = 0;
            if (session.CanBombard)
            {
                var bombard = ButtonBox(actions, BombardName, buttonX, 0, buttonWidth, 24, PixelStyle.ButtonFill, session.Bombard);
                Write(bombard, null, session.Targeting ? "CANCEL" : "BOMBARD", 7, TextTop, PixelStyle.Text);
                buttonX += buttonWidth + 7;
            }
            if (session.CanAttack)
            {
                // Beside the Bombard button where there is one.
                var attack = ButtonBox(actions, AttackName, buttonX, 0, buttonWidth, 24, PixelStyle.ButtonFill,
                    session.Attack);
                Write(attack, null, session.Attacking ? "CANCEL" : "ATTACK", 7, TextTop, PixelStyle.Text);
                buttonX += buttonWidth + 7;
            }
            if (formText != null)
            {
                var open = ButtonBox(actions, FormButtonName, buttonX, 0, buttonWidth, 24, PixelStyle.ButtonFill, session.OpenForm);
                Write(open, null, formText, 7, TextTop, PixelStyle.Text);
                buttonX += buttonWidth + 7;
            }
            if (session.CanResupply)
            {
                // A Brigade has at most Bombard and March beside it, so there is room.
                var resupply = ButtonBox(actions, ResupplyName, buttonX, 0, buttonWidth, 24, PixelStyle.ButtonFill,
                    session.OpenResupply);
                Write(resupply, null, "RESUPPLY", 7, TextTop, PixelStyle.Text);
                buttonX += buttonWidth + 7;
            }
            if (session.CanMarch)
            {
                var march = ButtonBox(actions, MarchName, buttonX, 0, buttonWidth, 24, PixelStyle.ButtonFill, session.March);
                Write(march, null, session.Marching ? "CANCEL" : "MARCH", 7, TextTop, PixelStyle.Text);
            }
            DrawHandAndLog(side, session);
        }

        /// <summary>
        /// Forming a Brigade (SCR-006): pick a count and roll, then click Sections to hold them, re-roll, pick the officer
        /// and confirm. CLOSE puts the form away and leaves a roll waiting (BRG-039).
        /// </summary>
        private static void DrawForm(VisualElement side, CampaignSession session, FormPanel form)
        {
            var parent = Place(side, FormName, 14, 12, PanelContentWidth, 460);
            Write(parent, FormTitleName, form.Title, 0, 1, PixelStyle.Selection);

            void Wide(string name, int y, string text, Action pressed)
            {
                var button = ButtonBox(parent, name, 0, y, PanelContentWidth, 24, PixelStyle.ButtonFill, pressed);
                Write(button, null, text, 7, TextTop, PixelStyle.Text);
            }

            if (!form.Rolled)
            {
                Write(parent, null, "SECTIONS", 0, 29, PixelStyle.MutedText);
                for (var i = 0; i < form.Counts.Count; i++)
                {
                    var count = form.Counts[i];
                    var picked = count == form.Count;
                    var button = ButtonBox(parent, FormCountName + "-" + count, i * 48, 54, 40, 24,
                        picked ? PixelStyle.ButtonFill : PixelStyle.CardFill, () => session.PickCount(count));
                    if (picked) Border(button, 2, PixelStyle.Selection);
                    Write(button, null, count.ToString(), 13, TextTop, picked ? PixelStyle.Selection : PixelStyle.Text);
                }
                Wide(FormRollName, 96, "ROLL", () => session.Roll());
                Wide(FormCloseName, 128, "CLOSE", session.CloseForm);
                return;
            }

            for (var i = 0; i < form.Rows.Count; i++)
            {
                var index = i;
                var row = form.Rows[i];
                var box = ButtonBox(parent, FormHoldName + "-" + i, 0, 29 + i * 28, PanelContentWidth, 24,
                    row.Held ? PixelStyle.ButtonFill : PixelStyle.CardFill, () => session.ToggleHold(index));
                if (row.Held) Border(box, 2, PixelStyle.Selection);
                Write(box, null, row.Name, 6, TextTop, PixelStyle.Text);
                if (row.Held) Write(box, null, "HELD", 160, TextTop, PixelStyle.Selection);
                Write(box, null, row.SpCost + " SP", PanelContentWidth - 68, TextTop, PixelStyle.Text);
            }
            var below = 29 + form.Rows.Count * 28 + 4;
            Write(parent, FormCostName, form.CostText, 0, below, PixelStyle.Text);
            Wide(FormRerollName, below + 28, form.RerollText, () => session.Reroll());
            Wide(FormOfficerName, below + 60, form.OfficerText, session.NextOfficer);
            var next = below + 100;
            if (form.PlaceText.Length > 0)
            {
                Wide(FormPlaceName, below + 92, form.PlaceText, session.NextPlace);
                next += 32;
            }
            Wide(FormConfirmName, next, "CONFIRM", () => session.Confirm());
            Wide(FormCloseName, next + 32, "CLOSE", session.CloseForm);
        }

        /// <summary>
        /// Call In The Big Guns (SCR-006): pick where and how many, click Section types to add them and picked ones to
        /// take them out, then the officer and PLAY.
        /// </summary>
        private static void DrawBigGuns(VisualElement side, CampaignSession session, BigGunsPanel guns)
        {
            var parent = Place(side, BigGunsName, 14, 12, PanelContentWidth, session.Size.PanelHeight - 24);
            var titles = TextWrap.Lines(guns.Title, PanelContentWidth, PixelStyle.FontSize);
            Write(parent, CardPanelTitleName, string.Join("\n", titles), 0, 1, PixelStyle.Selection);
            var y = 7 + titles.Count * 22;

            Button Row(string name, string text, Color fill, Color ink, Action pressed)
            {
                var button = ButtonBox(parent, name, 0, y, PanelContentWidth, 22, fill, pressed);
                Write(button, null, text, 7, TextTop - 1, ink);
                y += 25;
                return button;
            }

            Row(GunPlaceName, guns.PlaceText, PixelStyle.ButtonFill, PixelStyle.Text, session.NextPlace);
            for (var i = 0; i < guns.Counts.Count; i++)
            {
                var count = guns.Counts[i];
                var picked = count == guns.Count;
                var button = ButtonBox(parent, GunCountName + "-" + count, i * 48, y, 40, 22,
                    picked ? PixelStyle.ButtonFill : PixelStyle.CardFill, () => session.PickCount(count));
                if (picked) Border(button, 2, PixelStyle.Selection);
                Write(button, null, count.ToString(), 13, TextTop - 1, picked ? PixelStyle.Selection : PixelStyle.Text);
            }
            y += 30;

            foreach (var section in guns.Sections)
            {
                var type = section.TypeId;
                var ink = section.Open ? PixelStyle.Text : PixelStyle.MutedText;
                var button = Row(GunSectionName + "-" + type, "+ " + section.Name,
                    section.Open ? PixelStyle.ButtonFill : PixelStyle.CardFill, ink, () => session.AddSection(type));
                Write(button, null, section.SpCost + " SP", PanelContentWidth - 68, TextTop - 1, ink);
            }

            y += 4;
            Write(parent, null, "PICKED " + guns.Picked.Count + " OF " + guns.Count, 0, y, PixelStyle.MutedText);
            y += 22;
            for (var i = 0; i < guns.Picked.Count; i++)
            {
                var index = i;
                Row(GunPickedName + "-" + i, guns.Picked[i], PixelStyle.CardFill, PixelStyle.Selection,
                    () => session.RemoveSection(index));
            }
            Write(parent, GunCostName, guns.CostText, 0, y, PixelStyle.Text);
            y += 24;
            Row(GunOfficerName, guns.OfficerText, PixelStyle.ButtonFill, PixelStyle.Text, session.NextOfficer);
            if (guns.Ready) Row(PlayName, "PLAY", PixelStyle.ButtonFill, PixelStyle.Text, () => session.PlayBigGuns());
            Row(CancelName, "CANCEL", PixelStyle.ButtonFill, PixelStyle.Text, session.CancelTargeting);
        }

        /// <summary>Playing a Card or resupplying (SCR-006): what it is, any choice or amount, then confirm or cancel.</summary>
        private static void DrawCardPanel(VisualElement side, CampaignSession session, CardPanel action)
        {
            var parent = Place(side, CardPanelName, 14, 12, PanelContentWidth, 420);
            // A long title wraps rather than leaving the panel.
            var titles = TextWrap.Lines(action.Title, PanelContentWidth, PixelStyle.FontSize);
            Write(parent, CardPanelTitleName, string.Join("\n", titles), 0, 1, PixelStyle.Selection);
            var y = 7 + titles.Count * 22;
            foreach (var line in action.Lines)
            {
                Write(parent, null, line, 0, y, PixelStyle.Text);
                y += 24;
            }
            y += 8;

            void Wide(string name, string text, Action pressed)
            {
                var button = ButtonBox(parent, name, 0, y, PanelContentWidth, 24, PixelStyle.ButtonFill, pressed);
                Write(button, null, text, 7, TextTop, PixelStyle.Text);
                y += 32;
            }

            for (var i = 0; i < action.Choices.Count; i++)
            {
                var index = i;
                Wide(CardChoiceName + "-" + i, action.Choices[i], () => session.Choose(index));
            }
            if (action.Amount is int amount)
            {
                void Step(string name, int x, string text, int by)
                {
                    var button = ButtonBox(parent, name, x, y, 44, 24, PixelStyle.ButtonFill, () => session.ChangeAmount(by));
                    Write(button, null, text, 7, TextTop, PixelStyle.Text);
                }
                Step(AmountLessName + "-10", 0, "-10", -10);
                Step(AmountLessName, 50, "-1", -1);
                Write(parent, AmountName, amount + " SP", 112, y + 1, PixelStyle.Selection);
                Step(AmountMoreName, 190, "+1", 1);
                Step(AmountMoreName + "-10", 240, "+10", 10);
                y += 40;
            }
            if (action.ConfirmText != null) Wide(PlayName, action.ConfirmText, () => session.ConfirmAction());
            Wide(CancelName, "CANCEL", session.CancelTargeting);
        }

        /// <summary>Who won and the way on, in a box over the middle of the finished map (SCR-009).</summary>
        private static void DrawGameOver(VisualElement map, string title, Color colour, ScreenSize size, Action restart)
        {
            // The inner width is the box less its 2px borders.
            const int width = 420, height = 150, inner = width - 4, button = 160;
            var box = Frame(map, GameOverName, (size.MapWidth - width) / 2, (size.PanelHeight - height) / 2,
                width, height);
            Centred(box, null, "THE GAME IS OVER", 22, inner, PixelStyle.MutedText);
            Centred(box, GameOverTitleName, title, 52, inner, colour);
            var again = ButtonBox(box, RestartName, (inner - button) / 2, 96, button, 28, PixelStyle.ButtonFill, restart);
            Centred(again, null, "RESTART", 1, button - 4, PixelStyle.Text);
        }

        private static void Centred(VisualElement parent, string name, string text, int y, int width, Color colour)
        {
            Label Across(int dx, int top, Color ink, string label)
            {
                var made = Text(label, text, dx, top, ink);
                made.style.width = width;
                made.style.unityTextAlign = TextAnchor.UpperCenter;
                parent.Add(made);
                return made;
            }

            Across(2, y + 2, Color.black, null).userData = 2;
            Across(0, y, colour, name);
        }

        /// <summary>The hand (SCR-011), whose Cards are buttons to play or discard, and the log under it (SCR-013).</summary>
        private static void DrawHandAndLog(VisualElement side, CampaignSession session)
        {
            var cards = session.Hand;
            var discard = session.MustDiscard;
            var layout = HandLayout.For(cards.Count, session.BottomBarHeight, session.Size.Height);

            Write(side, CardHeadingName, HandLayout.Heading(cards.Count, session.HandLimit, discard), 14, HandLayout.HeadingTop,
                discard ? PixelStyle.Selection : PixelStyle.MutedText);
            var hand = Place(side, HandName, 14, HandLayout.CardsTop, PanelContentWidth, cards.Count * layout.Step);
            for (var i = 0; i < cards.Count; i++)
            {
                var id = cards[i].Id;
                var box = ButtonBox(hand, CardName + "-" + i, 0, i * layout.Step, PanelContentWidth, layout.Step - 2,
                    PixelStyle.CardFill, () => session.ClickCard(id));
                box.AddToClassList(CardClass);
                var top = (layout.Step - 26) / 2 + TextTop;
                Write(box, null, cards[i].Name.ToUpperInvariant(), 6, top, PixelStyle.Text);
                Write(box, null, cards[i].CpCost + " CP", PanelContentWidth - 48, top, PixelStyle.Selection);
            }

            Write(side, null, "LOG", 14, layout.LogHeadingTop, PixelStyle.MutedText);
            var log = Place(side, LogName, 14, layout.LogTop, PanelContentWidth, layout.LogLines * HandLayout.LogLineHeight);
            var lines = session.Log(PanelContentWidth);
            for (var i = 0; i < Math.Min(lines.Count, layout.LogLines); i++)
            {
                var line = Text(null, lines[i], 0, i * HandLayout.LogLineHeight, PixelStyle.Text);
                line.style.fontSize = HandLayout.LogTextSize;
                line.AddToClassList(LogLineClass);
                log.Add(line);
            }
        }

        /// <summary>A framed box that is a real button. It takes no keyboard focus, so a key never presses it.</summary>
        private static Button ButtonBox(VisualElement parent, string name, int x, int y, int width, int height,
            Color fill, Action pressed)
        {
            var button = new Button(pressed) { name = name, focusable = false };
            var style = button.style;
            style.position = Position.Absolute;
            style.left = x;
            style.top = y;
            style.width = width;
            style.height = height;
            style.marginTop = style.marginBottom = style.marginLeft = style.marginRight = 0;
            style.paddingTop = style.paddingBottom = style.paddingLeft = style.paddingRight = 0;
            style.borderTopLeftRadius = style.borderTopRightRadius = 0;
            style.borderBottomLeftRadius = style.borderBottomRightRadius = 0;
            style.backgroundColor = fill;
            Border(button, 2, PixelStyle.Frame);
            parent.Add(button);
            return button;
        }

        /// <summary>The selected Brigade (SCR-003), its name in full (SCR-022).</summary>
        private static void DrawBrigade(VisualElement parent, BrigadePanel brigade)
        {
            Write(parent, BrigadeTitleName, brigade.Title, 0, 1, PixelStyle.Selection);
            Write(parent, SupplyLineName, brigade.SupplyLine, 0, 29, PixelStyle.Text);

            var rows = PanelLayout.For(brigade.Sections.Count);
            for (var i = 0; i < brigade.Sections.Count; i++)
            {
                var section = brigade.Sections[i];
                var top = PanelLayout.FirstRowTop + rows.Step * i;
                Write(parent, null, section.Name, 0, top, PixelStyle.Text);
                parent[parent.childCount - 1].AddToClassList(SectionNameClass);
                WriteRight(parent, section.HealthText, top, PixelStyle.MutedText).AddToClassList(SectionHealthClass);

                DrawHealth(parent, section.Health, section.MaxHealth, top + rows.BarTop, rows.BarHeight);
            }
        }

        /// <summary>The selected HQ or FOB (SCR-004), with its health where the view gives it.</summary>
        private static void DrawBase(VisualElement parent, BasePanel at)
        {
            Write(parent, BaseTitleName, at.Title, 0, 1, PixelStyle.Selection);
            Write(parent, BaseHealthName, at.HealthText, 0, 29, PixelStyle.Text);
            if (at.Health is int health && at.MaxHealth is int max) DrawHealth(parent, health, max, 57, 8);
        }

        // One segment per health point, as wide as the mockup's unless that would not fit.
        private static void DrawHealth(VisualElement parent, int health, int maxHealth, int top, int height)
        {
            var step = Math.Min(23, (PanelContentWidth + 2) / maxHealth);
            for (var point = 0; point < maxHealth; point++)
            {
                var segment = Place(parent, null, point * step, top, step - 2, height);
                var missing = point >= health;
                segment.AddToClassList(missing ? MissingSegmentClass : HealthSegmentClass);
                segment.style.backgroundColor = (Color)(missing ? PixelStyle.HealthMissing : PixelStyle.Health);
            }
        }

        /// <summary>Text ending at the right of the panel, with its drop shadow.</summary>
        private static Label WriteRight(VisualElement parent, string text, int y, Color colour)
        {
            Label Right(int x, int top, Color ink)
            {
                var label = Text(null, text, x, top, ink);
                label.style.width = PanelContentWidth;
                label.style.unityTextAlign = TextAnchor.UpperRight;
                parent.Add(label);
                return label;
            }

            Right(2, y + 2, Color.black).userData = 2;
            return Right(0, y, colour);
        }

        private const int PanelContentWidth = 284;
        private const int TextTop = -2;
        private const int EndTurnWidth = 118;
        private static Texture2D mapTexture;

        /// <summary>
        /// The painted map (SCR-018) with the flag names and Brigade labels over it. The picture is the whole map, scrolled
        /// under the map area (SCR-016).
        /// </summary>
        private static void DrawMap(VisualElement map, CampaignSession session)
        {
            var model = session.Map();
            var image = MapPainter.Paint(model, session.SelectedHex, session.MoveHexes, session.TargetHexes,
                session.BattleHexes);
            // Only one map is on screen, so the last picture is finished with.
            if (mapTexture != null) DestroyImmediate(mapTexture);
            mapTexture = ToTexture(image);
            // SCR-016: zooming stretches the picture by a whole number; text keeps its size (SCR-022).
            var zoom = session.Scroll.Zoom;
            var picture = Place(map, MapPictureName, 0, 0, image.Width * zoom, image.Height * zoom);
            picture.style.backgroundImage = new StyleBackground(mapTexture);

            foreach (var flag in model.Flags)
            {
                var (x, y) = HexLayout.Centre(flag.Column, flag.Row);
                var colour = (Color)ToColour(MapPainter.FlagColour(flag.Owner));
                var top = y + (model.Occupied(flag.Column, flag.Row) ? MapPainter.OccupiedFlagNameTop : MapPainter.FlagNameTop);
                WriteOnMap(picture, flag.Name, x * zoom, top * zoom, zoom, colour, FlagLabelClass);
            }

            foreach (var brigade in model.Brigades)
            {
                var (x, y) = HexLayout.Centre(brigade.Column, brigade.Row);
                WriteOnMap(picture, MapLabels.Fit(brigade.Name, zoom), x * zoom, (y + MapPainter.BrigadeLabelTop) * zoom, zoom,
                    brigade.Remembered ? PixelStyle.MutedText : PixelStyle.Text, BrigadeLabelClass);
            }
        }

        /// <summary>A name centred under a point of the map, with its drop shadow.</summary>
        private static void WriteOnMap(VisualElement parent, string text, int centreX, int top, int zoom, Color colour,
            string className)
        {
            var width = HexLayout.Width * zoom;
            CentredText(parent, text, centreX + 1, top + 1, width, Color.black).userData = 1;
            CentredText(parent, text, centreX, top, width, colour).AddToClassList(className);
        }

        private static Label CentredText(VisualElement parent, string text, int centreX, int top, int width, Color colour)
        {
            var label = Text(null, text, centreX - width / 2, top, colour);
            label.style.width = width;
            label.style.fontSize = MapLabels.TextSize;
            label.style.unityTextAlign = TextAnchor.UpperCenter;
            parent.Add(label);
            return label;
        }

        private static Texture2D ToTexture(PixelImage image)
        {
            var pixels = new Color32[image.Pixels.Length];
            // Texture rows count from the bottom, the picture's from the top.
            for (var y = 0; y < image.Height; y++)
                for (var x = 0; x < image.Width; x++)
                    pixels[(image.Height - 1 - y) * image.Width + x] = ToColour(image.At(x, y));
            var texture = new Texture2D(image.Width, image.Height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        private static Color32 ToColour(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 0xff);

        private static VisualElement Place(VisualElement parent, string name, int x, int y, int width, int height)
        {
            var element = new VisualElement { name = name };
            element.style.position = Position.Absolute;
            element.style.left = x;
            element.style.top = y;
            element.style.width = width;
            element.style.height = height;
            parent.Add(element);
            return element;
        }

        /// <summary>The mockup's framed box: 2px of gold, 1px of dark, then the fill.</summary>
        private static VisualElement Frame(VisualElement parent, string name, int x, int y, int width, int height)
        {
            var outer = Place(parent, name, x, y, width, height);
            outer.style.backgroundColor = (Color)PixelStyle.PanelFill;
            Border(outer, 2, PixelStyle.Frame);
            var inner = new VisualElement { pickingMode = PickingMode.Ignore };
            inner.style.position = Position.Absolute;
            inner.style.left = inner.style.top = inner.style.right = inner.style.bottom = 0;
            Border(inner, 1, PixelStyle.FrameInner);
            outer.Add(inner);
            return outer;
        }

        private static void Border(VisualElement element, int width, Color colour)
        {
            var style = element.style;
            style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = width;
            style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor = colour;
        }

        /// <summary>
        /// Text with the mockup's hard drop shadow. The shadow is a second label, because a rastered font
        /// draws no text-shadow style.
        /// </summary>
        private static void Write(VisualElement parent, string name, string text, int x, int y, Color colour)
        {
            var shadow = Text(null, text, x + 2, y + 2, Color.black);
            // How far it is dropped, which is scaled with the text and not with the boxes.
            shadow.userData = 2;
            parent.Add(shadow);
            parent.Add(Text(name, text, x, y, colour));
        }

        private static Label Text(string name, string text, int x, int y, Color colour)
        {
            var label = new Label(text) { name = name };
            var style = label.style;
            style.position = Position.Absolute;
            style.left = x;
            style.top = y;
            style.marginTop = style.marginBottom = style.marginLeft = style.marginRight = 0;
            style.paddingTop = style.paddingBottom = style.paddingLeft = style.paddingRight = 0;
            style.color = colour;
            style.whiteSpace = WhiteSpace.NoWrap;
            return label;
        }

        /// <summary>
        /// Presses and releases the left button over a hex through the Input System, so that a scripted run takes the
        /// same path as a person's click. The position is worked out as the frame is drawn, then counted from the bottom.
        /// </summary>
        private IEnumerator Click((int Column, int Row) hex)
        {
            var (x, y) = HexLayout.Centre(hex.Column, hex.Row);
            var (zx, zy) = (x * session.Scroll.Zoom, y * session.Scroll.Zoom);
            // A person would scroll to a hex out of view before clicking it.
            if (zx < session.Scroll.X || zx >= session.Scroll.X + session.Size.MapWidth
                || zy < session.Scroll.Y || zy >= session.Scroll.Y + session.Size.PanelHeight) session.Scroll.CentreOn((x, y));
            return ClickAt(zx - session.Scroll.X, ScreenLayout.PanelY + zy - session.Scroll.Y);
        }

        /// <summary>A left click at a layout point.</summary>
        private IEnumerator ClickAt(float x, float y)
        {
            clicked = new Vector2(x, y);
            var mouse = scripted ??= ScriptedMouse();
            var scale = session.Size.Scale;
            var position = new Vector2(x * scale, UnityEngine.Screen.height - y * scale);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
            yield return NextFrame();
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left));
            yield return NextFrame();
            yield return NextFrame();
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
            for (var i = 0; i < 5; i++) yield return NextFrame();
        }

        /// <summary>A left click at a point in window pixels from the bottom left.</summary>
        private static IEnumerator ClickPixels(Mouse mouse, Vector2 position, bool tap = false)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
            yield return NextFrame();
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left));
            if (!tap)
            {
                yield return NextFrame();
                yield return NextFrame();
            }
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
            for (var i = 0; i < 5; i++) yield return NextFrame();
        }

        private Mouse scripted;

        /// <summary>
        /// A mouse of the scripted run's own, with the real ones off. The real one reports where the pointer really is,
        /// for one when the app loses focus, and that would replace the scripted position in the middle of a click.
        /// </summary>
        internal static Mouse ScriptedMouse()
        {
            foreach (var real in InputSystem.devices.OfType<Mouse>().ToArray()) InputSystem.DisableDevice(real);
            var mouse = InputSystem.AddDevice<Mouse>("ScriptedMouse");
            mouse.MakeCurrent();
            return mouse;
        }

        /// <summary>
        /// One frame of a scripted click. On macOS, UI Toolkit reads no input while the app is not focused, and no
        /// setting turns that off, so a scripted run then asks its event system to read it anyway. The press still takes
        /// the usual way from the mouse to the button. These are Unity internals: a change to them fails the run at once.
        /// </summary>
        internal static IEnumerator NextFrame()
        {
            yield return null;
            if (Application.isFocused) yield break;
            try
            {
                const BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
                var utility = typeof(VisualElement).Assembly.GetType("UnityEngine.UIElements.UIElementsRuntimeUtility", true);
                var events = utility.GetProperty("defaultEventSystem", any).GetValue(null);
                var update = events.GetType().GetMethod("Update", any, null,
                    new[] { events.GetType().GetNestedType("UpdateMode", any) }, null);
                update.Invoke(events, new[] { Enum.Parse(update.GetParameters()[0].ParameterType, "Always") });
            }
            catch (Exception e)
            {
                // Thrown out of here, it would stop only the coroutines and leave the app up until the script's alarm.
                Debug.LogException(e);
                Application.Quit(1);
            }
        }

        private Vector2? clicked;

        /// <summary>What a failed scripted click needs to be explained: focus, the point and what is under it.</summary>
        private string ClickReport()
        {
            var report = "; focused=" + Application.isFocused;
            if (!(clicked is Vector2 at)) return report + ", nothing was clicked";
            var panel = GetComponent<UIDocument>().rootVisualElement.panel;
            var under = panel.Pick(at * session.Size.Scale);
            // The nearest named element says more than a bare label or border.
            var named = under;
            while (named != null && string.IsNullOrEmpty(named.name)) named = named.parent;
            return report + ", clicked layout point " + at.x + "," + at.y + ", element under it: "
                + (under == null ? "none" : under.GetType().Name + " in '" + named?.name + "'")
                + ", mouse=" + Mouse.current?.name + " enabled=" + Mouse.current?.enabled;
        }

        private IEnumerator Capture(LaunchOptions options)
        {
            Application.focusChanged += focused => Debug.Log("Focus changed: focused=" + focused + " at frame " + Time.frameCount);
            Debug.Log("Scripted run starts: focused=" + Application.isFocused + " at frame " + Time.frameCount);
            var path = options.ScreenshotPath;
            for (var i = 0; i < 10; i++) yield return null;
            foreach (var (column, row) in options.Clicks)
            {
                yield return Click((column, row));
                if (session.SelectedHex != (column, row))
                {
                    Debug.LogError("The click on hex " + column + "," + row + " selected " + session.SelectedHex + ClickReport());
                    Application.Quit(1);
                    yield break;
                }
            }
            foreach (var press in options.Presses)
            {
                // "ok:name" is a button whose command the core must accept, not merely one that does something.
                var mustAccept = press.StartsWith("ok:", StringComparison.Ordinal);
                var name = mustAccept ? press.Substring(3) : press;
                // A step that makes no click must not report an earlier one's point.
                clicked = null;
                if (name == ChargePress && session.Fighting != null)
                {
                    session.Fighting.Charge();
                    // The result and its Continue button are drawn and laid out.
                    for (var i = 0; i < 10; i++) yield return NextFrame();
                    continue;
                }
                if (name == LabelPress && session.Fighting != null)
                {
                    fight.TakeTheMouse();
                    var at = fight.FirstLabelPixels();
                    var mouse = scripted ??= ScriptedMouse();
                    if (at is (Vector2 label, string _)) yield return ClickPixels(mouse, label);
                    var wantedKey = at?.Key;
                    Debug.Log("Name click at " + at?.At + " selected=" + fight.Tactical.SelectedKey + ", expected " + wantedKey);
                    if (wantedKey == null || fight.Tactical.SelectedKey != wantedKey)
                    {
                        Debug.LogError("Clicking a Section's name selected " + fight.Tactical.SelectedKey + ", not " + wantedKey);
                        Application.Quit(1);
                        yield break;
                    }
                    continue;
                }
                // DEP-001: the same, but with clicks sent through the Input System mouse, the path a person's click takes.
                // "deploy-tap" presses and releases within one frame, as a quick click on a slow frame does.
                if ((name == ClickPlacePress || name == TapPlacePress) && session.Fighting != null)
                {
                    fight.TakeTheMouse();
                    var points = fight.PlacingPixels();
                    var placedFrom = fight.FirstSectionAt;
                    if (points is (Vector2 from, Vector2 to))
                    {
                        var mouse = scripted ??= ScriptedMouse();
                        var tap = name == TapPlacePress;
                        yield return ClickPixels(mouse, from, tap);
                        yield return ClickPixels(mouse, to, tap);
                    }
                    if (points == null || fight.FirstSectionAt.Equals(placedFrom))
                    {
                        Debug.LogError("A real click did not place the Section: " + fight.Tactical.Refusal
                            + ", window " + UnityEngine.Screen.width + "x" + UnityEngine.Screen.height + ", points " + points);
                        Application.Quit(1);
                        yield break;
                    }
                    continue;
                }
                // The deployment screen is clicked on the battlefield, not on a button.
                if (name == PlacePress && session.Fighting != null)
                {
                    if (!fight.ShowPlacing())
                    {
                        Debug.LogError("Placing a Section did not go through: " + fight.Tactical.Refusal);
                        Application.Quit(1);
                        yield break;
                    }
                    for (var i = 0; i < 5; i++) yield return NextFrame();
                    continue;
                }
                // In a battle, a press before the end must send it a command, as choosing the Officer does.
                if (session.Fighting is SkirmishSession battle && name != SkirmishScreen.ContinueName)
                {
                    var sent = battle.State.Log.Count;
                    var wanted = GetComponent<UIDocument>().rootVisualElement.Q<Button>(name);
                    if (wanted != null) yield return ClickAt(wanted.worldBound.center.x / session.Size.Scale, wanted.worldBound.center.y / session.Size.Scale);
                    if (battle.State.Log.Count > sent) continue;
                    Debug.LogError("Pressing " + name + " sent the battle no accepted command" + ClickReport());
                    Application.Quit(1);
                    yield break;
                }
                // "hex:column,row" clicks the map in among the presses, as when picking a Card's target.
                if (name.StartsWith("hex:", StringComparison.Ordinal))
                {
                    var at = name.Substring(4).Split(',');
                    var hex = (int.Parse(at[0]), int.Parse(at[1]));
                    // A miss also changes the screen, by backing out, so the hex must be a marked one.
                    var marked = false;
                    foreach (var target in session.TargetHexes) marked |= target == hex;
                    var revisionBefore = session.Revision;
                    if (marked) yield return Click(hex);
                    if (session.Revision != revisionBefore) continue;
                    Debug.LogError("Clicking " + name + " did nothing, or it is not a marked hex" + ClickReport());
                    Application.Quit(1);
                    yield break;
                }
                var button = GetComponent<UIDocument>().rootVisualElement.Q<Button>(name);
                var (before, revision) = (session, session.Revision);
                var commands = session.State.Log.Count;
                if (button != null) yield return ClickAt(button.worldBound.center.x / session.Size.Scale, button.worldBound.center.y / session.Size.Scale);
                if (session == before && session.Revision == revision)
                {
                    Debug.LogError("Pressing " + name + " did nothing" + (button == null ? ", there is no such button" : ClickReport()));
                    Application.Quit(1);
                    yield break;
                }
                if (mustAccept && session.State.Log.Count == commands)
                {
                    Debug.LogError("Pressing " + name + " sent no accepted command: " + session.BottomLine + ClickReport());
                    Application.Quit(1);
                    yield break;
                }
            }
            yield return new WaitForEndOfFrame();

            SaveAndQuit(path);
        }

        internal static void SaveAndQuit(string path)
        {
            var code = 1;
            try
            {
                var texture = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Debug.Log("Screenshot " + texture.width + "x" + texture.height + " written to " + path);
                code = 0;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            Application.Quit(code);
        }
    }
}
