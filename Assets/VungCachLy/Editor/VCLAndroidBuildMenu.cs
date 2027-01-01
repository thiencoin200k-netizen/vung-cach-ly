using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace VungCachLy.Editor
{
    /// <summary>
    /// One-click Unity 6 Android configuration and APK test builder (Apartment 0603 -> Basement B1).
    /// Bakes all GLBs, materials, Reflection Probes, 8 infected, touch HUD, and AudioClip bank before Player build.
    /// </summary>
    public static class VCLAndroidBuildMenu
    {
        public const string AndroidPackageId = "com.vungcachly.game";
        public const string ChapterOneScenePath = "Assets/VungCachLy/Scenes/ChapterOne.unity";
        public const string OutputApkPath = "Builds/Android/VungCachLy-Ch1-B1.apk";

        [MenuItem("Vùng Cách Ly/Android/Cấu hình Android (ARM64 · Landscape · URP Mobile)")]
        public static void ConfigureAndroidSettings()
        {
            PlayerSettings.companyName = "HienNam";
            PlayerSettings.productName = "Vùng Cách Ly";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, AndroidPackageId);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            AssetDatabase.SaveAssets();
            Debug.Log("[VCLAndroidBuildMenu] Đã cấu hình Android: " + AndroidPackageId + " (ARM64, IL2CPP, MinSDK 26, Landscape).");
        }

        [MenuItem("Vùng Cách Ly/Android/Build APK Test (0603 → Hầm B1)")]
        public static void BuildAndroidApkMenu()
        {
            BuildAndroidCli();
        }

        public static void BuildAndroidCli()
        {
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Dừng Play mode trước khi build APK.");

            if (File.Exists(ChapterOneScenePath))
            {
                EditorSceneManager.OpenScene(ChapterOneScenePath);
                VCLHomeVisualUpgrade.InstallAll();
            }

            ConfigureAndroidSettings();

            string outDir = Path.GetDirectoryName(OutputApkPath);
            if (!string.IsNullOrEmpty(outDir)) Directory.CreateDirectory(outDir);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ChapterOneScenePath },
                locationPathName = OutputApkPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report == null || report.summary.result != BuildResult.Succeeded)
            {
                string resName = report != null ? report.summary.result.ToString() : "null";
                int errs = report != null ? report.summary.totalErrors : -1;
                throw new InvalidOperationException("Build APK thất bại: " + resName + " (errors=" + errs + ")");
            }

            Debug.Log("[VCLAndroidBuildMenu] Build APK thành công: " + OutputApkPath);
        }
    }
}
