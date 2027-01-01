using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using VungCachLy.Audio;
using VungCachLy.Core;
using VungCachLy.UI;

namespace VungCachLy.Editor
{
    /// <summary>
    /// One-click idempotent Unity 6 Editor installer upgrading Căn 0603, Floor 6..1, Room 0405,
    /// Floor 3 zombie-flooded detour, and Basement B1 with PBR textures, rigged Zombie/Mỹ/Bà Sáu GLBs,
    /// planar reflections, rain, volumetric fog, audio, story, companion AI, and Vietnamese UI.
    /// Preserves all VCLInteractable names, pivots, colliders, and VCLVerification invariants.
    /// </summary>
    public static class VCLHomeVisualUpgrade
    {
        const string TexDir = "Assets/VungCachLy/Textures/PBR/";
        const string MatDir = "Assets/VungCachLy/Materials/PBR/";
        const string UpgradeGlb = "Assets/VungCachLy/Art/Home0603-VisualUpgrade.glb";
        const string SliceGlb = "Assets/VungCachLy/Art/Chapter1-BasementB1.glb";
        const string ZombieOfficeGlb = "Assets/VungCachLy/Art/Characters/Zombie-Office.glb";
        const string ZombieResidentGlb = "Assets/VungCachLy/Art/Characters/Zombie-Resident.glb";
        const string ZombieWorkerGlb = "Assets/VungCachLy/Art/Characters/Zombie-Worker.glb";
        const string BaSauGlb = "Assets/VungCachLy/Art/Characters/BaSau-Silhouette.glb";
        const float FloorY = 16.404f;
        const float BasementY = -3.396f;

        [MenuItem("Vùng Cách Ly/Install Full Vertical Slice")]
        public static void InstallAll()
        {
            Install();
            InstallVerticalSliceMenu();
            VCLSceneCheck.ValidateCurrentScene();
        }

        [MenuItem("Vùng Cách Ly/Căn 0603/Nâng cấp đồ họa & chi tiết")]
        public static void Install()
        {
            var session = UnityEngine.Object.FindAnyObjectByType<VCLSession>();
            if (!session || session.gameObject.scene.name != "ChapterOne" || EditorApplication.isPlaying)
                throw new InvalidOperationException("Mở scene ChapterOne ở chế độ Edit trước.");

            Directory.CreateDirectory(MatDir);
            var root = session.gameObject;
            var map = root.transform.Find("HienNam_Optimized");
            if (!map) throw new InvalidOperationException("Chưa có HienNam_Optimized — chạy Áp dụng kiến trúc trước.");
            var home = map.Find("Home0603");
            if (!home) throw new InvalidOperationException("Chưa có Home0603 — chạy Áp dụng kiến trúc trước.");

            // 1. Build / update URP Lit PBR materials (including _OcclusionMap binding)
            var woodFloor = MakePbrMat("WoodFloor", "WoodFloor", new Vector2(1.8f, 1.8f), 0.72f);
            var plaster = MakePbrMat("PlasterWall", "PlasterWall", new Vector2(2f, 2f), 0.25f);
            var porcelain = MakePbrMat("PorcelainTile", "PorcelainTile", new Vector2(2.2f, 2.2f), 0.85f);
            var gachBong = MakePbrMat("GachBong", "GachBong", new Vector2(3.5f, 3.5f), 0.75f);
            var balconyTile = MakePbrMat("BalconyTerrazzo", "BalconyTerrazzo", new Vector2(3f, 3f), 0.78f);
            var fabricSofa = MakePbrMat("FabricSofa", "FabricSofa", new Vector2(2.5f, 2.5f), 0.18f);
            var rug = MakePbrMat("RugIndochine", "RugIndochine", Vector2.one, 0.12f);
            var walnut = MakePbrMat("WalnutWood", "WalnutWood", new Vector2(1.5f, 1.5f), 0.58f);
            var quartz = MakePbrMat("QuartzCounter", "QuartzCounter", new Vector2(2f, 2f), 0.82f);
            var metal = MakePbrMat("BrushedMetal", "BrushedMetal", new Vector2(2f, 2f), 0.82f);
            var wetGlass = MakeShaderMat("WetWindowGlass", "VungCachLy/WetWindowGlass", m =>
            {
                var n = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "RainDropNormal_Normal.png");
                if (n) m.SetTexture("_RainNormal", n);
                m.SetColor("_Tint", new Color(0.56f, 0.74f, 0.78f, 0.22f));
            });

