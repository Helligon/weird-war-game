using System;

namespace WeirdWar.Screen
{
    /// <summary>The app's own command-line arguments. Others (Unity's) are ignored.</summary>
    public sealed class LaunchOptions
    {
        private LaunchOptions(string? screenshotPath, string situation, bool reveal, (int, int)? click)
        {
            Click = click;
            Reveal = reveal;
            ScreenshotPath = screenshotPath;
            Situation = situation;
        }

        /// <summary>"-screenshot path": render, save a PNG there and quit. Null for a normal start.</summary>
        public string? ScreenshotPath { get; }

        /// <summary>"-situation name": a name known to <see cref="Situations"/>.</summary>
        public string Situation { get; }

        /// <summary>"-reveal": start with the reveal key on (SCR-014), for screenshots.</summary>
        public bool Reveal { get; }

        /// <summary>"-click column,row": in a screenshot run, click that hex with the mouse first.</summary>
        public (int Column, int Row)? Click { get; }

        public static LaunchOptions Parse(string[] args)
        {
            string? screenshot = null;
            var situation = Situations.Start;
            var reveal = false;
            (int, int)? click = null;
            for (var i = 0; i < args.Length; i++)
            {
                if (args[i] == "-screenshot") screenshot = Value(args, ref i);
                else if (args[i] == "-situation") situation = Value(args, ref i);
                else if (args[i] == "-reveal") reveal = true;
                else if (args[i] == "-click") click = Hex(Value(args, ref i));
            }
            return new LaunchOptions(screenshot, situation, reveal, click);
        }

        private static (int, int) Hex(string value)
        {
            var parts = value.Split(',');
            if (parts.Length != 2 || !int.TryParse(parts[0], out var column) || !int.TryParse(parts[1], out var row))
                throw new ArgumentException("-click needs column,row: " + value);
            return (column, row);
        }

        private static string Value(string[] args, ref int i)
        {
            if (i + 1 >= args.Length || args[i + 1].StartsWith("-", StringComparison.Ordinal))
                throw new ArgumentException(args[i] + " needs a value");
            return args[++i];
        }
    }
}
