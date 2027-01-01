using System;
using System.Linq;
using UnityEngine;
using VungCachLy.Audio;
using VungCachLy.UI;

namespace VungCachLy
{
    /// <summary>
    /// Automatic Play-mode bootstrap so opening ChapterOne.unity and pressing Play works out-of-the-box
    /// even before running Editor bake menus. Immediately returns during any --verify-* CLI verification run.
    /// </summary>
    public static class VCLVerticalSliceBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Initialize()
        {
            var args = Environment.GetCommandLineArgs();
            if (args.Any(a => a.StartsWith("--verify-"))) return;

            var session = UnityEngine.Object.FindAnyObjectByType<VCLSession>();
            if (!session) return;
            var root = session.gameObject;

            Ensure<VCLAudioManager>(root);
            Ensure<VCLAmbientDirector>(root);
            Ensure<VCLSaveManager>(root);
            Ensure<VCLPostFXDirector>(root);
            Ensure<VCLParticles>(root);
            Ensure<VCLStoryDirector>(root);
            Ensure<VCLCompanionAI>(root);
            Ensure<VCLChapter1VerticalSlice>(root);
            Ensure<VCLUIManager>(root);
            Ensure<VCLTouchControls>(root);

            if (Application.isMobilePlatform)
            {
                Application.targetFrameRate = 60;
                Screen.sleepTimeout = SleepTimeout.NeverSleep;
            }

            var rig = root.transform.Find("VCL_AtmosphereRig");
            GameObject rigGo = rig ? rig.gameObject : new GameObject("VCL_AtmosphereRig");
            if (!rig) rigGo.transform.SetParent(root.transform, false);
            Ensure<VCLPlanarReflection>(rigGo);
            Ensure<VCLRainSystem>(rigGo);
            Ensure<VCLAtmosphereController>(rigGo);

#if UNITY_EDITOR
            EnsureEditorGlb(root.transform, "Chapter1_BasementB1", "Assets/VungCachLy/Art/Chapter1-BasementB1.glb", true);
            var map = root.transform.Find("HienNam_Optimized");
            var home = map ? map.Find("Home0603") : null;
            if (home) EnsureEditorGlb(home, "VisualUpgrade", "Assets/VungCachLy/Art/Home0603-VisualUpgrade.glb", false);
#endif
        }

        static T Ensure<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c ? c : go.AddComponent<T>();
        }

#if UNITY_EDITOR
        static void EnsureEditorGlb(Transform parent, string name, string assetPath, bool addFloorColliders)
        {
            if (parent.Find(name)) return;
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (!prefab) return;
            var inst = UnityEngine.Object.Instantiate(prefab, parent, false);
            inst.name = name;
            if (addFloorColliders)
            {
                foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!mf.sharedMesh || mf.GetComponent<Collider>()) continue;
                    string n = mf.name;
                    if (n.Contains("Puddle") || n.Contains("Marking") || n.Contains("Sign") || n.Contains("Blinker") || n.Contains("Grime"))
                        continue;
                    mf.gameObject.AddComponent<MeshCollider>();
                }
            }
        }
#endif
    }
}
