using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using WeirdWar.Core.Battle;
using WeirdWar.Screen;

namespace WeirdWar.Unity
{
    /// <summary>
    /// The greybox battle scene: flat-shaded shapes with name labels, seen from behind the player's Officer
    /// (PCH-001), from straight above in the tactical view (CMD-001), or by a fixed camera over the whole map when asked for or before an Officer is chosen. With no Officer left, only the tactical view is shown (PCH-006).
    /// It reads the battle through <see cref="SkirmishSession"/>, passes input to <see cref="OfficerControls"/> and
    /// holds no rules (DLV-012). Battle X is world X and battle Y is
    /// world Z, in metres.
    /// </summary>
    public sealed class SkirmishScreen : MonoBehaviour
    {
        public const string GroundName = "ground";
        public const string LowCoverName = "cover-low";
        public const string TallCoverName = "cover-tall";
        public const string EdgeName = "edge";
        public const string UnitName = "unit";
        public const string OfficerName = "officer";
        public const string LabelClass = "battle-name";
        public const string ResultName = "battle-result";
        public const string AimName = "aim-line";
        public const string PickerName = "officer-picker";
        public const string OrdersName = "orders";
        public const string OrderTextName = "order-text";
        public const string RefusalName = "order-refusal";
        public const string RouteName = "route";
        public const string WaypointName = "waypoint";
        public const string TargetName = "target-line";
        public const string HelpName = "order-help";
        public const string TracerName = "shot-tracer";
        public const string HitMarkerName = "hit-marker";
        public const string ReadyName = "ready-indicator";
        public const string ReadyTextName = "ready-text";
        public const string ReadyBarName = "ready-bar";

        public const string BackdropObjectName = "backdrop";
        public const string BackdropLabelName = "backdrop-name";
        public const string ContinueName = "battle-continue";

        public const string DeployName = "deploy";
        public const string DeployTextName = "deploy-text";
        public const string DeployFinishName = "deploy-finish";
        public const string DeployRefusalName = "deploy-refusal";
        public const string ZoneName = "deployment-zone";

        public const string TimeName = "time";
        public const string TimeTextName = "time-text";
        public const string TimeButtonName = "time-toggle";

        /// <summary>An order button is this followed by the <see cref="TacticalOrder"/>.</summary>
        public const string OrderName = "order-";

        /// <summary>A picker button is this followed by the Officer's id.</summary>
        public const string ChooseName = "choose-";

        // scripts/check_screenshot.py looks for these colours.
        private const int Ground = 0x6b7a4a;
        private const int LowCover = 0xc8b27c;
        private const int TallCover = 0x55453a;
        private const int Own = 0x3c78d8;
        private const int Enemy = 0xd0453a;
        private const int OwnEdge = 0x23447a;
        private const int EnemyEdge = 0x7a2822;
        private const int OfficerMark = 0xf4e070;
        private const int Background = 0x121218;
        private const int AimLine = 0x40f0f0;
        private const int BackdropColour = 0x9a9aa8;
        private const int ZoneColour = 0x8fa8a0;
        // Level with the Officer's head, so it shows above the Officer on screen, and thin.
        private const float AimHeight = BattleView.OfficerHeight;
        private const float AimWidth = 0.1f;
        private const float RouteWidth = 0.5f;
        private const int TargetLine = 0xff1010;
        private const float WaypointSize = 2;
        // CMD-028: a thin pale line from the weapon, and a larger orange square where a shot struck.
        private const int TracerColour = 0xfff4b0;
        private const int HitColour = 0xff8a1c;
        private const float TracerWidth = 0.3f;
        // CMD-029: the ready indicator's bar, for ready, waiting for the next shot, and not ready.
        private const int ReadyColour = 0x60e060;
        private const int WaitingColour = 0xf0b030;
        private const int NotReadyColour = 0xd04040;
        private const float HitMarkerSize = 3;
        private readonly List<Transform> tracers = new List<Transform>();
        private readonly List<Transform> hitMarkers = new List<Transform>();

        private readonly Dictionary<string, Label> labels = new Dictionary<string, Label>();
        private readonly List<GameObject> figures = new List<GameObject>();
        private readonly List<Transform> lines = new List<Transform>();
        private readonly List<Transform> waypoints = new List<Transform>();
        private readonly Dictionary<int, Material> materials = new Dictionary<int, Material>();
        private SkirmishSession session;
        private Camera view;
        private VisualElement overlay;
        private Transform world;
        private Transform aimLine;
        private Transform targetLine;
        private bool overviewOnly;
        private bool running;
        // Set for a campaign battle: what Continue does once it is decided.
        private Action ended;
        private Label backdrop;
        private Transform zone;

        /// <summary>The player's controls of the battle shown.</summary>
        public OfficerControls Controls { get; private set; }

        /// <summary>The switch to and from the tactical view.</summary>
        public TacticalView Tactical { get; private set; }

