using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Hordebreak.EditorTools
{
    /// <summary>
    /// The web build: Tools > Hordebreak > Build Web, or headless with
    /// <c>-executeMethod Hordebreak.EditorTools.WebBuild.BuildFromCommandLine</c>. Applies the web player settings
    /// (the Hordebreak page template in Assets/WebGLTemplates; gzip with a decompression fallback, so any static host
    /// or a local test server can serve it; data caching on; memory grows as needed), switches the active platform to Web and builds every scene in the build list to
    /// <c>Builds/Web</c>. Design: GDD "Platform" (web first, 0.0.5).
    /// </summary>
    public static class WebBuild
    {
        public const string OutputPath = "Builds/Web";
        /// <summary>The player version written into PlayerSettings.bundleVersion on every web build.</summary>
        public const string Version = "0.1.0";
        private const string Template = "PROJECT:Hordebreak";
        private const string MenuPath = "Tools/Hordebreak/Build Web";

        [MenuItem(MenuPath, priority = 40)]
        private static void BuildFromMenu()
        {
            BuildReport report = Build();
            if (report != null && report.summary.result == BuildResult.Succeeded) EditorUtility.RevealInFinder(OutputPath);
        }

        /// <summary>Batch-mode entry point: exits with 1 when the build fails.</summary>
        public static void BuildFromCommandLine()
        {
            BuildReport report = Build();
            if (report == null || report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        /// <summary>Applies the web settings without building (also run by <see cref="Build"/>).</summary>
        public static void ApplySettings()
        {
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.WebGL.template = Template;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.linkerTarget = WebGLLinkerTarget.Wasm;
            PlayerSettings.WebGL.nameFilesAsHashes = false;
            PlayerSettings.WebGL.showDiagnostics = false;
            PlayerSettings.runInBackground = false; // a hidden browser tab stops the game
        }

        /// <summary>Builds the web player. Returns the report, or null when there is nothing to build.</summary>
        public static BuildReport Build()
        {
            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                Debug.LogError("[Hordebreak] No scenes in the build list. Run Tools > Hordebreak > Build Survivor Content first.");
                return null;
            }

            ApplySettings();
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = OutputPath,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            string size = (summary.totalSize / (1024f * 1024f)).ToString("0.0");
            if (summary.result == BuildResult.Succeeded)
                Debug.Log($"[Hordebreak] Web build done in {summary.totalTime.TotalSeconds:0}s: {size} MB in {OutputPath}.");
            else
                Debug.LogError($"[Hordebreak] Web build {summary.result} with {summary.totalErrors} errors.");
            return report;
        }
    }
}
