using UnityEditor;
using UnityEngine;
using VungCachLy.Audio;
using VungCachLy.UI;

namespace VungCachLy.Editor
{
    /// <summary>
    /// Editor diagnostic validator checking ChapterOne scene completeness after InstallAll().
    /// </summary>
    public static class VCLSceneCheck
    {
        [MenuItem("Vùng Cách Ly/Kiểm tra Scene Chương 1")]
        public static void ValidateCurrentScene()
        {
            var session = UnityEngine.Object.FindAnyObjectByType<VCLSession>();
            if (!session)
            {
                Debug.LogError("[VCLSceneCheck] Không tìm thấy VCLSession trong scene hiện tại.");
                return;
            }
            var root = session.gameObject;
            int missing = 0;
            missing += CheckComponent<VCLStoryDirector>(root);
            missing += CheckComponent<VCLCompanionAI>(root);
            missing += CheckComponent<VCLChapter1VerticalSlice>(root);
            missing += CheckComponent<VCLAudioManager>(root);
            missing += CheckComponent<VCLSaveManager>(root);
            missing += CheckComponent<VCLPostFXDirector>(root);
            missing += CheckComponent<VCLParticles>(root);
            missing += CheckComponent<VCLUIManager>(root);

            if (!root.transform.Find("Chapter1_BasementB1"))
            {
                Debug.LogWarning("[VCLSceneCheck] Chưa có Chapter1_BasementB1 trong scene (chạy Install Full Vertical Slice).");
                missing++;
            }
            if (missing == 0)
                Debug.Log("[VCLSceneCheck] PASS — Scene ChapterOne đã đủ toàn bộ hệ thống Vertical Slice.");
            else
                Debug.LogWarning($"[VCLSceneCheck] Phát hiện {missing} hạng mục chưa gắn.");
        }

        static int CheckComponent<T>(GameObject go) where T : Component
        {
            if (go.GetComponent<T>()) return 0;
            Debug.LogWarning($"[VCLSceneCheck] Thiếu component {typeof(T).Name} trên {go.name}");
            return 1;
        }
    }
}
