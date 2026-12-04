using System;
using System.Collections;
using System.IO;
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
        public const string EndTurnName = "end-turn";
        public const string MapName = "map";
        public const string MapPictureName = "map-picture";
        public const string FlagLabelClass = "flag-name";
        public const string BrigadeLabelClass = "brigade-name";
        public const string SidePanelName = "side-panel";
        public const string SelectionName = "selection";
        public const string ActionsName = "actions";
        public const string HandName = "hand";
        public const string BottomBarName = "bottom-bar";
        public const string BottomLineName = "bottom-line";

        public const string BrigadeTitleName = "brigade-title";
        public const string SupplyLineName = "supply";
        public const string SectionNameClass = "section-name";
        public const string SectionHealthClass = "section-health";
        public const string HealthSegmentClass = "health-segment";
        public const string MissingSegmentClass = "health-missing";

        private RenderTexture frame;
        private PanelSettings panel;
        private CampaignSession session;
        private int drawn;

        private IEnumerator Start()
        {
            LaunchOptions options = null;
            GameState state = null;
            try
            {
                options = LaunchOptions.Parse(Environment.GetCommandLineArgs());
                state = Situations.Build(options.Situation);
                DrawIntoFrame(GetComponent<UIDocument>().panelSettings);
                var started = new CampaignSession(state, options.Reveal);
                Show(GetComponent<UIDocument>().rootVisualElement, started);
                session = started;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                // A scripted run must fail loudly, not sit on an empty screen.
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "-screenshot") >= 0)
                    Application.Quit(1);
                yield break;
            }

            if (options.ScreenshotPath == null)
            {
                // Set every time: Unity remembers the last window mode, including a screenshot run's (SCR-002).
                var display = Display.main;
                UnityEngine.Screen.SetResolution(display.systemWidth, display.systemHeight, FullScreenMode.FullScreenWindow);
                Debug.Log("Campaign screen started: " + TurnText.For(state));
                yield break;
            }

            yield return Capture(options);
        }

        private void Update()
        {
            if (session == null) return;
            var redraw = session.Sync();

            var keys = Keyboard.current;
            if (keys != null)
            {
                // SCR-014: R shows the whole map, and R again the side's own view.
                if (keys.rKey.wasPressedThisFrame)
                {
                    session.ToggleReveal();
                    redraw = true;
                }
                // SCR-016
                session.Arrows(Axis(keys.leftArrowKey, keys.rightArrowKey), Axis(keys.upArrowKey, keys.downArrowKey),
                    Time.unscaledDeltaTime);
            }

            var mouse = Mouse.current;
            if (mouse != null)
            {
                var pointer = mouse.position.ReadValue();
                var (x, y) = WindowBox().FromPointer(pointer.x, pointer.y, UnityEngine.Screen.height);
                var button = mouse.leftButton;
                if (button.wasPressedThisFrame) session.PointerDown(x, y);
                if (button.isPressed) session.PointerMove(x, y);
                if (button.wasReleasedThisFrame) redraw |= session.PointerUp(x, y);
            }

            // A command sent from anywhere changes what is shown.
            redraw |= session.Revision != drawn;
            drawn = session.Revision;

            var root = GetComponent<UIDocument>().rootVisualElement;
            if (redraw) Show(root, session);
            else Scroll(root.Q(MapPictureName), session);
        }

        private static int Axis(ButtonControl back, ButtonControl forward) =>
            (forward.isPressed ? 1 : 0) - (back.isPressed ? 1 : 0);

        /// <summary>Only the picture and what is on it moves; the bars and side panel stay put (SCR-016).</summary>
        public static void Scroll(VisualElement picture, CampaignSession session)
        {
            picture.style.left = -session.Scroll.X;
            picture.style.top = -session.Scroll.Y;
        }

        /// <summary>
        /// The panel is drawn at 1280x720 into a texture, which is then scaled to the window as a whole,
        /// so everything on it keeps hard edges (SCR-017).
        /// </summary>
        private void DrawIntoFrame(PanelSettings settings)
        {
            panel = settings;
            frame = PixelStyle.CreateFrameTexture();
            panel.targetTexture = frame;
            panel.SetScreenToPanelSpaceFunction(point =>
            {
                var (x, y) = WindowBox().ToLayout(point.x, point.y);
                return new Vector2(x, y);
            });
        }

        private static Letterbox WindowBox() => ScreenLayout.Fit(UnityEngine.Screen.width, UnityEngine.Screen.height);

        private void OnGUI()
        {
            if (frame == null || Event.current.type != EventType.Repaint) return;
            var box = WindowBox();
            GL.Clear(true, true, Color.black);
            Graphics.DrawTexture(new Rect(box.X, box.Y, box.Width, box.Height), frame);
        }

        private void OnDestroy()
        {
            if (frame == null) return;
            panel.targetTexture = null;
            panel.SetScreenToPanelSpaceFunction(null);
            frame.Release();
        }

        /// <summary>The bars, the map's place and the side panel (SCR-010, SCR-011), laid out as in the mockup.</summary>
        public static void Show(VisualElement root, CampaignSession session)
        {
            var state = session.State;
            var view = state.FogOfWar.ViewFor(state, state.ActiveFaction);
            var text = TopBarText.For(view);

            root.Clear();
            root.style.width = ScreenLayout.Width;
            root.style.height = ScreenLayout.Height;
            root.style.backgroundColor = (Color)PixelStyle.Background;
            root.style.unityFontDefinition = FontDefinition.FromSDFFont(PixelStyle.Font);
            root.style.fontSize = PixelStyle.FontSize;
            root.style.color = (Color)PixelStyle.Text;

            var top = Frame(root, TopBarName, 0, 0, ScreenLayout.Width, ScreenLayout.BarHeight);
            var turnColour = view.Faction == "west" ? PixelStyle.West : PixelStyle.East;
            // Positions inside a frame are measured from inside its 2px border.
            Write(top, TurnLabelName, text.Turn, 4, TextTop, turnColour);
            Write(top, SpLabelName, text.Sp, 194, TextTop, PixelStyle.Text);
            Write(top, UpkeepLabelName, text.Upkeep, 290, TextTop, PixelStyle.Text);
            Write(top, CpLabelName, text.Cp, 446, TextTop, PixelStyle.Text);

            // Wired to its command in a later Story.
            var endTurn = Frame(root, EndTurnName, 1162, 0, ScreenLayout.Width - 1162, ScreenLayout.BarHeight);
            endTurn.style.backgroundColor = (Color)PixelStyle.ButtonFill;
            Write(endTurn, null, "END TURN", 9, TextTop, PixelStyle.Text);

            var map = Place(root, MapName, 0, ScreenLayout.PanelY, ScreenLayout.MapWidth, ScreenLayout.PanelHeight);
            map.style.overflow = Overflow.Hidden;
            DrawMap(map, session);

            // Empty places for later Stories, at the mockup's heights.
            var side = Frame(root, SidePanelName, ScreenLayout.PanelX, ScreenLayout.PanelY,
                ScreenLayout.PanelWidth, ScreenLayout.PanelHeight);
            var selection = Place(side, SelectionName, 14, 12, PanelContentWidth, PanelLayout.SelectionHeight);
            if (session.Panel is BrigadePanel brigade) DrawBrigade(selection, brigade);
            Place(side, ActionsName, 14, 240, 284, 24);
            Write(side, null, "CARDS", 14, 301, PixelStyle.MutedText);
            Place(side, HandName, 14, 332, 284, 322);

            var bottom = Frame(root, BottomBarName, 0, ScreenLayout.Height - ScreenLayout.BarHeight,
                ScreenLayout.Width, ScreenLayout.BarHeight);
            Write(bottom, BottomLineName, session.BottomLine, 4, TextTop, (Color)ToColour(MapPainter.ReachGold));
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

                // One segment per health point, as wide as the mockup's unless that would not fit.
                var step = Math.Min(23, (PanelContentWidth + 2) / section.MaxHealth);
                for (var point = 0; point < section.MaxHealth; point++)
                {
                    var segment = Place(parent, null, point * step, top + rows.BarTop, step - 2, rows.BarHeight);
                    var missing = point >= section.Health;
                    segment.AddToClassList(missing ? MissingSegmentClass : HealthSegmentClass);
                    segment.style.backgroundColor = (Color)(missing ? PixelStyle.HealthMissing : PixelStyle.Health);
                }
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

            Right(2, y + 2, Color.black);
            return Right(0, y, colour);
        }

        private const int PanelContentWidth = 284;
        private const int TextTop = -2;
        private static Texture2D mapTexture;

        /// <summary>
        /// The painted map (SCR-018) with the flag names and Brigade labels over it. The picture is the whole map, scrolled
        /// under the map area (SCR-016).
        /// </summary>
        private static void DrawMap(VisualElement map, CampaignSession session)
        {
            var model = session.Map();
            var image = MapPainter.Paint(model, session.SelectedHex, session.MoveHexes);
            // Only one map is on screen, so the last picture is finished with.
            if (mapTexture != null) DestroyImmediate(mapTexture);
            mapTexture = ToTexture(image);
            var picture = Place(map, MapPictureName, 0, 0, image.Width, image.Height);
            picture.style.backgroundImage = new StyleBackground(mapTexture);
            Scroll(picture, session);

            foreach (var flag in model.Flags)
            {
                var (x, y) = HexLayout.Centre(flag.Column, flag.Row);
                var colour = (Color)ToColour(MapPainter.FlagColour(flag.Owner));
                var top = y + (model.Occupied(flag.Column, flag.Row) ? MapPainter.OccupiedFlagNameTop : MapPainter.FlagNameTop);
                WriteOnMap(picture, flag.Name, x, top, colour, FlagLabelClass);
            }

            foreach (var brigade in model.Brigades)
            {
                var (x, y) = HexLayout.Centre(brigade.Column, brigade.Row);
                WriteOnMap(picture, brigade.Label, x, y + MapPainter.BrigadeLabelTop,
                    brigade.Remembered ? PixelStyle.MutedText : PixelStyle.Text, BrigadeLabelClass);
            }
        }

        /// <summary>A name centred under a point of the map, with its drop shadow.</summary>
        private static void WriteOnMap(VisualElement parent, string text, int centreX, int top, Color colour, string className)
        {
            CentredText(parent, text, centreX + 1, top + 1, Color.black);
            CentredText(parent, text, centreX, top, colour).AddToClassList(className);
        }

        private static Label CentredText(VisualElement parent, string text, int centreX, int top, Color colour)
        {
            var label = Text(null, text, centreX - HexLayout.Width / 2, top, colour);
            label.style.width = HexLayout.Width;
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
            parent.Add(Text(null, text, x + 2, y + 2, Color.black));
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
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var mouse = Mouse.current ?? InputSystem.AddDevice<Mouse>();
            var box = WindowBox();
            var (x, y) = HexLayout.Centre(hex.Column, hex.Row);
            var position = new Vector2(
                box.X + (x - session.Scroll.X) * box.Scale,
                UnityEngine.Screen.height - (box.Y + (ScreenLayout.PanelY + y - session.Scroll.Y) * box.Scale));
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
            for (var i = 0; i < 5; i++) yield return null;
        }

        private IEnumerator Capture(LaunchOptions options)
        {
            var path = options.ScreenshotPath;
            UnityEngine.Screen.SetResolution(ScreenLayout.Width, ScreenLayout.Height, FullScreenMode.Windowed);
            // The window changes size at the end of a frame; give it and the panel a few to settle.
            for (var i = 0; i < 10; i++) yield return null;
            foreach (var (column, row) in options.Clicks)
            {
                yield return Click((column, row));
                if (session.SelectedHex != (column, row))
                {
                    Debug.LogError("The click on hex " + column + "," + row + " selected " + session.SelectedHex);
                    Application.Quit(1);
                    yield break;
                }
            }
            yield return new WaitForEndOfFrame();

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
