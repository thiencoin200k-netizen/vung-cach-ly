"""Author the functional kitchen fitted to the existing 0603 model; run with Blender -b."""
import bpy, bmesh, json, math
from pathlib import Path
from mathutils import Vector
root=Path(__file__).resolve().parents[1]
bpy.ops.wm.open_mainfile(filepath=str(root/'SourceArt/Home0603.blend'))
scene=bpy.context.scene
collection=bpy.data.collections.new('0603 • cuisine et objets personnels')
scene.collection.children.link(collection)
parts=[]; hidden=[]; actions=[]
def mat(name):return bpy.data.materials['0603 '+name]
oak=mat('Gỗ tần bì'); edge=mat('Cạnh gỗ mềm'); enamel=mat('Men ngà'); steel=mat('Inox')
black=mat('Nhựa nhám'); green=mat('Vải xô xanh'); paper=mat('Linen'); dark=mat('Nhôm sơn'); clay=mat('Gỗ tần bì')
def box(name,x,y,z,w,h,d,material,bevel=.005):
    mesh=bpy.data.meshes.new(name)
    bm=bmesh.new(); bmesh.ops.create_cube(bm,size=1)
    for v in bm.verts:v.co.x*=w;v.co.y*=d;v.co.z*=h
    if bevel:bmesh.ops.bevel(bm,geom=list(bm.edges),offset=min(bevel,min(w,h,d)*.36),segments=2,affect='EDGES')
    bm.normal_update();bm.to_mesh(mesh);bm.free();mesh.materials.append(material)
    obj=bpy.data.objects.new(name,mesh);collection.objects.link(obj);obj.location=(-x,-z,y);parts.append(obj);return obj
def hide(prefix):
    matches=[o for o in scene.objects if o.type=='MESH' and (o.name==prefix or o.name.startswith(prefix+'.'))]
    if not matches:raise ValueError(prefix)
    for o in matches:o.hide_render=True;o.hide_set(True);hidden.append(o.name)
def action(id,noun,point,turn=0,travel=(0,0,0),verb='Mở',reverse='Đóng',message=''):
    actions.append(dict(id=id,noun=noun,p=list(point),turn=turn,travel=list(travel),verb=verb,reverse=reverse,message=message))
# Keep the original toe kicks, worktops and sink; the original solid carcasses cannot open.
for n in ('Tủ lạnh','Cánh tủ lạnh','Tay mở tủ lạnh','Bếp • thùng tủ','Bếp • cánh dưới','Bếp • cánh góc','Bếp • mặt tủ treo','Bếp • tủ treo','Bếp • tay nắm • cụm T06','Ghế • chân • cụm T06'):
    hide(n)
for n in ('Ghế • đệm.001','Ghế • đệm.003','Ghế • tựa.001','Ghế • tựa.003'):hide(n)
for z in (21.30,22.12):
    for dx in (-.16,.16):
        for dz in (-.16,.16):box('Dining chair leg',-1.4+dx,16.65,z+dz,.043,.43,.043,oak)
# Fridge liner opens to +X. The top and bottom doors have independent hinges.
for z in (21.655,22.305):box('Fridge enamel side',-3.785,17.38,z,.66,1.87,.045,enamel,.018)
box('Fridge insulated back',-4.093,17.38,21.98,.055,1.87,.62,enamel)
for y in (16.48,17.52,18.28):box('Fridge liner crosspiece',-3.78,y,21.98,.65,.057,.64,enamel)
for y in (16.70,17.04,17.80):box('Fridge shelf',-3.78,y,21.98,.52,.022,.58,steel)
for id,y,height,label in [('Fridge',17.00,.99,'ngăn mát'),('Freezer',17.91,.75,'ngăn đông')]:
    box(id+'_panel',-3.43,y,21.98,.061,height,.654,enamel,.022)
    box(id+'_grip',-3.38,y+.08,22.22,.055,.24,.035,dark,.014)
    action(id,label,(-3.43,y,21.65),turn=92)
for i,x in enumerate((-1.08,-1.72,-2.36,-3,-3.64)):
    left=x-.32
    box('Lower cabinet gable',left,16.91,23.55,.033,.73,.65,oak)
    for y in (16.575,16.91):box('Lower cabinet shelf',x,y,23.55,.61,.031,.62,edge)
    box('Cabinet back',x,16.91,23.855,.63,.70,.025,oak)
    id='CutleryDrawer' if i==0 else 'BaseCupboard'+str(i)
    if i==0:
        box(id+'_front',x,17.126,23.20,.61,.225,.04,edge)
        box(id+'_tray',x,17.045,23.49,.57,.028,.51,oak)
        for dx in (-.276,.276):box(id+'_cheek',x+dx,17.10,23.49,.019,.13,.52,oak)
        box(id+'_back',x,17.10,23.745,.56,.13,.02,oak)
        box(id+'_spoon',x+.13,17.075,23.45,.035,.012,.17,steel)
        action(id,'ngăn kéo muỗng đũa',(x,17.1,23.2),travel=(0,0,-.44),verb='Kéo',reverse='Đẩy')
        id='BaseCupboard0';y=16.79;h=.418
    else:y=16.91;h=.65
    box(id+'_front',x,y,23.20,.61,h,.04,edge,.011)
    box(id+'_grip',x+.19,y+h*.33,23.163,.14,.022,.036,dark)
    action(id,'tủ bếp',(x+.295 if i==4 else left+.024,y,23.20),turn=-88 if i==4 else 88)
