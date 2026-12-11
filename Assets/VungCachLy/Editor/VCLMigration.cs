using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace VungCachLy.Editor
{
    public static class VCLMigration
    {
        const string Root = "Assets/VungCachLy";
        static readonly Vector3 Mirror = new Vector3(-1, 1, 1);

        public static Vector3 P(float x, float y, float z) => new Vector3(-x, y, z);

        [MenuItem("Vùng Cách Ly/Dựng Chương 1")]
        public static void Build()
        {
            Directory.CreateDirectory(Root + "/Scenes");
            Directory.CreateDirectory(Root + "/Prefabs");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("ChapterOne");
            var session = root.AddComponent<VCLSession>();
            root.AddComponent<VCLVerification>();
            session.avatarPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Art/Thien-v3-SoftMotion.glb");
            if (!session.avatarPrefab) throw new InvalidOperationException("Chưa import rig IT.");
            var building = Model("hien_nam", root.transform);
            StaticCollision(building, true);
            StaticCollision(Model("apartment_0603", root.transform), false);

            for (int floor = 2; floor <= 10; floor++)
            {
                var trim = Model("hall_finish", root.transform);
                trim.name = "HallFinish_" + floor;
                trim.transform.position = Vector3.up * (floor - 6) * 3.05f;
                StaticCollision(trim, false);
            }
            var sunlight = new GameObject("Sun").AddComponent<Light>();
            sunlight.type = LightType.Directional;
            sunlight.color = new Color(1, .87f, .71f);
            sunlight.intensity = 1.1f;
            sunlight.shadows = LightShadows.Soft;
            sunlight.transform.rotation = Quaternion.Euler(42, 132, 0);
            sunlight.transform.SetParent(root.transform);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.38f, .42f, .46f);
            RenderSettings.fog = false;
            RenderSettings.skybox = null;

            var room = PointLight(root.transform, "ApartmentLight", P(3.5f,18.85f,19.5f), 1.8f,4.3f);
            PointLight(root.transform, "KitchenLight", P(2.65f,18.72f,22.65f),.35f,4.5f);
            for (int floor = 1; floor <= 10; floor++)
            {
                float level = floor == 1 ? 0 : 4.2f + (floor - 2) * 3.05f;
                float ceiling = floor == 1 ? 3.84f : level + 2.7f;
                foreach (var xy in new[] {new Vector2(2.8f,-2.6f),new Vector2(6.35f,-1.2f),
                    new Vector2(7.69f,4),new Vector2(7.69f,12),new Vector2(7.69f,20),
                    new Vector2(-4,-7.69f),new Vector2(-12,-7.69f),new Vector2(-20,-7.69f)})
                    PointLight(root.transform, "HallLight_" + floor, P(xy.x,ceiling,xy.y),1.2f,6.7f);
            }
            var camera = new GameObject("Overview").AddComponent<Camera>();
            camera.transform.SetParent(root.transform);
            camera.transform.position = P(5.9f,18.08f,17.4f);
            camera.transform.LookAt(P(2.7f,17.8f,20.5f));
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.54f,.64f,.72f);
            session.overview = camera;

            var doors = Model("doors", root.transform);
            int count = 0;
            foreach (var filter in doors.GetComponentsInChildren<MeshFilter>())
            {
                string id = filter.name;
                if (id != "ApartmentDoor" && id != "BathroomDoor" && !id.StartsWith("StairDoor")) continue;
                if (id.Contains("Handle")) continue;
                var target = filter.gameObject.AddComponent<VCLInteractable>();
                target.interactionId = id;
                target.isDoor = true;
                target.state = true;
                target.width = filter.sharedMesh.bounds.size.x;
                target.closedDelta = Mathf.DeltaAngle(filter.transform.localEulerAngles.y,
                    id == "ApartmentDoor" ? 90 : id == "BathroomDoor" ? 180 : -270);
                var box = filter.gameObject.AddComponent<BoxCollider>();
                box.center = filter.sharedMesh.bounds.center;
                box.size = filter.sharedMesh.bounds.size;
                count++;
            }
            if (count != 12) throw new InvalidOperationException("Expected 12 doors, received " + count);
            var lightSwitch = Prop(root.transform, "LightSwitch", P(6.4f,17.75f,21.89f),new Vector3(.17f,.22f,.20f));
            lightSwitch.targetLight = room;
            var tap = Prop(root.transform,"Tap",P(1.58f,17.58f,23.64f),new Vector3(.25f,.25f,.34f));
            tap.state = false;
            var water = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            water.name = "WaterStream";
            water.transform.SetParent(root.transform);
            water.transform.position = P(1.58f,17.475f,23.60f);
            water.transform.localScale = new Vector3(.021f,.125f,.021f);
            UnityEngine.Object.DestroyImmediate(water.GetComponent<Collider>());
            var waterMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            waterMaterial.color = new Color(.57f,.81f,.86f);
            AssetDatabase.CreateAsset(waterMaterial, Root + "/Water.mat");
            water.GetComponent<Renderer>().sharedMaterial = waterMaterial;
            water.SetActive(false);
            tap.water = water;
            Prop(root.transform,"Computer",P(4.70f,17.54f,16.49f),new Vector3(.63f,.38f,.17f)).inspection =
                "Bản tin Cần Thơ · 2030\nNhiều tuyến đường đang ùn tắc. Thành phố đề nghị cư dân ở trong nhà, chờ thông báo tiếp theo.";
            Prop(root.transform,"Parcels",P(2.04f,17.29f,21.32f),new Vector3(.37f,.24f,.28f)).inspection =
                "Đơn hàng của Mỹ\nHai kiện đã dán nhãn. Người giao hàng chưa tới lấy.";

            var probe = new GameObject("LiftReflection").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(root.transform);
            probe.transform.position = P(4.8f,17.9f,-2.4f);
            probe.size = new Vector3(9,2.95f,8.2f);
            probe.boxProjection = true;
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;

            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (pipeline) pipeline.msaaSampleCount = 2;
            PlayerSettings.productName = "Vùng Cách Ly";
            PlayerSettings.companyName = "HienNam";
            PlayerSettings.runInBackground = true;
            VCLStylizedAssets.Apply(root);
            string scenePath = Root + "/Scenes/ChapterOne.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath,true) };
            PrefabUtility.SaveAsPrefabAsset(root,Root + "/Prefabs/ChapterOne.prefab");
            AssetDatabase.SaveAssets();
            Debug.Log("VCL MIGRATION: scene ready, 12 doors, 4 props, rig and lights.");
        }

        static GameObject Model(string name, Transform parent)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Art/" + name + ".glb");
            if (!source) throw new InvalidOperationException("Missing model: " + name);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
            instance.transform.SetParent(parent, false);
            return instance;
        }
        static void StaticCollision(GameObject model, bool building)
        {
            var filters = model.GetComponentsInChildren<MeshFilter>();
            bool proxy = building && filters.Any(m=>m.name.Contains("colonly"));
            foreach (var filter in filters)
            {
                bool collisionOnly = filter.name.Contains("colonly");
                if (collisionOnly && filter.TryGetComponent<Renderer>(out var renderer)) renderer.enabled = false;
                if (!proxy || collisionOnly)
                {
                    var collider = filter.gameObject.AddComponent<MeshCollider>();
                    collider.sharedMesh = filter.sharedMesh;
                }
                GameObjectUtility.SetStaticEditorFlags(filter.gameObject,StaticEditorFlags.BatchingStatic);
            }
        }
        static Light PointLight(Transform parent,string name,Vector3 position,float intensity,float range)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent);
            obj.transform.position = position;
            var light = obj.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = range;
            light.intensity = intensity;
            light.color = new Color(1,.91f,.78f);
            light.shadows = LightShadows.None;
            return light;
        }
        static VCLInteractable Prop(Transform parent,string id,Vector3 position,Vector3 size)
        {
            var obj = new GameObject(id);
            obj.transform.SetParent(parent);
            obj.transform.position = position;
            var collider = obj.AddComponent<BoxCollider>();
            collider.size = size;
            collider.isTrigger = true;
            var prop = obj.AddComponent<VCLInteractable>();
            prop.interactionId = id;
            return prop;
        }
    }
}
