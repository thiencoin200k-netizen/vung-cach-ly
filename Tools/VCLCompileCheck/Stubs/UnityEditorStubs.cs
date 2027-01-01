#if UNITY_EDITOR
using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor.Build.Reporting;

namespace UnityEditor
{
    public enum TextureImporterType
    {
        Default = 0,
        NormalMap = 1,
        GUI = 2,
        Sprite = 8
    }

    public enum PrefabUnpackMode
    {
        OutermostRoot,
        Completely
    }

    public enum InteractionMode
    {
        UserAction,
        AutomatedAction
    }

    [Flags]
    public enum StaticEditorFlags
    {
        ContributeGI = 1,
        OccluderStatic = 2,
        BatchingStatic = 4,
        OccludeeStatic = 16,
        ReflectionProbeStatic = 64
    }

    public enum BuildTarget
    {
        Android = 13,
        StandaloneWindows64 = 19,
        StandaloneLinux64 = 24
    }

    public enum BuildTargetGroup
    {
        Unknown = 0,
        Standalone = 1,
        Android = 7
    }

    public enum ScriptingImplementation
    {
        Mono2x = 0,
        IL2CPP = 1
    }

    public enum AndroidSdkVersions
    {
        AndroidApiLevelAuto = 0,
        AndroidApiLevel26 = 26
    }

    [Flags]
    public enum AndroidArchitecture
    {
        None = 0,
        ARMv7 = 1,
        ARM64 = 2
    }

    public enum UIOrientation
    {
        Portrait = 0,
        PortraitUpsideDown = 1,
        LandscapeLeft = 2,
        LandscapeRight = 3,
        AutoRotation = 4
    }

    [Flags]
    public enum BuildOptions
    {
        None = 0,
        Development = 1
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public sealed class MenuItemAttribute : Attribute
    {
        public MenuItemAttribute(string itemName) { }
        public MenuItemAttribute(string itemName, bool isValidateFunction) { }
        public MenuItemAttribute(string itemName, bool isValidateFunction, int priority) { }
    }

    public class AssetImporter : UnityEngine.Object
    {
        public string assetPath { get; set; }
        public void SaveAndReimport() { }
    }

    public sealed class TextureImporter : AssetImporter
    {
        public int anisoLevel { get; set; }
        public FilterMode filterMode { get; set; }
        public bool mipmapEnabled { get; set; }
        public TextureImporterType textureType { get; set; }
        public bool sRGBTexture { get; set; }
        public bool alphaIsTransparency { get; set; }
    }

    public class AssetPostprocessor
    {
        public string assetPath { get; set; }
        public AssetImporter assetImporter { get; set; }
    }

    public static class AssetDatabase
    {
        public static T LoadAssetAtPath<T>(string assetPath) where T : UnityEngine.Object => default;
        public static void CreateAsset(UnityEngine.Object asset, string path) { }
        public static string CreateFolder(string parentFolder, string newFolderName) => string.Empty;
        public static bool IsValidFolder(string path) => false;
        public static void SaveAssets() { }
        public static void Refresh() { }
        public static string AssetPathToGUID(string path) => string.Empty;
        public static string[] FindAssets(string filter, string[] searchInFolders = null) => Array.Empty<string>();
        public static string GUIDToAssetPath(string guid) => string.Empty;
    }

    public static class EditorApplication
    {
        public static bool isPlaying { get; set; }
    }

    public static class EditorUtility
    {
        public static void SetDirty(UnityEngine.Object target) { }
        public static void CopySerialized(UnityEngine.Object source, UnityEngine.Object dest) { }
    }

    public sealed class EditorBuildSettingsScene
    {
        public string path { get; set; }
        public bool enabled { get; set; }
        public EditorBuildSettingsScene() { }
        public EditorBuildSettingsScene(string path, bool enabled) { this.path = path; this.enabled = enabled; }
    }

