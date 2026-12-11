"""Blender authoring file for the occupied apartment. Coordinates in helpers are Unity metres."""
import bpy, json, math
from pathlib import Path
from mathutils import Vector, Matrix
root=Path(__file__).resolve().parents[1]
art=root/'Assets/VungCachLy/Art'
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(art/'Hien-Nam-Optimized.glb'),loglevel=3)
reference=list(bpy.context.scene.objects)
kit=bpy.data.collections.new('Căn 0603 • cấu kiện chỉnh sửa')
bpy.context.scene.collection.children.link(kit)
delta=[]
changes=[]
def xyz(x,y,z): return Vector((-x,-z,y))
def mat(name,rgb,rough=.65,metal=0,alpha=1):
    m=bpy.data.materials.new('0603 '+name); m.use_nodes=True
    p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    p.inputs['Base Color'].default_value=(*rgb,1); p.inputs['Roughness'].default_value=rough
    p.inputs['Metallic'].default_value=metal; p.inputs['Alpha'].default_value=alpha
    m.diffuse_color=(*rgb,alpha)
    if alpha<1: m.surface_render_method='BLENDED'
    return m
cream=mat('Vôi ấm',(.64,.60,.50)); linen=mat('Linen',(.75,.70,.58),.92)
wood=mat('Gỗ tần bì',(.35,.225,.135)); edge=mat('Cạnh gỗ mềm',(.47,.33,.20))
metal=mat('Nhôm sơn',(.115,.15,.15),.31,.62); steel=mat('Inox',(.54,.58,.55),.25,.74)
glass=mat('Kính ban công',(.59,.78,.78),.17,.08,.115); tile=mat('Gạch lô gia',(.35,.37,.33),.82)
sage=mat('Vải xô xanh',(.21,.33,.28),.95); teal=mat('Dệt chăn',(.105,.24,.23),.95)
dark=mat('Nhựa nhám',(.035,.048,.048),.51); white=mat('Men ngà',(.79,.78,.69),.33)
paper=mat('Giấy',(.81,.74,.59),.94); clay=mat('Đất nung',(.45,.20,.11),.86)
def box(name,x,y,z,w,h,d,m,bevel=0):
    bpy.ops.mesh.primitive_cube_add(size=1,location=xyz(x,y,z)); o=bpy.context.object
    o.name=name; o.dimensions=(w,d,h); bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    o.data.materials.append(m)
    if bevel:
        mod=o.modifiers.new('Mép bắt sáng','BEVEL');mod.width=bevel;mod.segments=2
        bpy.ops.object.modifier_apply(modifier=mod.name)
        normals=o.modifiers.new('Pháp tuyến mặt','WEIGHTED_NORMAL');bpy.ops.object.modifier_apply(modifier=normals.name)
    for c in list(o.users_collection):c.objects.unlink(o)
    kit.objects.link(o);delta.append(o);return o
def remove(o):
    changes.append(dict(name=o.name,hide=True));o.hide_render=True;o.hide_set(True)
def move(o,old,new,yaw=0):
    # glTF importer flattens some assemblies; update each renderer in world space.
    mat4=Matrix.Translation(xyz(*new))@Matrix.Rotation(math.radians(-yaw),4,'Z')@Matrix.Translation(-xyz(*old))
    o.matrix_world=mat4@o.matrix_world
    changes.append(dict(name=o.name,old=list(old),dest=list(new),yaw=yaw))
def belongs(n,prefixes):return any(n==p or n.startswith(p+'.') or n.startswith(p+' •') for p in prefixes)
for o in reference:
    if o.type!='MESH':continue
    n=o.name
    if belongs(n,['Cánh kính trượt','Đố đứng cánh • cụm T06.004']):remove(o)
    elif belongs(n,['Sofa','Gối tựa']):move(o,(-2.43,16.435,18.66),(-6.02,16.39,18.52),-90)
    elif belongs(n,['Bàn trà','Tách trà','Trà','Sổ tay']):move(o,(-2.42,16.435,17.46),(-4.71,16.435,18.52),-90)
    elif belongs(n,['TV','Kệ TV']):move(o,(-2.43,16.435,16.33),(-3.27,16.435,17.64),-90)
    elif belongs(n,['Thảm dệt','Thảm • dệt biên']):move(o,(-2.33,16.435,17.72),(-4.79,16.435,18.52),-90)