            // 2. Apply PBR materials non-destructively (handles "Vữa" plaster + hallway floor tiles)
            foreach (var r in map.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = r.name;
                if (n.Contains("0603 • sàn gạch")) r.sharedMaterial = woodFloor;
                else if (n.Contains("WC • sàn")) r.sharedMaterial = gachBong;
                else if (n.Contains("Balcony cantilever slab")) r.sharedMaterial = balconyTile;
                else if (n.Contains("Thảm dệt")) r.sharedMaterial = rug;
                else if (n.Contains("Sofa •") || n.Contains("Gối tựa")) r.sharedMaterial = fabricSofa;
                else if (n.Contains("Bếp • mặt đá")) r.sharedMaterial = quartz;
                else if (n.Contains("Bàn ăn • mặt") || n.Contains("Bàn kỹ thuật • mặt") || n.Contains("Bàn trà")) r.sharedMaterial = walnut;
                else if (n.Contains("Sàn hành lang") || n.Contains("Sàn quanh giếng thang") || n.Contains("Sàn đại sảnh") || (n.Contains("Hành lang") && n.Contains("sàn")))
                    r.sharedMaterial = porcelain;
                else if (n.Contains("Slider_Glass") || n.Contains("Window_Glass") || n.Contains("FixedGlass_Glass")) r.sharedMaterial = wetGlass;
                else if (n.Contains("Vòi ") || n.Contains("Tay nắm") || n.Contains("Thanh sen")) r.sharedMaterial = metal;
                else if (n.Contains("Vách ") || n.Contains("Tường ") || n.Contains("Trần căn hộ") || n.Contains("Facade "))
                {
                    if (r.sharedMaterial && (r.sharedMaterial.name.Contains("Vôi") || r.sharedMaterial.name.Contains("Vữa")))
                        r.sharedMaterial = plaster;
                }
            }

            // 3. Hide old blocky keyboard, mouse, blank wall frames behind IT slats, and unlit hallway exit boxes
            string[] oldDeskProps = { "Keyboard base", "Keyboard row", "Mouse shell", "Tranh mảng màu", "Biển lối thoát" };
            foreach (var t in map.GetComponentsInChildren<Transform>(true))
            {
                if (oldDeskProps.Any(p => t.name == p || t.name.StartsWith(p + ".")))
                    t.gameObject.SetActive(false);
            }

            // 4. Instantiate Home0603-VisualUpgrade.glb cleanly under Home0603/VisualUpgrade
            var oldUpgrade = home.Find("VisualUpgrade");
            if (oldUpgrade) UnityEngine.Object.DestroyImmediate(oldUpgrade.gameObject);
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(UpgradeGlb);
            if (!asset) throw new InvalidOperationException("Chưa import " + UpgradeGlb);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            inst.name = "VisualUpgrade";
            inst.transform.SetParent(home, false);

            // 5. Create skybox material & atmosphere rig
            var skyMat = MakeShaderMat("OvercastSky", "VungCachLy/OvercastSky", null);
            RenderSettings.skybox = skyMat;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.36f, 0.44f, 0.50f);
            RenderSettings.fogDensity = 0.015f;

            var oldRig = root.transform.Find("VCL_AtmosphereRig");
            if (oldRig) UnityEngine.Object.DestroyImmediate(oldRig.gameObject);
            var rig = new GameObject("VCL_AtmosphereRig");
            rig.transform.SetParent(root.transform, false);

            // Planar reflection overlays for Floor 6 (flush at 16.404f) and Basement B1 (-3.396f)
            var reflMat = MakeShaderMat("PlanarFloorOverlay", "VungCachLy/PlanarFloorOverlay", null);
            var f6Plane = CreatePlanarOverlay(rig.transform, "PlanarReflectionOverlay_F6", new Vector3(-3.8f, FloorY, 8.5f), new Vector3(1.6f, 1f, 3.6f), reflMat);
            var b1Plane = CreatePlanarOverlay(rig.transform, "PlanarReflectionOverlay_B1", new Vector3(1.0f, BasementY, 1.0f), new Vector3(3.0f, 1f, 2.6f), reflMat);

