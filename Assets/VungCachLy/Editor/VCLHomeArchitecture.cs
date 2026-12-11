using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace VungCachLy.Editor
{
    public static class VCLHomeArchitecture
    {
        [Serializable] class Layout { public Edit[] changes; }
        [Serializable] class Edit { public string name; public bool hide; public float[] old, dest; public float yaw; }
        const string Art = "Assets/VungCachLy/Art/";
        static Vector3 Pos(float[] p) => new Vector3(p[0],p[1],p[2]);

        [MenuItem("Vùng Cách Ly/Căn 0603/Áp dụng kiến trúc")]
        public static void Install()
        {
            var session = UnityEngine.Object.FindAnyObjectByType<VCLSession>();
            if (!session || session.gameObject.scene.name != "ChapterOne" || EditorApplication.isPlaying)
                throw new InvalidOperationException("Open ChapterOne in Edit mode first.");
            Apply(session.gameObject);
            EditorSceneManager.MarkSceneDirty(session.gameObject.scene);
            if (!EditorSceneManager.SaveScene(session.gameObject.scene)) throw new IOException("Scene save failed.");
            PrefabUtility.SaveAsPrefabAsset(session.gameObject,"Assets/VungCachLy/Prefabs/ChapterOne.prefab");
            AssetDatabase.SaveAssets();
        }

        public static void Apply(GameObject root)
        {
            var map = root.transform.Find("HienNam_Optimized");
            if (!map) throw new InvalidOperationException("Optimized apartment missing.");
            if (map.Find("Home0603")) { VCLHomeFurnishings.Apply(root,map); return; }
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Art+"Home0603.glb");
            if (!source) throw new InvalidOperationException("Import Home0603.glb before applying architecture.");
            var layout = JsonUtility.FromJson<Layout>(File.ReadAllText("SourceArt/Home0603-layout.json"));
            var originals = map.GetComponentsInChildren<MeshRenderer>().ToDictionary(r=>r.name);
            var missing = layout.changes.Where(e=>!originals.ContainsKey(e.name)).Select(e=>e.name).ToArray();
            if (missing.Length>0) throw new InvalidOperationException("Missing source geometry: "+string.Join(", ",missing));
            foreach (var e in layout.changes)
            {
                var t=originals[e.name].transform;
                if (e.hide) t.gameObject.SetActive(false);
                else
                {
                    t.RotateAround(Pos(e.old),Vector3.up,e.yaw);
                    t.position+=Pos(e.dest)-Pos(e.old);
                }
            }
            BakeStaticCollision(map);
            var kit=(GameObject)PrefabUtility.InstantiatePrefab(source);
            PrefabUtility.UnpackPrefabInstance(kit,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            kit.transform.SetParent(map,false); kit.name="Home0603";
            var meshes=kit.GetComponentsInChildren<MeshFilter>();
            foreach(var f in meshes)
            {
                if (f.name.StartsWith("Street ") || f.name.StartsWith("Distant ") ||
                    f.name.Contains("curtain") || f.name.Contains("Curtain") || f.name.Contains("Drain ") ||
                    f.name.Contains("Folded ")) continue;
                var box=f.gameObject.AddComponent<BoxCollider>();
                box.center=f.sharedMesh.bounds.center; box.size=Vector3.Max(f.sharedMesh.bounds.size,Vector3.one*.008f);
            }
            // Continuous rail contact avoids camera and player threading between individual bars.
            var guard=new GameObject("Balcony guard collision"); guard.transform.SetParent(kit.transform,false);
            guard.transform.position=new Vector3(1.375f,16.995f,19.99f);
            guard.AddComponent<BoxCollider>().size=new Vector3(.055f,1.12f,7.95f);
            foreach(var z in new[]{16.04f,23.94f})
            {
                var end=new GameObject("Balcony end collision"); end.transform.SetParent(kit.transform,false);
                end.transform.position=new Vector3(.70f,16.995f,z);
                end.AddComponent<BoxCollider>().size=new Vector3(1.42f,1.12f,.055f);
            }
            BindPanel(kit,meshes,"BalconySlider","Slider_",new Vector3(-.036f,16.47f,19.56f),Vector3.forward*1.63f,Vector3.zero,"cửa ban công");
            BindPanel(kit,meshes,"BedroomWindow","Window_",new Vector3(-.036f,17.33f,17.04f),Vector3.forward*1.05f,Vector3.zero,"cửa sổ phòng ngủ");
            BindPanel(kit,meshes,"BedroomDoor","BedroomDoor_",new Vector3(-2.65f,16.435f,19.42f),Vector3.zero,Vector3.up*88,"cửa phòng ngủ");
            var diffuser=originals["Tán quang"];
            var rim=originals["Đèn ốp trần"];
            foreach (var r in new[]{diffuser,rim})
            {
                var copy=UnityEngine.Object.Instantiate(r.gameObject,kit.transform);
                copy.transform.position+=new Vector3(-2.65f,0,.55f);
            }
            var bedroom=new GameObject("Bedroom fixture light"); bedroom.transform.SetParent(kit.transform,false);
            SetFixture(bedroom.AddComponent<Light>(),new Vector3(-2.10f,19.05f,18),1.75f);
            for (int i=0;i<2;i++)
            {
                var lamp=root.GetComponentsInChildren<Light>().First(l=>l.name==(i==0?"ApartmentLight":"KitchenLight"));
                SetFixture(lamp,i==0?new Vector3(-4.75f,19.05f,18.55f):new Vector3(-4.40f,19.05f,21.10f),i==0?2.8f:2.35f);
            }
            var bath=new GameObject("Bathroom fixture light"); bath.transform.SetParent(kit.transform,false);
            SetFixture(bath.AddComponent<Light>(),new Vector3(-5.5f,19.05f,22.80f),1.8f);
            VCLHomeFurnishings.Apply(root,map);
            Physics.SyncTransforms();
        }

        internal static void BakeStaticCollision(Transform map)
        {
            var home=map.Find("Home0603");
            var chunks=map.Find("Collision");
            var oldChunks=chunks.GetComponentsInChildren<MeshCollider>(true).ToDictionary(c=>c.name);
            foreach(var c in oldChunks.Values) c.enabled=false;
            var filters=map.GetComponentsInChildren<MeshFilter>().Where(f=>(!home || !f.transform.IsChildOf(home)) && VCLStylizedAssets.IsSolid(f));
            foreach(var group in filters.GroupBy(f=>{
                var p=f.GetComponent<Renderer>().bounds.center;
                return "Chunk_"+Mathf.FloorToInt(p.x/8)+"_"+Mathf.FloorToInt(p.y/3.05f)+"_"+Mathf.FloorToInt(p.z/8);
            }))
            {
                MeshCollider target;
                if (!oldChunks.TryGetValue(group.Key,out target))
                {
                    var go=new GameObject(group.Key); go.transform.SetParent(chunks,false);
                    target=go.AddComponent<MeshCollider>();
                }
                target.sharedMesh=VCLStylizedAssets.SaveMesh(VCLStylizedAssets.Combine(group,target.transform),group.Key);
                target.enabled=true;
            }
        }

        static void BindPanel(GameObject kit,MeshFilter[] meshes,string id,string prefix,Vector3 hinge,Vector3 travel,Vector3 turn,string noun)
        {
            var pivot=new GameObject(id);
            pivot.transform.SetParent(kit.transform,false); pivot.transform.position=hinge;
            foreach(var f in meshes.Where(m=>m.name.StartsWith(prefix,StringComparison.Ordinal)))
                f.transform.SetParent(pivot.transform,true);
            if (pivot.transform.childCount==0) throw new InvalidOperationException("No panels for "+id);
            var action=pivot.AddComponent<VCLHomeAction>(); action.travel=travel; action.turn=turn;
            action.checkClearance=true; action.whenOff="Mở "+noun; action.whenOn="Đóng "+noun;
            var item=pivot.AddComponent<VCLInteractable>(); item.interactionId=id; item.state=false; item.household=action;
        }

        static void SetFixture(Light light,Vector3 p,float intensity)
        {
            light.transform.SetPositionAndRotation(p,Quaternion.Euler(90,0,0));
            light.type=LightType.Spot; light.spotAngle=120; light.innerSpotAngle=76;
            light.range=4.2f; light.intensity=intensity; light.color=new Color(1,.91f,.78f);
            light.shadows=LightShadows.Soft; light.shadowNearPlane=.08f;
        }
    }
}