F=16.435; H=19.185
def wall(n,x,z,w,d,h=2.75,base=F):return box(n,x,base+h/2,z,w,h,d,cream,.005)
# The existing facade is open from the structural floor to the underside of the slab.
wall('Facade south return',0,16.55,.155,.94)
wall('Facade north return',0,23.45,.155,1.02)
wall('Facade continuous head',0,19.98,.155,5.96,.38,H-.38)
wall('Facade bedroom pier',0,19.42,.16,.24)
wall('Bedroom long partition',-2.98,17.75,.13,3.48)
wall('Bedroom head left',-2.83,19.42,.31,.13)
wall('Bedroom head right',-.87,19.42,1.76,.13)
wall('Bedroom door lintel',-2.22,19.42,.94,.13,.63,H-.63)
for x in (-2.69,-1.75):box('Bed jamb',x,F+1.07,19.42,.048,2.14,.155,wood,.004)
box('Bed door head',-2.22,F+2.13,19.42,.99,.054,.155,wood,.005)
# Door pivot is bound at the jamb, not at the centre of the panel.
box('BedroomDoor_Leaf',-2.22,F+1.054,19.42,.875,2.09,.042,wood,.013)
box('BedroomDoor_Lever',-1.885,F+.98,19.369,.13,.032,.073,metal,.012)
box('Balcony cantilever slab',.675,F-.108,19.99,1.49,.18,7.93,tile,.014)
box('Balcony fascia',1.39,F-.115,19.99,.064,.195,7.97,cream,.008)
for z in (16.04,23.94):box('Balcony return cap',.70,F+1.105,z,1.44,.055,.048,metal,.01)
box('Balcony front cap',1.375,F+1.105,19.99,.055,.055,7.95,metal,.011)
for i in range(7):
    z=16.06+i*1.31
    box('Guard upright',1.375,F+.55,z,.044,1.10,.043,metal,.006)
for x in (.09,.70):
    for z in (16.04,23.94):box('Return upright',x,F+.55,z,.04,1.1,.04,metal,.005)
for y in (.14,.50,.86):
    box('Guard horizontal',1.375,F+y,19.99,.026,.034,7.92,metal,.004)
    for z in (16.04,23.94):box('Return horizontal',.70,F+y,z,1.39,.034,.026,metal,.003)
box('Drain surround',.99,F-.014,23.54,.16,.013,.16,steel,.008)
for i in range(4):box('Drain slot',.94+i*.029,F-.006,23.54,.011,.004,.115,dark)
def glazed(id,z0,z1,x,base,height):
    mid=(z0+z1)/2; width=z1-z0
    box(id+'_Glass',x,base+height/2,mid,.014,height-.072,width-.076,glass)
    for z in (z0+.019,z1-.019):box(id+'_Stile',x,base+height/2,z,.044,height,.038,metal,.003)
    for y in (base+.02,base+height-.02):box(id+'_Rail',x,y,mid,.044,.04,width-.056,metal,.003)
    if id in ('Slider','Window'):box(id+'_Pull',x-.033,base+height*.48,z0+.055,.054,.16,.031,steel,.007)
for idx,(lo,hi) in enumerate(((17.02,19.30),(19.54,22.94))):
    bottom=F if idx else F+.86
    if not idx:
        wall('Bedroom window sill wall',0,(lo+hi)/2,.15,hi-lo,.86)
        box('Interior sill',-.05,bottom,(lo+hi)/2,.24,.035,hi-lo+.06,edge,.008)
    top=H-.38
    for y in (bottom+.013,top-.02):box('Continuous sliding track',0,y,(lo+hi)/2,.135,.027,hi-lo,metal,.004)
    for z in (lo,hi):box('Facade jamb',0,(top+bottom)/2,z,.14,top-bottom,.055,metal,.004)
    mid=(lo+hi)/2
    glazed('Slider' if idx else 'Window',lo+.025,mid+.008,-.036,bottom+.03,top-bottom-.055)
    glazed('FixedGlass',mid-.008,hi-.025,.031,bottom+.03,top-bottom-.055)
