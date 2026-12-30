using System;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

[InitializeOnLoad]
public static class FogBuild
{
    private const string Prefix = "FOG_CL-";

    static FogBuild()
    {
        BuildPlayerWindow.RegisterBuildPlayerHandler(BuildFromWindow);
    }

    [MenuItem("Build/Build FOG for Windows")]
    public static void BuildWindows()
    {
        var options = new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled)
                .Select(scene => scene.path).ToArray(),
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone
        };

        BuildNumbered(options);
    }

    private static void BuildFromWindow(BuildPlayerOptions options)
    {
        if (options.target == BuildTarget.StandaloneWindows64 ||
            options.target == BuildTarget.StandaloneWindows)
        {
            BuildNumbered(options);
            return;
        }

        BuildPlayerWindow.DefaultBuildMethods.BuildPlayer(options);
    }

    private static void BuildNumbered(BuildPlayerOptions options)
    {
        var root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds"));
        Directory.CreateDirectory(root);

        string name;
        string folder;
        // Hold the lock while reserving the next number, including across batch builds.
        using (File.Open(Path.Combine(root, ".fog-build.lock"), FileMode.OpenOrCreate,
                   FileAccess.ReadWrite, FileShare.None))
        {
            int latest = 0;
            foreach (var existing in Directory.EnumerateDirectories(root, Prefix + "*"))
            {
                var suffix = Path.GetFileName(existing).Substring(Prefix.Length);
                if (int.TryParse(suffix, NumberStyles.None, CultureInfo.InvariantCulture, out int number))
                    latest = Math.Max(latest, number);
            }

            name = Prefix + checked(latest + 1).ToString("D4", CultureInfo.InvariantCulture);
            folder = Path.Combine(root, name);
            Directory.CreateDirectory(folder);
        }

        options.locationPathName = Path.Combine(folder, name + ".exe");
        var report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException(name + " failed: " + report.summary.result);

        Debug.Log("Built " + report.summary.outputPath);
    }
}
