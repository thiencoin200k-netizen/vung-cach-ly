using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace VungCachLy.Editor
{
    public static partial class VCLHomeFurnishings
    {
        [Serializable] class Manifest { public string[] hidden; public Panel[] actions; }
        [Serializable] class Panel { public string id,noun,verb,reverse,message; public float[] p,travel; public float turn; }
        const string Art="Assets/VungCachLy/Art/";
        static Vector3 V(float[] a)=>new Vector3(a[0],a[1],a[2]);
        static AudioClip Sound(string n)=>AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/VungCachLy/Audio/Home/"+n+".wav");
        static GameObject Node(Transform parent,string n,Vector3 at)
        {
            var o=new GameObject(n);o.transform.SetParent(parent,false);o.transform.position=at;return o;
        }
        static BoxCollider Solid(MeshFilter m)
        {
            var box=m.GetComponent<BoxCollider>();
            if(!box)box=m.gameObject.AddComponent<BoxCollider>();
            box.center=m.sharedMesh.bounds.center;
            box.size=Vector3.Max(m.sharedMesh.bounds.size,Vector3.one*.009f);
            return box;
        }
        static VCLInteractable Target(GameObject o,string id,string off,string on,string audio)
        {
            var t=o.GetComponent<VCLInteractable>()??o.AddComponent<VCLInteractable>();
            t.interactionId=id;t.state=false;
            var a=o.AddComponent<VCLHomeAction>();
            a.whenOff=off;a.whenOn=on;a.sound=Sound(audio);t.household=a;
            return t;
        }
        static MeshFilter[] Matching(MeshFilter[] meshes,string prefix)
            => meshes.Where(m=>m.name.StartsWith(prefix,StringComparison.Ordinal)).ToArray();
        static VCLInteractable Assembly(Transform kit,string id,MeshFilter[] parts,Vector3 pivot,string off,string on,string sound)
        {
            if(parts.Length==0)throw new InvalidOperationException("Empty assembly "+id);
            var o=Node(kit,id,pivot);
            foreach(var f in parts){Solid(f);f.transform.SetParent(o.transform,true);}
            return Target(o,id,off,on,sound);
        }
        static VCLInteractable Portable(Transform kit,string id,MeshFilter[] parts,string noun,string description)
        {
            var bounds=parts[0].GetComponent<Renderer>().bounds;
            foreach(var f in parts)bounds.Encapsulate(f.GetComponent<Renderer>().bounds);
            var anchor=Node(kit,id,bounds.center);
            var t=Target(anchor,id,"Nhặt "+noun,"Đặt lại "+noun,"Switch");
            var visual=Node(anchor.transform,"Visual",bounds.center);
            foreach(var f in parts)
            {
                var b=f.GetComponent<BoxCollider>();if(b)UnityEngine.Object.DestroyImmediate(b);
                f.transform.SetParent(visual.transform,true);
            }
            var box=anchor.AddComponent<BoxCollider>();box.isTrigger=true;
            box.size=Vector3.Max(bounds.size+Vector3.one*.014f,new Vector3(.045f,.038f,.045f));
            t.household.portableVisual=visual.transform;t.household.detail=description;
            t.household.onMessage=description;return t;
        }
        static Light Lamp(Transform parent,string name,Vector3 at,float strength,float range,Color color)
        {
            var l=Node(parent,name,at).AddComponent<Light>();l.type=LightType.Point;l.range=range;
            l.color=color;l.intensity=strength;l.shadows=LightShadows.None;return l;
        }
        static void Screen(VCLInteractable item,Renderer surface,Vector3 normal,string label)
        {
            var board=Node(surface.transform,"Screen content",surface.bounds.center+normal*.012f);
            board.transform.rotation=Quaternion.LookRotation(-normal,Vector3.up);
            // Put text under an unscaled parent; the imported panel can carry a nonuniform scale.
            board.transform.SetParent(item.transform,true);
            board.transform.localScale=Vector3.one;
            var caption=board.AddComponent<TextMesh>();caption.text=label;
            caption.fontSize=42;caption.characterSize=.021f;caption.anchor=TextAnchor.MiddleCenter;
            caption.alignment=TextAlignment.Center;caption.color=new Color(.76f,.93f,.86f);
            item.household.indicator=board;board.SetActive(false);
        }
        public static void Apply(GameObject root,Transform map)
        {
            var home=map.Find("Home0603");
            if(home.Find("Household")){ApplyAmenities(root,map,home);return;}
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(Art+"Home0603-Furnishings.glb");
            if(!source)throw new InvalidOperationException("Import Home0603-Furnishings.glb.");
            var manifest=JsonUtility.FromJson<Manifest>(File.ReadAllText("SourceArt/Home0603-furnishings.json"));
            var original=map.GetComponentsInChildren<MeshFilter>().Where(m=>!m.transform.IsChildOf(home)).ToDictionary(m=>m.name);
            var rooms=home.GetComponentsInChildren<MeshFilter>().ToLookup(f=>f.name);
            foreach(var n in manifest.hidden)if(!original.ContainsKey(n))throw new InvalidOperationException(n);
            var obj=(GameObject)PrefabUtility.InstantiatePrefab(source);
            PrefabUtility.UnpackPrefabInstance(obj,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            obj.transform.SetParent(home,false);obj.name="Household";
            var kit=obj.transform;
            var meshes=kit.GetComponentsInChildren<MeshFilter>();
            foreach(var n in manifest.hidden)original[n].gameObject.SetActive(false);
            foreach(var m in meshes)Solid(m);
            foreach(var p in manifest.actions)
            {
                var pieces=Matching(meshes,p.id+"_").ToList();
                if(p.id=="Fridge")pieces.AddRange(Matching(meshes,"FridgeReminder_"));
                var t=Assembly(kit,p.id,pieces.ToArray(),V(p.p),p.verb+" "+p.noun,p.reverse+" "+p.noun,
                    p.id=="CutleryDrawer"?"Drawer":p.id=="Fridge"||p.id=="Freezer"?"Fridge":"Latch");
                t.household.checkClearance=true;t.household.travel=V(p.travel);t.household.turn=Vector3.up*p.turn;
                if(p.id=="Fridge")
                {
                    t.household.detail="Tờ giấy trên cửa ghi “Nhớ mua trứng, rau và gạo khi tan làm.”";
                    t.household.linkedLight=Lamp(kit,"Fridge interior",new Vector3(-3.69f,17.4f,22),.85f,.8f,new Color(.83f,.94f,1));
                    t.household.linkedLight.enabled=false;
                }
            }
            Portable(kit,"Knife",Matching(meshes,"Knife_"),"dao làm bếp","Dao gọt thường dùng của căn 0603.");
            Portable(kit,"Phone",Matching(meshes,"Phone_"),"điện thoại","Điện thoại của Thiên. Pin còn 67%.");
            Portable(kit,"Keys",Matching(meshes,"Keys_"),"chìa khóa","Chìa căn 0603 và thẻ gửi xe.");
            Portable(kit,"Remote",Matching(meshes,"Remote_"),"điều khiển TV","Điều khiển TV ở phòng khách.");
            Portable(kit,"Milk",Matching(meshes,"Grocery milk"),"hộp sữa","Trong ngăn mát chỉ còn một hộp sữa.");
            var doc=Assembly(kit,"ShippingNote",Matching(meshes,"ShippingNote_"),new Vector3(-2.12f,17.18f,22.12f),"Đọc phiếu gửi","Gấp phiếu gửi","Switch");
            doc.household.onMessage="Phiếu gửi của Mỹ · Ninh Kiều, Cần Thơ · một kiện chờ lấy.";
            doc.household.detail=doc.household.onMessage;
            var existing=root.GetComponentsInChildren<VCLInteractable>().ToDictionary(t=>t.interactionId);
            var monitor=original["LCD"].GetComponent<Renderer>();
            var computer=Target(existing["Computer"].gameObject,"Computer","Bật máy tính","Tắt máy tính","Chime");
            computer.household.detail=computer.inspection;computer.household.onMessage=computer.inspection;
            Screen(computer,monitor,Vector3.forward,"CẦN THƠ 2030\nBản tin buổi sáng");
            var tvMesh=original["TV • màn"];
            var tv=Assembly(kit,"Television",new[]{tvMesh},tvMesh.GetComponent<Renderer>().bounds.center,"Bật TV","Tắt TV","Chime");
            Screen(tv,tvMesh.GetComponent<Renderer>(),Vector3.left,"THÀNH PHỐ CẦN THƠ\nBản tin sáng   •   06:30");
            tv.household.detail="Bản tin địa phương đang cập nhật tình hình sáng nay.";
            foreach(var sw in new[]{new[]{"BedroomSwitch","Bedroom fixture light","phòng ngủ"},new[]{"BathSwitch","Bathroom fixture light","phòng tắm"},
                new[]{"KitchenSwitch","KitchenLight","bếp"},new[]{"BalconySwitch","Balcony wall light","ban công"}})
            {
                var parts=Matching(meshes,sw[0]+"_");
                var target=Assembly(kit,sw[0],parts,parts[0].GetComponent<Renderer>().bounds.center,"Bật đèn "+sw[2],"Tắt đèn "+sw[2],"Switch");
                var l=root.GetComponentsInChildren<Light>().FirstOrDefault(x=>x.name==sw[1]);
                if(!l)l=Lamp(kit,sw[1],new Vector3(.24f,18.35f,23.25f),.8f,2.6f,new Color(1,.84f,.65f));
                target.state=sw[0]!="BalconySwitch";target.household.linkedLight=l;l.enabled=target.state;
            }
            var bedside=rooms["Bedside lamp shade"].Single();
            var deskLamp=Assembly(kit,"BedsideLamp",new[]{bedside},bedside.GetComponent<Renderer>().bounds.center,
                "Bật đèn đầu giường","Tắt đèn đầu giường","Switch");
            deskLamp.household.linkedLight=Lamp(kit,"Bedside glow",new Vector3(-2.32f,17.19f,16.6f),.9f,2.3f,new Color(1,.72f,.46f));
            deskLamp.household.linkedLight.enabled=false;
            // Only rebuild the legacy static chunks; all parts of the authored kit have their own collisions.
            VCLHomeArchitecture.BakeStaticCollision(map);
            ApplyAmenities(root,map,home);
            Physics.SyncTransforms();
        }
    }
}
