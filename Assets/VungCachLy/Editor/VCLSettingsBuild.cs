using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace VungCachLy.Editor
{
    public static class VCLSettingsBuild
    {
        [MenuItem("Vùng Cách Ly/Build bản thử Cài đặt")]
        public static void Build()
        {
            try
            {
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { "Assets/VungCachLy/Scenes/ChapterOne.unity" },
                    locationPathName = "Builds/SettingsPreview/VungCachLy.exe",
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.Development
                });
                File.WriteAllText("VCLSettings.build-result", report.summary.result + "\nErrors=" + report.summary.totalErrors + "\nWarnings=" + report.summary.totalWarnings);
                if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Build failed");
            }
            catch (Exception e)
            {
                File.WriteAllText("VCLSettings.build-result", e.ToString());
                Debug.LogException(e);
            }
        }
    }
}