# A queen-size bed has access from its foot and the wardrobe aisle.
box('Bed platform',-1.23,F+.18,17.2,1.51,.33,2.10,wood,.04)
box('Bed headboard',-1.23,F+.50,16.16,1.60,1.0,.085,edge,.036)
box('Bed mattress',-1.23,F+.41,17.22,1.49,.24,1.99,linen,.075)
box('Bed woven throw',-1.23,F+.54,17.62,1.50,.065,1.15,teal,.032)
box('Bed folded hem',-1.23,F+.579,17.14,1.48,.028,.16,sage,.011)
for x in (-1.61,-.85):box('Bed pillow',x,F+.57,16.55,.61,.13,.37,linen,.058)
box('Bedside chest',-2.32,F+.24,16.43,.44,.47,.51,wood,.024)
box('Bedside drawer',-2.32,F+.35,16.70,.40,.17,.036,edge,.012)
box('Bedside lamp foot',-2.32,F+.49,16.43,.17,.036,.15,metal,.01)
box('Bedside lamp stem',-2.32,F+.59,16.43,.022,.21,.022,metal)
box('Bedside lamp shade',-2.32,F+.75,16.43,.23,.20,.20,linen,.024)
# Wardrobe faces the foot of the bed; sliding panels need no swing clearance.
for x in (-1.54,-.11):box('Wardrobe side',x,F+.98,19.09,.046,1.96,.51,wood,.008)
for y in (.08,1.24,1.94):box('Wardrobe shelf',-.825,F+y,19.09,1.40,.04,.5,wood,.006)
box('Wardrobe back',-.825,F+.99,19.336,1.40,1.88,.023,wood)
for i in range(2):
    box('Wardrobe panel '+str(i),-1.17+i*.69,F+1.01,18.82+i*.04,.70,1.84,.034,edge,.012)
for i in range(3):box('Folded clothes',-.54,F+1.30+i*.055,19.1,.38,.052,.29,[teal,linen,sage][i],.014)
# Pleated textile with a real folded silhouette and bottom hem.
def curtain(name,z0,z1,x,top,bottom):
    verts=[];faces=[]
    for i in range(31):
        z=z0+(z1-z0)*i/30
        for j in range(3):
            verts.append(xyz(x+.032*math.cos(i*math.pi/2)*(1+j*.16),top+(bottom-top)*j/2,z))
        if i:
            k=i*3
            faces.extend([(k-3,k,k+1,k-2),(k-2,k+1,k+2,k-1)])
    mesh=bpy.data.meshes.new(name);mesh.from_pydata(verts,[],faces);mesh.materials.append(linen)
    o=bpy.data.objects.new(name,mesh);kit.objects.link(o);delta.append(o)
for n,lo,hi in [('BedroomCurtain',17.02,19.28),('LivingCurtain',19.57,22.91)]:
    curtain(n,hi-.38,hi-.02,-.145,H-.22,F+.12)
    box(n+' track',-.16,H-.20,(lo+hi)/2,.025,.03,hi-lo,steel)
box('Balcony wall sconce base',-.02,F+1.93,23.25,.23,.23,.15,metal,.015)
box('Balcony opal diffuser',.103,F+1.93,23.25,.075,.16,.12,white,.012)
# Finish both long sightlines past the existing courtyard and short road.
box('Distant ground',25,-.36,25,155,.14,150,sage)
box('Street east continuation',48,-.19,25.7,44,.18,2.90,tile)
box('Street west continuation',-25,-.19,25.7,38,.18,2.90,tile)
for i in range(11):
    x=-23+i*6.25; z=33+(.0,1.3,.65)[i%3]; h=(6.3,8.8,5.9,7.6)[i%4]
    box('Street townhouse',x,h/2-.23,z,5.72,h,7,[cream,tile,edge,sage][i%4],.04)
    box('Street parapet',x,h-.15,z-3.45,5.85,.41,.16,cream,.015)
    for floor in range(max(1,int(h/2.9))):
        for dx in (-1.46,1.46):box('Street recessed shutter',x+dx,1.60+floor*2.85,z-3.51,1.46,1.45,.05,metal)
    box('Street shade',x,2.76,z-3.85,5.62,.12,.82,[teal,clay][i%2],.02)
def finish():
    bpy.ops.object.select_all(action='DESELECT')
    for o in delta:o.select_set(True)
    bpy.context.scene.unit_settings.system='METRIC'
    bpy.ops.wm.save_as_mainfile(filepath=str(root/'SourceArt/Home0603.blend'))
    bpy.ops.export_scene.gltf(filepath=str(art/'Home0603.glb'),export_format='GLB',use_selection=True,export_animations=False)
    (root/'SourceArt/Home0603-layout.json').write_text(json.dumps({'changes':changes},ensure_ascii=False,indent=2),encoding='utf8')
    print('HOME0603',len(delta),'authored objects;',len(changes),'baseline edits')
finish()
