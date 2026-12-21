import bpy, math, os, random, json
from mathutils import Vector
from math import sin,cos,pi
P=os.path.abspath(os.path.join(os.path.dirname(__file__),'..'))
random.seed(14)
bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(use_global=False)
for c in list(bpy.data.collections): 
    if c.name!='Collection': bpy.data.collections.remove(c)
for m in list(bpy.data.materials): bpy.data.materials.remove(m)
scene=bpy.context.scene
scene.unit_settings.system='METRIC'
M={}
def mat(n,c,rough=.72,metal=0,emit=0):
    m=bpy.data.materials.new(n);m.diffuse_color=(*c,1);m.use_nodes=True;p=m.node_tree.nodes.get('Principled BSDF');p.inputs['Base Color'].default_value=(*c,1);p.inputs['Roughness'].default_value=rough;p.inputs['Metallic'].default_value=metal
    if emit:p.inputs['Emission Color'].default_value=(*c,1);p.inputs['Emission Strength'].default_value=emit
    M[n]=m;return m
for n,c in {'teal':(.055,.31,.29),'tealdark':(.025,.16,.15),'gold':(.92,.48,.025),'tan':(.59,.34,.15),'cream':(.91,.67,.29),'brown':(.21,.105,.055),'dark':(.045,.025,.023),'rust':(.35,.15,.075),'steel':(.15,.16,.17),'red':(.64,.095,.055),'purple':(.34,.08,.23),'blue':(.16,.40,.65),'lime':(.29,.50,.012),'olive':(.12,.22,.006),'pink':(.82,.07,.19),'mouth':(.075,.008,.021),'sand':(.72,.37,.15),'sandlight':(.87,.53,.26),'sanddark':(.45,.22,.10),'ivory':(.83,.63,.36),'white':(.86,.85,.66)}.items():mat(n,c)
mat('amber',(.98,.42,.009),.3,emit=.35);mat('orange glow',(1,.23,.015),.35,emit=.9);mat('green glow',(.40,.9,.025),.35,emit=.7);mat('violet glow',(.47,.055,.9),.35,emit=.75);mat('cyan glow',(.02,.72,.7),.35,emit=.6)
ROOT=None; C=None; manifest=[]; assets=[]
def start(name,category):
    global ROOT,C
    C=bpy.data.collections.new(name); scene.collection.children.link(C)
    ROOT=bpy.data.objects.new(name+'_Root',None); C.objects.link(ROOT);ROOT.empty_display_size=.15
    ROOT['category']=category;ROOT['forward_blender']='-Y'
    return ROOT
def link(o,n,m=None,parent=True):
    o.name=n
    for col in list(o.users_collection):col.objects.unlink(o)
    C.objects.link(o)
    if parent:o.parent=ROOT
    if m:o.data.materials.append(M[m])
    return o
def ico(n,p,s,m,sub=2,rot=None):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=sub,radius=1,location=p);o=bpy.context.object;o.scale=s
    if rot:o.rotation_euler=rot
    return link(o,n,m)
def uv(n,p,s,m,seg=12,rings=6):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg,ring_count=rings,radius=1,location=p);o=bpy.context.object;o.scale=s;return link(o,n,m)
def box(n,p,s,m,bevel=.04,rot=None):
    bpy.ops.mesh.primitive_cube_add(size=1,location=p);o=bpy.context.object;o.dimensions=s;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    if rot:o.rotation_euler=rot
    if bevel:
        mod=o.modifiers.new('Single edge bevel','BEVEL');mod.width=bevel;mod.segments=1;bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=mod.name)
    return link(o,n,m)
def segment(n,a,b,r1,r2,m,verts=8):
    a,b=Vector(a),Vector(b);d=b-a
    bpy.ops.mesh.primitive_cone_add(vertices=verts,radius1=r1,radius2=r2,depth=d.length,location=(a+b)/2)
    o=bpy.context.object;o.rotation_euler=d.to_track_quat('Z','Y').to_euler();return link(o,n,m)
def tube(n,pts,rs,m,sides=8):
    v=[];f=[]
    for i,p in enumerate(pts):
        p=Vector(p);d=Vector(pts[min(i+1,len(pts)-1)])-Vector(pts[max(0,i-1)]);d.normalize()
        u=d.cross(Vector((0,0,1)))
        if u.length<.05:u=d.cross(Vector((1,0,0)))
        u.normalize();w=d.cross(u).normalized()
        for j in range(sides):
            ang=j*2*pi/sides;v.append(tuple(p+rs[i]*(cos(ang)*u+sin(ang)*w)))
    for i in range(len(pts)-1):
        for j in range(sides): k=(j+1)%sides;f.append((i*sides+j,i*sides+k,(i+1)*sides+k,(i+1)*sides+j))
    f+=[tuple(range(sides-1,-1,-1)),tuple((len(pts)-1)*sides+j for j in range(sides))]
    me=bpy.data.meshes.new(n);me.from_pydata(v,[],f);me.update();o=bpy.data.objects.new(n,me);C.objects.link(o);o.parent=ROOT;me.materials.append(M[m]);return o
def torus(n,p,major,minor,m,rot=(pi/2,0,0)):
    bpy.ops.mesh.primitive_torus_add(major_segments=12,minor_segments=6,location=p,major_radius=major,minor_radius=minor,rotation=rot);return link(bpy.context.object,n,m)
def socket(n,p):
    o=bpy.data.objects.new(n,None);C.objects.link(o);o.parent=ROOT;o.location=p;o.empty_display_type='ARROWS';o.empty_display_size=.12;return o
