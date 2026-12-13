using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RaidPartyManager.Editor
{
    public static class RetroWindowsBuild
    {
        [MenuItem("Raid Party Manager/Build Retro Windows x64")]
        public static void Build() => BuildRetro(BuildTarget.StandaloneWindows64);

        [MenuItem("Raid Party Manager/Build Retro Web")]
        public static void BuildWeb()
        {
            var template = PlayerSettings.WebGL.template;
            var compression = PlayerSettings.WebGL.compressionFormat;
            var fallback = PlayerSettings.WebGL.decompressionFallback;
            try
            {
                PlayerSettings.WebGL.template = "PROJECT:Retro";
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
                PlayerSettings.WebGL.decompressionFallback = true;
                BuildRetro(BuildTarget.WebGL);
            }
            finally
            {
                PlayerSettings.WebGL.template = template;
                PlayerSettings.WebGL.compressionFormat = compression;
                PlayerSettings.WebGL.decompressionFallback = fallback;
            }
        }

        private static void BuildRetro(BuildTarget platform)
        {
            const string product = "RaidPartyManagerRetro";
            bool web = platform == BuildTarget.WebGL;
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.FirstOrDefault() != "Assets/Scenes/MainMenu.unity")
                throw new BuildFailedException("The retro edition must start in MainMenu.");

            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-retroOutput");
            string output = web ? $"WebGL/{product}-Web" : $"Windows/{product}-x64";
            string directory = Path.GetFullPath(index >= 0 && index + 1 < args.Length ? args[index + 1] :
                $"Builds/{output}-{DateTime.Now:yyyyMMdd-HHmmss}");
            Directory.CreateDirectory(directory);
            var target = web ? NamedBuildTarget.WebGL : NamedBuildTarget.Standalone;
            var previousName = PlayerSettings.productName;
            var previousId = PlayerSettings.GetApplicationIdentifier(target);
            try
            {
                // Keep saves and preferences separate from the switchable edition.
                PlayerSettings.productName = product;
                PlayerSettings.SetApplicationIdentifier(target, "com.raidpartymanager.retro");
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = web ? directory : Path.Combine(directory, product + ".exe"),
                    target = platform,
                    extraScriptingDefines = new[] { "RPM_RETRO_ONLY" },
                    options = web ? BuildOptions.None : BuildOptions.CompressWithLz4HC
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new BuildFailedException($"Retro build failed with {report.summary.totalErrors} errors.");
                Debug.Log($"Retro {platform} built in {directory} ({report.summary.totalSize} bytes, {scenes.Length} scenes).");
            }
            finally
            {
                PlayerSettings.productName = previousName;
                PlayerSettings.SetApplicationIdentifier(target, previousId);
            }
        }
    }
}
