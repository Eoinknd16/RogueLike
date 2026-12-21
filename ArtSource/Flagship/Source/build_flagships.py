import bpy, math, os, json, random
from mathutils import Vector
from math import sin,cos,pi
P=os.path.abspath(os.path.join(os.path.dirname(__file__),'..'))
random.seed(19)
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
for c in list(bpy.data.collections):bpy.data.collections.remove(c)
for m in list(bpy.data.materials):bpy.data.materials.remove(m)
scene=bpy.context.scene
scene.unit_settings.system='METRIC';scene.render.fps=30
M={}
def mat(n,c,rough=.72,metal=0,emit=0):
    m=bpy.data.materials.new(n);m.diffuse_color=(*c,1);m.use_nodes=True;p=m.node_tree.nodes.get('Principled BSDF');p.inputs['Base Color'].default_value=(*c,1);p.inputs['Roughness'].default_value=rough;p.inputs['Metallic'].default_value=metal
    if emit:p.inputs['Emission Color'].default_value=(*c,1);p.inputs['Emission Strength'].default_value=emit
    M[n]=m
for n,c in {
'teal':(.047,.23,.22),'tealLight':(.075,.35,.32),'tealDark':(.022,.115,.12),'tealDeep':(.012,.065,.07),'ochre':(.85,.38,.012),'gold':(.98,.57,.035),'scarfDark':(.57,.215,.008),
'leather':(.29,.145,.065),'leatherLight':(.47,.246,.105),'leatherDark':(.135,.057,.024),'wrap':(.72,.49,.25),'wrapLight':(.86,.64,.34),'cloth':(.26,.17,.10),'dark':(.029,.013,.012),'face':(.056,.026,.018),
'metal':(.20,.115,.077),'metalDark':(.087,.054,.041),'metalLight':(.32,.204,.137),'rust':(.40,.16,.073),'rustDark':(.22,.078,.032),'brass':(.58,.278,.092),
'cream':(.91,.67,.29),'tooth':(.95,.75,.41),'mouth':(.12,.012,.026),'gum':(.39,.039,.08),'tongue':(.84,.065,.18),'tongueLight':(.96,.18,.31),
'red':(.64,.095,.056),'redLight':(.86,.18,.10),'redDark':(.40,.044,.032),'purple':(.30,.075,.22),'purpleLight':(.44,.12,.32),'purpleDark':(.16,.035,.13),'stone':(.80,.46,.19),'stoneDark':(.53,.26,.095),'ivory':(.89,.73,.43),'black':(.014,.007,.004),'white':(.98,.91,.68)
}.items():mat(n,c, .58 if n.startswith('metal') else .73, .22 if n.startswith('metal') else 0)
mat('amber',(.95,.44,.007),.25,emit=.15);mat('eyeInner',(1,.66,.018),.3,emit=.25);mat('orangeGlow',(1,.20,.006),.26,emit=1.2);mat('orangeHighlight',(1,.52,.025),.30,emit=.55)
C=ROOT=None;D={};B='Body';MODULE='Body';assets=[]
def start(n,cat):
    global C,ROOT,D,B,MODULE
    C=bpy.data.collections.new(n);scene.collection.children.link(C);ROOT=bpy.data.objects.new(n+'_Root',None);C.objects.link(ROOT);ROOT.empty_display_size=.15
    D={'Root':(None,(0,0,0),(0,0,.24)),'Body':('Root',(0,0,.5),(0,0,.8))};B='Body';MODULE='Body'
    assets.append({'name':n,'category':cat,'collection':C,'root':ROOT,'bones':D})
def bone(n,head,tail=None,parent='Body'):
    global B
    D[n]=(parent,tuple(head),tuple(tail or (head[0],head[1],head[2]+.20)));B=n
def group(b='Body',module=None):
    global B,MODULE
    B=b;MODULE=module or b
def obj(o,n,m):
    o.name=n
    for c in list(o.users_collection):c.objects.unlink(o)
    C.objects.link(o);o.parent=ROOT;o['bone']=B;o['module']=MODULE
    if m:o.data.materials.append(M[m])
    return o
def ico(n,p,s,m,sub=2,rot=None):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=sub,radius=1,location=p);o=bpy.context.object;o.scale=s
    if rot:o.rotation_euler=rot
    return obj(o,n,m)
def uv(n,p,s,m,segs=16,rings=8,rot=None):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segs,ring_count=rings,radius=1,location=p);o=bpy.context.object;o.scale=s
    if rot:o.rotation_euler=rot
    return obj(o,n,m)
def box(n,p,s,m,b=.025,rot=None):
    bpy.ops.mesh.primitive_cube_add(size=1,location=p);o=bpy.context.object;o.dimensions=s;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    if rot:o.rotation_euler=rot
    if b:
        mod=o.modifiers.new('Chamfer','BEVEL');mod.width=b;mod.segments=1;bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=mod.name)
    return obj(o,n,m)
def seg(n,a,b,r1,r2,m,k=8):
    a,b=Vector(a),Vector(b);d=b-a
    bpy.ops.mesh.primitive_cone_add(vertices=k,radius1=r1,radius2=r2,depth=d.length,location=(a+b)/2)
    o=bpy.context.object;o.rotation_euler=d.to_track_quat('Z','Y').to_euler();return obj(o,n,m)
def mesh(n,v,f,m,facecols=None):
    me=bpy.data.meshes.new(n);me.from_pydata(v,[],f);me.update();o=bpy.data.objects.new(n,me);C.objects.link(o);o.parent=ROOT;o['bone']=B;o['module']=MODULE
    for name in ([m] if isinstance(m,str) else m):me.materials.append(M[name])
    if facecols:
        for i,k in enumerate(facecols):me.polygons[i].material_index=k
    return o
def tube(n,pts,rs,m,k=10,flat=1):
    v=[];f=[]
    for i,p in enumerate(pts):
        p=Vector(p);d=Vector(pts[min(i+1,len(pts)-1)])-Vector(pts[max(0,i-1)]);d.normalize()
        u=d.cross(Vector((0,0,1)))
        if u.length<.05:u=d.cross(Vector((1,0,0)))
        u.normalize();w=d.cross(u).normalized()
        for j in range(k):
            a=j*2*pi/k;v.append(tuple(p+rs[i]*(cos(a)*u+sin(a)*w*flat)))
    for i in range(len(pts)-1):
        for j in range(k):h=(j+1)%k;f.append((i*k+j,i*k+h,(i+1)*k+h,(i+1)*k+j))
    f+=[tuple(range(k-1,-1,-1)),tuple((len(pts)-1)*k+j for j in range(k))]
    return mesh(n,v,f,m)
