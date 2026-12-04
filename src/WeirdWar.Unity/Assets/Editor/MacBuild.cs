using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace WeirdWar.Unity.Editor
{
    /// <summary>The standalone Mac build (SCR-002), also from the editor's own Build button.</summary>
    public sealed class MacBuild : IPostprocessBuildWithReport
    {
        public const string Scene = "Assets/Scenes/Campaign.unity";
        public const string Output = "Builds/WeirdWar.app";
        private const string DataSource = "Assets/WeirdWarDlls/Data";

        public int callbackOrder => 0;

        /// <summary>Unity -batchmode -quit -executeMethod WeirdWar.Unity.Editor.MacBuild.Build</summary>
        public static void Build()
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene },
                locationPathName = Output,
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.StrictMode,
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("Mac build failed: " + report.summary.result);
        }

        /// <summary>
        /// The core looks for Data/ next to its own assembly (TEC-016), and Unity only copies the DLL,
        /// so put the data beside it in the app.
        /// </summary>
        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.StandaloneOSX) return;
            var managed = Path.Combine(report.summary.outputPath, "Contents/Resources/Data/Managed");
            if (!File.Exists(Path.Combine(managed, "WeirdWar.Core.dll")))
                throw new BuildFailedException("No WeirdWar.Core.dll in " + managed);
            var target = Path.Combine(managed, "Data");
            Directory.CreateDirectory(target);
            foreach (var file in Directory.GetFiles(DataSource))
                if (!file.EndsWith(".meta"))
                    File.Copy(file, Path.Combine(target, Path.GetFileName(file)), true);
            Sign(report.summary.outputPath);
        }

        /// <summary>Adding files breaks Unity's ad-hoc signature, so sign the app again the same way.</summary>
        private static void Sign(string app)
        {
            using var codesign = Process.Start("/usr/bin/codesign",
                "--force --deep --sign - --preserve-metadata=entitlements \"" + app + "\"");
            codesign.WaitForExit();
            if (codesign.ExitCode != 0)
                throw new BuildFailedException("codesign failed with exit code " + codesign.ExitCode);
        }
    }
}
