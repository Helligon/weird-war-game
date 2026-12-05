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
    /// (PCH-001), from straight above in the tactical view (CMD-001), or by a fixed camera over the whole map when asked for or when the player has no Officer (PCH-006).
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
        // Level with the Officer's head, so it shows above the Officer on screen, and thin.
        private const float AimHeight = BattleView.OfficerHeight;
        private const float AimWidth = 0.1f;

        private readonly Dictionary<string, Label> labels = new Dictionary<string, Label>();
        private readonly List<GameObject> figures = new List<GameObject>();
        private readonly Dictionary<int, Material> materials = new Dictionary<int, Material>();
        private SkirmishSession session;
        private Camera view;
        private VisualElement overlay;
        private Transform world;
        private Transform aimLine;
        private bool overviewOnly;
        private bool running;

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
            aimLine = Shape(world, AimName, "Cube.fbx");
            aimLine.GetComponent<MeshRenderer>().sharedMaterial = Material(AimLine, true, 0, 1);
            Draw();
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
            // "-tactical": the switch, the whole sweep, then a click on the first own Section. The key and the mouse
            // themselves are the EditMode tests'.
            if (options.Tactical && !ShowTactical())
            {
                Debug.LogError("The tactical view selected no Section");
                Application.Quit(1);
                yield break;
            }
            for (var i = 0; i < 5; i++) yield return null;
            yield return new WaitForEndOfFrame();
            CampaignScreen.SaveAndQuit(options.ScreenshotPath);
        }

        private bool ShowTactical()
        {
            Tactical.Update(new OfficerInput { SwitchView = true }, 0, view.aspect);
            Tactical.Update(default, Tactical.Settings.SweepSeconds, view.aspect);
            Draw();
            var section = session.State.Sides[session.OwnSide].Brigades[0].Sections[0];
            var at = view.WorldToViewportPoint(new Vector3(SkirmishSession.Metres(section.Position.X),
                BattleView.UnitHeight / 2, SkirmishSession.Metres(section.Position.Y)));
            Tactical.Update(new OfficerInput { Click = true, PointerX = at.x, PointerY = at.y }, 0, view.aspect);
            Draw();
            return Tactical.SelectedSectionId == section.Id;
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
                Tactical.Update(OfficerInputReader.Read(Keyboard.current, Mouse.current,
                    new Vector2(view.pixelWidth, view.pixelHeight)), seconds, view.aspect);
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

            var now = session.Figures;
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
                // CMD-016: the one selected Section stands out.
                var selected = wanted.Key == "section-" + Tactical.SelectedSectionId;
                label.style.backgroundColor = (Color)Colour(selected ? OfficerMark : Background);
                label.style.color = selected ? (Color)Colour(Background) : (Color)PixelStyle.Text;
                label.style.fontSize = size.TextPixels;
                // Above the heads of what it names on screen, whatever the camera and the window's shape.
                var head = wanted.Officer ? BattleView.OfficerHeight : BattleView.UnitHeight;
                var at = view.WorldToViewportPoint(new Vector3(wanted.X, head, wanted.Y) + view.transform.up * 0.8f);
                // Behind the camera, a point would otherwise show mirrored in front.
                label.style.display = at.z > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                label.style.left = Length.Percent(at.x * 100);
                label.style.top = Length.Percent((1 - at.y) * 100);
                label.style.translate = new Translate(Length.Percent(-50), Length.Percent(-100));
            }

            if (!overviewOnly && Tactical.Arrived) Unstack(shown, now);

            DrawPicker(size.TextPixels);

            if (session.Result is string result && overlay.Q(ResultName) == null)
            {
                var box = Box(overlay, ResultName, Background);
                box.text = result;
                box.style.fontSize = size.TextPixels * 3;
                box.style.left = Length.Percent(50);
                box.style.top = Length.Percent(50);
                box.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50));
            }
            overlay.Q(ResultName)?.BringToFront();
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
                var button = new Button(() => Choose(id))
                {
                    name = ChooseName + id,
                    text = choice.Name + ": " + choice.Sections,
                    focusable = false,
                };
                button.style.fontSize = textPixels;
                button.style.color = (Color)PixelStyle.Text;
                button.style.backgroundColor = (Color)Colour(Background);
                button.style.borderTopWidth = button.style.borderBottomWidth = 2;
                button.style.borderLeftWidth = button.style.borderRightWidth = 2;
                button.style.borderTopColor = button.style.borderBottomColor = (Color)Colour(Own);
                button.style.borderLeftColor = button.style.borderRightColor = (Color)Colour(Own);
                button.style.marginTop = 4;
                button.style.paddingLeft = button.style.paddingRight = 8;
                button.style.paddingTop = button.style.paddingBottom = 4;
                picker.Add(button);
            }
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
            view.orthographicSize = BattleView.CameraHalfHeight(map, view.aspect);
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

        private void Slab(string name, GroundRect rect, float bottom, float height, int colour)
        {
            var slab = Shape(world, name, "Cube.fbx");
            slab.localPosition = new Vector3(rect.X, bottom + height / 2, rect.Y);
            slab.localScale = new Vector3(rect.Width, height, rect.Depth);
            slab.GetComponent<MeshRenderer>().sharedMaterial = Material(colour);
        }

        // Built from meshes rather than CreatePrimitive, which wants the physics module for its colliders.
        private static Transform Shape(Transform parent, string name, string mesh)
        {
            var shape = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            shape.transform.SetParent(parent, false);
            shape.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>(mesh);
            return shape.transform;
        }

        // FOW-011: nothing hides a Unit or an Officer, so they are drawn after the ground and cover, over them, the
        // farthest first.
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