def prism(n,poly,axis,front,back,m,bev=.012):
    # coordinates in remaining axes; flat silhouette with chamfer
    def p(a,b,d):
        return (d,a,b) if axis=='X' else (a,d,b) if axis=='Y' else (a,b,d)
    v=[p(a,b,d) for d in [front,back] for a,b in poly];k=len(poly)
    f=[tuple(range(k-1,-1,-1)),tuple(range(k,2*k))]
    for j in range(k):i=(j+1)%k;f.append((j,i,i+k,j+k))
    o=mesh(n,v,f,m)
    # correct face normals
    bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o;bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.mesh.normals_make_consistent(inside=False);bpy.ops.object.mode_set(mode='OBJECT')
    if bev:
        mod=o.modifiers.new('Chamfer','BEVEL');mod.width=bev;mod.segments=1;bpy.ops.object.modifier_apply(modifier=mod.name)
    return o
def torus(n,p,major,minor,m,rot=(0,0,0),major_segments=16):
    bpy.ops.mesh.primitive_torus_add(major_segments=major_segments,minor_segments=6,location=p,major_radius=major,minor_radius=minor,rotation=rot);return obj(bpy.context.object,n,m)
def socket(n,p):
    o=bpy.data.objects.new(n,None);C.objects.link(o);o.parent=ROOT;o.location=p;o.empty_display_type='ARROWS';o.empty_display_size=.10;o['socket_name']=n;return o
def bolt(n,p,m='brass',axis='Y',r=.024):
    d={'X':(.018,0,0),'Y':(0,-.018,0),'Z':(0,0,.018)}[axis];seg(n,p,tuple(Vector(p)+Vector(d)),r,r,m,6)
def strap(n,a,b,width=.07,m='leatherDark',depth=.035):
    a,b=Vector(a),Vector(b);d=b-a;o=box(n,(a+b)/2,(width,depth,d.length),m,.008);o.rotation_euler=d.to_track_quat('Z','Y').to_euler();return o
def ringmesh(n,rings,m,cap=True):
    # each ring = list of 3D points in identical winding
    k=len(rings[0]);v=sum(rings,[]);f=[]
    if cap:f.append(tuple(range(k-1,-1,-1)))
    for j in range(len(rings)-1):
        for i in range(k):a=(i+1)%k;f.append((j*k+i,j*k+a,(j+1)*k+a,(j+1)*k+i))
    if cap:f.append(tuple((len(rings)-1)*k+i for i in range(k)))
    o=mesh(n,v,f,m);return o
def elliptical(z,rx,ry,cx=0,cy=0,n=12):
    return [(cx+rx*cos(a*2*pi/n),cy+ry*sin(a*2*pi/n),z) for a in range(n)]
# ===== SCAVENGER =====
start('Scavenger_Refined','Character')
D['Body']=('Root',(0,0,.79),(0,0,1.20))
# boots, thigh, shin, bandage wraps
for s,L in [(-1,'L'),(1,'R')]:
    x=s*.20
    bone('Thigh_'+L,(x,0,.83),(x,.005,.54),'Root');group('Thigh_'+L,'Character')
    ico('Trouser_upper_'+L,(x,.015,.66),(.163,.19,.235),'cloth',2)
    box('Trouser_fold_'+L,(x,-.15,.62),(.16,.05,.17),'leatherDark',.02,rot=(0,s*.14,0))
    bone('Shin_'+L,(x,0,.55),(x,-.015,.24),'Thigh_'+L);group('Shin_'+L,'Character')
    seg('Shin_'+L,(x,0,.27),(x,0,.54),.108,.13,'wrap',10)
    for j in range(3):torus('Leg_wrap_'+L,(x,-.01,.31+j*.07),.112+j*.003,.019,'wrapLight',(0,0,0),12)
    bone('Foot_'+L,(x,0,.26),(x,-.20,.12),'Shin_'+L);group('Foot_'+L,'Character')
    box('Boot_sole_'+L,(x,-.065,.085),(.31,.44,.12),'leatherDark',.035)
    box('Boot_toe_'+L,(x,-.115,.17),(.29,.34,.16),'leather',.055)
    box('Boot_shaft_'+L,(x,.025,.225),(.25,.22,.21),'leatherLight',.04)
    box('Toe_cap_'+L,(x,-.253,.165),(.26,.065,.105),'leatherDark',.018)
    box('Boot_strap_'+L,(x,-.077,.255),(.25,.06,.055),'wrap',.009)
    for j in range(2):box('Boot_tread_'+L,(x,-.17+j*.15,.039),(.25,.07,.045),'dark',.005)
# body shape, ragged tunic hem
group('Body','Character')
ringmesh('Fitted_tunic',[elliptical(.70,.40,.245),elliptical(.86,.34,.242),elliptical(1.11,.31,.205),elliptical(1.24,.35,.19)],'tealDark')
ringmesh('Chest_layer',[elliptical(.96,.30,.23),elliptical(1.07,.33,.23),elliptical(1.23,.37,.19),elliptical(1.28,.25,.16)],'teal')
for i in range(9):
    a=2*pi*i/9;da=.32
    # overlapping ragged panels follow waist curvature
    v=[(.35*cos(a-da),.245*sin(a-da),.89),(.35*cos(a+da),.245*sin(a+da),.89),(.45*cos(a+da),.29*sin(a+da),.62+(.05 if i%2 else 0)),(.48*cos(a),.30*sin(a),.53+(.09 if i%3==0 else 0)),(.45*cos(a-da),.29*sin(a-da),.66)]
    back=[(x*.97,y*.96,z+.012) for x,y,z in v]
    mesh('Ragged_coat_panel',v+back,[(0,1,2,3,4),(9,8,7,6,5),(0,5,6,1),(1,6,7,2),(2,7,8,3),(3,8,9,4),(4,9,5,0)],'teal' if i%3 else 'tealLight')
# broad fitted belt with side pouches
ringmesh('Leather_waist_belt',[elliptical(.82,.375,.268),elliptical(.92,.36,.254)],'leatherDark')
box('Buckle',(0,-.272,.865),(.15,.06,.12),'brass',.015)
box('Buckle_inset',(0,-.311,.865),(.077,.016,.06),'leatherDark',.006)
# leather chest harness, vertical straps + cross strap
for s in [-1,1]:
    strap('Front_harness',(s*.20,-.184,1.22),(s*.205,-.253,.91),.082,'leatherLight',.037)
    box('Harness_buckle',(s*.20,-.223,1.10),(.10,.037,.11),'brass',.012)
    box('Harness_inset',(s*.20,-.245,1.10),(.057,.014,.06),'leatherDark',.005)
