using System;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace VungCachLy.Editor
{
    public static partial class VCLHomeFurnishings
    {
        static void ApplyAmenities(GameObject root,Transform map,Transform home)
        {
            if(home.Find("Fixtures")) return;
            var src=AssetDatabase.LoadAssetAtPath<GameObject>(Art+"Home0603-Fixtures.glb");
            if(!src)throw new InvalidOperationException("Import Home0603-Fixtures.glb first.");
            var pack=(GameObject)PrefabUtility.InstantiatePrefab(src);
            PrefabUtility.UnpackPrefabInstance(pack,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            var kit=pack.transform;kit.SetParent(home,false);kit.name="Fixtures";
            var props=kit.GetComponentsInChildren<MeshFilter>();
            var all=map.GetComponentsInChildren<MeshFilter>().ToLookup(f=>f.name);
            MeshFilter M(string name)=>all[name].First();
            var items=root.GetComponentsInChildren<VCLInteractable>().ToDictionary(t=>t.interactionId);
            VCLInteractable Group(string id,MeshFilter[] members,Vector3 pivot,string off,string on,string audio)
                =>Assembly(kit,id,members,pivot,off,on,audio);
            VCLInteractable Toggle(string id,MeshFilter[] members,string noun,string audio)
                =>Group(id,members,members[0].GetComponent<Renderer>().bounds.center,"Bật "+noun,"Tắt "+noun,audio);
            VCLHomeAction Moving(string id,MeshFilter[] members,Vector3 pivot,string noun,Vector3 turn,Vector3 travel)
            {
                var h=Group(id,members,pivot,"Mở "+noun,"Đóng "+noun,travel==Vector3.zero?"Latch":"Drawer").household;
                h.turn=turn;h.travel=travel;h.checkClearance=true;return h;
            }
            foreach(var f in props)if(!f.name.Contains("stream")) Solid(f);
            foreach(var n in new[]{"Lavabo • tủ treo","Bedside chest","Giá giày","Kệ TV","Kệ TV • hộc"})M(n).gameObject.SetActive(false);
            Moving("Vanity",Matching(props,"VanityDoor_"),new Vector3(-5.997f,16.96f,22.15f),"tủ lavabo",Vector3.up*86,Vector3.zero);
            Moving("BedDrawer",Matching(props,"BedDrawer_").Concat(new[]{M("Bedside drawer")}).ToArray(),
                new Vector3(-2.32f,16.75f,16.7f),"ngăn kéo đầu giường",Vector3.zero,Vector3.forward*.31f);
            Moving("ShoeStorage",new[]{M("Cánh tủ giày"),M("Tay nắm tủ")},new Vector3(-6.05f,16.72f,19.20f),"tủ giày",Vector3.up*84,Vector3.zero);
            Moving("MediaStorage",Matching(props,"MediaDoor_"),new Vector3(-3.496f,16.72f,18.04f),"hộc kệ TV",Vector3.up*86,Vector3.zero);
            Moving("Wardrobe",new[]{M("Wardrobe panel 0")},new Vector3(-1.17f,17.44f,18.82f),"tủ quần áo",Vector3.zero,Vector3.right*.665f);
            foreach(var prefix in new[]{"BedroomCurtain","LivingCurtain"})
            {
                var member=M(prefix);var bb=member.GetComponent<Renderer>().bounds;
                var pivot=new Vector3(bb.center.x,bb.max.y,bb.max.z);
                var t=Group(prefix,new[]{member},pivot,"Kéo rèm lại","Vén rèm","Drawer");
                // Scale around the fixed end of the rail so the pleated cloth covers the opening.
                t.household.scaleOn=new Vector3(1,1,prefix=="BedroomCurtain"?6.1f:9.1f);
                foreach(var b in t.GetComponentsInChildren<BoxCollider>())b.isTrigger=true;
            }
            Moving("LaptopLid",new[]{M("Laptop • màn")},new Vector3(-5.22f,17.19f,16.50f),"nắp laptop",Vector3.right*87,Vector3.zero);
            var lid=kit.Find("LaptopLid").GetComponent<VCLHomeAction>();
            lid.whenOff="Gập laptop";lid.whenOn="Mở laptop";
            var laptop=Toggle("LaptopPower",new[]{M("Laptop • phím")},"laptop","Chime");
            laptop.household.onMessage="Lịch làm việc · Kiểm tra kết nối mạng căn 0603.";
            laptop.household.detail=laptop.household.onMessage;
            Screen(laptop,M("Laptop • màn").GetComponent<Renderer>(),Vector3.forward,"06:30\nLịch làm việc");
            // Keep the screen overlay on its lid throughout folding.
            laptop.household.indicator.transform.SetParent(M("Laptop • màn").transform,true);
            var router=Toggle("Router",new[]{M("Router")},"router","Switch");
            var leds=Node(kit,"Router status",M("Router").transform.position);
            foreach(var n in new[]{"LED mạng","LED mạng.001","LED mạng.002"})M(n).transform.SetParent(leds.transform,true);
            router.household.indicator=leds;router.household.detail="Ba đèn báo nguồn, đường truyền và Wi-Fi.";router.state=true;
            var lamp=Toggle("DeskLamp",Matching(props,"DeskLamp_"),"đèn bàn","Switch");
            lamp.household.linkedLight=Lamp(kit,"Desk task light",new Vector3(-4.27f,17.43f,16.51f),.8f,1.65f,new Color(1,.86f,.68f));
            lamp.household.linkedLight.enabled=false;
            foreach(var id in new[]{"Tap","LightSwitch"})
            {
                var old=items[id];var saved=old.state;
                var t=Target(old.gameObject,id,id=="Tap"?"Mở vòi bếp":"Bật đèn phòng khách",id=="Tap"?"Khóa vòi bếp":"Tắt đèn phòng khách",id=="Tap"?"Tap":"Switch");
                t.state=saved;t.household.indicator=old.water;t.household.linkedLight=old.targetLight;
                if(id=="Tap")t.household.loop=Sound("Water");
            }
            foreach(var door in items.Values.Where(i=>i.isDoor))door.latch=Sound("Latch");
            foreach(var n in new[]{"BedroomDoor","BedroomWindow","BalconySlider"})items[n].household.sound=Sound(n=="BedroomDoor"?"Latch":"Drawer");
            foreach(var val in new[]{new[]{"BasinTap","BasinTap_","Basin stream","vòi lavabo"},new[]{"Shower","ShowerTap_","Shower stream","vòi sen"}})
            {
                var flow=Toggle(val[0],Matching(props,val[1]),val[3],"Tap");
                var water=Node(kit,val[0]+" flow",flow.transform.position);
                foreach(var m in Matching(props,val[2]))m.transform.SetParent(water.transform,true);
                water.SetActive(false);flow.household.indicator=water;flow.household.loop=Sound("Water");
            }
            var flush=Group("Flush",new[]{M("Nút xả")},M("Nút xả").GetComponent<Renderer>().bounds.center,"Nhấn xả nước","Xả nước",
                "Flush");flush.household.travel=Vector3.down*.008f;flush.household.seconds=.16f;
            flush.household.pulse=true;
            var hood=Toggle("Hood",Matching(props,"Hood control"),"máy hút mùi","Switch");
            hood.household.loop=Sound("Fan");hood.household.indicator=M("Hood telltale").gameObject;hood.household.indicator.SetActive(false);
            var cooker=Toggle("RicePower",new[]{M("Công tắc nồi")},"nồi cơm","Switch");
            cooker.household.indicator=M("Cooker power lamp").gameObject;cooker.household.indicator.SetActive(false);
            Moving("RiceLid",new[]{M("Nắp nồi")},new Vector3(-3.77f,17.59f,22.94f),"nắp nồi cơm",Vector3.right*72,Vector3.zero);
            var lit=new Material(Shader.Find("Universal Render Pipeline/Lit"));lit.color=new Color(.62f,.155f,.06f);
            string path=Art+"Home0603-Heat.mat";
            var stored=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!stored){AssetDatabase.CreateAsset(lit,path);stored=lit;}else UnityEngine.Object.DestroyImmediate(lit);
            for(int i=0;i<2;i++){var m=M(i==0?"Vòng nhiệt":"Vòng nhiệt.001");
                var t=Toggle("Hob"+i,new[]{m},"vùng nấu "+(i+1),"Chime");t.household.illuminatedSurface=m.GetComponent<Renderer>();t.household.litMaterial=stored;}
            Portable(kit,"TeaCup",new[]{M("Tách trà"),M("Trà")},"tách trà","Tách trà còn lại trên bàn phòng khách.");
            var notebook=Group("Notebook",new[]{M("Sổ tay")},M("Sổ tay").GetComponent<Renderer>().bounds.center,"Đọc sổ tay","Gấp sổ tay","Switch");
            notebook.household.onMessage="Mỹ ghi: lấy kiện hàng, ghé chợ mua thực phẩm."; notebook.household.detail=notebook.household.onMessage;
            foreach(var entry in new[]{new[]{"SofaSeat","Sofa • đệm.001","sofa","90"},new[]{"DeskSeat","Ghế IT • đệm","ghế làm việc","180"},
                new[]{"DiningSeat1","Ghế • đệm","ghế ăn","270"},new[]{"DiningSeat2","Ghế • đệm.002","ghế ăn","270"},new[]{"BedSeat","Bed mattress","mép giường","0"}})
            {
                var m=M(entry[1]);var b=m.GetComponent<Renderer>().bounds;
                var at=new Vector3(b.center.x,b.max.y,b.center.z);
                if(entry[0]=="BedSeat")at.z=b.max.z-.11f;
                var t=Group(entry[0],new[]{m},at,"Ngồi xuống "+entry[2],"Đứng dậy","Drawer");
                t.household.seat=true;t.household.seatHeading=int.Parse(entry[3]);t.household.seatSurface=at;
            }
            VCLHomeArchitecture.BakeStaticCollision(map);Physics.SyncTransforms();
        }
    }
}