            var refl = rig.AddComponent<VCLPlanarReflection>();
            refl.floorY = FloorY;
            refl.f6FloorY = FloorY;
            refl.b1FloorY = BasementY;
            refl.floorOverlay = f6Plane;
            refl.b1Overlay = b1Plane;

            var rain = rig.AddComponent<VCLRainSystem>();
            rain.floorY = 16.435f;

            // Box-Projected interior Reflection Probes per AGENTS.md (blendDistance <= 0.5 * minBoxDim)
            InstallReflectionProbes(rig.transform);

            // Create fill spots BEFORE capturing interiorLights so blackout dims them cleanly!
            AddFillSpot(rig.transform, "IT_DeskWarmFill", new Vector3(-4.70f, 18.22f, 16.58f), Quaternion.Euler(78, 0, 0), 1.4f, 3.0f, new Color(1f, 0.87f, 0.72f));
            AddFillSpot(rig.transform, "BalconyCoolBounce", new Vector3(0.45f, 18.2f, 20.6f), Quaternion.Euler(22, -90, 0), 1.6f, 7.5f, new Color(0.68f, 0.82f, 0.96f));

            var atmo = rig.AddComponent<VCLAtmosphereController>();
            atmo.skyMaterial = skyMat;
            atmo.rainSystem = rain;
            var allLights = root.GetComponentsInChildren<Light>(true);
            atmo.sunLight = allLights.FirstOrDefault(l => l.type == LightType.Directional);
            atmo.interiorLights = allLights.Where(l =>
                l.name.Contains("Apartment") || l.name.Contains("Kitchen") || l.name.Contains("Bedroom") ||
                l.name.Contains("Bathroom") || l.name.Contains("Desk task") || l.name.Contains("Bedside glow") ||
                l.name.Contains("Balcony wall light") || l.name.Contains("IT_DeskWarmFill") || l.name.Contains("BalconyCoolBounce")).ToArray();
            atmo.hallLights = allLights.Where(l => l.name.StartsWith("HallLight_")).ToArray();

            AttachRuntimeSystems(root);