        /// <summary>Builds the ground, cover and edges, then draws the battle as it stands.</summary>
        public void Show(SkirmishSession battle, Camera camera, VisualElement root, bool overview = false)
        {
            session = battle;
            overviewOnly = overview;
            Controls = new OfficerControls(battle, new ThirdPersonSettings());
            Tactical = new TacticalView(battle, Controls, new TacticalSettings());
            view = camera;
            overlay = root;
            overlay.Clear();
            overlay.pickingMode = PickingMode.Ignore;
            overlay.style.flexGrow = 1;
            // The campaign screen's own size and fill would hide the battlefield.
            overlay.style.width = overlay.style.height = StyleKeyword.Null;
            overlay.style.backgroundColor = StyleKeyword.Null;
            overlay.style.fontSize = StyleKeyword.Null;
            overlay.style.unityFontDefinition = FontDefinition.FromSDFFont(PixelStyle.Font);
            world = new GameObject("battlefield").transform;
            world.SetParent(transform, false);

            var map = session.State.Map;
            Slab(GroundName, GroundRect.Between(map.Min, map.Max), -1, 1, Ground);
            for (var side = 0; side < map.SideEdges.Count; side++)
                Slab(EdgeName, BattleView.Edge(map, map.SideEdges[side]), -1, 1.2f,
                    side == session.OwnSide ? OwnEdge : EnemyEdge);
            foreach (var cover in map.Cover)
            {
                var low = cover.Height == CoverHeight.Low;
                Slab(low ? LowCoverName : TallCoverName, GroundRect.Between(cover.Min, cover.Max), 0,
                    low ? BattleView.LowCoverHeight : BattleView.TallCoverHeight, low ? LowCover : TallCover);
            }
            // BMP-007: seen, but off the battlefield; nothing in the battle knows of it.
            backdrop = null;
            if (session.Backdrop != null)
            {
                Slab(BackdropObjectName, BattleView.Backdrop(map), -1, BattleView.BackdropHeight + 1, BackdropColour);
                backdrop = Box(overlay, BackdropLabelName, Background);
                backdrop.text = session.Backdrop;
            }
            // DEP-009: flat on the ground, under the cover; shown only while deploying.
            zone = null;
            if (Tactical.Zone is GroundRect strip) zone = Slab(ZoneName, strip, 0, 0.02f, ZoneColour);
            aimLine = Shape(world, AimName, "Cube.fbx");
            aimLine.GetComponent<MeshRenderer>().sharedMaterial = Material(AimLine, true, 0, 1);
            targetLine = Shape(world, TargetName, "Cube.fbx");
            targetLine.GetComponent<MeshRenderer>().sharedMaterial = Material(TargetLine, true, 0, 1);
            Draw();
        }

        /// <summary>
        /// A campaign battle (SCR-007): shown, and played by the clock if live. Once decided, Continue calls
        /// <paramref name="finished"/>.
        /// </summary>
        public void Fight(SkirmishSession battle, Camera camera, VisualElement root, bool live, Action finished)
        {
            ended = finished;
            Show(battle, camera, root);
            running = live;
        }

        /// <summary>Takes the battlefield away and frees the mouse. The component is then done with.</summary>
        public void Close()
        {
            session = null;
            Remove(world.gameObject);
            foreach (var material in materials.Values) Remove(material);
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
            Remove(this);
        }

        // EditMode tests cannot use Destroy.
        private static void Remove(UnityEngine.Object gone)
        {
            if (Application.isPlaying) Destroy(gone);
            else DestroyImmediate(gone);
        }

        /// <summary>The app's run: shows the battle and lets the clock go, or saves a still picture and quits.</summary>
        public IEnumerator Run(LaunchOptions options)
        {
            try
            {
                Show(SkirmishSession.Load(options.Situation), FindAnyObjectByType<Camera>(),
                    GetComponent<UIDocument>().rootVisualElement, options.Overview);
            }
            catch (Exception e)
            {
                CampaignScreen.Fail(e);
                yield break;
            }

            if (options.ScreenshotPath == null)
            {
                running = true;
                Debug.Log("Skirmish started");
                yield break;
            }

            // A still picture: the clock does not run, so the same position is drawn every time.
            for (var i = 0; i < 10; i++) yield return null;
            Draw();
            // "-press name": real mouse clicks on those buttons first. The run fails if one chooses nothing.
            if (options.Presses.Count > 0)
            {
                var mouse = CampaignScreen.ScriptedMouse();
                foreach (var press in options.Presses)
                {
                    var button = overlay.Q<Button>(press);
                    var commands = session.State.Log.Count;
                    if (button != null) yield return Click(mouse, button.worldBound.center);
                    if (session.State.Log.Count > commands) continue;
                    Debug.LogError("Pressing " + press + " sent no accepted command");
                    Application.Quit(1);
                    yield break;
                }
            }
            // "-tactical": the switch, the whole sweep, then a click on the first own Section, or
            // with "-officer" on the uncontrolled Officer. The key and the mouse
            // themselves are the EditMode tests'.
            if (options.Tactical && !ShowTactical(options.Officer))
            {
                Debug.LogError("The tactical view selected nothing");
                Application.Quit(1);
                yield break;
            }
            // "-orders": two waypoints, a real click on the Stop button, then one waypoint too many.
            if (options.Orders)
            {
                ClickGround(new Vector2(-30, -20));
                ClickGround(new Vector2(-14, 0));
                for (var i = 0; i < 5; i++) yield return null;
                var stop = overlay.Q<Button>(OrderName + TacticalOrder.Stop);
                var commands = session.State.Log.Count;
                if (stop != null) yield return Click(CampaignScreen.ScriptedMouse(), stop.worldBound.center);
                var stopped = session.State.Log.Count > commands;
                ClickGround(new Vector2(0, 10));
                if (!stopped || Tactical.Route.Count != 3 || Tactical.Refusal == null)
                {
                    Debug.LogError("The orders did not go through: " + Tactical.OrderText + " / " + Tactical.Refusal);
                    Application.Quit(1);
                    yield break;
                }
            }
            // "-target": a click on an enemy Section, then a real click on the Protect button, left waiting for its ally.
            if (options.Target)
            {
                var enemy = session.State.Sides[1 - session.OwnSide].Brigades[0].Sections[0].UnitPositions[0];
                ClickGround(new Vector2(SkirmishSession.Metres(enemy.X), SkirmishSession.Metres(enemy.Y)),
                    BattleView.UnitHeight / 2);
                for (var i = 0; i < 5; i++) yield return null;
                var protect = overlay.Q<Button>(OrderName + TacticalOrder.Protect);
                if (protect != null) yield return Click(CampaignScreen.ScriptedMouse(), protect.worldBound.center);
                if (Tactical.TargetLine == null || Tactical.Awaiting != TacticalOrder.Protect)
                {
                    Debug.LogError("The target did not go through: " + Tactical.OrderText + " / " + Tactical.Refusal);
                    Application.Quit(1);
                    yield break;
                }
            }
            for (var i = 0; i < 5; i++) yield return null;
            yield return new WaitForEndOfFrame();
            CampaignScreen.SaveAndQuit(options.ScreenshotPath);
        }