strap('Diagonal_harness',(-.22,-.225,1.18),(.19,-.27,.91),.062,'leatherDark')
# center pouch and utility bottle
box('Front_pouch',(0,-.294,.72),(.255,.18,.26),'leatherLight',.04)
box('Pouch_flap',(0,-.395,.80),(.25,.042,.125),'wrap',.012)
box('Pouch_patch',(0,-.42,.70),(.145,.025,.13),'wrap',.011,rot=(0,.13,0))
for i in range(4):box('Patch_stitch',(-.065+i*.042,-.438,.765),(.019,.011,.029),'cream',.004)
box('Side_pouch',(-.34,-.13,.77),(.17,.18,.21),'leather',.045,rot=(0,0,-.17))
uv('Canteen',(.30,-.26,.69),(.103,.078,.14),'wrapLight',12,6)
seg('Canteen_neck',(.30,-.26,.78),(.30,-.26,.86),.045,.042,'brass',8)
box('Bottle_loop',(.30,-.21,.88),(.08,.06,.09),'leatherDark',.009)
# shoulders and visibly separate arms
for s,L in [(-1,'L'),(1,'R')]:
    a=(s*.32,.005,1.19);b=(s*.50,-.016,1.02);d=(s*.68,-.07,.82)
    bone('UpperArm_'+L,a,b,'Body');group('UpperArm_'+L,'Character')
    seg('Upper_sleeve_'+L,a,b,.141,.112,'tealLight',8)
    ico('Shoulder_cape_'+L,(s*.36,-.005,1.21),(.18,.205,.135),'teal',1,rot=(0,s*.4,0))
    bone('Forearm_'+L,b,d,'UpperArm_'+L);group('Forearm_'+L,'Character')
    seg('Forearm_wrap_'+L,b,d,.114,.095,'wrap',10)
    u=Vector(d)-Vector(b)
    for f in [.22,.48,.74]:
        q=Vector(b)+u*f;ob=torus('Arm_band_'+L,q,.105,.018,'wrapLight',(0,0,0),12);ob.rotation_euler=u.to_track_quat('Z','Y').to_euler()
    box('Leather_bracer_'+L,(s*.59,-.079,.93),(.18,.136,.15),'leather',.025,rot=(0,s*.62,0))
    bone('Hand_'+L,d,(s*.75,-.10,.72),'Forearm_'+L);group('Hand_'+L,'Character')
    box('Glove_'+L,(s*.72,-.074,.75),(.19,.18,.20),'leatherDark',.038,rot=(0,s*.46,0))
    for j in range(3):box('Knuckle_'+L,(s*.70+(j-1)*.046,-.175,.76),(.042,.038,.074),'leatherLight',.008,rot=(0,s*.46,0))
    ico('Thumb_'+L,(s*.645,-.116,.72),(.066,.065,.085),'leather',1)
# backpack body, trim, layers and bedroll
group('Body','Character')
box('Backpack',(0,.30,1.01),(.49,.32,.49),'leatherDark',.06)
box('Backpack_outer',(0,.47,1.01),(.46,.13,.43),'leatherLight',.04)
box('Backpack_lid',(0,.43,1.23),(.50,.22,.16),'leather',.039)
for s in [-1,1]:
    box('Backpack_strap',(s*.15,.56,1.02),(.069,.035,.42),'wrap',.009)
    box('Backpack_buckle',(s*.15,.59,.97),(.12,.033,.09),'brass',.012)
    box('Backpack_buckle_dark',(s*.15,.612,.97),(.06,.018,.048),'leatherDark',.006)
box('Backpack_bottom',(0,.41,.78),(.47,.24,.13),'leather',.027)
seg('Bedroll',(-.265,.35,1.35),(.265,.35,1.35),.12,.12,'wrap',12)
for x in [-.17,.17]:torus('Bedroll_strap',(x,.35,1.35),.117,.027,'leatherDark',(0,pi/2,0),12)
for s in [-1,1]:
    ps=[]
    for j in range(21):
        a=j/20*2*pi*1.65;r=.105*(1-j/23);ps.append((s*.273,.35+r*cos(a),1.35+r*sin(a)))
    tube('Bedroll_spiral',ps,[.012]*len(ps),'leatherDark',6)
# hood enclosing a deep face cavity: shaped front aperture and sloped rear cloth.
bone('Head',(0,0,1.28),(0,0,1.73),'Body');group('Head','Character')
# profile shape, starts at top and proceeds clockwise (front view)
outer=[(0,2.02),(.17,1.91),(.32,1.77),(.42,1.54),(.37,1.43),(.23,1.39),(0,1.38),(-.23,1.39),(-.37,1.43),(-.42,1.54),(-.32,1.77),(-.17,1.91)]
inner=[(0,1.82),(.13,1.77),(.22,1.66),(.265,1.54),(.24,1.45),(.14,1.42),(0,1.41),(-.14,1.42),(-.24,1.45),(-.265,1.54),(-.22,1.66),(-.13,1.77)]
rim=[(x,-.288,z) for x,z in inner]
inside=[(x*.90,-.20,1.60+(z-1.60)*.9) for x,z in inner]
front=[(x,-.245-(.055 if z>1.65 else 0),z) for x,z in outer]
mid=[(x*1.02,.04,1.66+(z-1.66)*1.01) for x,z in outer]
rear=[(x*.72,.30,1.66+(z-1.66)*.82) for x,z in outer]
end=[(x*.15,.39,1.68+(z-1.66)*.18) for x,z in outer]
ringmesh('Hood_opening',[inside,rim,front,mid,rear,end],['teal'] if False else 'teal')
# dark face inside black hood cavity
ico('Shadowed_face',(0,-.219,1.59),(.238,.068,.181),'face',2)
for s in [-1,1]:
    poly=[(s*.034,1.66),(s*.138,1.70),(s*.181,1.672),(s*.154,1.59),(s*.103,1.565),(s*.058,1.604)]
    prism('Glowing_eye',poly,'Y',-.286,-.272,'amber',.006)
# irregular backward fold and inner edge accents
prism('Hood_tail',[(-.01,1.93),(.18,1.90),(.46,1.79),(.34,1.71),(.43,1.57),(.21,1.60),(.22,1.45),(.03,1.52)],'X',-.19,.19,'tealDark',.015)
for s in [-1,1]:
    prism('Hood_cheek_fold',[(s*.28,1.72),(s*.42,1.54),(s*.34,1.45),(s*.24,1.47)],'Y',-.275,-.245,'tealLight',.012)
