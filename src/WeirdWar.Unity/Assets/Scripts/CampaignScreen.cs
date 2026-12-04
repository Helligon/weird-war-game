using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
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

        private RenderTexture frame;
        private PanelSettings panel;
        private GameState game;
        private bool reveal;

        private IEnumerator Start()
        {
            LaunchOptions options = null;
            GameState state = null;
            try
            {
                options = LaunchOptions.Parse(Environment.GetCommandLineArgs());
                state = Situations.Build(options.Situation);
                DrawIntoFrame(GetComponent<UIDocument>().panelSettings);
                reveal = options.Reveal;
                Show(GetComponent<UIDocument>().rootVisualElement, state, reveal);
                game = state;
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

            yield return Capture(options.ScreenshotPath);
        }

        private void Update()
        {
            // SCR-014: R shows the whole map, and R again the side's own view.
            if (game == null || Keyboard.current == null || !Keyboard.current.rKey.wasPressedThisFrame) return;
            reveal = !reveal;
            Show(GetComponent<UIDocument>().rootVisualElement, game, reveal);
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
        public static void Show(VisualElement root, GameState state, bool reveal = false)
        {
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
            DrawMap(map, MapModel.For(state, reveal));

            // Empty places for later Stories, at the mockup's heights.
            var side = Frame(root, SidePanelName, ScreenLayout.PanelX, ScreenLayout.PanelY,
                ScreenLayout.PanelWidth, ScreenLayout.PanelHeight);
            Place(side, SelectionName, 14, 12, 284, 224);
            Place(side, ActionsName, 14, 240, 284, 24);
            Write(side, null, "CARDS", 14, 301, PixelStyle.MutedText);
            Place(side, HandName, 14, 332, 284, 322);

            Frame(root, BottomBarName, 0, ScreenLayout.Height - ScreenLayout.BarHeight,
                ScreenLayout.Width, ScreenLayout.BarHeight);
        }

        private const int TextTop = -2;
        private static Texture2D mapTexture;

        /// <summary>
        /// The painted map (SCR-018) with the flag names and Brigade labels over it. The picture is the whole map; what does not fit
        /// is cut off until the map scrolls.
        /// </summary>
        private static void DrawMap(VisualElement map, MapModel model)
        {
            var image = MapPainter.Paint(model);
            // Only one map is on screen, so the last picture is finished with.
            if (mapTexture != null) DestroyImmediate(mapTexture);
            mapTexture = ToTexture(image);
            var picture = Place(map, MapPictureName, 0, 0, image.Width, image.Height);
            picture.style.backgroundImage = new StyleBackground(mapTexture);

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

        private static IEnumerator Capture(string path)
        {
            UnityEngine.Screen.SetResolution(ScreenLayout.Width, ScreenLayout.Height, FullScreenMode.Windowed);
            // The window changes size at the end of a frame; give it and the panel a few to settle.
            for (var i = 0; i < 10; i++) yield return null;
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