        private bool ShowTactical(bool officer)
        {
            Tactical.Update(new OfficerInput { SwitchView = true }, 0, view.aspect);
            Tactical.Update(default, Tactical.Settings.SweepSeconds, view.aspect);
            Draw();
            var brigades = session.State.Sides[session.OwnSide].Brigades;
            var section = brigades[0].Sections[0];
            var other = officer ? brigades.Select(b => b.Officer).First(o => !o.IsPlayerControlled) : null;
            var at = other?.Position ?? section.Position;
            ClickGround(new Vector2(SkirmishSession.Metres(at.X), SkirmishSession.Metres(at.Y)),
                (officer ? BattleView.OfficerHeight : BattleView.UnitHeight) / 2);
            return officer ? Tactical.SelectedOfficerId == other.Id : Tactical.SelectedSectionId == section.Id;
        }

        /// <summary>
        /// Screenshot runs only: picks the first own Section, places it elsewhere in the zone, then clicks outside the
        /// zone to be refused. True if it all went so.
        /// </summary>
        public bool ShowPlacing()
        {
            if (!(Tactical.Zone is GroundRect strip)) return false;
            var section = session.State.Sides[session.OwnSide].Brigades[0].Sections[0];
            ClickGround(new Vector2(SkirmishSession.Metres(section.Position.X), SkirmishSession.Metres(section.Position.Y)),
                BattleView.UnitHeight / 2);
            var from = section.Position;
            // Towards one end of the strip, which is its longer way.
            ClickGround(strip.Depth > strip.Width
                ? new Vector2(strip.X, strip.Y + strip.Depth * 0.4f)
                : new Vector2(strip.X + strip.Width * 0.4f, strip.Y));
            if (section.Position.Equals(from) || Tactical.Refusal != null) return false;
            var map = GroundRect.Between(session.State.Map.Min, session.State.Map.Max);
            ClickGround(new Vector2(map.X, map.Y));
            return Tactical.Refusal != null;
        }

        /// <summary>Screenshot runs only: the battle takes the real mouse, as in play, instead of standing still.</summary>
        public void TakeTheMouse() => running = true;

        /// <summary>
        /// Screenshot runs only: where on the screen, in pixels from the bottom left, the first own Section stands and a
        /// place elsewhere in the zone is, so that a real click can be sent to each (DEP-001).
        /// </summary>
        public (Vector2 From, Vector2 To)? PlacingPixels()
        {
            if (!(Tactical.Zone is GroundRect strip)) return null;
            var section = session.State.Sides[session.OwnSide].Brigades[0].Sections[0];
            Vector2 Pixels(Vector2 metres, float height)
            {
                var at = view.WorldToScreenPoint(new Vector3(metres.x, height, metres.y));
                return new Vector2(at.x, at.y);
            }
            var to = strip.Depth > strip.Width ? new Vector2(strip.X, strip.Y + strip.Depth * 0.4f)
                : new Vector2(strip.X + strip.Width * 0.4f, strip.Y);
            return (Pixels(new Vector2(SkirmishSession.Metres(section.Position.X), SkirmishSession.Metres(section.Position.Y)),
                BattleView.UnitHeight / 2), Pixels(to, 0));
        }

        /// <summary>Screenshot runs only: the centre of the first own Section's name, in window pixels from the bottom left.</summary>
        public (Vector2 At, string Key)? FirstLabelPixels()
        {
            var own = session.Labels.Where(l => l.Own && !l.Officer).Select(l => l.Key).ToList();
            if (own.Count == 0 || !labels.TryGetValue(own[0], out var box)) return null;
            var scale = UnityEngine.Screen.width / overlay.layout.width;
            var c = box.worldBound.center;
            return (new Vector2(c.x * scale, UnityEngine.Screen.height - c.y * scale), own[0]);
        }

        /// <summary>Where the first own Section is, for a check that a click moved it.</summary>
        public FixedVector2 FirstSectionAt => session.State.Sides[session.OwnSide].Brigades[0].Sections[0].Position;

        private void ClickGround(Vector2 metres, float height = 0)
        {
            var at = view.WorldToViewportPoint(new Vector3(metres.x, height, metres.y));
            Tactical.Update(new OfficerInput { Click = true, PointerX = at.x, PointerY = at.y }, 0, view.aspect);
            Draw();
        }

