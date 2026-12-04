using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;
using WeirdWar.Core.Simulation;
using WeirdWar.Screen;

namespace WeirdWar.Unity
{
    /// <summary>The campaign screen. It reads the game from the core and holds no rules (SCR-001, DLV-012).</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class CampaignScreen : MonoBehaviour
    {
        public const string TurnLabelName = "turn";

        private IEnumerator Start()
        {
            LaunchOptions options = null;
            GameState state = null;
            try
            {
                options = LaunchOptions.Parse(Environment.GetCommandLineArgs());
                state = Situations.Build(options.Situation);
                Show(GetComponent<UIDocument>().rootVisualElement, state);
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

        public static void Show(VisualElement root, GameState state)
        {
            root.Clear();
            root.style.flexGrow = 1;
            root.style.backgroundColor = (Color)new Color32(0x14, 0x13, 0x19, 0xff);
            var turn = new Label(TurnText.For(state)) { name = TurnLabelName };
            turn.style.color = (Color)new Color32(0xdd, 0xd5, 0xb8, 0xff);
            turn.style.fontSize = 24;
            turn.style.marginLeft = 6;
            root.Add(turn);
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
