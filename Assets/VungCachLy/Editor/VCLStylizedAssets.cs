using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace VungCachLy.Editor
{
    public static class VCLStylizedAssets
    {
        const string Art = "Assets/VungCachLy/Art/";
        const string CollisionFolder = Art + "HienNamCollision";

        [MenuItem("Vùng Cách Ly/Áp dụng asset stylized")]
        public static void ApplyScene()
        {
            var session = UnityEngine.Object.FindAnyObjectByType<VCLSession>();
            if (!session || EditorApplication.isPlaying)
                throw new InvalidOperationException("Open ChapterOne in Edit mode.");
            Apply(session.gameObject);
            EditorSceneManager.SaveScene(session.gameObject.scene);
            PrefabUtility.SaveAsPrefabAsset(session.gameObject, "Assets/VungCachLy/Prefabs/ChapterOne.prefab");
            AssetDatabase.SaveAssets();
        }

        public static void Apply(GameObject root)
        {
            var session = root.GetComponent<VCLSession>();
            var character = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Thien-v3-SoftMotion.glb");
            var hands = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Thien-FPS-Arms.glb");
            var map = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Hien-Nam-Optimized.glb");
            if (!character || !hands || !map || !character.GetComponentInChildren<Animation>())
                throw new InvalidOperationException("Import the optimized map and Legacy character animations first.");
            if (!AssetDatabase.IsValidFolder(CollisionFolder))
                AssetDatabase.CreateFolder(Art.TrimEnd('/'), "HienNamCollision");

            var styled = (GameObject)PrefabUtility.InstantiatePrefab(map);
            PrefabUtility.UnpackPrefabInstance(styled, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            styled.name = "HienNam_Optimized_Staging";
            styled.transform.SetParent(root.transform, false);
            var doors = root.GetComponentsInChildren<VCLInteractable>(true).Where(d => d.isDoor).ToArray();
            var replacements = new Dictionary<VCLInteractable, Transform>();
            foreach (var door in doors)
            {
                string name;
                if (door.interactionId == "ApartmentDoor") name = "0603 • cửa chính • quay tại bản lề";
                else if (door.interactionId == "BathroomDoor") name = "WC • cửa bản lề";
                else name = "Thang bộ • cửa mở tầng " + int.Parse(door.interactionId.Substring(9));
                var replacement = styled.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == name);
                if (!replacement && door.interactionId != "StairDoor06")
                {
                    UnityEngine.Object.DestroyImmediate(styled);
                    throw new InvalidOperationException("Missing authored door: " + name);
                }
                replacements.Add(door, replacement);
            }

            var doorContainer = root.transform.Find("doors");
            if (doorContainer && PrefabUtility.IsPartOfPrefabInstance(doorContainer.gameObject))
                PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(doorContainer.gameObject),
                    PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (var entry in replacements)
            {
                var door = entry.Key;
                var replacement = entry.Value;
                if (!replacement)
                {
                    // The authored floor-six entrance is now an open passage.
                    UnityEngine.Object.DestroyImmediate(door.gameObject);
                    continue;
                }
                foreach (Transform child in door.transform.Cast<Transform>().ToArray())
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
                door.transform.SetPositionAndRotation(replacement.position, replacement.rotation);
                replacement.SetParent(door.transform, true);
                var combined = Combine(replacement.GetComponentsInChildren<MeshFilter>(), door.transform);
                var mesh = SaveMesh(combined, "Door_" + door.interactionId);
                door.GetComponent<MeshFilter>().sharedMesh = mesh;
                door.GetComponent<Renderer>().enabled = false;
                var box = door.GetComponent<BoxCollider>();
                box.center = mesh.bounds.center;
                box.size = mesh.bounds.size;
                door.width = mesh.bounds.size.x;
            }

            var collision = new GameObject("Collision");
            collision.transform.SetParent(styled.transform, false);
            var filters = styled.GetComponentsInChildren<MeshFilter>().Where(IsSolid).ToArray();
            var groups = filters.GroupBy(f =>
            {
                var center = f.GetComponent<Renderer>().bounds.center;
                return Mathf.FloorToInt(center.x / 8) + "_" + Mathf.FloorToInt(center.y / 3.05f)
                    + "_" + Mathf.FloorToInt(center.z / 8);
            });
            foreach (var group in groups)
            {
                var obj = new GameObject("Chunk_" + group.Key);
                obj.transform.SetParent(collision.transform, false);
                obj.AddComponent<MeshCollider>().sharedMesh = SaveMesh(Combine(group, obj.transform), obj.name);
            }
            foreach (Transform child in root.transform.Cast<Transform>().ToArray())
            {
                bool legacy = child.name == "hien_nam" || child.name == "apartment_0603"
                    || child.name.StartsWith("HallFinish_") || child.name == "HienNam_Stylized"
                    || child.name == "HienNam_Optimized";
                if (legacy) UnityEngine.Object.DestroyImmediate(child.gameObject);
            }
            styled.name = "HienNam_Optimized";
            VCLHomeArchitecture.Apply(root);
            session.avatarPrefab = character;
            session.viewmodelPrefab = hands;
            EditorUtility.SetDirty(session);
            EditorSceneManager.MarkSceneDirty(root.scene);
        }

        internal static bool IsSolid(MeshFilter filter)
        {
            // Small surface details stay out of the walking and camera collision mesh.
            string[] decoration = { "Mũi bậc", "Ron gạch", "Đèn", "Trần hành lang • đèn", "Dây", "Chỉ",
                "Biển", "Màn báo", "Tay nắm", "Bản mã", "Nẹp", "Lá", "Tán", "Nhánh", "Cụm cây",
                "SM_HN_Hall_PaintedBands", "T06 • Nẹp" };
            for (var current = filter.transform; current != null; current = current.parent)
                if (current.name.Contains("• text") || decoration.Any(p => current.name.StartsWith(p))) return false;
            return filter.sharedMesh && filter.sharedMesh.vertexCount > 0 && filter.GetComponent<Renderer>();
        }

        internal static Mesh Combine(IEnumerable<MeshFilter> filters, Transform relativeTo)
        {
            var parts = new List<CombineInstance>();
            foreach (var filter in filters)
                for (int i = 0; i < filter.sharedMesh.subMeshCount; i++)
                    parts.Add(new CombineInstance { mesh = filter.sharedMesh, subMeshIndex = i,
                        transform = relativeTo.worldToLocalMatrix * filter.transform.localToWorldMatrix });
            var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(parts.ToArray(), true, true);
            mesh.RecalculateBounds();
            return mesh;
        }

        internal static Mesh SaveMesh(Mesh mesh, string name)
        {
            mesh.name = name;
            string path = CollisionFolder + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!existing)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, existing);
            UnityEngine.Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            return existing;
        }
    }
}