# patch on hood front, stitched corners
patch=prism('Hood_patch',[(.08,1.89),(.19,1.82),(.15,1.72),(.04,1.79)],'Y',-.325,-.300,'wrap',.006)
for x,z in [( .08,1.875),(.16,1.82),(.13,1.75),(.055,1.80)]:box('Hood_stitch',(x,-.344,z),(.028,.014,.019),'cream',.003,rot=(0,-.45,0))
# scarf thick wrapped layers, ribbon tail follows shoulder
group('Body','Character')
torus('Scarf_wrap_lower',(0,-.01,1.33),.266,.071,'scarfDark',(0,0,0),16)
torus('Scarf_wrap_upper',(0,-.015,1.39),.265,.072,'ochre',(0,0,0),16)
prism('Scarf_front',[(-.29,1.42),(-.09,1.37),(.16,1.42),(.28,1.34),(.13,1.29),(-.14,1.30)],'Y',-.30,-.225,'gold',.012)
bone('ScarfTail',(-.27,.05,1.35),(-.52,.23,1.30),'Body');group('ScarfTail','Character')
# flowing ribbon as faceted broad strips
v=[(-.25,.04,1.36),(-.25,.04,1.25),(-.49,.20,1.34),(-.50,.20,1.19),(-.68,.37,1.28),(-.69,.37,1.13),(-.88,.43,1.32),(-.84,.43,1.20),(-.92,.43,1.15)]
mesh('Scarf_tail',v,[(0,1,3,2),(2,3,5,4),(4,5,8,7,6)],'ochre')
ico('Scarf_knot',(-.27,.05,1.34),(.092,.10,.10),'gold',1)
socket('Socket_Weapon_R',(.72,-.115,.75));socket('Socket_Backpack',(0,.50,1.03));socket('Socket_Head',(0,0,1.96))
print('BUILT hero',len(C.objects),flush=True)
# ===== FULLY MUTATED LIVING GUN =====
# -Y forward; origin at grip. Main chassis is tapered faceted metal plating.
start('Living_Gun_Refined','Weapon')
D['Body']=('Root',(0,0,.37),(0,-.25,.37))
group('Body','Chassis')
prism('Main_cast_receiver',[(-.78,.13),(-.83,.68),(-.60,.91),(.32,.89),(.61,.74),(.69,.31),(.49,.12)],'X',-.37,.37,'metal',.075)
prism('Lower_rail',[(-.78,.15),(-.61,.03),(.49,.03),(.67,.16),(.51,.28),(-.66,.25)],'X',-.41,.41,'metalDark',.04)
prism('Top_casting',[(-.63,.65),(-.54,.87),(.21,.98),(.51,.81),(.53,.69),(-.21,.67)],'X',-.34,.34,'metalLight',.04)
# separate stamped plates, dusty rusty details and rivets
for s in [-1,1]:
    x=s*.397
    for y,z,sy,sz in [(.29,.50,.30,.45),(-.42,.51,.22,.48),(-.67,.43,.20,.43),(.12,.17,.44,.17)]:
        box('Receiver_side_plate',(x,y,z),(.095,sy,sz),'metalLight' if y>.0 else 'metal',.025)
        for yy in [y-sy*.36,y+sy*.36]:
            for zz in [z-sz*.35,z+sz*.35]:bolt('Rivet',(x+s*.047,yy,zz),'rust',axis='X',r=.024)
    box('Rust_patch',(x+s*.054,.31,.54),(.019,.12,.15),'rustDark',.01,rot=(.25,0,0))
    box('Panel_small',(x+s*.04,.45,.69),(.08,.15,.13),'rust',.015)
# rear cap and handle
prism('Rear_grip_guard',[(.30,.38),(.65,.39),(.72,.15),(.55,-.03),(.20,-.03),(.11,.12)],'X',-.245,.245,'metalDark',.04)
box('Grip',(0,.30,-.18),(.29,.26,.61),'leatherDark',.047,rot=(.28,0,0))
for j in range(5):box('Grip_band',(0,.30-(j-2)*.018,-.36+j*.075),(.30,.26,.051),'wrap' if j%2==0 else 'wrapLight',.014,rot=(.28,0,0))
tube('Trigger_guard',[(0,.04,.16),(0,-.16,.11),(0,-.16,-.08),(0,.12,-.14)],[.045,.043,.043,.043],'metalDark',8)
box('Trigger',(0,.018,.02),(.07,.08,.19),'brass',.015,rot=(.20,0,0))
# carry loop and exposed pipes
tube('Carry_handle',[(0,.34,.83),(0,.31,1.08),(0,.07,1.16),(0,-.16,1.09),(0,-.17,.83)],[.073,.073,.070,.07,.07],'metalDark',8)
for j in range(4):box('Handle_rib',(0,.24-j*.10,1.11),(.16,.047,.09),'metalLight',.011,rot=(.1,0,0))
for s in [-1,1]:
    tube('Feed_tube',[(s*.31,.44,.73),(s*.39,.36,.95),(s*.39,.15,.99),(s*.37,.02,.78)],[.047,.052,.052,.047],'rust',8)
    for y in [.40,.03]:box('Pipe_clamp',(s*.38,y,.81),(.13,.10,.10),'brass',.015)
# Jaw assembly, hinged on both upper & lower pivots, fleshy dark hollow cavity.
bone('JawMount',(0,-.72,.47),(0,-.95,.47),'Body');group('JawMount','Jaw')
box('Jaw_mount',(0,-.78,.52),(.91,.22,.66),'metalDark',.045)
ico('Mouth_dark_cavity',(0,-.91,.54),(.44,.16,.37),'mouth',2)
for s in [-1,1]:
    seg('Jaw_hinge',(s*.38,-.79,.52),(s*.51,-.79,.52),.145,.145,'metalLight',12)
    bolt('Jaw_hinge_bolt',(s*.52,-.79,.52),'brass','X',.06)
