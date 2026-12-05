using System;
using System.Collections.Generic;

namespace WeirdWar.Screen
{
    /// <summary>The app's own command-line arguments. Others (Unity's) are ignored.</summary>
    public sealed class LaunchOptions
    {
        private LaunchOptions(bool skirmish, bool overview, bool tactical, bool orders, bool target, bool officer, string? screenshotPath, string situation, bool reveal, bool zoom, IReadOnlyList<(int Column, int Row)> clicks,
            IReadOnlyList<string> presses, (int Width, int Height) window, bool typedResult)
        {
            TypedResult = typedResult;
            Skirmish = skirmish;
            Overview = overview;
            Tactical = tactical;
            Orders = orders;
            Target = target;
            Officer = officer;
            Presses = presses;
            Window = window;
            Clicks = clicks;
            Reveal = reveal;
            Zoom = zoom;
            ScreenshotPath = screenshotPath;
            Situation = situation;
        }

        /// <summary>"-skirmish": play the standalone battle instead of the campaign. -situation then names a battle position.</summary>
        public bool Skirmish { get; }

        /// <summary>"-overview": show the skirmish from the fixed camera over the whole map, with no controls.</summary>
        public bool Overview { get; }

        /// <summary>"-tactical": a screenshot run of the skirmish switches to the tactical view and selects a Section.</summary>
        public bool Tactical { get; }

        /// <summary>"-orders": with -tactical, the run also orders the selected Section.</summary>
        public bool Orders { get; }

        /// <summary>"-target": with -tactical, the run also targets an enemy Section and presses Protect.</summary>
        public bool Target { get; }

        /// <summary>"-officer": with -tactical, the run selects the uncontrolled Officer instead of a Section.</summary>
        public bool Officer { get; }

        /// <summary>"-screenshot path": render, save a PNG there and quit. Null for a normal start.</summary>
        public string? ScreenshotPath { get; }

        /// <summary>"-situation name": a name known to <see cref="Situations"/>.</summary>
        public string Situation { get; }

        /// <summary>"-typed-result": a fought battle's result is typed into the form, not played, for scripted runs.</summary>
        public bool TypedResult { get; }

        /// <summary>"-reveal": start with the reveal key on (SCR-014), for screenshots.</summary>
        public bool Reveal { get; }

        /// <summary>"-zoom": start zoomed in (SCR-016), for screenshots.</summary>
        public bool Zoom { get; }

        /// <summary>"-click column,row", repeatable: in a screenshot run, click those hexes with the mouse first, in order.</summary>
        public IReadOnlyList<(int Column, int Row)> Clicks { get; }

        /// <summary>"-press name", repeatable: in a screenshot run, after any clicks, press those buttons with the mouse; "hex:column,row" clicks that marked hex instead; "ok:name" also fails the run unless a command is accepted.</summary>
        public IReadOnlyList<string> Presses { get; }

        /// <summary>"-window widthxheight": a screenshot run's window, to try letterboxing. 1280x720 if not given.</summary>
        public (int Width, int Height) Window { get; }

        public static LaunchOptions Parse(string[] args)
        {
            var skirmish = false;
            var overview = false;
            var tactical = false;
            var orders = false;
            var target = false;
            var officer = false;
            string? screenshot = null;
            var situation = Situations.Start;
            var reveal = false;
            var zoom = false;
            var typedResult = false;
            var clicks = new List<(int, int)>();
            var presses = new List<string>();
            var window = (ScreenLayout.Width, ScreenLayout.Height);
            for (var i = 0; i < args.Length; i++)
            {
                if (args[i] == "-screenshot") screenshot = Value(args, ref i);
                else if (args[i] == "-skirmish") skirmish = true;
                else if (args[i] == "-overview") overview = true;
                else if (args[i] == "-tactical") tactical = true;
                else if (args[i] == "-orders") orders = true;
                else if (args[i] == "-target") target = true;
                else if (args[i] == "-officer") officer = true;
                else if (args[i] == "-situation") situation = Value(args, ref i);
                else if (args[i] == "-reveal") reveal = true;
                else if (args[i] == "-zoom") zoom = true;
                else if (args[i] == "-typed-result") typedResult = true;
                else if (args[i] == "-click") clicks.Add(Hex(Value(args, ref i)));
                else if (args[i] == "-press") presses.Add(Value(args, ref i));
                else if (args[i] == "-window") window = Size(Value(args, ref i));
            }
            return new LaunchOptions(skirmish, overview, tactical, orders, target, officer, screenshot, situation, reveal, zoom, clicks, presses, window, typedResult);
        }

        private static (int, int) Size(string value)
        {
            var parts = value.Split('x');
            if (parts.Length != 2 || !int.TryParse(parts[0], out var width) || !int.TryParse(parts[1], out var height))
                throw new ArgumentException("-window needs widthxheight: " + value);
            return (width, height);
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