def eye(n,p,rx=.22,side=0):
    x,y,z=p
    ico(n+'_lens',(x,y,z),(rx,.55*rx,rx),'amber',2)
    ico(n+'_pupil',(x,y-rx*.49,z),(.23*rx,.16*rx,.73*rx),'dark',2)
    ico(n+'_glint',(x-rx*.20,y-rx*.62,z+rx*.36),(.14*rx,.08*rx,.19*rx),'white',1)
def finish():
    cat=ROOT['category'];name=C.name
    # scale applied for export; asset objects individually editable.
    bpy.ops.object.select_all(action='DESELECT')
    meshes=[o for o in C.objects if o.type=='MESH']
    for o in meshes:o.select_set(True)
    bpy.context.view_layer.objects.active=meshes[0];bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    tris=0
    for o in meshes:o.data.calc_loop_triangles();tris+=len(o.data.loop_triangles)
    bpy.ops.object.select_all(action='DESELECT')
    for o in C.objects:o.select_set(True)
    bpy.context.view_layer.objects.active=ROOT
    folder=os.path.join(P,'FBX',cat);os.makedirs(folder,exist_ok=True)
    path=os.path.join(folder,name+'.fbx')
    bpy.ops.export_scene.fbx(filepath=path,use_selection=True,object_types={'EMPTY','MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,bake_anim=False)
    manifest.append(dict(name=name,category=cat,triangles=tris,mesh_objects=len(meshes),file=os.path.relpath(path,P),sockets=[o.name for o in C.objects if o.type=='EMPTY' and o!=ROOT]))
    assets.append((name,cat,C,ROOT))
    print('ASSET',name,tris,flush=True)
# characters: shared design language, distinct helmet and clothing silhouettes. Front -Y.
def hero(name,col,kind):
    start(name,'Characters')
    h=1 if kind not in ['scrapper','demo'] else .92
    w=1.19 if kind in ['scrapper','demo'] else .86 if kind=='scout' else 1
    # pants, boots, wrapping, tunic
    for s,l in [(-1,'L'),(1,'R')]:
        x=s*.20*w
        box('Boot_'+l,(x,-.045,.13),(.31,.43,.26),'brown',.055)
        segment('Shin_'+l,(x,0,.24),(x,.015,.52*h),.125,.135,'cream')
        ico('Trouser_'+l,(x,.015,.61*h),(.16,.18,.24),'brown',2)
    segment('Tunic',(0,0,.55*h),(0,0,1.10*h),.47*w,.31*w,col,10)
    box('Belt',(0,-.015,.82*h),(.75*w,.49,.09),'brown',.025)
    box('Buckle',(0,-.28,.82*h),(.13,.05,.11),'gold',.015)
    # upper arms in relaxed A pose; hands open blocks 
    for s,l in [(-1,'L'),(1,'R')]:
        a=(s*.30*w,0,1.08*h);b=(s*.49*w,-.015,.87*h);d=(s*.64*w,-.07,.69*h)
        segment('Upper_arm_'+l,a,b,.13,.115,col)
        segment('Forearm_'+l,b,d,.12,.10,'cream')
        box('Glove_'+l,(s*.66*w,-.07,.65*h),(.20,.19,.22),'brown',.035,rot=(0,s*.25,0))
        box('Cuff_'+l,(s*.53*w,-.025,.80*h),(.18,.19,.10),'tan',.02)
    # neck scarf with trailing cloth
    torus('Scarf',(0,0,1.16*h),.25*w,.085,'gold' if kind in ['scavenger','scrapper'] else 'cream',rot=(0,0,0))
    box('Scarf_tail',(.36,.15,1.04*h),(.50,.07,.18),'gold' if kind in ['scavenger','scrapper'] else 'cream',.015,(0,.24,-.25))
    # oversized hood/helm and black face opening
    z=1.49*h
    if kind=='demo':
        uv('Pot_helmet',(0,0,z),(.41*w,.33,.32),'rust',12,6);torus('Helmet_ring',(0,0,z-.12),.37*w,.045,'tan',(0,0,0));torus('Pot_handle',(0,.03,z+.30),.11,.03,'brown')
    elif kind=='scrapper':
        ico('Heavy_helmet',(0,0,z),(.40*w,.35,.32),'red',2)
        for s in [-1,1]:box('Temple_plate',(s*.36*w,.01,z),(.18,.32,.28),'steel',.045)
        box('Forehead_plate',(0,-.28,z+.14),(.48,.12,.15),'rust',.03)
    elif kind=='medic':
        ico('Hair',(0,.02,z),(.36,.30,.34),col,2)
        for j in range(3):segment('Hair_spike',(0,.07,z+.21),((j-1)*.15,.06,z+.45),.10,.015,col,5)
    else:
        ico('Hood',(0,.015,z),(.38*w,.34,.41),col,2)
        segment('Hood_tip',(0,.06,z+.23),(0,.22,z+.45),.19,.015,col,6)
    ico('Face_void',(0,-.274,z-.035),(.28*w,.10,.225),'dark',2)
    for s in [-1,1]:
        ico('Eye_'+str(s),(s*.105*w,-.361,z-.025),(.065,.025,.092),'amber',2)
    if kind in ['scout','medic']:
        for s in [-1,1]:torus('Goggle_'+str(s),(s*.115,-.34,z+.09),.105,.026,'tan')
    if kind=='hive':
        for s in [-1,1]:tube('Antenna_'+str(s),[(s*.14,.015,z+.26),(s*.22,.025,z+.46),(s*.30,-.02,z+.51)],[.035,.025,.014],'lime',6)
        for s in [-1,1]:ico('Wing_'+str(s),(s*.32,.26,.88*h),(.21,.055,.43),'cream',1,(0,s*.35,0))
    if kind=='medic':
        box('Apron',(0,-.258,.72*h),(.48,.05,.42),'white',.015)
        box('Cross_vertical',(0,-.294,.75*h),(.07,.025,.20),'red',.004);box('Cross_horizontal',(0,-.294,.75*h),(.19,.025,.07),'red',.004)
    # equipment pack and straps
    box('Backpack',(0,.30,.98*h),(.48*w,.27,.54),'tan',.05)
    box('Pack_lid',(0,.32,1.25*h),(.51*w,.31,.15),'brown',.035)
    segment('Bedroll',(-.25,.33,1.31*h),(.25,.33,1.31*h),.105,.105,'cream',10)
    for s in [-1,1]:box('Harness',(s*.19*w,-.25,1.03*h),(.065,.055,.38),'tan',.012)
    box('Satchel',(.29*w,-.19,.70*h),(.23,.18,.25),'tan',.03)
    box('Patch',(-.18,-.24,z+.15),(.11,.04,.10),'cream',.01)
    socket('Socket_Weapon_R',(.66*w,-.10,.64*h));socket('Socket_Backpack',(0,.46,1.0*h));socket('Socket_Head',(0,0,z+.35))
    finish()
for n,col,k in [('Scavenger','teal','scavenger'),('Scrapper','red','scrapper'),('Stalker','purple','scout'),('Demolitionist','teal','demo'),('Hivekeeper','lime','hive'),('Alchemist','blue','medic')]:hero(n,col,k)

# Weapons: -Y forward, origin at grip. Standard module socket positions across same chassis.
def core(length=.95,scale=1):
    w=.35*scale
    box('Receiver',(0,-.13,.25),(w,length,.34*scale),'rust',.045)
    box('Top_rail',(0,-.13,.44*scale),(w*.83,length*.88,.06),'steel',.02)
    box('Bottom_rail',(0,-.13,.07),(w*.80,length*.80,.065),'steel',.012)
    box('Grip',(0,.13,-.04),(.22,.23,.40),'brown',.038,(.19,0,0))
    for j in range(3):box('Grip_wrap',(0,.13,-.20+j*.075),(.23,.24,.036),'cream',.009,(.19,0,0))
    for s in [-1,1]:
        for y in [-.42,.12]:segment('Bolt',(s*w*.49,y,.26),(s*w*.56,y,.26),.035,.035,'tan',6)
    segment('Barrel',(0,-length*.5-.13,.25),(0,-length*.5-.29,.25),.13*scale,.14*scale,'steel',10)
    torus('Muzzle_rim',(0,-length*.5-.295,.25),.112*scale,.035*scale,'rust')
    ico('Muzzle_dark',(0,-length*.5-.30,.25),(.095*scale,.025,.095*scale),'dark',1)
    socket('Socket_Muzzle',(0,-length*.5-.30,.25));socket('Socket_Top',(0,-.10,.46));socket('Socket_Left',(-w*.5,-.13,.25));socket('Socket_Right',(w*.5,-.13,.25));socket('Socket_Stock',(0,length*.5-.12,.25));socket('Socket_Grip',(0,0,0))
def jaw(p=(0,-.65,.25),size=.52,tongue=True):
    x,y,z=p;r=size*.5
    torus('Mouth_frame',(x,y,z),r,.075,'rust')
    ico('Mouth_cavity',(x,y+.025,z),(r,.07,r),'mouth',2)
    for j in range(10):
        a=j*2*pi/10;v=(x+r*.88*cos(a),y-.065,z+r*.88*sin(a));q=(x+r*.54*cos(a),y-.095,z+r*.54*sin(a));segment('Tooth',v,q,.043,.005,'ivory',5)
    if tongue:tube('Tongue',[(x,y-.08,z-.06),(x,y-.33,z-.11),(x+.12,y-.49,z-.05),(x+.21,y-.53,z+.09)],[.10,.095,.075,.035],'pink',8)
def sac(p=(0,0,0),color='orange glow',count=3):
    x,y,z=p
    box('Sac_mount',(x,y,z),(.12,.52,.11),'steel',.016)
    for j in range(count):
        q=y+(j-(count-1)/2)*.19
        ico('Sac_'+str(j),(x,q,z),(.12,.095,.12),color,2)
        torus('Sac_band',(x,q,z),.102,.018,'rust',(0,0,0))
def claw(a,b,sgn=1,scale=1):
    a=Vector(a);b=Vector(b);mid=(a+b)/2+Vector((sgn*.12,0,.08))*scale
    ico('Claw_joint',a,(.095*scale,)*3,'steel',1)
    segment('Claw_arm',a,mid,.10*scale,.085*scale,'red')
    segment('Claw_tip',mid,b,.09*scale,.025*scale,'red')
def gun(name,kind):
    start(name,'Weapons')
    L=1.65 if kind=='sniper' else 1.0 if kind in ['rotary','shotgun'] else .95
    core(L,1.15 if kind in ['rotary','shotgun'] else 1)
    y=-L*.5-.30
    if kind=='starter':
        ico('Eye_housing',(0,-.15,.48),(.18,.19,.17),'rust',2);eye('Sleepy_eye',(0,-.29,.49),.13);box('Lid',(0,-.33,.57),(.24,.055,.075),'rust',.018)
    elif kind=='frog':
        jaw((0,y,.27),.61);eye('Cyclops',(0,-.30,.66),.22);sac((.28,-.10,.25));sac((-.28,-.10,.25));claw((.12,.05,.12),(.42,-.01,-.17),1);claw((-.12,.05,.12),(-.42,-.01,-.17),-1)
    elif kind=='shotgun':
        for x in [-.18,.18]:jaw((x,y,.27),.36,False)
        ico('Crab_shell',(0,.09,.43),(.36,.41,.19),'red',2);eye('Crab_eye',(0,-.34,.57),.16);sac((.30,-.12,.25))
    elif kind=='sniper':
        segment('Spine_barrel',(0,-.35,.27),(0,y-.20,.27),.11,.08,'ivory',8)
        for j in range(5):segment('Bone_rib',(.07,-.38-j*.16,.28),(.21,-.51-j*.16,.40),.06,.008,'ivory',5)
        segment('Scope_body',(0,.12,.57),(0,-.39,.57),.17,.19,'purple',10);eye('Scope_eye',(0,-.42,.57),.15)
    elif kind=='puffer':
        ico('Puffer',(0,y+.04,.29),(.34,.30,.34),'orange glow',2);torus('Puffer_mouth',(0,y-.25,.29),.14,.055,'pink');ico('Puffer_tube',(0,y-.27,.29),(.12,.025,.12),'mouth',2);eye('Puffer_eye',(0,y-.13,.53),.12)
        for j in range(7):
            a=2*pi*j/7;segment('Spine',(.28*cos(a),y+.02,.29+.28*sin(a)),(.42*cos(a),y+.02,.29+.42*sin(a)),.067,.006,'ivory',5)
    elif kind=='insect':
        ico('Carapace',(0,.10,.49),(.29,.39,.17),'lime',2);jaw((0,y,.25),.43,False);sac((.24,-.13,.24),'green glow')
        eye('Insect_eye',(0,-.51,.49),.12)
        for s in [-1,1]:tube('Feelers',[(s*.10,-.3,.52),(s*.24,-.45,.76),(s*.33,-.60,.79)],[.035,.025,.012],'olive',6)
    elif kind=='squid':
        ico('Squid_head',(0,-.18,.53),(.27,.29,.26),'purple',2);eye('Squid_eye',(0,-.40,.56),.16);sac((.24,-.10,.23),'violet glow')
        for j in range(5):
            a=2*pi*j/5; x=.17*cos(a);z=.26+.17*sin(a);tube('Tentacle',[(x,y,z),(x*1.6,y-.17,z+(z-.26)*.4),(x*2,y-.30,z+(z-.26)*.8),(x*1.6,y-.38,z+(z-.26)*1.1)],[.07,.065,.044,.013],'pink',7)
    elif kind=='fungal':
        for x,y0,z0,r in [(0,.12,.70,.25),(.23,-.13,.58,.16),(-.16,.27,.57,.17)]:
            segment('Stem',(x,y0,.40),(x,y0,z0),.07,.06,'cream');ico('Cap',(x,y0,z0), (r,r,.13),'teal',2);ico('Cap_spot',(x,y0,z0+.105),(.065,.06,.025),'cream',1)
        ico('Spore_bladder',(0,-.05,-.03),(.24,.24,.23),'gold',2);torus('Spore_bell',(0,y-.05,.25),.19,.07,'cream');ico('Spore_core',(0,y-.06,.25),(.13,.03,.13),'green glow',2)
    elif kind=='rotary':
        segment('Rotor',(0,-.30,.28),(0,y-.22,.28),.38,.38,'steel',12)
        for j in range(6):
            a=2*pi*j/6;x=.245*cos(a);z=.28+.245*sin(a);jaw((x,y-.26,z),.20,False)
        for x in [-.18,0,.18]:eye('Eye_array',(x,-.32,.68),.105)
        ico('Living_back',(0,.12,.48),(.35,.35,.21),'purple',2)
    finish()
for n,k in [('Starter_Gun','starter'),('Frog_Blas ter'.replace(' ',''),'frog'),('Crab_Shotgun','shotgun'),('Bone_Sniper','sniper'),('Puffer_Launcher','puffer'),('Mantis_Carbine','insect'),('Squid_Cannon','squid'),('Spore_Thrower','fungal'),('Mouth_Minigun','rotary')]:gun(n,k)
# individual attachment prefabs, origin at attachment socket
for name,kind in [('Mutation_Tongue','tongue'),('Mutation_Bomb_Sacs','sac'),('Mutation_Crab_Claw','claw'),('Mutation_Carapace','shell'),('Mutation_Eye','eye'),('Mutation_Venom_Sacs','venom'),('Mutation_Shock_Tentacle','shock'),('Mutation_Spore_Cap','spore')]:
    start(name,'Mutations')
    if kind=='tongue':jaw((0,0,0),.54)
    elif kind in ['sac','venom']:sac((0,0,0),'orange glow' if kind=='sac' else 'green glow')
    elif kind=='claw':claw((0,0,0),(.30,-.12,-.33),1,1.2)
    elif kind=='shell':ico('Shell',(0,0,.12),(.37,.48,.19),'red',2);box('Mount',(0,0,0),(.24,.29,.09),'steel',.02)
    elif kind=='eye':ico('Eye_mount',(0,0,0),(.24,.21,.23),'rust',2);eye('Single_eye',(0,-.16,.04),.19)
    elif kind=='shock':tube('Tentacle',[(0,0,0),(0,-.18,-.12),(.1,-.38,-.16),(.23,-.43,0)],[.1,.09,.07,.025],'purple');ico('Electric_tip',(.23,-.43,0),(.055,.055,.055),'violet glow',1)
    elif kind=='spore':segment('Stem',(0,0,0),(0,0,.31),.09,.075,'cream');ico('Cap',(0,0,.34),(.31,.29,.15),'teal',2)
    finish()
# use the approved frog exactly, via its original FBX. Independent editable meshes preserved.
start('Frog_Enemy','Enemies')
bpy.ops.object.select_all(action='DESELECT')
frog_src=os.path.join(P,'Source','Approved_Frog.fbx')
bpy.ops.import_scene.fbx(filepath=frog_src)
imported=list(bpy.context.selected_objects)
for o in imported:
    if o.type=='MESH':
        mw=o.matrix_world.copy()
        for c in list(o.users_collection):c.objects.unlink(o)
        C.objects.link(o);o.parent=ROOT;o.matrix_world=mw
for o in imported:
    if o.type!='MESH':bpy.data.objects.remove(o,do_unlink=True)
finish()
def feet(x=.3,y=-.05,r=.17,z=.1,m='brown'):
    for s in [-1,1]:ico('Foot',(s*x,y,z),(r,r*1.35,r*.70),m,2)
def crab_legs(cx,cy,z,scale=1,count=3):
    for s in [-1,1]:
        for j in range(count):
            y=cy+(j-(count-1)/2)*.34*scale
            a=(cx+s*.40*scale,y,z);b=(cx+s*.78*scale,y+.08*scale,z+.12*scale);c=(cx+s*1.01*scale,y-.09*scale,.06)
            ico('Leg_joint',a,(.13*scale,)*3,'purple',1)
            segment('Upper_leg',a,b,.14*scale,.115*scale,'red')
            segment('Lower_leg',b,c,.13*scale,.035*scale,'red')
def enemy(name,kind):
    start(name,'Enemies')
    if kind=='bomb':
        ico('Bomb_body',(0,0,.60),(.52,.49,.53),'brown',2)
        torus('Metal_band',(0,0,.56),.48,.055,'tan',(0,0,0))
        ico('Eye_window',(0,-.441,.67),(.31,.065,.19),'dark',2)
        for s in [-1,1]:ico('Eye',(s*.115,-.499,.67),(.063,.025,.095),'amber',2)
        feet(.25,-.06,.17,.12);tube('Fuse',[(0,0,1.08),(0,.03,1.27),(.12,0,1.37)],[.065,.044,.032],'cream')
        ico('Spark',(.12,0,1.38),(.10,.10,.10),'orange glow',1)
    elif kind=='crab':
        ico('Body',(0,.05,.51),(.72,.50,.40),'purple',2)
        ico('Upper_shell',(0,.05,.72),(.72,.52,.33),'red',2)
        for s in [-1,1]:eye('Eye',(s*.23,-.38,.69),.15);claw((s*.44,-.21,.47),(s*.91,-.75,.28),s,1.2);claw((s*.52,-.30,.42),(s*.94,-.66,.47),s,1.1)
        crab_legs(0,.1,.40,.73)
    elif kind=='fungus':
        ico('Body',(0,0,.38),(.46,.40,.37),'tealdark',2)
        ico('Cap',(0,.01,.89),(.70,.65,.34),'teal',2)
        for x,y,z in [(-.30,-.27,1.10),(.32,.08,1.14),(.02,.30,1.18),(0,-.35,1.14)]:ico('Spots',(x,y,z),(.15,.14,.035),'cream',1)
        for s in [-1,1]:eye('Eye',(s*.16,-.35,.49),.10);ico('Spore_sac',(s*.47,-.02,.52),(.18,.18,.19),'green glow',2)
        for s in [-1,1]:
            for y in [-.24,.23]:segment('Root_leg',(s*.20,y,.36),(s*.39,y,.07),.13,.07,'tan',6)
    elif kind=='worm':
        for j in range(5):ico('Segment',(0,.25*j,.32+.13*j),(.44-.035*j,.35,.36-.025*j),'sandlight' if j%2==0 else 'tan',2)
        ico('Head',(0,-.22,.55),(.46,.37,.45),'rust',2)
        for s in [-1,1]:eye('Eye',(s*.23,-.47,.66),.13)
        torus('Drill_socket',(0,-.54,.48),.25,.06,'ivory')
        segment('Drill',(0,-.58,.48),(0,-1.13,.48),.23,.015,'orange glow',8)
        for j in range(2):torus('Drill_rib',(0,-.67-j*.13,.48),.20-j*.055,.035,'rust')
    elif kind=='cactus':
        ico('Cactus_body',(0,0,.65),(.49,.43,.60),'lime',2);feet(.24,-.05,.17,.13,'tan')
        for s in [-1,1]:ico('Arm',(s*.43,0,.68),(.24,.22,.29),'olive',2);eye('Eye',(s*.14,-.38,.77),.11)
        ico('Mouth',(0,-.42,.51),(.20,.045,.12),'mouth',2)
        for j in range(10):
            a=2*pi*j/10;v=(.43*cos(a),.40*sin(a),.72);segment('Thorn',v,(.58*cos(a),.55*sin(a),.81),.055,.005,'ivory',5)
        for j in range(6):
            a=2*pi*j/6;ico('Petal',(.20*cos(a),.20*sin(a),1.24),(.15,.15,.07),'pink',1)
        ico('Flower_core',(0,0,1.27),(.13,.13,.08),'gold',1)
    elif kind=='jelly':
        ico('Jelly_cap',(0,0,1.15),(.55,.53,.35),'purple',2)
        torus('Jelly_rim',(0,0,1.03),.45,.07,'violet glow',(0,0,0));eye('Eye',(0,-.48,1.17),.20)
        for j in range(6):
            a=2*pi*j/6;x=.3*cos(a);y=.3*sin(a);tube('Tentacle',[(x,y,1.02),(x+.09,y,.74),(x-.08,y+.03,.45),(x+.07,y,.20)],[.075,.064,.043,.018],'purple')
            ico('Tentacle_tip',(x+.07,y,.20),(.05,.05,.05),'violet glow',1)
    elif kind=='beetle':
        ico('Abdomen',(0,.19,.56),(.43,.58,.36),'green glow',2);ico('Shell',(0,.25,.72),(.46,.56,.24),'red',2);ico('Head',(0,-.37,.48),(.34,.30,.29),'rust',2)
        for s in [-1,1]:
            eye('Eye',(s*.14,-.59,.53),.11)
            tube('Mandible',[(s*.18,-.56,.41),(s*.34,-.81,.38),(s*.10,-.91,.37)],[.08,.07,.015],'ivory',6)
            tube('Antenna',[(s*.12,-.35,.69),(s*.23,-.5,.87),(s*.32,-.64,.92)],[.035,.025,.012],'rust',6)
        crab_legs(0,.05,.36,.53)
    elif kind=='bird':
        ico('Body',(0,.12,.87),(.35,.43,.39),'cream',2)
        segment('Neck',(0,-.13,.99),(0,-.37,1.65),.14,.11,'tan');ico('Head',(0,-.40,1.66),(.26,.26,.24),'red',2)
        segment('Beak',(0,-.56,1.64),(0,-.91,1.58),.18,.01,'ivory',6)
        for s in [-1,1]:
            eye('Eye',(s*.10,-.59,1.72),.10)
            segment('Upper_leg',(s*.17,.08,.82),(s*.19,.01,.44),.09,.075,'brown')
            segment('Shin',(s*.19,.01,.44),(s*.23,-.09,.12),.065,.045,'tan')
            ico('Foot',(s*.23,-.17,.085),(.12,.22,.08),'ivory',1)
            ico('Wing',(s*.28,.14,.90),(.12,.36,.29),'red',1)
        for j in range(3):segment('Tail',(0,.36,.96),((j-1)*.14,.76,1.15),.13,.012,'purple',6)
    elif kind=='mimic':
        box('Lower_body',(0,0,.38),(.90,.77,.50),'sand',.065);box('Upper_rock',(0,.015,.85),(1.05,.87,.47),'sandlight',.065)
        box('Eye_gap',(0,-.435,.65),(.74,.055,.15),'dark',.02)
        for s in [-1,1]:
            ico('Eye',(s*.16,-.48,.67),(.075,.025,.075),'amber',1);box('Arm',(s*.63,0,.51),(.32,.42,.49),'sanddark',.045,rot=(0,s*.14,0));box('Fist',(s*.66,-.13,.30),(.37,.40,.32),'sandlight',.055)
        feet(.28,0,.19,.12,'sanddark')
        for j in range(3):box('Top_rock',((j-1)*.24,.07,1.11),(.22,.32,.12),'sand',.035)
    elif kind=='puffer':
        ico('Puffer_body',(0,0,.75),(.57,.53,.59),'gold',2);ico('Explosive_belly',(0,-.33,.60),(.37,.23,.33),'orange glow',2)
        torus('Mouth',(0,-.51,.85),.16,.06,'pink');ico('Mouth_void',(0,-.54,.85),(.12,.02,.12),'mouth',2)
        for s in [-1,1]:eye('Eye',(s*.23,-.41,1.03),.13);ico('Fin',(s*.30,0,.13),(.23,.27,.15),'red',1)
        for j in range(9):
            a=2*pi*j/9;segment('Spine',(.50*cos(a),.45*sin(a),.88),(.68*cos(a),.63*sin(a),.99),.075,.008,'ivory',5)
        ico('Tail',(0,.52,.80),(.22,.08,.28),'red',1)
    elif kind=='snail':
        ico('Slug',(0,-.10,.26),(.43,.77,.26),'cream',2)
        ico('Neck',(0,-.50,.50),(.28,.29,.45),'cream',2)
        ico('Shell',(0,.20,.82),(.51,.55,.57),'rust',2)
        for s in [-1,1]:
            pts=[];rs=[]
            for j in range(16):
                a=j/15*2*pi*1.7;r=.40*(1-j/17);pts.append((s*.47,.20+r*cos(a),.82+r*sin(a)));rs.append(.045)
            tube('Shell_spiral',pts,rs,'sandlight',6)
            segment('Eye_stalk',(s*.17,-.54,.73),(s*.22,-.59,1.04),.055,.045,'cream',6);eye('Eye',(s*.22,-.64,1.06),.11)
        ico('Mouth',(0,-.77,.41),(.13,.025,.085),'mouth',1)
    finish()
for n,k in [('Walking_Bomb','bomb'),('Armoured_Crab','crab'),('Mushroom_Crawler','fungus'),('Sandworm','worm'),('Cactus_Hopper','cactus'),('Shock_Jellyfish','jelly'),('Acid_Beetle','beetle'),('Razorbird','bird'),('Stone_Mimic','mimic'),('Pufferbeast','puffer'),('Armoured_Snail','snail')]:enemy(n,k)
# boss scaled-up gun monster, articulated rigid leg segments and former owner's tiny cloak.
start('Dead_Gun_Boss','Bosses')
box('Boss_receiver',(0,0,2.1),(1.33,1.9,.86),'rust',.11)
box('Boss_bottom_rail',(0,.03,1.67),(1.14,1.70,.20),'steel',.06)
jaw((0,-1.06,2.18),1.34);eye('Boss_eye',(0,-.58,2.91),.49)
ico('Boss_shell',(0,.15,2.64),(.85,1.0,.38),'purple',2)
for j in range(4):segment('Carapace_spike',(0,.52-j*.34,2.80),(0,.67-j*.34,3.15),.18,.015,'red',6)
for s in [-1,1]:
    for j in range(3):
        ico('Bomb_sac',(s*.71,.48-j*.43,2.17),(.26,.23,.26),'orange glow',2)
        torus('Sac_band',(s*.71,.48-j*.43,2.17),.25,.035,'rust',(0,0,0))
    for j in range(2):
        a=(s*.55,(-.63+j*1.22),1.94);b=(s*1.37,(-.85+j*1.73),1.58);c=(s*1.85,(-1.03+j*2.00),.08)
        ico('Leg_joint',a,(.24,)*3,'steel',2);segment('Upper_leg',a,b,.23,.21,'steel');ico('Knee',b,(.29,)*3,'red',2);segment('Armour_leg',b,c,.27,.055,'red',6)
    claw((s*.37,-.40,1.65),(s*.20,-.35,1.02),s,1.5)
# little captive old hero with dangling limbs
ico('Old_hero_hood',(0,-.37,1.07),(.19,.18,.19),'teal',2);box('Old_hero_body',(0,-.34,.83),(.25,.22,.30),'teal',.03);box('Old_hero_bag',(0,-.19,.88),(.23,.15,.27),'tan',.03)
for s in [-1,1]:
    segment('Old_hero_arm',(s*.11,-.36,.91),(s*.18,-.37,.61),.051,.045,'brown',6)
    segment('Old_hero_leg',(s*.08,-.34,.69),(s*.10,-.36,.49),.055,.05,'brown',6)
    box('Old_hero_boot',(s*.10,-.40,.45),(.12,.17,.10),'brown',.014)
box('Old_hero_scarf',(.18,-.36,.97),(.29,.06,.10),'gold',.015,(0,.35,0))
socket('Socket_Boss_Muzzle',(0,-1.25,2.18));finish()
# desert modular environment assets. Grid-friendly pieces, ground roots.
def prop(name,kind):
    start(name,'Environment')
    if kind=='wall':
        for row in range(3):
            for j in range(3):
                x=(j-1)*.72+(row%2)*.11
                box('Sandstone_block',(x,0,.26+row*.43),(.70,.48,.42),'sandlight' if (row+j)%3==0 else 'sand',.035,rot=(0,0,random.uniform(-.025,.025)))
    elif kind=='broken_wall':
        for j,h in enumerate([3,3,2,1]):
            for row in range(h):box('Broken_block',((j-1.5)*.63,0,.21+row*.40),(.61,.46,.39),'sand' if row%2 else 'sandlight',.035,rot=(0,0,random.uniform(-.05,.05)))
    elif kind=='arch':
        for s in [-1,1]:
            for j in range(4):box('Pillar_block',(s*.92,0,.2+j*.40),(.53,.55,.39),'sand',.035)
        for j in range(7):
            a=pi*j/6;box('Arch_stone',(.92*cos(a),0,1.57+.92*sin(a)),(.51,.53,.43),'sandlight',.035,rot=(0,pi/2-a,0))
    elif kind=='pillar':
        box('Base',(0,0,.14),(.76,.76,.28),'sanddark',.045)
        for j in range(5):box('Column_course',(0,0,.38+j*.37),(.55,.55,.36),'sandlight' if j%2 else 'sand',.03)
        box('Capital',(0,0,2.21),(.79,.79,.24),'sandlight',.045)
    elif kind=='rock':
        for j,(x,y,z,sz) in enumerate([(0,0,.35,1),(.66,.27,.19,.54),(-.49,-.18,.17,.47)]):ico('Rock',(x,y,z),(.55*sz,.44*sz,.43*sz),'sanddark' if j==1 else 'sand',1,rot=(.1,.2,j*.3))
    elif kind=='boulder':ico('Boulder',(0,0,.68),(.96,.75,.80),'sand',1,rot=(.12,.2,.3));ico('Small_rock',(.8,.3,.23),(.4,.36,.25),'sandlight',1)
    elif kind=='succulent':
        for j in range(8):
            a=j*2*pi/8;segment('Leaf',(0,0,.06),(.62*cos(a),.62*sin(a),.71+(.18 if j%2 else 0)),.18,.008,'teal' if j%2 else 'tealdark',4)
        for j in range(4):
            a=j*pi/2;segment('Inner_leaf',(0,0,.08),(.24*cos(a),.24*sin(a),1.14),.14,.005,'teal',4)
    elif kind=='cacti':
        segment('Main_cactus',(0,0,0),(0,0,1.42),.19,.15,'olive',7)
        for s in [-1,1]:
            tube('Branch',[(0,0,.55),(s*.28,0,.57),(s*.35,0,.90)],[.12,.115,.09],'lime',7);ico('Branch_top',(s*.35,0,.90),(.09,.09,.08),'lime',1)
        ico('Cactus_top',(0,0,1.42),(.15,.15,.13),'olive',1)
    elif kind=='urn':
        uv('Urn',(0,0,.39),(.34,.34,.44),'rust',12,6);torus('Urn_rim',(0,0,.76),.22,.055,'sandlight',(0,0,0));ico('Urn_hole',(0,0,.74),(.18,.18,.03),'dark',1);torus('Urn_band',(0,0,.41),.32,.035,'sandlight',(0,0,0))
    elif kind=='crate':
        box('Crate',(0,0,.38),(.77,.74,.73),'tan',.035)
        for x in [-.30,.30]:box('Brace',(x,-.38,.38),(.10,.07,.70),'brown',.013)
        for z in [.10,.65]:box('Horizontal_brace',(0,-.38,z),(.68,.07,.10),'brown',.01)
        box('Diagonal',(0,-.39,.38),(.09,.07,.72),'brown',.01,(0,.75,0))
    elif kind=='floor':
        box('Tile',(0,0,.05),(2,2,.10),'sandlight',.02)
        for i in range(3):
            for j in range(3):box('Paver',((i-1)*.64,(j-1)*.64,.115),(.61,.61,.09),'sand' if (i+j)%3 else 'sandlight',.015)
    elif kind=='rubble':
        for j in range(8):
            x=random.uniform(-.60,.60);y=random.uniform(-.43,.43);r=random.uniform(.12,.25)
            ico('Debris',(x,y,r*.45),(r,r*.75,r*.65),'sandlight' if j%2 else 'sanddark',1,rot=(random.random(),0,random.random()))
    finish()
for n,k in [('Wall_2m','wall'),('Broken_Wall','broken_wall'),('Stone_Arch','arch'),('Stone_Pillar','pillar'),('Rock_Cluster','rock'),('Boulder','boulder'),('Desert_Succulent','succulent'),('Desert_Cactus','cacti'),('Clay_Urn','urn'),('Supply_Crate','crate'),('Ruined_Floor_Tile','floor'),('Rubble_Pile','rubble')]:prop(n,k)
# Save collection-based library and render category preview sheets.
# Organize categories in rows for editable master file; FBX files were already exported at origin.
from collections import defaultdict
groups=defaultdict(list)
for item in assets:groups[item[1]].append(item)
for ri,(cat,items) in enumerate(groups.items()):
    for i,(_,_,col,root) in enumerate(items):root.location=((i%6)*3.1,-ri*5-(i//6)*2.6,0)
scene.view_settings.view_transform='Standard';scene.view_settings.exposure=-.65
scene.world.color=(.16,.16,.16)
scene.render.engine='CYCLES';scene.cycles.samples=24;scene.cycles.use_denoising=False
scene.render.resolution_x=1500;scene.render.resolution_y=920;scene.render.resolution_percentage=100
studio=bpy.data.collections.new('Preview studio');scene.collection.children.link(studio)
def st(o):
    for c in list(o.users_collection):c.objects.unlink(o)
    studio.objects.link(o)
def light(n,pos,power,sz,color):
    bpy.ops.object.light_add(type='AREA',location=pos);o=bpy.context.object;o.name=n;o.data.energy=power;o.data.shape='DISK';o.data.size=sz;o.data.color=color;o.rotation_euler=(Vector((0,0,0))-o.location).to_track_quat('-Z','Y').to_euler();st(o)
light('Key',(-5,-8,12),3500,7,(1,.84,.64));light('Fill',(7,-5,9),2200,7,(.75,.88,1));light('Rim',(1,8,10),2800,7,(1,.83,.62))
mat('Studio_ground',(.65,.48,.30));bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.035));floor=bpy.context.object;floor.data.materials.append(M['Studio_ground']);st(floor)
bpy.ops.object.camera_add(location=(6,-12,9));cam=bpy.context.object;cam.data.type='ORTHO';st(cam);scene.camera=cam
# use transparent/neutral floor and arranged lineup. Save master before moving for previews.
for scr in bpy.data.screens:
    for ar in scr.areas:
        if ar.type=='VIEW_3D':ar.spaces.active.region_3d.view_distance=40;ar.spaces.active.region_3d.view_location=(7,-12,0);ar.spaces.active.shading.type='MATERIAL'
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(P,'Blender','Living_Arsenal_Asset_Library.blend'))
with open(os.path.join(P,'asset_manifest.json'),'w') as f:json.dump(manifest,f,indent=2)
# separate visual contact sheets, each actual Blender render
for cat,chunk,cols,spacing in [('Characters',groups['Characters'],3,2.8),('Weapons',groups['Weapons'],3,2.8),('Enemies',groups['Enemies'],4,2.7),('Environment',groups['Environment'],4,2.95),('Mutations',groups['Mutations'],4,1.8),('Bosses',groups['Bosses'],1,5)]:
    for name,c,col,r in assets:col.hide_render=True
    rows=math.ceil(len(chunk)/cols)
    for i,(name,c,col,r) in enumerate(chunk):
        col.hide_render=False; r.location=((i%cols-(cols-1)/2)*spacing, (rows-1)/2*spacing-(i//cols)*spacing,0)
        if cat=='Weapons':r.rotation_euler.z=pi/2
        if cat=='Mutations':r.rotation_euler.z=pi/3
    target=Vector((0,0,.55 if cat!='Bosses' else 1.4));cam.location=(3,-10,11) if cat!='Bosses' else (5,-8,4)
    cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler()
    cam.data.ortho_scale=max(cols*spacing+1,rows*spacing*1.5+1) if cat!='Bosses' else 6
    scene.render.filepath=os.path.join(P,'Previews',cat+'.png')
    bpy.ops.render.render(write_still=True)
print('COMPLETE',len(manifest),'assets',flush=True)