bone('JawUpper',(0,-.80,.60),(0,-1.30,1.04),'JawMount');group('JawUpper','Jaw')
upper=[(-.73,.65),(-.79,.89),(-1.06,1.12),(-1.39,1.03),(-1.55,.83),(-1.48,.67),(-1.32,.81),(-1.06,.83),(-.88,.67)]
prism('Upper_jaw_cast',upper,'X',-.47,.47,'metalLight',.046)
prism('Upper_gum',[(-.81,.65),(-1.06,.81),(-1.38,.79),(-1.50,.66),(-1.32,.67),(-1.05,.70)],'X',-.42,.42,'gum',.012)
# Side-jaw teeth angle down, front cone fangs across width.
for s in [-1,1]:
    for j,(y,z) in enumerate([(-.96,.79),(-1.15,.85),(-1.33,.79)]):
        seg('Upper_side_fang',(s*.36,y,z),(s*.37,y-.035,z-.20-(.03 if j==1 else 0)),.088,.008,'tooth',5)
for x in [-.27,-.09,.09,.27]:
    seg('Upper_front_tooth',(x,-1.45,.78),(x,-1.49,.53),.083,.009,'tooth',5)
for s in [-1,1]:
    box('Upper_jaw_plate',(s*.46,-1.08,.94),(.062,.29,.145),'metalDark',.018,rot=(.17,0,0))
    bolt('Jaw_rivet',(s*.5,-1.12,.94),'brass','X',.030)
bone('JawLower',(0,-.80,.40),(0,-1.40,.11),'JawMount');group('JawLower','Jaw')
lower=[(-.75,.39),(-.87,.18),(-1.14,.015),(-1.43,.07),(-1.56,.25),(-1.50,.40),(-1.34,.25),(-1.12,.22),(-.88,.40)]
prism('Lower_jaw_cast',lower,'X',-.44,.44,'metal',.045)
prism('Lower_gum',[(-.85,.36),(-1.12,.22),(-1.42,.25),(-1.52,.40),(-1.32,.38),(-1.10,.35)],'X',-.39,.39,'gum',.015)
for s in [-1,1]:
    for j,(y,z) in enumerate([(-.97,.31),(-1.18,.27),(-1.38,.31)]):
        seg('Lower_side_fang',(s*.35,y,z),(s*.36,y-.025,z+.17),.075,.006,'tooth',5)
for x in [-.26,-.085,.085,.26]:seg('Lower_front_tooth',(x,-1.50,.30),(x,-1.54,.51),.073,.008,'tooth',5)
# single large side-facing iris, articulated lens in heavy socket. +X face.
bone('Eye',(.41,-.49,.96),(.66,-.49,.96),'Body');group('Eye','Eye')
ico('Eye_metal_mount',(.31,-.48,.91),(.27,.40,.39),'metalDark',2)
torus('Eye_socket',(.51,-.48,.94),.30,.069,'metalLight',(0,pi/2,0),20)
uv('Amber_iris',(.555,-.48,.94),(.16,.273,.273),'amber',20,10)
uv('Iris_glow',(.687,-.48,.94),(.035,.22,.225),'eyeInner',18,8)
# narrow vertical slit pupil follows lens
uv('Pupil',(.718,-.485,.96),(.027,.059,.197),'black',16,8,rot=(.16,0,0))
ico('Pupil_glint',(.744,-.543,1.078),(.021,.036,.049),'white',2)
# eyebrow/lid plate fixed to eye socket
prism('Heavy_brow',[(-.77,1.06),(-.71,1.20),(-.54,1.29),(-.36,1.26),(-.23,1.15),(-.31,1.10),(-.48,1.16)],'X',.50,.67,'metal',.026)
# sac module three luminous spheres along +X, custom cage units and feed pipes.
bone('BombSacs',(.36,.06,.47),(.61,.06,.47),'Body');group('BombSacs','BombSacs')
box('Sac_base_rail',(.44,.02,.32),(.23,.94,.13),'metalDark',.025)
box('Sac_upper_rail',(.47,.02,.70),(.18,.94,.10),'metal',.024)
for j,y in enumerate([-.29,.03,.35]):
    ico('Sac_'+str(j),(.51,y,.51),(.188,.164,.206),'orangeGlow',2)
    ico('Sac_highlight',(.655,y-.038,.60),(.048,.068,.07),'orangeHighlight',1)
    for z in [.33,.69]:
        box('Sac_cage',(.59,y,z),(.12,.13,.087),'metalLight',.016)
        bolt('Sac_cage_rivet',(.66,y,z),'brass','X',.021)
    tube('Sac_hose',[(.48,y,.71),(.49,y,.84),(.42,y+.06,.91),(.30,y+.06,.85)],[.044,.047,.043,.035],'rust',8)
# Shell plates for stage five: individual purple shell segments with red outer edges.
bone('Shell',(0,.20,.87),(0,.20,1.10),'Body');group('Shell','Shell')
for j,y in enumerate([.40,.10,-.18]):
    ico('Shell_plate',(0,y,.93),(.44,.30,.20),'purple' if j%2 else 'purpleLight',2)
    for s in [-1,1]:prism('Shell_red_edge',[(y-.18,.91),(y-.13,1.08),(y+.12,1.10),(y+.23,.97),(y+.13,.85)],'X',s*.33,s*.50,'red',.023)
    seg('Shell_spike',(0,y,1.05),(0,y+.11,1.27),.108,.008,'purpleLight',5)
# crab shoulder grasping legs underneath gun; two independent joint chains
for s,L in [(-1,'L'),(1,'R')]:
    a=(s*.31,.12,.22);b=(s*.53,.10,.02);c=(s*.45,.04,-.23)
    bone('CrabUpper_'+L,a,b,'Body');group('CrabUpper_'+L,'Claws')
    ico('Crab_leg_joint',a,(.125,.14,.12),'metalDark',2)
    seg('Crab_upper_leg',a,b,.13,.106,'redDark',7)
    ico('Crab_upper_plate',((a[0]+b[0])/2,.075,.13),(.145,.145,.16),'red',1)
    bone('CrabLower_'+L,b,c,'CrabUpper_'+L);group('CrabLower_'+L,'Claws')
    ico('Crab_knee',b,(.125,.12,.12),'redLight',2)
    tube('Crab_grip_tip',[b,(s*.57,.04,-.10),c],[.105,.09,.008],'red',7)