box('Lower cabinet end',-.76,16.91,23.55,.035,.73,.65,oak)
for i,x in enumerate((-1.16,-1.92,-3.50)):
    for dx in (-.353,.353):box('Upper cabinet side',x+dx,18.58,23.68,.033,.71,.4,oak)
    for y in (18.245,18.55,18.913):box('Upper cabinet shelf',x,y,23.68,.68,.032,.4,edge)
    id='UpperCupboard'+str(i)
    box(id+'_front',x,18.58,23.458,.698,.663,.035,edge,.012)
    box(id+'_pull',x+.23,18.31,23.433,.11,.02,.03,dark)
    action(id,'tủ treo',(x-.333,18.58,23.458),turn=90)
for i,z in enumerate((22.55,22.99)):
    for dz in (-.208,.208):box('Corner cabinet side',-3.78,16.9,z+dz,.54,.71,.024,oak)
    box('Corner cabinet shelf',-3.78,16.68,z,.54,.033,.39,edge)
    id='CornerCupboard'+str(i)
    box(id+'_front',-3.48,16.90,z,.034,.65,.401,edge)
    box(id+'_pull',-3.451,17.11,z+.12,.034,.021,.09,dark)
    action(id,'tủ góc',(-3.48,16.90,z-.195),turn=85)
# Restrained evidence of everyday life and the two occupations.
box('Chopping board',-.99,17.348,23.51,.39,.034,.28,oak,.019)
box('Knife_blade',-1.028,17.373,23.51,.155,.008,.041,steel)
box('Knife_handle',-.895,17.377,23.51,.112,.018,.026,dark)
box('Phone_shell',-4.76,16.85,18.39,.078,.014,.151,black,.007)
box('Phone_display',-4.76,16.858,18.39,.067,.004,.134,dark)
box('Remote_body',-4.74,16.85,18.78,.049,.019,.155,dark)
for dz in (-.043,.003,.043):box('Remote_key',-4.74,16.864,18.78+dz,.032,.009,.018,enamel)
box('Keys_fob',-6.25,17.035,19.74,.046,.014,.055,clay)
for dx in (-.013,.011):box('Keys_brass',-6.25+dx,17.032,19.79,.014,.009,.073,steel)
box('Packing carton',-2.02,17.27,21.27,.33,.20,.23,oak)
box('Packing tape',-2.02,17.373,21.27,.05,.007,.23,paper)
box('ShippingNote_page',-2.12,17.175,22.12,.17,.005,.218,paper)
box('FridgeReminder_note',-3.394,17.22,21.9,.004,.145,.12,paper)
box('Grocery milk',-3.61,17.205,22.13,.083,.30,.085,enamel)
box('Grocery milk cap',-3.61,17.365,22.13,.048,.018,.043,green)
box('Keyboard base',-4.68,17.183,16.69,.42,.029,.145,dark)
for i in range(4):box('Keyboard row',-4.68,17.2,16.645+i*.026,.375,.009,.013,black)
box('Mouse shell',-4.36,17.192,16.69,.059,.043,.102,dark,.019)
for id,x,y,z in [('BathSwitch',-5.59,17.68,21.84),('BedroomSwitch',-1.59,17.68,19.512),('KitchenSwitch',-.54,17.78,23.86),('BalconySwitch',-.095,17.7,23.27)]:
    box(id+'_plate',x,y,z,.105,.119,.039,enamel,.008)
    box(id+'_rocker',x,y,z-.023,.069,.072,.02,green)
# Small wall-mounted fittings and room-specific surfaces; this pack uses the same master file.
item_start=len(parts)
def disc(name,x,y,z,r,h,material,n=16):
    mesh=bpy.data.meshes.new(name);bm=bmesh.new()
    bmesh.ops.create_cone(bm,cap_ends=True,cap_tris=False,segments=n,radius1=r,radius2=r,depth=h)
    bm.to_mesh(mesh);bm.free();mesh.materials.append(material)
    obj=bpy.data.objects.new(name,mesh);collection.objects.link(obj);obj.location=(-x,-z,y);parts.append(obj);return obj
# Open-backed cabinets expose a physical shelf instead of revealing a solid block.
for x in (-6.40,-6.035):
    box('Vanity shell side',x,16.96,22.47,.03,.41,.68,oak)
for y in (16.78,17.14):
    box('Vanity shell shelf',-6.21,y,22.47,.38,.025,.68,oak)
