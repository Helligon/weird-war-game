using System;

namespace WeirdWar.Screen
{
    /// <summary>The app's own command-line arguments. Others (Unity's) are ignored.</summary>
    public sealed class LaunchOptions
    {
        private LaunchOptions(string? screenshotPath, string situation)
        {
            ScreenshotPath = screenshotPath;
            Situation = situation;
        }

        /// <summary>"-screenshot path": render, save a PNG there and quit. Null for a normal start.</summary>
        public string? ScreenshotPath { get; }

        /// <summary>"-situation name": a name known to <see cref="Situations"/>.</summary>
        public string Situation { get; }

        public static LaunchOptions Parse(string[] args)
        {
            string? screenshot = null;
            var situation = Situations.Start;
            for (var i = 0; i < args.Length; i++)
            {
                if (args[i] == "-screenshot") screenshot = Value(args, ref i);
                else if (args[i] == "-situation") situation = Value(args, ref i);
            }
            return new LaunchOptions(screenshot, situation);
        }

        private static string Value(string[] args, ref int i)
        {
            if (i + 1 >= args.Length || args[i + 1].StartsWith("-", StringComparison.Ordinal))
                throw new ArgumentException(args[i] + " needs a value");
            return args[++i];
        }
    }
}