# flexible tongue independent, physically tucked at rest; extended preview by rig.
bone('Tongue',(0,-.93,.48),(0,-1.75,.48),'JawMount');group('Tongue','Tongue')
pts=[(0,-.93,.48),(0,-1.15,.48),(0,-1.43,.45),(0,-1.72,.38),(.02,-1.94,.39),(.02,-2.07,.53),(.02,-2.03,.68),(.02,-1.89,.71),(.02,-1.84,.64)]
tongue=tube('Tongue',pts,[.145,.145,.14,.13,.115,.098,.077,.058,.020],'tongue',10,flat=.78)
tongue['retract_anchor']=(0,-.93,.48);tongue['extended_scale']=6.25
# sockets correspond to module attachment origins
for n,p in [('Socket_Muzzle',(0,-.78,.50)),('Socket_Right',(.39,.02,.51)),('Socket_Left',(-.39,.02,.51)),('Socket_Top',(0,.14,.88)),('Socket_Stock',(0,.68,.45)),('Socket_Grip',(0,.30,-.18)),('Socket_Eye',(.41,-.49,.96)),('Socket_Claws',(0,.10,.22))]:socket(n,p)
print('BUILT gun',len(C.objects),flush=True)
# ===== ARMOURED CRAB =====
start('Armoured_Crab_Refined','Enemy')
D['Body']=('Root',(0,.03,.49),(0,.03,.84))
group('Body','Carapace')
# body underneath overlapping carapace plates
ico('Underbody',(0,.08,.43),(.63,.48,.33),'purpleDark',2)
ico('Belly_plate',(0,-.04,.26),(.49,.40,.19),'ivory',2)
ico('Main_shell',(0,.10,.68),(.73,.59,.38),'redDark',2)
# angular overlapping top carapace shaped into central ridge, sides and face brow
prism('Front_head_plate',[(-.55,.66),(-.64,.82),(-.35,.96),(0,.89),(.35,.96),(.64,.82),(.55,.66),(0,.70)],'Y',-.53,-.25,'red',.035)
# top polygonal plates, overlapping segmented layered shape
for j,y in enumerate([-.19,.11,.39]):
    ico('Shell_ridge_'+str(j),(0,y,.87),(.46-j*.025,.30,.20),'redLight' if j==0 else 'red',2)
    for s in [-1,1]:
        ico('Side_shell_lobe',(s*.45,y,.72),(.32,.31,.18),'red',1,rot=(0,s*.23,0))
        ico('Sandstone_armour_block',(s*.46,y-.01,.85),(.17,.17,.11),'stone',1,rot=(.13,s*.28,.14))
ico('Crown_stone',(0,-.22,1.05),(.22,.17,.105),'stone',1,rot=(.11,.05,.13))
# face eyes with strong angry brows, pale mandibles
for s,L in [(-1,'L'),(1,'R')]:
    bone('Eye_'+L,(s*.27,-.41,.63),(s*.27,-.55,.63),'Body');group('Eye_'+L,'Eyes')
    ico('Eye_socket',(s*.27,-.43,.63),(.22,.16,.18),'purpleDark',2)
    uv('Amber_eye',(s*.27,-.565,.63),(.154,.091,.143),'amber',16,8)
    uv('Slit_pupil',(s*.27,-.65,.63),(.041,.025,.113),'black',14,8,rot=(0,s*.22,0))
    ico('Eye_glint',(s*.27-.045,-.675,.69),(.032,.014,.034),'white',1)
group('Body','Carapace')
for s in [-1,1]:
    prism('Angry_brow',[(s*.07,.76),(s*.23,.87),(s*.48,.86),(s*.49,.73),(s*.26,.70)],'Y',-.57,-.44,'redLight',.015)
ico('Mouth_under_shadow',(0,-.47,.43),(.30,.13,.14),'purpleDark',2)
for s in [-1,1]:ico('Mandible',(s*.13,-.54,.43),(.16,.105,.10),'ivory',1,rot=(0,s*.23,0))
# three articulated walking legs per side; more natural polygonal joint sequence.
for s,L in [(-1,'L'),(1,'R')]:
    for j,y in enumerate([-.24,.12,.43]):
        a=(s*.49,y,.49);b=(s*.79,y+.08,.40);d=(s*.99,y-.025,.065)
        bone('LegUpper_'+L+str(j),a,b,'Body');group('LegUpper_'+L+str(j),'Legs')
        ico('Leg_hip',a,(.135,.145,.135),'purpleDark',2)
        seg('Leg_upper',a,b,.135,.117,'purple',7)
        ico('Leg_upper_plate',tuple((Vector(a)+Vector(b))*.5),(.18,.12,.13),'purpleLight',1,rot=(0,s*.30,0))
        bone('LegLower_'+L+str(j),b,d,'LegUpper_'+L+str(j));group('LegLower_'+L+str(j),'Legs')
        ico('Knee',b,(.12,.12,.13),'purpleDark',2)
        seg('Leg_lower',b,d,.129,.027,'purple',7)
        ico('Leg_foot',d,(.068,.085,.066),'purpleDark',1)
    # large forward pincers, shoulder & forearm joints plus independent pinch fingers
    a=(s*.45,-.20,.52);b=(s*.70,-.43,.48);d=(s*.80,-.72,.40)
    bone('ClawArm_'+L,a,b,'Body');group('ClawArm_'+L,'Claws')
    ico('Claw_shoulder',a,(.19,.18,.18),'purpleDark',2)
    seg('Claw_upper',a,b,.17,.15,'redDark',8)
    ico('Claw_upper_plate',((a[0]+b[0])/2,-.33,.52),(.20,.22,.18),'red',2)
    bone('ClawFore_'+L,b,d,'ClawArm_'+L);group('ClawFore_'+L,'Claws')
    ico('Claw_elbow',b,(.16,.16,.15),'purple',2)
    seg('Claw_forearm',b,d,.153,.17,'red',8)
    ico('Claw_palm',d,(.30,.28,.23),'redLight',2)
    ico('Claw_palm_plate',(s*.84,-.73,.54),(.23,.21,.115),'red',1)
    ico('Claw_knob',(s*.89,-.75,.62),(.09,.08,.053),'stone',1)
    # pincer lobes shaped by swept curved segments, visibly open at default.
    h=(s*.89,-.80,.40);q=(s*1.07,-1.09,.40)
    bone('PincerOuter_'+L,h,q,'ClawFore_'+L);group('PincerOuter_'+L,'Claws')
    tube('Outer_pincer',[h,(s*1.12,-.91,.43),(s*1.19,-1.12,.37),(s*1.04,-1.29,.34),(s*.93,-1.28,.34)],[.18,.17,.145,.09,.016],'red',8,flat=.83)
    for j in range(2):seg('Pincer_inner_tooth',(s*(1.09+.04*j),-.98-.10*j,.39),(s*(.96+.025*j),-1.04-.10*j,.39),.057,.005,'ivory',5)
    h2=(s*.69,-.83,.36);q2=(s*.73,-1.15,.33)
    bone('PincerInner_'+L,h2,q2,'ClawFore_'+L);group('PincerInner_'+L,'Claws')
    tube('Inner_pincer',[h2,(s*.55,-.99,.34),(s*.64,-1.16,.32),(s*.80,-1.23,.33),(s*.86,-1.20,.33)],[.14,.135,.10,.065,.016],'redDark',8,flat=.83)
    seg('Inner_pincer_tooth',(s*.65,-1.08,.33),(s*.79,-1.09,.33),.055,.005,'ivory',5)