            EditorSceneManager.MarkSceneDirty(session.gameObject.scene);
            if (!EditorSceneManager.SaveScene(session.gameObject.scene)) throw new IOException("Lưu scene thất bại.");
            PrefabUtility.SaveAsPrefabAsset(session.gameObject, "Assets/VungCachLy/Prefabs/ChapterOne.prefab");
            AssetDatabase.SaveAssets();
            Debug.Log("[VCLHomeVisualUpgrade] Đã nâng cấp PBR, chi tiết 3D, phản xạ đa tầng, mưa, skybox & hệ thống Chương 1.");
        }

        [MenuItem("Vùng Cách Ly/Chương 1/Gắn hệ thống Cốt truyện & Companion AI")]
        public static void InstallStoryMenu()
        {
            var session = UnityEngine.Object.FindAnyObjectByType<VCLSession>();
            if (!session || EditorApplication.isPlaying)
                throw new InvalidOperationException("Mở scene ChapterOne ở chế độ Edit trước.");
            AttachRuntimeSystems(session.gameObject);
            EditorSceneManager.MarkSceneDirty(session.gameObject.scene);
            EditorSceneManager.SaveScene(session.gameObject.scene);
            PrefabUtility.SaveAsPrefabAsset(session.gameObject, "Assets/VungCachLy/Prefabs/ChapterOne.prefab");
            Debug.Log("[VCLHomeVisualUpgrade] Đã gắn đủ hệ thống Audio, Save, PostFX, Story, Companion AI & UI.");
        }

        [MenuItem("Vùng Cách Ly/Chương 1/Dựng trọn chặng 0603 → Hầm B1")]
        public static void InstallVerticalSliceMenu()
        {
            var session = UnityEngine.Object.FindAnyObjectByType<VCLSession>();
            if (!session || EditorApplication.isPlaying)
                throw new InvalidOperationException("Mở scene ChapterOne ở chế độ Edit trước.");
            var root = session.gameObject;
            AttachRuntimeSystems(root);

            var oldSlice = root.transform.Find("Chapter1_BasementB1");
            if (oldSlice) UnityEngine.Object.DestroyImmediate(oldSlice.gameObject);

            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(SliceGlb);
            if (!asset) throw new InvalidOperationException("Chưa import " + SliceGlb);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            inst.name = "Chapter1_BasementB1";
            inst.transform.SetParent(root.transform, false);

            // Selective MeshColliders: skip decorative puddles, floor markings, signs, blinkers, grime
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh || mf.GetComponent<Collider>()) continue;
                string n = mf.name;
                if (n.Contains("Puddle") || n.Contains("Marking") || n.Contains("Sign") ||
                    n.Contains("Blinker") || n.Contains("Grime") || n.Contains("RampDaylight"))
                    continue;
                mf.gameObject.AddComponent<MeshCollider>();
            }

            var slice = root.GetComponent<VCLChapter1VerticalSlice>();
            if (!slice) slice = root.AddComponent<VCLChapter1VerticalSlice>();
            slice.basementRoot = inst.transform;
            slice.zombies.Clear();

            var zRoot = root.transform.Find("VCL_Zombies");
            if (zRoot) UnityEngine.Object.DestroyImmediate(zRoot.gameObject);
            zRoot = new GameObject("VCL_Zombies").transform;
            zRoot.SetParent(root.transform, false);

            // Rigged Zombie GLB archetypes across Floor 6, Room 0405, Floor 3 Flooded Detour, and Basement B1
            slice.zombies.Add(SpawnRiggedZombie(zRoot, "Zombie_Floor6", "", ZombieResidentGlb, new Vector3(-7.6f, 16.44f, 6.2f), new[] { new Vector3(-7.6f, 16.44f, 3.5f), new Vector3(-7.6f, 16.44f, 10.5f) }, VCLInfectedArchetype.Walker));
            slice.zombies.Add(SpawnRiggedZombie(zRoot, "Zombie_0405", "0405", ZombieResidentGlb, new Vector3(-2.6f, 10.32f, 2.2f), new[] { new Vector3(-3.4f, 10.32f, 2.0f), new Vector3(-1.8f, 10.32f, 2.8f) }, VCLInfectedArchetype.Stalker));
            // Floor 3 Zombie-Flooded Stair A Detour encounter (forces detour across Floor 3 hallway -> Stair B)
            slice.zombies.Add(SpawnRiggedZombie(zRoot, "Zombie_F3_Horde1", "f3_horde", ZombieOfficeGlb, new Vector3(-6.4f, 7.25f, -3.4f), new[] { new Vector3(-7.2f, 7.25f, -3.2f), new Vector3(-5.5f, 7.25f, -3.6f) }, VCLInfectedArchetype.Runner));
            slice.zombies.Add(SpawnRiggedZombie(zRoot, "Zombie_F3_Hall", "f3_hall", ZombieWorkerGlb, new Vector3(-7.6f, 7.25f, 5.2f), new[] { new Vector3(-7.6f, 7.25f, 2.0f), new Vector3(-7.6f, 7.25f, 11.5f) }, VCLInfectedArchetype.WorkerBrute));
            // Basement B1 patrolling pack (4 infected across distinct archetypes)
            slice.zombies.Add(SpawnRiggedZombie(zRoot, "Zombie_B1_1", "b1_1", ZombieOfficeGlb, new Vector3(-2.0f, -3.40f, -1.8f), new[] { new Vector3(-4.5f, -3.40f, -1.8f), new Vector3(3.0f, -3.40f, -1.8f) }, VCLInfectedArchetype.Walker));
            slice.zombies.Add(SpawnRiggedZombie(zRoot, "Zombie_B1_2", "b1_2", ZombieWorkerGlb, new Vector3(6.8f, -3.40f, -1.5f), new[] { new Vector3(6.8f, -3.40f, -4.5f), new Vector3(10.0f, -3.40f, -1.5f) }, VCLInfectedArchetype.WorkerBrute));
            slice.zombies.Add(SpawnRiggedZombie(zRoot, "Zombie_B1_3", "b1_3", ZombieResidentGlb, new Vector3(-2.5f, -3.40f, 8.2f), new[] { new Vector3(-6.0f, -3.40f, 8.2f), new Vector3(1.2f, -3.40f, 9.6f) }, VCLInfectedArchetype.Stalker));
            slice.zombies.Add(SpawnRiggedZombie(zRoot, "Zombie_B1_4", "b1_4", ZombieWorkerGlb, new Vector3(9.4f, -3.40f, 4.0f), new[] { new Vector3(9.4f, -3.40f, 0.0f), new Vector3(4.0f, -3.40f, 6.2f) }, VCLInfectedArchetype.Runner));

            // Stage Bà Sáu outside Door 0603 for Peephole beat (hidden until C1_A02)
            var oldBaSau = root.transform.Find("VCL_BaSau_NPC");
            if (oldBaSau) UnityEngine.Object.DestroyImmediate(oldBaSau.gameObject);
            var baSauAsset = AssetDatabase.LoadAssetAtPath<GameObject>(BaSauGlb);
            if (baSauAsset)
            {
                var bs = (GameObject)PrefabUtility.InstantiatePrefab(baSauAsset);
                PrefabUtility.UnpackPrefabInstance(bs, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                bs.name = "VCL_BaSau_NPC";
                bs.transform.SetParent(root.transform, false);
                bs.transform.SetPositionAndRotation(new Vector3(-7.35f, 16.40f, 21.25f), Quaternion.Euler(0f, 90f, 0f));
                bs.SetActive(false);
                slice.baSauNpc = bs;
            }

            EditorSceneManager.MarkSceneDirty(session.gameObject.scene);
            EditorSceneManager.SaveScene(session.gameObject.scene);
            PrefabUtility.SaveAsPrefabAsset(session.gameObject, "Assets/VungCachLy/Prefabs/ChapterOne.prefab");
            Debug.Log("[VCLHomeVisualUpgrade] Đã dựng trọn chặng 0603 → Tầng 6 → 0405 → Tầng 3 vòng Thang B → Hầm B1 với 8 kẻ nhiễm bệnh rigged.");
        }

        static VCLZombieController SpawnRiggedZombie(Transform parent, string name, string tag, string glbPath, Vector3 pos, Vector3[] patrol, VCLInfectedArchetype archetype = VCLInfectedArchetype.Walker)
        {
            var go = new GameObject(name);
            go.layer = 9; // Zombie layer
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            var cc = go.AddComponent<CharacterController>();
            cc.radius = 0.28f;
            cc.height = 1.72f;
            cc.center = Vector3.up * 0.86f;
            cc.stepOffset = 0.28f;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
            if (prefab)
            {
                var vis = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                PrefabUtility.UnpackPrefabInstance(vis, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                vis.name = "Visual";
                vis.transform.SetParent(go.transform, false);
                vis.transform.localPosition = Vector3.zero;
            }

            var z = go.AddComponent<VCLZombieController>();
            z.storyTag = tag;
            z.archetype = archetype;
            z.patrolPoints = patrol;
            return z;
        }

        static void InstallReflectionProbes(Transform rigTransform)
        {
            CreateBoxProbe(rigTransform, "Probe_Home0603", new Vector3(-3.3f, 17.85f, 19.8f), new Vector3(7.6f, 3.2f, 8.6f), 0.7f);
            CreateBoxProbe(rigTransform, "Probe_HallwayF6", new Vector3(-7.6f, 17.85f, 10.5f), new Vector3(3.0f, 3.2f, 24.0f), 0.8f);
            CreateBoxProbe(rigTransform, "Probe_Room0405", new Vector3(-2.6f, 11.75f, 2.2f), new Vector3(7.0f, 3.2f, 7.6f), 0.7f);
            CreateBoxProbe(rigTransform, "Probe_BasementB1", new Vector3(2.0f, -1.75f, 2.0f), new Vector3(22.0f, 3.8f, 18.0f), 1.0f);
        }

        static void CreateBoxProbe(Transform parent, string name, Vector3 pos, Vector3 boxSize, float blendDistance)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var probe = go.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Baked;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.boxProjection = true;
            probe.size = boxSize;
            probe.center = Vector3.zero;
            probe.blendDistance = Mathf.Min(blendDistance, 0.5f * Mathf.Min(boxSize.x, Mathf.Min(boxSize.y, boxSize.z)));
            probe.resolution = 128;
            probe.intensity = 0.9f;
            probe.importance = 1;
        }

        static Renderer CreatePlanarOverlay(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var planeGo = GameObject.CreatePrimitive(PrimitiveType.Plane);
            planeGo.name = name;
            planeGo.transform.SetParent(parent, false);
            planeGo.transform.position = pos;
            planeGo.transform.localScale = scale;
            UnityEngine.Object.DestroyImmediate(planeGo.GetComponent<Collider>());
            var planeRen = planeGo.GetComponent<Renderer>();
            planeRen.sharedMaterial = mat;
            planeRen.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return planeRen;
        }

        static void AttachRuntimeSystems(GameObject root)
        {
            var audio = root.GetComponent<VCLAudioManager>();
            if (!audio) audio = root.AddComponent<VCLAudioManager>();
            BakeAudioClipBank(audio);
            if (!root.GetComponent<VCLAmbientDirector>()) root.AddComponent<VCLAmbientDirector>();
            if (!root.GetComponent<VCLSaveManager>()) root.AddComponent<VCLSaveManager>();
            if (!root.GetComponent<VCLPostFXDirector>()) root.AddComponent<VCLPostFXDirector>();
            if (!root.GetComponent<VCLParticles>()) root.AddComponent<VCLParticles>();
            if (!root.GetComponent<VCLStoryDirector>()) root.AddComponent<VCLStoryDirector>();
            if (!root.GetComponent<VCLCompanionAI>()) root.AddComponent<VCLCompanionAI>();
            if (!root.GetComponent<VCLChapter1VerticalSlice>()) root.AddComponent<VCLChapter1VerticalSlice>();
            if (!root.GetComponent<VCLUIManager>()) root.AddComponent<VCLUIManager>();
            if (!root.GetComponent<VCLTouchControls>()) root.AddComponent<VCLTouchControls>();
        }

        static void BakeAudioClipBank(VCLAudioManager audio)
        {
            if (!audio) return;
            string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/VungCachLy/Audio" });
            if (guids == null || guids.Length == 0) return;

            var paths = guids
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => !string.IsNullOrEmpty(p))
                .Select(p => p.Replace('\\', '/'))
                .OrderBy(p => p.StartsWith("Assets/VungCachLy/Audio/Home/", StringComparison.OrdinalIgnoreCase) ? 1 : 0)
                .ThenBy(p => p, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            var grouped = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<AudioClip>>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in paths)
            {
                string stem = Path.GetFileNameWithoutExtension(p);
                if (string.IsNullOrEmpty(stem)) continue;
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(p);
                if (!clip) continue;
                string key = stem.ToLowerInvariant();
                if (!grouped.TryGetValue(key, out var list))
                {
                    list = new System.Collections.Generic.List<AudioClip>();
                    grouped[key] = list;
                }
                if (!list.Contains(clip)) list.Add(clip);
            }

            audio.clipBank.Clear();
            foreach (var kv in grouped.OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                audio.clipBank.Add(new VCLAudioClipEntry { eventId = kv.Key, clips = kv.Value.ToArray() });
            }
            EditorUtility.SetDirty(audio);
        }

        static Material MakePbrMat(string matName, string texPrefix, Vector2 tiling, float smoothness)
        {
            string path = MatDir + "VCL_" + matName + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + texPrefix + "_Albedo.png");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + texPrefix + "_Normal.png");
            var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + texPrefix + "_Mask.png");
            if (albedo) { mat.SetTexture("_BaseMap", albedo); mat.SetTextureScale("_BaseMap", tiling); }
            if (normal)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetTextureScale("_BumpMap", tiling);
                mat.SetFloat("_BumpScale", 1.0f);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (mask)
            {
                mat.SetTexture("_MetallicGlossMap", mask);
                mat.SetTextureScale("_MetallicGlossMap", tiling);
                mat.SetTexture("_OcclusionMap", mask);
                mat.SetTextureScale("_OcclusionMap", tiling);
                mat.SetFloat("_OcclusionStrength", 0.85f);
                mat.SetFloat("_Smoothness", 1.0f);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            else mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material MakeShaderMat(string matName, string shaderName, Action<Material> setup)
        {
            string path = MatDir + "VCL_" + matName + ".mat";
            var sh = Shader.Find(shaderName);
            if (!sh) throw new InvalidOperationException("Không tìm thấy shader: " + shaderName);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(sh);
                AssetDatabase.CreateAsset(mat, path);
            }
            else mat.shader = sh;
            setup?.Invoke(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void AddFillSpot(Transform parent, string name, Vector3 pos, Quaternion rot, float intensity, float range, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.spotAngle = 110f;
            l.innerSpotAngle = 65f;
            l.range = range;
            l.intensity = intensity;
            l.color = color;
            l.shadows = LightShadows.None;
        }
    }
}