box('VanityDoor_leaf',-5.997,16.96,22.47,.035,.35,.64,edge)
box('VanityDoor_pull',-5.967,17.05,22.68,.045,.024,.105,dark)
for z in (22.33,22.45):disc('Vanity toiletry',-6.15,16.87,z,.031,.14,enamel)
# Shallow bedside drawer within an open carcass.
for x in (-2.525,-2.115):box('Bed cabinet side',x,16.675,16.43,.024,.46,.50,oak)
for y in (16.45,16.68,16.90):box('Bed cabinet shelf',-2.32,y,16.43,.42,.026,.50,edge)
box('BedDrawer_tray',-2.32,16.70,16.44,.38,.025,.43,oak)
for x in (-2.505,-2.135):box('BedDrawer_side',x,16.75,16.44,.019,.10,.43,wood if 'wood' in globals() else oak)
box('BedDrawer_back',-2.32,16.75,16.23,.37,.10,.024,oak)
# Empty spaces in shoe storage and a practical receiver beneath the TV.
for z in (19.18,20.32):box('Shoe shelf side',-6.28,16.73,z,.4,.55,.024,oak)
for y in (16.46,16.73,17.01):box('Shoe shelf board',-6.28,y,19.75,.42,.025,1.15,edge)
for z in (17.64-.885,17.64+.885):box('Media stand side',-3.27,16.68,z,.43,.46,.031,oak)
for y in (16.47,16.99):box('Media stand shelf',-3.27,y,17.64,.44,.044,1.82,edge)
box('MediaDoor_leaf',-3.496,16.72,17.64,.032,.44,.83,oak)
box('MediaDoor_pull',-3.523,16.86,17.29,.032,.022,.12,dark)
box('TV receiver',-3.29,16.53,18.23,.20,.06,.28,black)
box('TV receiver light',-3.397,16.535,18.26,.014,.013,.019,green)
# Fixtures already present in 0603 get their own controls and feedback.
box('BasinTap_lever',-6.285,17.40,22.47,.10,.019,.035,steel)
box('ShowerTap_lever',-4.63,17.46,23.75,.19,.045,.066,steel)
for j in range(5):
    box('Shower stream',-4.63+(j%3-1)*.036,17.48,23.52+(j//3)*.034,.008,1.88,.008,mat('Kính ban công'),0)
box('Basin stream',-6.242,17.31,22.47,.017,.16,.017,mat('Kính ban công'),.003)
box('Towel rail',-4.30,17.64,22.57,.08,.028,.56,steel)
for j in range(7):box('Hanging cotton towel',-4.35-.012*math.cos(j),17.45,22.37+j*.055,.032,.37,.06,green)
disc('Paper roll',-6.38,16.97,23.67,.065,.102,paper)
box('Hood control',-2.75,18.23,23.322,.24,.044,.02,black)
box('Hood telltale',-2.68,18.23,23.307,.019,.012,.013,green)
box('Cooker power lamp',-3.595,17.45,22.73,.016,.017,.015,clay)
# Paper parcel labels, a photograph, and fabric patterns carry the personal detail.
box('Photo frame',-5.76,17.31,16.43,.20,.25,.027,edge)
box('Photo sky',-5.76,17.31,16.447,.174,.218,.008,green)
for x,hh in [(-5.80,.082),(-5.73,.071)]:
    box('Photo figure',x,17.26,16.455,.058,hh,.005,dark)
    box('Photo portrait',x,17.26+hh*.66,16.456,.038,.045,.006,paper)
disc('DeskLamp_base',-4.27,17.185,16.37,.075,.032,dark)
box('DeskLamp_stem',-4.27,17.33,16.37,.021,.28,.021,dark)
box('DeskLamp_head',-4.27,17.46,16.43,.13,.039,.15,enamel)
# Export two independent groups while keeping the complete authored apartment in a single .blend.
for obj in parts[:item_start]:obj.select_set(False)
bpy.ops.object.select_all(action='DESELECT')
for obj in parts[item_start:]:obj.select_set(True)
bpy.ops.export_scene.gltf(filepath=str(root/'Assets/VungCachLy/Art/Home0603-Fixtures.glb'),export_format='GLB',use_selection=True,export_animations=False)

bpy.ops.object.select_all(action='DESELECT')
for obj in parts[:item_start]:obj.select_set(True)
bpy.ops.wm.save_as_mainfile(filepath=str(root/'SourceArt/Home0603-Furnished.blend'))
bpy.ops.export_scene.gltf(filepath=str(root/'Assets/VungCachLy/Art/Home0603-Furnishings.glb'),export_format='GLB',use_selection=True,export_animations=False)
(root/'SourceArt/Home0603-furnishings.json').write_text(json.dumps(dict(hidden=hidden,actions=actions),ensure_ascii=False,indent=2),encoding='utf8')
print('Authored',len(parts),'parts;',len(actions),'moving assemblies')