    public static class EditorBuildSettings
    {
        public static EditorBuildSettingsScene[] scenes { get; set; } = Array.Empty<EditorBuildSettingsScene>();
    }

    public static class PlayerSettings
    {
        public static string productName { get; set; }
        public static string companyName { get; set; }
        public static bool runInBackground { get; set; }
        public static UIOrientation defaultInterfaceOrientation { get; set; }
        public static bool allowedAutorotateToPortrait { get; set; }
        public static bool allowedAutorotateToPortraitUpsideDown { get; set; }
        public static bool allowedAutorotateToLandscapeLeft { get; set; }
        public static bool allowedAutorotateToLandscapeRight { get; set; }
        public static void SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget buildTarget, string identifier) { }
        public static void SetScriptingBackend(UnityEditor.Build.NamedBuildTarget buildTarget, ScriptingImplementation backend) { }

        public static class Android
        {
            public static AndroidSdkVersions minSdkVersion { get; set; }
            public static AndroidArchitecture targetArchitectures { get; set; }
        }
    }

    public static class PrefabUtility
    {
        public static UnityEngine.Object InstantiatePrefab(UnityEngine.Object assetComponentOrGameObject) => null;
        public static UnityEngine.Object InstantiatePrefab(UnityEngine.Object assetComponentOrGameObject, Transform parent) => null;
        public static void UnpackPrefabInstance(GameObject instanceRoot, PrefabUnpackMode unpackMode, InteractionMode action) { }
        public static GameObject SaveAsPrefabAsset(GameObject instanceRoot, string assetPath) => null;
        public static GameObject SaveAsPrefabAssetAndConnect(GameObject instanceRoot, string assetPath, InteractionMode action) => null;
        public static bool IsPartOfPrefabInstance(UnityEngine.Object componentOrGameObject) => false;
        public static GameObject GetOutermostPrefabInstanceRoot(UnityEngine.Object componentOrGameObject) => null;
    }

    public static class GameObjectUtility
    {
        public static void SetStaticEditorFlags(GameObject go, StaticEditorFlags flags) { }
    }

    public struct BuildPlayerOptions
    {
        public string[] scenes { get; set; }
        public string locationPathName { get; set; }
        public BuildTarget target { get; set; }
        public BuildOptions options { get; set; }
    }

    public static class BuildPipeline
    {
        public static BuildReport BuildPlayer(BuildPlayerOptions buildPlayerOptions) => new BuildReport();
    }
}

namespace UnityEditor.SceneManagement
{
    public enum NewSceneSetup
    {
        EmptyScene,
        DefaultGameObjects
    }

    public enum NewSceneMode
    {
        Single,
        Additive
    }

    public static class EditorSceneManager
    {
        public static Scene NewScene(NewSceneSetup setup) => default;
        public static Scene NewScene(NewSceneSetup setup, NewSceneMode mode) => default;
        public static Scene OpenScene(string scenePath) => default;
        public static bool SaveScene(Scene scene) => true;
        public static bool SaveScene(Scene scene, string dstScenePath) => true;
        public static void MarkSceneDirty(Scene scene) { }
    }
}

namespace UnityEditor.Build
{
    public readonly struct NamedBuildTarget
    {
        public static readonly NamedBuildTarget Android = new NamedBuildTarget("Android");
        public static readonly NamedBuildTarget Standalone = new NamedBuildTarget("Standalone");
        public string TargetName { get; }
        NamedBuildTarget(string name) { TargetName = name; }
    }
}

namespace UnityEditor.Build.Reporting
{
    public enum BuildResult
    {
        Unknown,
        Succeeded,
        Failed,
        Cancelled
    }

    public struct BuildSummary
    {
        public BuildResult result { get; set; }
        public int totalErrors { get; set; }
        public int totalWarnings { get; set; }
    }

    public sealed class BuildReport
    {
        public BuildSummary summary { get; set; }
    }
}
#endif