        private static IEnumerator Click(Mouse mouse, Vector2 at)
        {
            var position = new Vector2(at.x, UnityEngine.Screen.height - at.y);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
            yield return CampaignScreen.NextFrame();
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left));
            yield return CampaignScreen.NextFrame();
            yield return CampaignScreen.NextFrame();
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
            for (var i = 0; i < 5; i++) yield return CampaignScreen.NextFrame();
        }

        /// <summary>The picker's button for this Officer was pressed (PCH-002).</summary>
        public void Choose(int officerId)
        {
            if (!session.Choose(officerId)) return;
            Controls.Follow();
            Draw();
        }

        private void Update()
        {
            if (session == null) return;
            if (running) Play(Time.unscaledDeltaTime);
            Draw();
            if (!running) return;
            var held = !overviewOnly && !Tactical.Active && Controls.Captured && Controls.Officer != null && session.Result == null;
            UnityEngine.Cursor.lockState = held ? CursorLockMode.Locked : CursorLockMode.None;
            UnityEngine.Cursor.visible = !held;
        }

        /// <summary>One frame of play: the input as it now is, then the time passed.</summary>
        public void Play(double seconds)
        {
            // VIC-001: once there is a result the battle stops.
            if (session.Result != null) return;
            // From the overview there are no controls.
            if (!overviewOnly)
            {
                var input = OfficerInputReader.Read(Keyboard.current, Mouse.current,
                    new Vector2(view.pixelWidth, view.pixelHeight));
                // A click on the order or time buttons is theirs, not one on the ground behind them.
                var at = new Vector2((float)input.PointerX * overlay.layout.width,
                    (1 - (float)input.PointerY) * overlay.layout.height);
                var deployClick = input.Click && Tactical.Deploying;
                var swallowedBy = new[] { DeployName, OrdersName, TimeName }
                    .FirstOrDefault(n => overlay.Q(n) is VisualElement panel && panel.worldBound.Contains(at));
                if (swallowedBy != null)
                {
                    input.Click = false;
                    // DEP-001: a click eaten by a panel must not be silent in the log.
                    if (deployClick)
                        Debug.Log("Deploy click swallowed by " + swallowedBy + ": pointer " + at + " in overlay "
                            + overlay.layout.width + "x" + overlay.layout.height + ", panel " + overlay.Q(swallowedBy).worldBound);
                    deployClick = false;
                }
                Tactical.Update(input, seconds, view.aspect);
                // DEP-001: a click that places nothing is silent, so each one is logged for a bug report.
                if (deployClick)
                    Debug.Log("Deploy click: pointer " + input.PointerX.ToString("0.000") + "," + input.PointerY.ToString("0.000")
                        + " of view " + view.pixelWidth + "x" + view.pixelHeight + ", window " + UnityEngine.Screen.width + "x"
                        + UnityEngine.Screen.height + ", overlay " + overlay.layout.width + "x" + overlay.layout.height
                        + ", selected " + Tactical.SelectedKey + ", refusal " + Tactical.Refusal);
            }
            session.Elapse(seconds);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) Controls?.Release();
        }

        /// <summary>Puts the Units, Officers, labels and any result where the battle now has them.</summary>
        public void Draw()
        {
            var size = ScreenLayout.Fit(UnityEngine.Screen.width, UnityEngine.Screen.height);
            PlaceCamera();

            // PCH-015: from behind the Officer, tall cover hides enemies, asked afresh every frame as the camera moves. The
            // tactical view, open or sweeping, and the overview show everything.
            (float, float)? eye = overviewOnly || Tactical.Active || session.Result != null || Controls.Officer == null ? null
                : (view.transform.position.x, view.transform.position.z);
            bool Seen(float x, float y, bool own) => FigureSight.Shown(session.State.Map, eye, x, y, own);

            var now = session.Figures.Where(f => Seen(f.X, f.Y, f.Own)).ToList();
            var used = 0;
            foreach (var figure in now)
            {
                if (used == figures.Count) figures.Add(Figure());
                Dress(figures[used++], figure);
            }
            for (var i = 0; i < figures.Count; i++) figures[i].SetActive(i < used);

            var shown = session.Labels;
            foreach (var gone in labels.Keys.Except(shown.Select(l => l.Key)).ToList())
            {
                labels[gone].RemoveFromHierarchy();
                labels.Remove(gone);
            }
            foreach (var wanted in shown)
            {
                if (!labels.TryGetValue(wanted.Key, out var label))
                    labels[wanted.Key] = label = Box(overlay, wanted.Key, wanted.Own ? Own : Enemy);
                label.AddToClassList(LabelClass);
                label.text = wanted.Text;
                // CMD-016, CMD-018: the one selected Section or Officer stands out.
                var selected = wanted.Key == Tactical.SelectedKey;
                label.style.backgroundColor = (Color)Colour(selected ? OfficerMark : Background);
                label.style.color = selected ? (Color)Colour(Background) : (Color)PixelStyle.Text;
                label.style.fontSize = size.TextPixels;
                // Above the heads of what it names on screen, whatever the camera and the window's shape.
                var head = wanted.Officer ? BattleView.OfficerHeight : BattleView.UnitHeight;
                var at = view.WorldToViewportPoint(new Vector3(wanted.X, head, wanted.Y) + view.transform.up * 0.8f);
                // Behind the camera, a point would otherwise show mirrored in front.
                label.style.display = at.z > 0 && Seen(wanted.X, wanted.Y, wanted.Own) ? DisplayStyle.Flex : DisplayStyle.None;
                label.style.left = Length.Percent(at.x * 100);
                label.style.top = Length.Percent((1 - at.y) * 100);
                label.style.translate = new Translate(Length.Percent(-50), Length.Percent(-100));
            }

            if (!overviewOnly && Tactical.Arrived) Unstack(shown.Where(l => labels[l.Key].style.display != DisplayStyle.None).ToList(), now);

            if (backdrop != null)
            {
                var at = BattleView.Backdrop(session.State.Map);
                var point = view.WorldToViewportPoint(new Vector3(at.X, BattleView.BackdropHeight, at.Y));
                backdrop.style.display = point.z > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                backdrop.style.fontSize = size.TextPixels;
                backdrop.style.left = Length.Percent(point.x * 100);
                backdrop.style.top = Length.Percent((1 - point.y) * 100);
                backdrop.style.translate = new Translate(Length.Percent(-50), Length.Percent(-100));
            }

            if (zone != null) zone.gameObject.SetActive(Tactical.Deploying);
            DrawDeployment(size.TextPixels);
            DrawPicker(size.TextPixels);
            DrawOrders(size.TextPixels);
            DrawTime(size.TextPixels);
            DrawReady(size.TextPixels);
            DrawRoute();
            DrawTarget();
            DrawShots();

            if (session.Result is string result && overlay.Q(ResultName) == null)
            {
                var box = Box(overlay, ResultName, Background);
                box.text = result;
                box.style.fontSize = size.TextPixels * 3;
                box.style.left = Length.Percent(50);
                box.style.top = Length.Percent(50);
                box.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50));
                if (ended != null)
                {
                    var next = PickButton(ContinueName, "CONTINUE", () => ended());
                    next.style.position = Position.Absolute;
                    next.style.fontSize = size.TextPixels;
                    next.style.left = Length.Percent(50);
                    next.style.top = Length.Percent(60);
                    next.style.translate = new Translate(Length.Percent(-50), 0);
                    overlay.Add(next);
                }
            }
            overlay.Q(ResultName)?.BringToFront();
            overlay.Q(ContinueName)?.BringToFront();
        }

        // CMD-017: from straight above, labels are moved off the Units and each other. Their sizes are known once they
        // have been laid out, so this settles on the frame after they first show.
        private void Unstack(IReadOnlyList<SkirmishLabel> shown, IReadOnlyList<SkirmishFigure> units)
        {
            var (width, height) = (overlay.layout.width, overlay.layout.height);
            var boxes = shown.Select(l => labels[l.Key]).ToList();
            if (!(width > 0) || boxes.Any(l => !(l.layout.width > 0))) return;
            var wanted = boxes.Select(l =>
            {
                var x = l.style.left.value.value / 100 * width;
                var foot = l.style.top.value.value / 100 * height;
                return new ScreenBox(x - l.layout.width / 2, foot - l.layout.height, l.layout.width, l.layout.height);
            }).ToList();
            var taken = units.Select(u =>
            {
                var top = new Vector3(u.X, u.Officer ? BattleView.OfficerHeight : BattleView.UnitHeight, u.Y);
                var at = view.WorldToViewportPoint(top);
                // An Officer's marker is wider than a Unit.
                var half = session.UnitRadius * (u.Officer ? 1.25f : 1);
                var across = (view.WorldToViewportPoint(top + view.transform.right * half).x - at.x) * width;
                return new ScreenBox(at.x * width - across, (1 - at.y) * height - across, 2 * across, 2 * across);
            }).ToList();
            var placed = BattleView.Unstack(wanted, taken, height / 2);
            for (var i = 0; i < boxes.Count; i++) boxes[i].style.top = Length.Percent((placed[i].Y + placed[i].Height) / height * 100);
        }

        // PCH-002: while an Officer is to be chosen, a button for each along the foot of the view, clear of the map's
        // middle.
        private void DrawPicker(int textPixels)
        {
            var choices = session.Choices;
            var picker = overlay.Q(PickerName);
            if (choices.Count == 0)
            {
                picker?.RemoveFromHierarchy();
                return;
            }
            if (picker != null) return;
            picker = new VisualElement { name = PickerName, pickingMode = PickingMode.Ignore };
            picker.style.position = Position.Absolute;
            picker.style.left = picker.style.right = 0;
            picker.style.bottom = Length.Percent(3);
            picker.style.alignItems = Align.Center;
            overlay.Add(picker);
            var title = Box(picker, "picker-title", Background);
            title.style.position = Position.Relative;
            title.text = "CHOOSE YOUR OFFICER";
            title.style.fontSize = textPixels;
            foreach (var choice in choices)
            {
                var id = choice.OfficerId;
                var button = PickButton(ChooseName + id, choice.Name + ": " + choice.Sections, () => Choose(id));
                button.style.fontSize = textPixels;
                picker.Add(button);
            }
        }

        // DEP-001: what to do, why the last placing was refused and the button that finishes, at the left, clear of
        // the map.
        private void DrawDeployment(int textPixels)
        {
            var panel = overlay.Q(DeployName);
            if (overviewOnly || !Tactical.Deploying)
            {
                panel?.RemoveFromHierarchy();
                return;
            }
            if (panel == null)
            {
                panel = new VisualElement { name = DeployName, pickingMode = PickingMode.Ignore };
                panel.style.position = Position.Absolute;
                panel.style.left = Length.Percent(1);
                panel.style.top = Length.Percent(35);
                panel.style.width = Length.Percent(24);
                panel.style.alignItems = Align.FlexStart;
                overlay.Add(panel);
                Line(panel, DeployTextName);
                panel.Add(PickButton(DeployFinishName, "FINISH DEPLOYING", () =>
                {
                    Tactical.FinishDeploying();
                    Draw();
                }));
                Line(panel, DeployRefusalName);
            }
            panel.Query<TextElement>().ForEach(t => t.style.fontSize = textPixels);
            // DEP-001: the way out of deploying stands out from the panel text.
            var finish = panel.Q<Button>(DeployFinishName);
            finish.style.fontSize = textPixels * 3 / 2;
            finish.style.color = (Color)Colour(Background);
            finish.style.backgroundColor = (Color)Colour(OfficerMark);
            finish.style.paddingTop = finish.style.paddingBottom = 10;
            finish.style.paddingLeft = finish.style.paddingRight = 16;
            var selected = session.Labels.Where(l => l.Key == Tactical.SelectedKey).Select(l => l.Text).FirstOrDefault();
            panel.Q<Label>(DeployTextName).text = "DEPLOY: the battle waits, nothing moves yet\n" + (selected == null
                ? "Click a Section of yours"
                : selected + "\nClick in the zone: place\nRight click: deselect")
                + "\nPress FINISH DEPLOYING to start the battle";
            var refusal = panel.Q<Label>(DeployRefusalName);
            refusal.text = Tactical.Refusal ?? "";
            refusal.style.display = Tactical.Refusal == null ? DisplayStyle.None : DisplayStyle.Flex;
        }

        // CMD-013: the selection's current order, the orders it may be given and why the last was refused.
        private void DrawOrders(int textPixels)
        {
            var panel = overlay.Q(OrdersName);
            if (overviewOnly || !Tactical.Arrived || Tactical.Deploying || Tactical.SelectedKey == null)
            {
                panel?.RemoveFromHierarchy();
                return;
            }
            if (panel == null)
            {
                // At the left, clear of the map, which stands upright in the middle.
                panel = new VisualElement { name = OrdersName, pickingMode = PickingMode.Ignore };
                panel.style.position = Position.Absolute;
                panel.style.left = Length.Percent(1);
                panel.style.top = Length.Percent(35);
                panel.style.width = Length.Percent(24);
                panel.style.alignItems = Align.FlexStart;
                overlay.Add(panel);
                Line(panel, OrderTextName);
                foreach (TacticalOrder order in Enum.GetValues(typeof(TacticalOrder)))
                {
                    var wanted = order;
                    panel.Add(PickButton(OrderName + order, order == TacticalOrder.Stop ? "Stop (X)"
                        : order == TacticalOrder.ClearWaypoints ? "Clear waypoints (C)"
                        : order == TacticalOrder.FallBack ? "Fall back (F)"
                        : order == TacticalOrder.TargetGround ? "Target ground (G)" : "Protect (P)",
                        () =>
                        {
                            Tactical.Give(wanted);
                            Draw();
                        }));
                }
                Line(panel, HelpName);
                Line(panel, RefusalName);
            }
            panel.Query<TextElement>().ForEach(t => t.style.fontSize = textPixels);
            // Only what the selection is offered.
            foreach (TacticalOrder order in Enum.GetValues(typeof(TacticalOrder)))
                panel.Q(OrderName + order).style.display =
                    Tactical.Offered.Contains(order) ? DisplayStyle.Flex : DisplayStyle.None;
            panel.Q<Label>(OrderTextName).text = session.Labels
                .First(l => l.Key == Tactical.SelectedKey).Text + "\n" + Tactical.OrderText;
            panel.Q<Label>(HelpName).text =
                Tactical.Awaiting == TacticalOrder.TargetGround ? "Click the ground to target\nRight click: cancel"
                : Tactical.Awaiting == TacticalOrder.Protect ? "Click an ally to protect\nRight click: cancel"
                : "Click the ground: move\nClick an enemy: target\nHold Shift: sprint\nRight click: deselect";
            var refusal = panel.Q<Label>(RefusalName);
            refusal.text = Tactical.Refusal ?? "";
            refusal.style.display = Tactical.Refusal == null ? DisplayStyle.None : DisplayStyle.Flex;
        }

        // CMD-029: in third person only, whether the Officer's weapon is ready, or waiting for its next shot, at the foot.
        private void DrawReady(int textPixels)
        {
            var panel = overlay.Q(ReadyName);
            var officer = overviewOnly || Tactical.Active || session.Result != null ? null : Controls.Officer;
            if (officer == null)
            {
                panel?.RemoveFromHierarchy();
                return;
            }
            if (panel == null)
            {
                panel = new VisualElement { name = ReadyName, pickingMode = PickingMode.Ignore };
                panel.style.position = Position.Absolute;
                panel.style.left = Length.Percent(50);
                panel.style.bottom = Length.Percent(3);
                panel.style.width = Length.Percent(14);
                panel.style.translate = new Translate(Length.Percent(-50), 0);
                panel.style.backgroundColor = (Color)Colour(Background);
                var text = Box(panel, ReadyTextName, Background);
                text.style.position = Position.Relative;
                text.style.unityTextAlign = TextAnchor.MiddleCenter;
                var track = new VisualElement { pickingMode = PickingMode.Ignore };
                track.style.height = Mathf.Max(6, textPixels);
                var bar = new VisualElement { name = ReadyBarName, pickingMode = PickingMode.Ignore };
                bar.style.height = Length.Percent(100);
                track.Add(bar);
                panel.Add(track);
                overlay.Add(panel);
            }
            var ready = ReadyIndicator.Of(session.State, officer);
            var label = panel.Q<Label>(ReadyTextName);
            label.text = ready.Text;
            label.style.fontSize = textPixels;
            var fill = panel.Q(ReadyBarName);
            fill.style.width = Length.Percent(ready.State == WeaponState.NotReady ? 100 : ready.Charged * 100);
            fill.style.backgroundColor = (Color)Colour(ready.State == WeaponState.Ready ? ReadyColour
                : ready.State == WeaponState.Waiting ? WaitingColour : NotReadyColour);
        }

        // CMD-002: whether time is running, and the button for it, at the right and clear of the map.
        private void DrawTime(int textPixels)
        {
            var panel = overlay.Q(TimeName);
            if (overviewOnly || !Tactical.Arrived || Tactical.Deploying || session.Result != null)
            {
                panel?.RemoveFromHierarchy();
                return;
            }
            if (panel == null)
            {
                panel = new VisualElement { name = TimeName, pickingMode = PickingMode.Ignore };
                panel.style.position = Position.Absolute;
                panel.style.right = Length.Percent(1);
                panel.style.top = Length.Percent(35);
                panel.style.alignItems = Align.FlexEnd;
                overlay.Add(panel);
                Line(panel, TimeTextName);
                panel.Add(PickButton(TimeButtonName, "", () =>
                {
                    Tactical.ToggleTime();
                    Draw();
                }));
            }
            panel.Query<TextElement>().ForEach(t => t.style.fontSize = textPixels);
            var text = panel.Q<Label>(TimeTextName);
            text.text = Tactical.TimeRunning ? "TIME RUNNING" : "PAUSED";
            text.style.backgroundColor = (Color)Colour(Tactical.TimeRunning ? OfficerMark : Background);
            text.style.color = Tactical.TimeRunning ? (Color)Colour(Background) : (Color)PixelStyle.Text;
            panel.Q<Button>(TimeButtonName).text = Tactical.TimeRunning ? "Pause (Space)" : "Resume (Space)";
        }

        private static Label Line(VisualElement parent, string name)
        {
            var line = Box(parent, name, Background);
            line.style.position = Position.Relative;
            line.style.whiteSpace = WhiteSpace.Normal;
            line.style.marginTop = 4;
            return line;
        }

        // The way from the selection through its queued waypoints, drawn over everything.
        private void DrawRoute()
        {
            var route = overviewOnly ? Array.Empty<(float X, float Y)>() : Tactical.Route;
            var shown = Math.Max(0, route.Count - 1);
            while (lines.Count < shown)
            {
                lines.Add(Mark(RouteName));
                waypoints.Add(Mark(WaypointName));
            }
            for (var i = 0; i < lines.Count; i++)
            {
                lines[i].gameObject.SetActive(i < shown);
                waypoints[i].gameObject.SetActive(i < shown);
                if (i >= shown) continue;
                var from = new Vector3(route[i].X, 0.1f, route[i].Y);
                var to = new Vector3(route[i + 1].X, 0.1f, route[i + 1].Y);
                waypoints[i].localPosition = to;
                waypoints[i].localScale = new Vector3(WaypointSize, 0.1f, WaypointSize);
                Stretch(lines[i], from, to);
            }
        }

        // CMD-026, CMD-018: from the selected Section or Officer to the Section it targets, wherever both now are.
        private void DrawTarget()
        {
            var line = overviewOnly ? null : Tactical.TargetLine;
            targetLine.gameObject.SetActive(line != null);
            if (!(line is var (start, end))) return;
            Stretch(targetLine, new Vector3(start.X, 0.1f, start.Y), new Vector3(end.X, 0.1f, end.Y));
        }

        // CMD-028: a tracer from each shooter's weapon along its shot, and a marker where one struck. What is shown, and
        // for how long, is ShotTracers'; the tactical view shows them too, as they are in the world.
        private void DrawShots()
        {
            session.Tracers.Observe(session.State);
            var shots = session.Tracers.Shown(session.State);
            var lines = shots.Where(t => t.LineShown).ToList();
            var marks = shots.Where(t => t.MarkerShown).ToList();
            Show(tracers, lines.Count, TracerName, TracerColour, 1);
            Show(hitMarkers, marks.Count, HitMarkerName, HitColour, 2);
            for (var i = 0; i < lines.Count; i++)
            {
                var height = (lines[i].OfficerShot ? BattleView.OfficerHeight : BattleView.UnitHeight) * 0.7f;
                var from = new Vector3(lines[i].FromX, height, lines[i].FromY);
                var to = new Vector3(lines[i].ToX, height, lines[i].ToY);
                tracers[i].localPosition = (from + to) / 2;
                if (to != from) tracers[i].localRotation = Quaternion.LookRotation(to - from);
                tracers[i].localScale = new Vector3(TracerWidth, TracerWidth, Vector3.Distance(from, to));
            }
            for (var i = 0; i < marks.Count; i++)
            {
                hitMarkers[i].localPosition = new Vector3(marks[i].ToX, BattleView.UnitHeight * 0.7f, marks[i].ToY);
                hitMarkers[i].localScale = Vector3.one * HitMarkerSize;
            }
        }

        private void Show(List<Transform> pool, int count, string name, int colour, int over)
        {
            while (pool.Count < count)
            {
                var mark = Shape(world, name, "Cube.fbx");
                mark.GetComponent<MeshRenderer>().sharedMaterial = Material(colour, true, 0, over);
                pool.Add(mark);
            }
            for (var i = 0; i < pool.Count; i++) pool[i].gameObject.SetActive(i < count);
        }

        private static void Stretch(Transform line, Vector3 from, Vector3 to)
        {
            line.localPosition = (from + to) / 2;
            if (to != from) line.localRotation = Quaternion.LookRotation(to - from);
            line.localScale = new Vector3(RouteWidth, 0.1f, Vector3.Distance(from, to));
        }

        private Transform Mark(string name)
        {
            var mark = Shape(world, name, "Cube.fbx");
            mark.GetComponent<MeshRenderer>().sharedMaterial = Material(AimLine, true, 0, 1);
            return mark;
        }

        private static Button PickButton(string name, string text, Action pressed)
        {
            var button = new Button(pressed) { name = name, text = text, focusable = false };
            button.style.color = (Color)PixelStyle.Text;
            button.style.backgroundColor = (Color)Colour(Background);
            button.style.borderTopWidth = button.style.borderBottomWidth = 2;
            button.style.borderLeftWidth = button.style.borderRightWidth = 2;
            button.style.borderTopColor = button.style.borderBottomColor = (Color)Colour(Own);
            button.style.borderLeftColor = button.style.borderRightColor = (Color)Colour(Own);
            button.style.marginTop = 4;
            button.style.paddingLeft = button.style.paddingRight = 8;
            button.style.paddingTop = button.style.paddingBottom = 4;
            return button;
        }

        // Behind the Officer with the aim line ahead of it, or the fixed overview.
        private void PlaceCamera()
        {
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = Colour(Background);
            var pose = overviewOnly ? null : Tactical.Camera(view.aspect);
            var aiming = pose != null && !Tactical.Active;
            aimLine.gameObject.SetActive(aiming);
            if (pose is ViewPose at)
            {
                view.orthographic = false;
                view.fieldOfView = Controls.Settings.FieldOfView;
                view.transform.position = new Vector3(at.X, at.Height, at.Y);
                // Unity's yaw is clockwise from north.
                view.transform.rotation = Quaternion.Euler(at.Pitch, 90 - at.Yaw, 0);
                if (!aiming) return;

                var officer = Controls.Officer.Position;
                var along = Quaternion.Euler(0, 90 - at.Yaw, 0) * Vector3.forward;
                var (from, to) = (Controls.Settings.AimLineStart, Controls.Settings.AimLineEnd);
                aimLine.localPosition = new Vector3(SkirmishSession.Metres(officer.X), AimHeight,
                    SkirmishSession.Metres(officer.Y)) + along * ((from + to) / 2);
                aimLine.localRotation = Quaternion.LookRotation(along);
                aimLine.localScale = new Vector3(AimWidth, AimWidth, to - from);
                return;
            }
            var map = session.State.Map;
            var middle = GroundRect.Between(map.Min, map.Max);
            view.orthographic = true;
            view.orthographicSize = BattleView.CameraHalfHeight(map, view.aspect, session.Backdrop != null);
            view.transform.rotation = Quaternion.Euler(BattleView.CameraPitch, 0, 0);
            view.transform.position = new Vector3(middle.X, 0, middle.Y) - view.transform.forward * 200;
        }

        private GameObject Figure()
        {
            var figure = new GameObject();
            figure.transform.SetParent(world, false);
            Shape(figure.transform, "body", "Capsule.fbx");
            Shape(figure.transform, "mark", "Cube.fbx");
            return figure;
        }

        // A capsule per Unit; an Officer's is taller, with a marker on top.
        private void Dress(GameObject figure, SkirmishFigure shown)
        {
            figure.name = shown.Officer ? OfficerName : UnitName;
            figure.transform.localPosition = new Vector3(shown.X, 0, shown.Y);
            var height = shown.Officer ? BattleView.OfficerHeight : BattleView.UnitHeight;
            // P-CMD-12 is the size a shot can hit, and the size drawn. The built-in Capsule.fbx is 2 across and 4 high.
            var across = session.UnitRadius * 2;
            var body = figure.transform.GetChild(0);
            body.localPosition = new Vector3(0, height / 2, 0);
            body.localScale = new Vector3(across / 2, height / 4, across / 2);
            body.GetComponent<MeshRenderer>().sharedMaterial = Material(shown.Own ? Own : Enemy, true);
            var mark = figure.transform.GetChild(1);
            mark.gameObject.SetActive(shown.Officer);
            mark.localPosition = new Vector3(0, height + across / 2, 0);
            mark.localScale = Vector3.one * across * 1.25f;
            mark.GetComponent<MeshRenderer>().sharedMaterial = Material(OfficerMark, true, 0);
        }

        private Transform Slab(string name, GroundRect rect, float bottom, float height, int colour)
        {
            var slab = Shape(world, name, "Cube.fbx");
            slab.localPosition = new Vector3(rect.X, bottom + height / 2, rect.Y);
            slab.localScale = new Vector3(rect.Width, height, rect.Depth);
            slab.GetComponent<MeshRenderer>().sharedMaterial = Material(colour);
            return slab;
        }

        // Built from meshes rather than CreatePrimitive, which wants the physics module for its colliders.
        private static Transform Shape(Transform parent, string name, string mesh)
        {
            var shape = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            shape.transform.SetParent(parent, false);
            shape.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>(mesh);
            return shape.transform;
        }

        // FOW-011: no fog of war. Figures are drawn after the ground and cover, over them, the farthest first; tall cover
        // hides an enemy by it not being drawn at all (PCH-015, FigureSight).
        // The Officer's marker and the aim line are not shaded, so they read from any side.
        private Material Material(int colour, bool onTop = false, float shade = 1, int over = 0)
        {
            if (materials.TryGetValue(colour, out var material)) return material;
            material = new Material(Resources.Load<Shader>("Shaders/Greybox")) { color = Colour(colour) };
            material.SetFloat("_Shade", shade);
            if (onTop)
            {
                material.SetFloat("_ZTest", (float)CompareFunction.Always);
                material.renderQueue = (int)RenderQueue.Transparent + over;
            }
            return materials[colour] = material;
        }

        private static Label Box(VisualElement parent, string name, int colour)
        {
            var label = new Label { name = name, pickingMode = PickingMode.Ignore };
            label.style.position = Position.Absolute;
            label.style.color = (Color)PixelStyle.Text;
            label.style.backgroundColor = (Color)Colour(Background);
            label.style.borderBottomWidth = 2;
            label.style.borderBottomColor = (Color)Colour(colour);
            label.style.paddingLeft = label.style.paddingRight = 3;
            label.style.paddingTop = label.style.paddingBottom = 0;
            label.style.marginLeft = label.style.marginRight = 0;
            label.style.marginTop = label.style.marginBottom = 0;
            label.style.whiteSpace = WhiteSpace.NoWrap;
            parent.Add(label);
            return label;
        }

        private static Color32 Colour(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 0xff);
    }
}