socket('Socket_Weakpoint',(0,-.52,.60));socket('Socket_Drop',(0,.12,.94))
print('BUILT crab',len(C.objects),flush=True)
# ===== SOURCE SAVE, RIG AND EXPORT =====
import bmesh
from mathutils import Quaternion
# Correct closed mesh normals. Set dimensions and material appearance.
for a in assets:
    for o in a['collection'].objects:
        if o.type=='MESH':
            bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(o.data);bm.free()
    bpy.ops.object.select_all(action='DESELECT')
    ms=[o for o in a['collection'].objects if o.type=='MESH']
    for o in ms:o.select_set(True)
    bpy.context.view_layer.objects.active=ms[0];bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
# Source assets placed apart for inspection.
for i,a in enumerate(assets):a['root'].location=(i*4.5,0,0)
scene.world.color=(.15,.15,.15)
studio=bpy.data.collections.new('Studio');scene.collection.children.link(studio)
def st(o):
    for c in list(o.users_collection):c.objects.unlink(o)
    studio.objects.link(o)
def light(n,pos,power,sz,col):
    bpy.ops.object.light_add(type='AREA',location=pos);o=bpy.context.object;o.name=n;o.data.energy=power;o.data.shape='DISK';o.data.size=sz;o.data.color=col;o.rotation_euler=(Vector((0,0,.7))-o.location).to_track_quat('-Z','Y').to_euler();st(o)
light('Warm_Key',(-3,-4,6),750,3.8,(1,.86,.72));light('Soft_Fill',(4,-3,3),470,4,(.76,.87,1));light('Rim',(1,3,5),950,3,(1,.84,.64))
mat('StudioSand',(.58,.42,.25));bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.045));floor=bpy.context.object;floor.data.materials.append(M['StudioSand']);st(floor)
bpy.ops.object.camera_add(location=(3,-6,3));cam=bpy.context.object;st(cam);cam.data.type='ORTHO';scene.camera=cam
scene.render.engine='CYCLES';scene.cycles.samples=70;scene.cycles.use_denoising=False;scene.render.resolution_x=1000;scene.render.resolution_y=1000;scene.view_settings.view_transform='AgX';scene.view_settings.look='AgX - Medium High Contrast';scene.view_settings.exposure=-.08
for scr in bpy.data.screens:
    for ar in scr.areas:
        if ar.type=='VIEW_3D':ar.spaces.active.region_3d.view_distance=14;ar.spaces.active.region_3d.view_location=(4.5,0,.8);ar.spaces.active.shading.type='MATERIAL'
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(P,'Blender','Flagship_Modeling_Source.blend'))
manifest=[]
def rot(b,axis,angle):
    v=b.bone.matrix_local.to_3x3().inverted()@Vector(axis);b.rotation_quaternion=Quaternion(v.normalized(),angle)
def action_for(rig,clip,cat,name):
    rig.animation_data_create();a=bpy.data.actions.new(name+'_'+clip);rig.animation_data.action=a
    frames=[1,9,17,25,33] if clip!='Attack' else [1,6,11,19,31]
    for f in frames:
        phase=(f-1)/(frames[-1]-1);w=sin(phase*2*pi);pulse=sin(phase*pi)
        for b in rig.pose.bones:
            n=b.name;b.rotation_mode='QUATERNION';b.rotation_quaternion=(1,0,0,0);b.location=(0,0,0);b.scale=(1,1,1)
            if clip=='Idle':
                if n=='Body':b.scale=(1+.012*w,1-.010*w,1+.012*w)
                if n=='Head':rot(b,(0,0,1),.035*w)
                if n=='ScarfTail':rot(b,(0,0,1),.13*w)
                if n=='Eye' or n.startswith('Eye_'):rot(b,(0,0,1),.04*w)
            if clip=='Move':
                s=-1 if '_L' in n else 1
                if n.startswith(('UpperArm','Thigh')):rot(b,(1,0,0),(.46 if n.startswith('Thigh') else -.48)*s*w)
                elif n.startswith('Shin'):rot(b,(1,0,0),.34*max(0,s*w))
                elif n.startswith('Forearm'):rot(b,(1,0,0),.20*s*w)
                elif n.startswith('Foot'):rot(b,(1,0,0),-.20*s*w)
                elif n.startswith('LegUpper'):
                    idx=int(n[-1]);rot(b,(0,0,1),.23*sin(phase*2*pi+idx*pi+s*pi/2)*s)
                elif n.startswith('LegLower'):
                    idx=int(n[-1]);rot(b,(0,1,0),.20*max(0,sin(phase*2*pi+idx*pi+s*pi/2))*s)
                elif n=='ScarfTail':rot(b,(0,0,1),.20*w)
                if n=='Root' and cat=='Character':b.location=b.bone.matrix_local.to_3x3().inverted()@Vector((0,0,.045*abs(w)))
            if clip=='Attack':
                if n=='Tongue':b.scale=({1:1,6:2.6,11:6.25,19:3.0,31:1}[f],)*3
                if n=='JawUpper':rot(b,(1,0,0),-.12*pulse)
                if n=='JawLower':rot(b,(1,0,0),.09*pulse)
                if n=='BombSacs':b.scale=(1+.10*pulse,)*3
                if n.startswith('CrabUpper'):rot(b,(0,1,0),.20*pulse*(-1 if '_L' in n else 1))
                if n.startswith('CrabLower'):rot(b,(0,1,0),-.26*pulse*(-1 if '_L' in n else 1))
                if n.startswith('ClawArm'):rot(b,(0,0,1),.31*pulse*(-1 if '_L' in n else 1))
                if n.startswith('ClawFore'):rot(b,(1,0,0),.22*pulse)
                if n.startswith('PincerOuter'):rot(b,(0,0,1),-.27*pulse*(-1 if '_L' in n else 1))
                if n.startswith('PincerInner'):rot(b,(0,0,1),.21*pulse*(-1 if '_L' in n else 1))
                if n=='UpperArm_R':rot(b,(1,0,0),-.55*pulse)
                if n=='Forearm_R':rot(b,(1,0,0),-.45*pulse)
                if n=='Body' and cat=='Weapon':b.location=b.bone.matrix_local.to_3x3().inverted()@Vector((0,.055*pulse,0))
            for path in ('location','rotation_quaternion','scale'):b.keyframe_insert(data_path=path,frame=f,group=n)
    rig.animation_data.action=None
    t=rig.animation_data.nla_tracks.new();t.name=clip;strip=t.strips.new(clip,1,a);strip.name=clip;strip.extrapolation='NOTHING'
    return t
for a in assets:
    col=a['collection'];root=a['root'];old=root.location.copy();root.location=(0,0,0);bpy.context.view_layer.update()
    name=a['name'];cat=a['category'];ms=[o for o in col.objects if o.type=='MESH']
    arm=bpy.data.armatures.new(name+'_Skeleton');rig=bpy.data.objects.new(name+'_Rig',arm);col.objects.link(rig);rig.parent=root;rig.show_in_front=True;a['rig']=rig
    bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);bpy.context.view_layer.objects.active=rig;bpy.ops.object.mode_set(mode='EDIT')
    for n,(parent,h,t) in a['bones'].items():
        b=arm.edit_bones.new(n);b.head=h;b.tail=t;b.use_deform=True
    for n,(parent,h,t) in a['bones'].items():
        if parent:arm.edit_bones[n].parent=arm.edit_bones[parent]
    bpy.ops.object.mode_set(mode='OBJECT')
    # Weight parts to their own articulated bones. Tongue has a true tucked rest mesh.
    groups={}
    for o in ms:
        if 'retract_anchor' in o:
            an=Vector(o['retract_anchor']);inv=o.matrix_world.inverted()
            for v in o.data.vertices:v.co=inv@(an+(o.matrix_world@v.co-an)/o['extended_scale'])
        vg=o.vertex_groups.new(name=o['bone']);vg.add(list(range(len(o.data.vertices))),1.0,'REPLACE')
        mw=o.matrix_world.copy();o.parent=rig;o.matrix_world=mw
        module=o['module'] if cat!='Character' else 'Character'
        groups.setdefault(module,[]).append(o)
    for module,obs in groups.items():
        bpy.ops.object.select_all(action='DESELECT')
        for o in obs:o.select_set(True)
        active=obs[0];bpy.context.view_layer.objects.active=active
        if len(obs)>1:bpy.ops.object.join()
        active.name=module+'_Mesh';active['module']=module
        mod=active.modifiers.new('Skin','ARMATURE');mod.object=rig
    ms=[o for o in col.objects if o.type=='MESH']
    clips=['Idle','Attack'] if cat=='Weapon' else ['Idle','Move','Attack']
    tracks=[action_for(rig,k,cat,name) for k in clips]
    scene.frame_set(1)
    bpy.ops.object.select_all(action='DESELECT')
    for o in col.objects:o.select_set(True)
    bpy.context.view_layer.objects.active=rig
    # export exact socket names by ensuring uniqueness across collections
    socks=[o for o in col.objects if 'socket_name' in o]
    for other in assets:
        if other is not a:
            for o in other['collection'].objects:
                if 'socket_name' in o:o.name=other['name']+'__'+o['socket_name']
    for o in socks:o.name=o['socket_name']
    f=os.path.join(P,'FBX',name+'.fbx')
    bpy.ops.export_scene.fbx(filepath=f,use_selection=True,object_types={'EMPTY','ARMATURE','MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,bake_anim=True,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=True,bake_anim_use_all_bones=True,add_leaf_bones=False,bake_anim_simplify_factor=0)
    # export weapon modules as independently selectable FBXs sharing the same armature and common origin.
    if cat=='Weapon':
        folder=os.path.join(P,'FBX','Gun_Modules');os.makedirs(folder,exist_ok=True)
        for o in ms:
            bpy.ops.object.select_all(action='DESELECT');root.select_set(True);rig.select_set(True);o.select_set(True)
            for s in socks:s.select_set(True)
            bpy.context.view_layer.objects.active=rig
            bpy.ops.export_scene.fbx(filepath=os.path.join(folder,o['module']+'.fbx'),use_selection=True,object_types={'EMPTY','ARMATURE','MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,bake_anim=True,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=True,add_leaf_bones=False,bake_anim_simplify_factor=0)
    for t in tracks:t.mute=True
    for p in rig.pose.bones:p.matrix_basis.identity()
    scene.frame_set(1);root.location=old
    tri=0
    for o in ms:o.data.calc_loop_triangles();tri+=len(o.data.loop_triangles)
    manifest.append(dict(name=name,category=cat,file=os.path.relpath(f,P),triangles=tri,mesh_objects=len(ms),bones=list(arm.bones.keys()),clips=clips,sockets=[o['socket_name'] for o in socks],modules=[o['module'] for o in ms]))
    print('EXPORTED',name,tri,len(ms),len(arm.bones),flush=True)
json.dump(manifest,open(os.path.join(P,'manifest.json'),'w'),indent=2)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(P,'Blender','Flagship_Rigged_Assets.blend'))
# ===== actual render checks =====
for a in assets:
    for b in assets:b['collection'].hide_render=b is not a
    a['root'].location=(0,0,0)
    rig=a['rig'];rig.animation_data.action=None
    for t in rig.animation_data.nla_tracks:t.mute=True
    for b in rig.pose.bones:b.matrix_basis.identity()
    if a['category']=='Character':
        target=(0,0,1.02);cam.location=(3.1,-6,2.7);cam.data.ortho_scale=2.65
    elif a['category']=='Weapon':
        target=(0,-.43,.44);cam.location=(5,-3.3,2.4);cam.data.ortho_scale=3.45
        floor.location.z=-.49
        rig.animation_data.action=bpy.data.actions[a['name']+'_Attack']
    else:
        target=(0,-.18,.52);cam.location=(3.15,-6.0,2.7);cam.data.ortho_scale=3.35;floor.location.z=-.035
    cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler()
    scene.frame_set(11 if a['category']=='Weapon' else 1)
    scene.render.filepath=os.path.join(P,'Previews',a['name']+'.png');bpy.ops.render.render(write_still=True)
    if a['category']=='Weapon':
        scene.frame_set(1);scene.render.filepath=os.path.join(P,'Previews','Living_Gun_Retracted.png');bpy.ops.render.render(write_still=True)
    if a['category']=='Character':
        cam.location=(3,6,2.8);cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler();scene.render.filepath=os.path.join(P,'Previews','Scavenger_Back.png');bpy.ops.render.render(write_still=True)
print('COMPLETE',flush=True)
