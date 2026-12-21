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
    print('BUILD',n,flush=True);C=bpy.data.collections.new(n);scene.collection.children.link(C);ROOT=bpy.data.objects.new(n+'_Root',None);C.objects.link(ROOT);ROOT.empty_display_size=.15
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
    points=[Vector(p) for p in pts];radii=list(rs)
    if len(points)>=3 and any(word in n.lower() for word in ('tongue','fang','pincer','claw','tentacle','feeler','antenna','spike','beak','rib','lip','scarf','mandible')):
        pp=[];rr=[]
        for i in range(len(points)-1):
            p0=points[max(0,i-1)];p1=points[i];p2=points[i+1];p3=points[min(len(points)-1,i+2)]
            for j in range(3):
                t=j/3;pp.append(.5*((2*p1)+(-p0+p2)*t+(2*p0-5*p1+4*p2-p3)*t*t+(-p0+3*p1-3*p2+p3)*t*t*t))
                rr.append(radii[i]*(1-t)+radii[i+1]*t)
        points=pp+[points[-1]];radii=rr+[radii[-1]]
    v=[];f=[];last=None
    for i,p in enumerate(points):
        d=(points[min(i+1,len(points)-1)]-points[max(0,i-1)]).normalized()
        if last is None:
            u=d.cross(Vector((0,0,1)))
            if u.length<.05:u=d.cross(Vector((1,0,0)))
        else:
            u=last-d*last.dot(d)
            if u.length<.05:u=d.cross(Vector((0,0,1)))
            if u.length<.05:u=d.cross(Vector((1,0,0)))
        u.normalize();last=u;w=d.cross(u).normalized()
        for j in range(k):
            a=j*2*pi/k;v.append(tuple(p+radii[i]*(cos(a)*u+sin(a)*w*flat)))
    for i in range(len(points)-1):
        for j in range(k):h=(j+1)%k;f.append((i*k+j,i*k+h,(i+1)*k+h,(i+1)*k+j))
    f+=[tuple(range(k-1,-1,-1)),tuple((len(points)-1)*k+j for j in range(k))]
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
# The original orthographic weapon sheet defines all proportions, colours and attachments.
# Work in side-view coordinates: +X muzzle, -Y visible side. Convert to -Y muzzle before export.
from mathutils import Matrix
for n,c in {
'cast':(.19,.084,.040),'edge':(.32,.155,.075),'rustp':(.49,.19,.075),'goldpipe':(.95,.48,.015),
'mush':(.055,.37,.33),'mushShade':(.028,.22,.21),'mushspot':(.97,.69,.27),'stem':(.87,.53,.23),
'coral':(.78,.15,.07),'coralLight':(.94,.27,.12),'coralDark':(.44,.063,.029),
'violet':(.39,.075,.34),'violetLight':(.62,.14,.49),'violetDark':(.21,.034,.19),
'orangeFish':(.97,.32,.022),'fishLight':(1,.52,.034),'fishDark':(.66,.13,.018),'pinkMuzzle':(.83,.10,.13),
'tooth2':(.95,.72,.36),'deep':(.035,.014,.009),'greenCage':(.48,.46,.12)
}.items():mat(n,c,rough=.62)
mat('greenGlow',(.38,.82,.008),.28,emit=.25);mat('greenCenter',(.85,1,.06),.25,emit=1.4)
mat('purpleGlow',(.64,.025,.79),.26,emit=.33);mat('yellowGlow',(1,.43,.005),.25,emit=1.2)
def sidebolt(n,p,r=.031):
    x,y,z=p;s=-1 if y<0 else 1;seg(n,p,(x,y+s*.025,z),r,r,'rustp',6)
def axle(n,x,r,w,m='edge',z=.14):
    return seg(n,(x-w/2,0,z),(x+w/2,0,z),r,r,m,12)
def band(n,x,r,w,z=.14):
    axle(n,x,r,w,'edge',z)
    for i in range(8):
        a=2*pi*i/8;ico('Band_rivet',(x,r*cos(a),z+r*sin(a)),(.032,.032,.032),'brass',1)
def annular(n,xs,outer,inner,z,m,k=16):
    # ring-profile mesh, open bore, normals recalculated later
    v=[];f=[]
    for x,r in list(zip(xs,outer))+list(zip(xs[::-1],inner[::-1])):
        for j in range(k):
            a=2*pi*j/k;v.append((x,r*cos(a),z+r*sin(a)))
    for i in range(len(xs)*2):
        j=(i+1)%(len(xs)*2)
        for k0 in range(k):k1=(k0+1)%k;f.append((i*k+k0,i*k+k1,j*k+k1,j*k+k0))
    return mesh(n,v,f,m)
def handle(x=-.63,z=-.06):
    group('Body','Chassis')
    prism('Grip_silhouette',[(x-.13,z),(x+.11,z),(x-.08,z-.55),(x-.35,z-.55)],'Y',-.13,.13,'cast',.032)
    for i in range(4):
        box('Cream_wrapped_grip',(x-.04-i*.057,0,z-.08-i*.112),(.25,.275,.105),'wrapLight' if i%2==0 else 'stem',.013,rot=(0,.46,0))
    box('Grip_heel',(x-.24,0,z-.53),(.29,.30,.13),'leatherDark',.02,rot=(0,.46,0))
    tube('Trigger_guard',[(x+.10,0,z-.01),(x+.42,0,z-.035),(x+.44,0,z-.18),(x+.33,0,z-.25),(x+.05,0,z-.24)],[.035]*5,'cast',8)
    tube('Trigger',[(x+.21,0,z-.03),(x+.20,0,z-.14),(x+.27,0,z-.18)],[.025]*3,'brass',6)
    socket('Socket_Grip',(x-.10,0,z-.26))
def receiver(x0=-.9,x1=.62,r=.20,z=.14):
    group('Body','Chassis');axle('Forged_receiver',(x0+x1)/2,r,x1-x0,'cast',z)
    for x in [x0+.055,x0+.34,x1-.09]:band('Riveted_receiver_band',x,r+.04,.105,z)
    for s in [-1,1]:
        for x in [x0+.18,x1-.24]:
            box('Receiver_side_panel',(x,s*r,z),(.23,.075,.22),'edge',.017)
            for dx in [-.065,.065]:
                for dz in [-.07,.07]:sidebolt('Panel_rivet',(x+dx,s*(r+.045),z+dz),.019)
        box('Underside_rail',((x0+x1)/2,s*(r-.04),z-.17),(x1-x0-.12,.095,.075),'cast',.009)
        for i in range(5):box('Top_studded_rail',(x0+.12+i*(x1-x0-.24)/4,s*.10,z+r+.02),(.12,.12,.08),'edge',.01)
def eye(n,x,y,z,r,groupname='Eye'):
    bone(n,(x,y,z),(x,y-.15,z),'Body');group(n,groupname)
    sign=-1 if y<0 else 1
    uv('Heavy_eyeball_socket',(x,y,z),(r*1.12,r*.52,r*1.12),'cast',20,10)
    torus('Eyeball_rim',(x,y+sign*r*.45,z),r*.84,r*.14,'edge',(pi/2,0,0),20)
    uv('Golden_iris',(x,y+sign*r*.53,z),(r*.80,r*.40,r*.80),'amber',20,10)
    uv('Cat_eye_pupil',(x+r*.08,y+sign*r*.89,z),(r*.19,r*.08,r*.58),'black',16,8,rot=(0,.12,0))
    ico('Eye_glint',(x-r*.21,y+sign*r*.94,z+r*.36),(r*.13,r*.06,r*.17),'white',2)
def sockets(muzzle,top):
    socket('Socket_Muzzle',muzzle);socket('Socket_Top',top);socket('Socket_Left',(0,-.25,.13));socket('Socket_Right',(0,.25,.13))
def cap(n,x,y,z,r,h,tilt=0):
    # dome with flared lip and cream spots integrated as low-profile ellipsoids
    levels=[(0,.98),(.10,1),(.38,.83),(.78,.50),(1,.19)]
    rings=[[(x+r*rr*cos(a*2*pi/14),y+r*rr*sin(a*2*pi/14),z+h*hh+tilt*r*rr*cos(a*2*pi/14)) for a in range(14)] for hh,rr in levels]
    ringmesh(n,rings,'mush');ringmesh('Mushroom_underskirt',[elliptical(z-.045,r*.91,r*.91,x,y,14),elliptical(z,r,r,x,y,14)],'mushShade')
    for j in range(8):
        a=j*2*pi/8+.15;rr=.65 if j%2==0 else .78
        px=x+r*rr*cos(a);py=y+r*rr*sin(a);pz=z+h*(.48 if rr<.7 else .33)+tilt*(px-x)
        ico('Cream_cap_spot',(px,py,pz),(r*.17,r*.14,.021),'mushspot',2,rot=(.25*sin(a),-.25*cos(a),a))
    ico('Top_cap_spot',(x+r*.04,y,z+h*.98),(r*.16,r*.16,.024),'mushspot',2)

# Direct-mesh primitives: no context-dependent primitive operators. Faster for the full roster.
import bmesh
from mathutils import Matrix,Euler
def from_bm(n,bm,m,p=(0,0,0),rot=None):
    me=bpy.data.meshes.new(n);bm.to_mesh(me);bm.free();o=bpy.data.objects.new(n,me);C.objects.link(o);o.parent=ROOT;o.location=p
    if rot:o.rotation_euler=rot
    o['bone']=B;o['module']=MODULE;me.materials.append(M[m]);return o
def ico(n,p,s,m,sub=2,rot=None):
    bm=bmesh.new();bmesh.ops.create_icosphere(bm,subdivisions=sub,radius=1)
    for v in bm.verts:v.co.x*=s[0];v.co.y*=s[1];v.co.z*=s[2]
    return from_bm(n,bm,m,p,rot)
def uv(n,p,s,m,segs=16,rings=8,rot=None):
    bm=bmesh.new();bmesh.ops.create_uvsphere(bm,u_segments=segs,v_segments=rings,radius=1)
    for v in bm.verts:v.co.x*=s[0];v.co.y*=s[1];v.co.z*=s[2]
    return from_bm(n,bm,m,p,rot)
def box(n,p,s,m,b=.025,rot=None):
    bm=bmesh.new();bmesh.ops.create_cube(bm,size=1)
    for v in bm.verts:v.co.x*=s[0];v.co.y*=s[1];v.co.z*=s[2]
    if b:
        try:bmesh.ops.bevel(bm,geom=list(bm.edges),offset=min(b,min(s)*.45),segments=1,affect='EDGES')
        except:pass
    return from_bm(n,bm,m,p,rot)
def seg(n,a,b,r1,r2,m,k=8):
    a=Vector(a);b=Vector(b);d=b-a;bm=bmesh.new()
    bmesh.ops.create_cone(bm,cap_ends=True,cap_tris=False,segments=k,radius1=max(0.0001,r1),radius2=max(.0001,r2),depth=d.length)
    return from_bm(n,bm,m,(a+b)*.5,d.to_track_quat('Z','Y').to_euler())
def prism(n,poly,axis,front,back,m,bev=.012):
    def p(a,b,d):return (d,a,b) if axis=='X' else (a,d,b) if axis=='Y' else (a,b,d)
    vertices=[p(a,b,d) for d in [front,back] for a,b in poly];k=len(poly)
    bm=bmesh.new();verts=[bm.verts.new(v) for v in vertices]
    for f in [tuple(range(k-1,-1,-1)),tuple(range(k,2*k))]+[(j,(j+1)%k,(j+1)%k+k,j+k) for j in range(k)]:
        try:bm.faces.new([verts[i] for i in f])
        except ValueError:pass
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    if bev:
        try:bmesh.ops.bevel(bm,geom=list(bm.edges),offset=min(bev,abs(front-back)*.36),segments=1,affect='EDGES')
        except:pass
    return from_bm(n,bm,m)
def torus(n,p,major,minor,m,rot=(0,0,0),major_segments=16):
    v=[];f=[];k=6
    for i in range(major_segments):
        a=i*2*pi/major_segments
        for j in range(k):
            b=j*2*pi/k;v.append(((major+minor*cos(b))*cos(a),(major+minor*cos(b))*sin(a),minor*sin(b)))
    for i in range(major_segments):
        for j in range(k):f.append((i*k+j,i*k+(j+1)%k,((i+1)%major_segments)*k+(j+1)%k,((i+1)%major_segments)*k+j))
    o=mesh(n,v,f,m);o.location=p;o.rotation_euler=rot;return o
# 1. Spore thrower: fan-shaped orange nozzle, gold tubing and teal mushrooms.
start('Spore_Thrower','Weapon');D['Body']=('Root',(0,0,.14),(.22,0,.14))
receiver(-.94,.72,.22,.14);handle(-.55,-.08)
group('Body','Chassis');axle('Back_receiver_cap',-.98,.25,.14,'edge')
for s in [-1,1]:
    tube('Brass_feed_pipe',[(-.64,s*.24,.14),(-.49,s*.29,.03),(-.21,s*.29,.03),(-.09,s*.29,.12),(.20,s*.29,.18)],[.038]*5,'goldpipe',10)
    for x in [-.64,.20]:seg('Pipe_coupling',(x,s*.18,.14),(x,s*.29,.14),.065,.065,'edge',10)
bone('Valve',(.18,0,.47),(.18,0,.7),'Body');group('Valve','Valve');seg('Valve_shaft',(.18,0,.38),(.18,0,.67),.055,.052,'goldpipe',10);torus('Valve_wheel',(.18,0,.68),.15,.036,'goldpipe')
for a in [0,pi/2,pi,3*pi/2]:seg('Valve_spoke',(.18,0,.68),(.18+.15*cos(a),.15*sin(a),.68),.022,.022,'goldpipe',6)
bone('Reservoir',(.04,0,-.13),(.04,0,-.37),'Body');group('Reservoir','Reservoir')
ico('Orange_spore_tank',(.04,0,-.255),(.26,.26,.26),'fishLight',2)
for x in [-.12,.17]:torus('Tank_retaining_strap',(x,0,-.25),.246,.039,'cast',(0,pi/2,0),14)
bone('Fungi',(-.70,0,.29),(-.70,0,.72),'Body');group('Fungi','Fungi')
for x,y,h,r,tx in [(-.72,.02,.69,.41,.05),(-1.0,-.12,.32,.29,-.16),(-.33,.06,.40,.22,.03),(-1.03,.14,.12,.14,-.12)]:
    seg('Fungal_stalk',(x, y,.29),(x+tx,y,.29+h),r*.23,r*.16,'stem',9)
    cap('Teal_fungal_cap',x+tx,y,.29+h,r,r*.49,tx*.5)
bone('Nozzle',(.70,0,.14),(1.2,0,.14),'Body');group('Nozzle','Nozzle')
annular('Trumpet_flared_mouth',[.59,.77,1.08,1.17],[.24,.26,.39,.39],[.15,.16,.29,.30],.14,'coral',14)
annular('Golden_scallop_lip',[1.10,1.20],[.40,.41],[.30,.30],.14,'stem',14)
for i in range(10):
    a=2*pi*i/10;ico('Petal_lip',(1.18,.345*cos(a),.14+.345*sin(a)),(.061,.083,.083),'mushspot',1)
group('Nozzle','SporeBuds')
for j,(y,z) in enumerate([(0,.14),(-.16,.22),(.16,.22),(-.13,.02),(.13,.02)]):
    ico('Spore_bud',(1.19+(j%2)*.06,y,z),(.09,.09,.09),'greenGlow',2)
sockets((1.22,0,.14),(.18,0,.69))
# 2. Crab shotgun: overlapping red shell segments and open opposing armoured jaws.
start('Crab_Shotgun','Weapon');D['Body']=('Root',(0,0,.15),(.22,0,.15))
receiver(-1.02,.52,.235,.16);handle(-.59,-.085)
group('Body','Chassis')
for s in [-1,1]:
    seg('Rear_pivot',(-.98,s*.18,.13),(-.98,s*.28,.13),.18,.18,'edge',14)
    seg('Rear_pivot_disc',(-.98,s*.28,.13),(-.98,s*.31,.13),.105,.105,'brass',12)
bone('Carapace',(-.60,0,.34),(-.10,0,.40),'Body');group('Carapace','Carapace')
for j,x in enumerate([-.85,-.54,-.22,.10]):
    # plate forms distinct ridge and tapered side pieces
    rings=[[(x-.20,-.26,.34),(x-.20,-.15,.49),(x-.20,.15,.49),(x-.20,.26,.34),(x-.20,.14,.32),(x-.20,-.14,.32)],[(x+.16,-.32,.30),(x+.16,-.19,.47),(x+.16,.19,.47),(x+.16,.32,.30),(x+.16,.15,.30),(x+.16,-.15,.30)]]
    ringmesh('Overlapping_red_shell',rings,'coral' if j%2==0 else 'coralLight')
    for s in [-1,1]:
        prism('Scalloped_shell_side',[(x-.24,.37),(x-.19,.49),(x+.015,.53),(x+.20,.45),(x+.23,.31),(x+.06,.27),(x-.12,.33)],'Y',s*(.25+j*.018),s*(.32+j*.018),'coral' if j%2==0 else 'coralLight',.023)
        ico('Shell_stud',(x,s*(.33+j*.018),.41),(.036,.024,.036),'brass',1)
bone('Antennae',(-.05,0,.45),(-.05,0,.73),'Body');group('Antennae','Antennae')
for s in [-1,1]:
    shift=.16 if s>0 else -.10
    tube('Cockroach_feeler',[(shift-.02,s*.10,.48),(shift-.065,s*.14,.60),(shift-.14,s*.16,.71),(shift-.26,s*.20,.79),(shift-.40,s*.22,.80),(shift-.46,s*.22,.78)],[.048,.04,.033,.028,.025,.021],'rustp',8)
    ico('Feeler_tip',(shift-.46,s*.22,.78),(.038,.031,.031),'coral',1)
bone('Cells',(-.22,0,.15),(.08,0,.15),'Body');group('Cells','Cells')
for s in [-1,1]:
    box('Cage_back',(-.20,s*.24,.15),(.63,.09,.32),'deep',.018)
    for i,x in enumerate([-.40,-.20,0]):
        ico('Lime_cell',(x,s*.30,.15),(.11,.10,.115),'greenGlow',2)
        for z in [.02,.28]:box('Cell_clip',(x,s*.32,z),(.12,.096,.073),'greenCage',.01);sidebolt('Cell_cage_fastener',(x,s*.38,z),.019)
    for z in [-.015,.315]:box('Cage_frame',(-.20,s*.29,z),(.72,.12,.07),'cast',.013)
eye('Eye',.35,-.24,.43,.19)
group('Body','Chassis');axle('Jaw_mount',.47,.29,.19,'cast',.15)
for s in [-1,1]:box('Jaw_side_mount',(.51,s*.26,.15),(.16,.095,.43),'edge',.025)
# split jaw profiles, exposed interior and cone teeth
for upper in [True,False]:
    n='JawUpper' if upper else 'JawLower';bone(n,(.52,0,.23 if upper else .09),(1.04,0,.48 if upper else -.18),'Body');group(n,'Jaw')
    poly=[(.45,.43),(.65,.58),(.99,.52),(1.26,.36),(1.19,.28),(.94,.39),(.65,.35),(.49,.24)] if upper else [(.48,.06),(.66,-.13),(.99,-.22),(1.26,-.06),(1.20,.04),(.92,-.085),(.67,-.015),(.50,.14)]
    prism(n+'_shell',poly,'Y',-.285,.285,'coral' if upper else 'coralDark',.030)
    for s in [-1,1]:
        for x,z in ([(.68,.37),(.88,.40),(1.09,.34)] if upper else [(.67,-.03),(.88,-.10),(1.09,-.045)]):
            seg('Ivory_jaw_tooth',(x,s*.21,z),(x+.025,s*.20,z+(-.17 if upper else .17)),.080,.008,'tooth2',6)
    for y in [-.10,.10]:
        z=.31 if upper else -.05;seg('Front_fang',(1.17,y,z),(1.19,y,z+(-.16 if upper else .16)),.069,.008,'tooth2',6)
    for s in [-1,1]:ico('Jaw_armor_rivet',(.75,s*.29,.46 if upper else -.13),(.039,.028,.04),'brass',1)
group('Body','Chassis');annular('Mouth_dark_bore',[.57,.79],[.23,.23],[.16,.16],.15,'deep',14)
sockets((1.3,0,.15),(-.1,0,.52))
# 3. Bone sniper: long narrow barrel, purple chamber, ribs, hooked shell and eyepiece.
start('Bone_Sniper','Weapon');D['Body']=('Root',(0,0,.14),(.22,0,.14))
receiver(-1.07,.36,.19,.13);handle(-.64,-.08)
group('Body','Chassis')
axle('Long_barrel',.96,.104,1.32,'cast',.14);axle('Barrel_breech',.40,.16,.19,'edge',.14)
for x in [.53,1.40,1.59]:band('Barrel_collar',x,.14,.10,.14)
annular('Muzzle_bore',[1.60,1.72],[.15,.15],[.095,.095],.14,'edge',12)
bone('Plasma',(.95,0,.14),(1.41,0,.14),'Body');group('Plasma','Plasma')
for s in [-1,1]:
    box('Purple_plasma_tube',(.92,s*.104,.14),(.78,.09,.115),'purpleGlow',.037)
    for z in [.04,.24]:box('Barrel_rail',(.92,s*.10,z),(1.10,.10,.05),'edge',.013)
for j,x in enumerate([.57,.79,1.01,1.23,1.45]):
    group('Body','Bones')
    for s in [-1,1]:
        tube('Top_bone_hook',[(x,s*.095,.25),(x-.045,s*.12,.34),(x-.03,s*.13,.43)],[.056,.045,.009],'tooth2',7)
        ico('Bone_joint',(x,s*.12,.25),(.067,.07,.058),'tooth2',1)
        if j<4:tube('Lower_curved_rib',[(x,s*.12,.03),(x+.065,s*.17,-.11),(x+.02,s*.18,-.22),(x-.08,s*.13,-.27)],[.067,.057,.032,.008],'tooth2',8)
bone('Carapace',(-.8,0,.24),(-.48,0,.40),'Body');group('Carapace','Carapace')
for j,x in enumerate([-1.12,-.89,-.65]):
    for s in [-1,1]:
        # swept purple scales, wrapping around upper-rear receiver
        tube('Purple_swept_scale',[(x+.12,s*.11,.31),(x-.015,s*.21,.34),(x-.15,s*.32,.23),(x-.25,s*.37,.04)],[.13,.16,.10,.012],'violet' if j%2==0 else 'violetLight',8,.65)
        tube('Ivory_rear_horn',[(x+.05,s*.14,.36),(x-.04,s*.18,.49),(x-.16,s*.24,.57),(x-.25,s*.26,.56)],[.071,.058,.032,.006],'tooth2',8)
bone('Scope',(.02,0,.39),(.02,0,.63),'Body');group('Scope','Scope')
box('Scope_mount',(-.01,0,.37),(.30,.20,.14),'edge',.02)
ico('Purple_scope',(-.08,0,.65),(.49,.17,.19),'violet',2)
for x in [-.38,-.16,.15]:axle('Scope_band',x,.192,.075,'edge',.65)
# front-facing single eye offset toward camera matches sight silhouette
bone('Eye',(.32,0,.65),(.52,0,.65),'Scope');group('Eye','Eye')
uv('Scope_eye_socket',(.31,0,.65),(.11,.19,.19),'cast',16,8)
torus('Scope_iris_ring',(.39,0,.65),.15,.041,'brass',(0,pi/2,0),16)
uv('Scope_iris',(.42,0,.65),(.079,.14,.14),'amber',18,10)
uv('Scope_pupil',(.488,0,.65),(.017,.028,.102),'black',12,8)
ico('Scope_glint',(.50,-.045,.70),(.012,.026,.025),'white',1)
# Turn the single iris towards the front-side angle, making it readable from both views.
from mathutils import Matrix
bpy.context.view_layer.update()
pivot=Vector((.31,0,.65))
eye_transform=Matrix.Translation(pivot)@Matrix.Rotation(-pi*.32,4,'Z')@Matrix.Translation(-pivot)
for o in C.objects:
    if o.type=='MESH' and o.get('bone')=='Eye':o.matrix_world=eye_transform@o.matrix_world
bpy.context.view_layer.update()
bone('Reservoir',(-.06,0,-.07),(-.06,0,-.35),'Body');group('Reservoir','Reservoir')
seg('Purple_vial',(-.06,0,-.38),(-.06,0,-.10),.12,.12,'purpleGlow',12)
for z in [-.39,-.10]:seg('Vial_metal_cap',(-.06,0,z-.035),(-.06,0,z+.035),.149,.149,'edge',12)
for s in [-1,1]:box('Vial_strut',(-.06,s*.12,-.24),(.08,.035,.29),'cast',.009)
sockets((1.72,0,.14),(-.10,0,.82))
# 4. Puffer launcher: large sphere, pink nozzle, short ivory spikes and orange fan fins.
start('Puffer_Launcher','Weapon');D['Body']=('Root',(0,0,.14),(.22,0,.14))
receiver(-.98,.02,.21,.15);handle(-.60,-.07)
group('Body','Chassis')
for s in [-1,1]:
    tube('Gold_pump_pipe',[(-.80,s*.22,.29),(-.80,s*.27,.42),(-.55,s*.27,.42),(-.48,s*.27,.25),(-.19,s*.26,.24)],[.04]*5,'goldpipe',9)
    for x,z in [(-.80,.29),(-.19,.24)]:seg('Pump_pipe_coupling',(x,s*.19,z),(x,s*.28,z),.058,.058,'edge',10)
bone('Fin',(-.98,0,.15),(-1.25,0,.15),'Body');group('Fin','Fin')
for s in [-1,1]:
    prism('Rear_fan_fin',[(-.98,.05),(-1.33,-.07),(-1.48,.06),(-1.48,.27),(-1.33,.41),(-.98,.25)],'Y',s*.025,s*.13,'orangeFish',.018)
    for j,z in enumerate([-.02,.13,.28]):tube('Fin_rib',[(-1.0,s*.14,.16),(-1.23,s*.145,z+.03),(-1.44,s*.12,z)],[.035,.035,.012],'fishLight',6)
bone('Puffer',(.42,0,.19),(.69,0,.19),'Body');group('Puffer','Puffer')
ico('Round_orange_fish_body',(.43,0,.19),(.57,.48,.57),'orangeFish',3)
ico('Golden_belly',(.45,0,-.12),(.46,.43,.30),'fishLight',2)
for s in [-1,1]:
    # bright round vent low on each side
    uv('Belly_spot',(.44,s*.405,-.11),(.18,.072,.16),'yellowGlow',16,8)
    torus('Belly_spot_lip',(.44,s*.44,-.11),.16,.026,'fishDark',(pi/2,0,0),14)
    for x,z in [(.15,.43),(.54,.56),(.79,.34),(.21,.10),(.72,-.16),(.23,-.33)]:
        v=Vector((x-.43,s*.45,z-.19)).normalized();r=1/math.sqrt((v.x/.57)**2+(v.y/.48)**2+(v.z/.57)**2);p=Vector((.43,0,.19))+v*(r-.045);seg('Cream_puffer_spike',p,p+v*.20,.095,.009,'tooth2',6)
    for x,z in [(0,.53),(.68,.47),(.12,.0),(.72,.06)]:ico('Puffer_skin_bump',(x,s*.43,z),(.072,.048,.066),'fishDark',1)
for x,z,n in [(.18,.71,'top'),(.63,.70,'top'),(.43,-.35,'bottom')]:
    v=Vector((x-.43,0,z-.19)).normalized();p=Vector((.43,0,.19))+v*.52;seg('Puffer_dorsal_spike',p,p+v*.20,.105,.006,'coralLight' if n=='top' else 'tooth2',6)
eye('Eye',.55,-.35,.55,.19)
bone('Muzzle',(.88,0,.23),(1.20,0,.23),'Puffer');group('Muzzle','Muzzle')
annular('Pink_fish_mouth',[.81,.94,1.12,1.16],[.27,.28,.25,.23],[.17,.17,.15,.15],.22,'pinkMuzzle',18)
annular('Mouth_inner_shadow',[.94,1.12],[.17,.16],[.12,.12],.22,'deep',16)
sockets((1.17,0,.22),(.45,0,.76))
# Additional side-view weapons authored against both weapon orthographic sheets.
def convert_asset(a,T):
    bpy.context.view_layer.update()
    for o in a['collection'].objects:
        if o!=a['root']:o.matrix_world=T@o.matrix_world
    for n,(parent,h,t) in list(a['bones'].items()):
        a['bones'][n]=(parent,tuple(T@Vector(h)),tuple(T@Vector(t)))
    bpy.context.view_layer.update()
def move_part_selection(obs,T):
    bpy.context.view_layer.update()
    for o in obs:o.matrix_world=T@o.matrix_world
    bpy.context.view_layer.update()
def leaf(n,a,b,width,m,depth=.027):
    a,b=Vector(a),Vector(b);d=b-a;u=d.cross(Vector((0,0,1)))
    if u.length<.05:u=d.cross(Vector((0,1,0)))
    u.normalize();v=d.cross(u).normalized()
    mid=a+d*.48;end=b;verts=[tuple(a),tuple(a+d*.24+u*width*.7),tuple(mid+u*width),tuple(a+d*.77+u*width*.59),tuple(end),tuple(a+d*.77-u*width*.59),tuple(mid-u*width),tuple(a+d*.24-u*width*.7),tuple(mid+v*depth),tuple(mid-v*depth)]
    faces=[(i,(i+1)%8,8) for i in range(8)]+[((i+1)%8,i,9) for i in range(8)]
    return mesh(n,verts,faces,m)
for n,c in {'leafLime':(.47,.59,.018),'leafDark':(.20,.29,.008),'leafLight':(.78,.78,.052),'wingCream':(.86,.76,.30),'berry':(.85,.035,.23),'mauve':(.36,.085,.23),'mauveL':(.54,.17,.36),'turquoise':(.035,.29,.255),'turqLight':(.08,.38,.32),'paleBlue':(.29,.53,.66),'blueDark':(.10,.24,.35),'apron':(.90,.73,.47),'limeFrog':(.52,.61,.018),'oliveFrog':(.25,.33,.010),'frogBelly':(.88,.63,.32),'sandy':(.62,.32,.13),'sandyL':(.90,.56,.23),'sandyD':(.40,.17,.065),'petalPink':(.95,.12,.24),'orangeD':(.70,.17,.025),'goldBright':(1,.50,.013)}.items():mat(n,c)
# Mantis carbine: lemon wings, green carapace, long antennae, serrated mouth.
start('Mantis_Carbine','Weapon');D['Body']=('Root',(0,0,.15),(.22,0,.15))
receiver(-.94,.63,.20,.15);handle(-.55,-.08)
bone('Wings',(-.4,0,.35),(-1.25,0,.40),'Body');group('Wings','Wings')
for side in [-1,1]:
    for j in range(2):
        a=(-.28-j*.04,side*.11,.43-j*.08);b=(-1.51+j*.17,side*(.35+j*.06),.44-j*.21)
        leaf('Golden_insect_wing',a,b,.23,'wingCream',.025)
        tube('Wing_midvein',[a,(-.88,side*.27,.54-j*.12),b],[.022,.013,.008],'leafLime',6)
        for k in range(3):seg('Wing_branch_vein',(-.65-k*.20,side*.20,.52-j*.12),(-.74-k*.20,side*.37,.45-j*.12),.009,.006,'leafLime',5)
        leaf('Green_covering_scale',(-.15-j*.25,side*.10,.43),(-.88-j*.23,side*.33,.46),.13,'leafLime',.055)
bone('Antennae',(.37,0,.38),(.37,0,.78),'Body');group('Antennae','Antennae')
for s in [-1,1]:
    tube('Antenna',[(.31+s*.11,s*.09,.38),(.25+s*.11,s*.14,.64),(.07+s*.11,s*.17,.83),(-.19+s*.11,s*.20,.90)],[.035,.030,.023,.013],'cast',7)
    tube('Antenna_lime_tip',[(.07+s*.11,s*.17,.83),(-.19+s*.11,s*.20,.90),(-.30+s*.11,s*.21,.88)],[.031,.020,.008],'leafLime',6)
bone('Cells',(.13,0,.18),(.4,0,.18),'Body');group('Cells','Cells')
for side in [-1,1]:
    box('Cell_cage',(.13,side*.23,.16),(.60,.11,.31),'cast',.022)
    for x in [-.05,.15,.35]:
        ico('Lime_cell',(x,side*.31,.16),(.095,.092,.10),'greenGlow',2)
        for z in [.02,.30]:box('Cell_clamp',(x,side*.30,z),(.11,.10,.08),'edge',.014)
eye('Eye',.71,-.19,.36,.15)
for upper in [True,False]:
    n='JawUpper' if upper else 'JawLower';bone(n,(.64,0,.23 if upper else .09),(1.13,0,.43 if upper else -.12),'Body');group(n,'Jaw')
    poly=[(.60,.38),(.76,.49),(1.06,.43),(1.25,.25),(1.16,.19),(.99,.31),(.72,.29)] if upper else [(.65,.02),(.77,-.14),(1.04,-.20),(1.22,-.05),(1.15,.06),(1.0,-.09),(.76,.05)]
    prism('Mantis_jaw',poly,'Y',-.20,.20,'coral' if upper else 'leafDark',.025)
    for s in [-1,1]:
        for x in [.80,.93,1.06,1.17]:
            z=.31-(x-.8)*.29 if upper else -.09+(x-.8)*.25
            seg('Serrated_fang',(x,s*.15,z),(x+.012,s*.15,z+(-.095 if upper else .10)),.045,.004,'tooth2',5)
bone('Reservoir',(.03,0,-.10),(.03,0,-.40),'Body');group('Reservoir','Reservoir')
seg('Lime_vial',(.03,0,-.39),(.03,0,-.12),.106,.106,'greenGlow',12)
for z in [-.39,-.12]:seg('Vial_cap',(.03,0,z-.045),(.03,0,z+.045),.14,.14,'edge',10)
sockets((1.25,0,.15),(.18,0,.47))
# Squid cannon: magenta head, single golden iris, six tapered curling tendrils.
start('Squid_Cannon','Weapon');D['Body']=('Root',(0,0,.14),(.2,0,.14))
receiver(-.96,.52,.225,.14);handle(-.55,-.08)
group('Body','Chassis');annular('Front_bore',[.43,.67],[.25,.24],[.14,.14],.14,'edge',16)
bone('SquidHead',(.13,0,.44),(.13,0,.80),'Body');group('SquidHead','SquidHead')
ico('Squid_mantle',(.14,0,.60),(.43,.34,.30),'violetLight',3)
for s in [-1,1]:leaf('Mantle_flange',(-.22,s*.12,.43),(.52,s*.26,.42),.13,'berry',.06)
eye('Eye',.31,-.23,.62,.15)
for j in range(6):
    a=2*pi*j/6;y=.19*cos(a);z=.14+.19*sin(a);n='Tentacle_'+str(j)
    bone(n,(.43,y,z),(1.15,y*1.6,z),'Body');group(n,'Tentacles')
    p=[(.43,y,z),(.72,y*1.25,z+.10*sin(a)),(.96,y*1.75,z+.17*sin(a)),(1.19,y*1.95,z+.14*sin(a)),(1.30,y*1.65,z+.045*sin(a)),(1.22,y*1.4,z-.04*sin(a))]
    tube('Curling_tentacle',p,[.084,.092,.084,.061,.041,.016],'violet' if j%2 else 'berry',10,.9)
bone('Cells',(-.02,0,.14),(.22,0,.14),'Body');group('Cells','Cells')
for s in [-1,1]:
    box('Cell_cage',(.05,s*.24,.14),(.64,.10,.30),'cast',.021)
    for x in [-.15,.05,.25]:ico('Purple_orb',(x,s*.31,.14),(.096,.096,.105),'purpleGlow',2)
    for z in [-.01,.29]:box('Cell_rail',(.05,s*.30,z),(.65,.12,.075),'edge',.016)
bone('Reservoir',(-.89,0,.12),(-.89,0,.35),'Body');group('Reservoir','Reservoir')
seg('Rear_purple_tank',(-.90,0,-.04),(-.90,0,.27),.20,.20,'purpleGlow',12)
for z in [-.045,.27]:seg('Tank_cap',(-.9,0,z-.04),(-.9,0,z+.04),.23,.23,'edge',12)
seg('Tank_neck',(-.9,0,.27),(-.9,0,.50),.15,.15,'cast',12)
sockets((.68,0,.14),(.14,0,.90))
# Mouth minigun: six individual tooth-lined bores and a three-eyed organic crown.
start('Mouth_Minigun','Weapon');D['Body']=('Root',(0,0,.14),(.2,0,.14))
receiver(-1.02,-.03,.22,.14);handle(-.56,-.11)
bone('BarrelRotor',(-.15,0,.14),(1.28,0,.14),'Body');group('BarrelRotor','Barrels')
axle('Central_axle',.58,.12,1.44,'edge',.14)
for j in range(6):
    a=j*2*pi/6;y=.27*cos(a);z=.14+.27*sin(a)
    seg('Rotary_barrel',(-.12,y,z),(1.05,y,z),.125,.125,'cast',10)
    # individual six hollow mouths (translated local annuluses)
    o=annular('Mouth_lip',[1.0,1.11,1.19],[.148,.148,.13],[.10,.10,.09],z,'pinkMuzzle',14);o.location.y=y
    for k in range(6):
        t=k*pi/3;p=(1.16,y+.11*cos(t),z+.11*sin(t));q=(1.20,y+.055*cos(t),z+.055*sin(t))
        seg('Mouth_tooth',p,q,.032,.002,'tooth2',5)
for x in [.12,.92]:
    axle('Barrel_drum_band',x,.45,.16,'edge',.14)
    for j in range(8):a=j*pi/4;ico('Drum_rivet',(x,.44*cos(a),.14+.44*sin(a)),(.024,.027,.027),'brass',1)
bone('Carapace',(-.45,0,.39),(.2,0,.45),'Body');group('Carapace','Carapace')
ico('Pink_living_crown',(-.34,0,.43),(.66,.38,.18),'berry',2)
for j in range(5):leaf('Pink_crown_spine',(-.03-j*.15,0,.48),(-.34-j*.16,0,.70-j*.02),.085,'violetLight',.08)
for j,x in enumerate([-.55,-.24,.07]):eye('Eye_'+str(j),x,-.22,.61+.03*(j==1),.15,'Eyes')
bone('Reservoir',(-.99,0,.11),(-.99,0,.35),'Body');group('Reservoir','Reservoir')
seg('Rear_vial',(-1.1,0,-.02),(-1.1,0,.25),.15,.15,'purpleGlow',10)
for z in [-.03,.25]:seg('Vial_cap',(-1.1,0,z-.035),(-1.1,0,z+.035),.18,.18,'edge',12)
sockets((1.20,0,.14),(-.25,0,.80))
# Main living gun: direct side and front profile from the original orthographic reference.
def living_gun(name,stage,boss=False):
    start(name,'Boss' if boss else 'Weapon');D['Body']=('Root',(0,0,.16),(.24,0,.16))
    group('Body','Chassis')
    # deep, squared receiver with separate bolted cast panels
    box('Rusty_cast_receiver',(-.32,0,.15),(1.23,.57,.67),'cast',.055)
    box('Top_rail',(-.32,0,.47),(1.26,.59,.12),'edge',.023)
    box('Lower_rail',(-.32,0,-.17),(1.28,.61,.12),'cast',.025)
    for s in [-1,1]:
        for x in [-.83,-.25,.29]:
            box('Vertical_cast_band',(x,s*.305,.15),(.15,.11,.69),'edge',.023)
            for z in [-.11,.41]:sidebolt('Band_rivet',(x,s*.371,z),.025)
        for x in [-.58,-.03]:
            box('Rusty_plate',(x,s*.30,.15),(.32,.08,.28),'metalLight',.018)
            for z in [.05,.25]:sidebolt('Rust_rivet',(x-.105,s*.35,z),.021);sidebolt('Rust_rivet',(x+.105,s*.35,z),.021)
        for x in [-.65,-.31,.02]:box('Fitted_lower_lug',(x,s*.23,-.25),(.16,.18,.11),'edge',.016)
    tube('Rear_carry_handle',[(-.74,0,.48),(-.70,0,.65),(-.58,0,.76),(-.38,0,.76),(-.25,0,.67),(-.23,0,.50)],[.070]*6,'cast',10)
    for j in range(4):box('Handle_rib',(-.59+j*.09,0,.755),(.062,.16,.12),'edge',.012)
    if not boss:handle(-.47,-.20)
    else:socket('Socket_Grip',(-.47,0,-.20))
    # bulbous eye on both side views of the reference (one optic housing, two visible lenses).
    bone('Eye',(.21,0,.57),(.21,0,.8),'Body');group('Eye','Eye')
    for s in [-1,1]:
        uv('Large_eye_mount',(.21,s*.26,.57),(.30,.16,.30),'cast',24,12)
        torus('Eye_socket',(.21,s*.40,.57),.247,.054,'edge',(pi/2,0,0),24)
        uv('Amber_eye',(.21,s*.435,.57),(.225,.105,.225),'amber',24,12)
        uv('Vertical_pupil',(.24,s*.523,.59),(.053,.028,.16),'black',16,8,rot=(0,-.10,0))
        ico('Eye_glint',(.15,s*.54,.67),(.036,.015,.045),'white',2)
        if stage==1:
            prism('Sleepy_eyelid',[(.21-.25,.57),(.21-.23,.73),(.21-.12,.83),(.21+.12,.83),(.21+.23,.73),(.21+.25,.57)],'Y',s*.49,s*.55,'cast',.012)
    group('Body','Chassis')
    if stage==1:
        annular('Starter_muzzle',[.29,.44,.55],[.23,.22,.20],[.14,.13,.12],.15,'edge',16)
        sockets((.55,0,.15),(-.12,0,.60))
    convert_asset(assets[-1],Matrix.Scale(.75,4))
living_gun('Starter_Gun',1)
def select_asset(name,b='Body',mod='Chassis'):
 global C,ROOT,D
 a=next(x for x in assets if x['name']==name)
 C=a['collection'];ROOT=a['root'];D=a['bones'];group(b,mod)
def cog(x,y,z,r,m='brass'):
 torus('Gear ring',(x,y,z),r*.69,r*.17,m,(pi/2,0,0),12)
 for j in range(8):
  a=j*pi/4;box('Tooth',(x+r*.86*cos(a),y,z+r*.86*sin(a)),(.34*r,.33*r,.31*r),m,.006,(0,-a,0))
for a in assets:
 select_asset(a['name'])
 if 'Grip' in ''.join(o.name for o in C.objects):
  grip=next((o for o in C.objects if o.get('socket_name')=='Socket_Grip'),None)
  if grip:
   x,y,z=grip.location
   for s in (-1,1):
    for j in range(3):box('Grip stitching',(x-.05*j+.07,s*.143,z+.11-j*.113),(.055,.014,.025),'leather',.004,(0,-.52,0))
select_asset('Starter_Gun')
annular('Oxide lip',[.42,.48,.56],[.24,.26,.25],[.139,.136,.122],.15,'metal',16)
for s in [-1,1]:
 cog(-.57,s*.365,.15,.117)
 for x in (-.11,-.03,.05):box('Cooling vent',(x,s*.345,.15),(.043,.024,.18),'face',.006,(0,.22,0))
select_asset('Mantis_Carbine','Wings','Wings')
for s in (-1,1):
 for j in range(2):
  y=s*(.38+j*.048)
  outline=[(-.23,.42),(-.54,.63),(-.99,.64),(-1.32,.54),(-1.60,.31),(-1.05,.34),(-.57,.39)]
  prism('Citrus wing',[(x,z-j*.172) for x,z in outline],'Y',y,y+s*.028,'wingCream' if j==0 else 'leafLight',.008)
  for X,Z in [(-1.57,.32),(-1.22,.55),(-.89,.63)]:
   seg('Vein',(-.34,y+s*.033,.44-j*.172),(X,y+s*.033,Z-j*.172),.014,.005,'leafDark',6)
select_asset('Spore_Thrower','Fungi','Fungi')
for x,z,r in [(-.67,.98,.41),(-1.16,.61,.29),(-.30,.69,.22)]:
 for j in range(12):
  a=j*pi/6;seg('Gill',(x,0,z-.045),(x+r*.86*cos(a),r*.86*sin(a),z),.022,.012,'wrap',5)
select_asset('Crab_Shotgun','Carapace','Carapace')
for s in (-1,1):
 for j in range(3):
  x=-.79+.31*j
  prism('Hanging chevron',[(x-.24,.41),(x-.08,.48),(x+.11,.39),(x+.17,.20),(x+.04,.25),(x-.10,.11),(x-.16,.28)],'Y',s*(.33+j*.015),s*(.41+j*.015),'red' if j%2 else 'coral',.02)
  sidebolt('Shell pin',(x,.44*s,.34),.032)
select_asset('Bone_Sniper','Scope','Scope')
for s in [-1,1]:
 for j in range(3):seg('Scope barb',(-.05-j*.124,.09*s,.78),(-.14-j*.124,.14*s,.92),.059,.006,'ivory',7)
select_asset('Puffer_Launcher','Muzzle','Muzzle')
torus('Lip',(1.13,0,.22),.198,.058,'pinkMuzzle',(0,pi/2,0))
select_asset('Puffer_Launcher','Puffer','Puffer')
for s in [-1,1]:
 for i in range(4):ico('Cheek spot',(.28+i*.078,.45*s,.30-.03*(i%2)),(.027,.024,.032),'tooth',1)
select_asset('Squid_Cannon')
for j in range(6):
 group('Tentacle_'+str(j),'Tentacles')
 a=2*pi*j/6
 for i in range(5):
  x=.70+i*.112;r=[.16,.20,.245,.284,.297][i]
  ico('Sucker',(x,r*cos(a),.14+r*sin(a)),(.042,.035,.038),'tongueLight',2)
select_asset('Mouth_Minigun','BarrelRotor','Barrels')
for i in range(12):
 a=i*pi/6;seg('Drum stud',(.94,.44*cos(a),.14+.44*sin(a)),(1.0,.44*cos(a),.14+.44*sin(a)),.03,.03,'brass',6)
# rotate all side-authored gun/boss coordinates so -Y is forward.
T=Matrix.Rotation(-pi/2,4,'Z')
for a in assets:
    convert_asset(a,T)
    for o in a['collection'].objects:
        if 'retract_anchor' in o:o['retract_anchor']=tuple(Vector(a['bones']['Tongue'][1]))

def evolve(name,k):
 global C,D,ROOT
 scaled={2:.40,3:.54,4:.72,5:1.,6:1.04}[k]
 start(name,'Weapon' if k<6 else 'Boss')
 D['Body']=('Root',(0,0,0),(0,0,.32))
 def p(x,y,d=0):return (.01*d,.01*(238-x),.01*(160-y))
 def shaft(x,X,r,R,m):seg('Barrel',p(x,162),p(X,162),r*.01,R*.01,m,16)
 def stud(x,y,d):
  s=1 if d>0 else -1
  seg('Rivet',p(x,y,d),p(x,y,d+2*s),.029,.023,'metalLight',6)
 group('Body','Chassis')
 shaft(114,137,48,62,'metalDark');shaft(135,296,62,65,'metal');shaft(285,325,63,59,'metalDark')
 for x,w,r in [(119,10,56),(139,25,66),(293,28,69)]:
  shaft(x-w/2-2,x+w/2+2,r-2,r-2,'face')
  shaft(x-w/2,x+w/2,r,r,'metal')
  for i in range(16):
   a=i*pi/8
   seg('Bolt',p(x,162+r*sin(a),r*cos(a)),p(x,162+(r+3)*sin(a),(r+3)*cos(a)),.03,.026,'rustDark',6)
 for s in (-1,1):
  for x,w,r in [(139,25,66),(293,28,69)]:
   for i in range(-2,3):
    a=i*.49;box('Plate',p(x,162+r*sin(a),s*r*cos(a)),(.07,w*.01,.313),'metal',.019,(0,-s*a,0))
    seg('Pin',p(x,162+69*sin(a),s*69*cos(a)),p(x,162+72*sin(a),s*72*cos(a)),.03,.024,'rustDark',6)
  for y in [126,193]:
   box('Bracket',p(215,y,s*54),(.20,1.34,.19),'metal',.019)
   for x in (174,218,260):
    box('Strap',p(x,y,s*56),(.24,.215,.215),'metal',.02)
    stud(x,y,s*68)
 for x in (176,218):box('Latch',p(x,113),(.97,.12,.125),'metal',.024)
 path=[(139,112),(142,92),(151,78),(162,72),(188,72),(201,81),(206,106)]
 tube('Carry', [p(*pt) for pt in path],[.099]*7,'metalDark',8)
 for a,b in zip(path,path[1:]):
  A=Vector(p(*a));Z=Vector(p(*b));seg('Handle',A.lerp(Z,.04),A.lerp(Z,.96),.135,.121,'metal',8)
 group('Tail','Tail')
 tube('CentreTuft',[p(125,161),p(90,160),p(56,162),p(32,162)],[.32,.37,.22,.006],'teal',8)
 bone('Tail',p(127,162),p(45,170));group('Tail','Tail')
 for s in (-1,1):
  for coords,r,m in [
  ([(128,165,11),(91,170,22),(62,192,18),(42,213,36)],[32,33,19,1],'tealDark'),
  ([(130,175,10),(102,191,21),(88,210,14),(71,223,16)],[25,28,16,1],'teal'),
  ([(128,163,9),(88,158,15),(60,157,20),(31,170,29)],[24,31,16,1],'tealLight'),
  ([(120,167,16),(91,170,32),(74,187,32),(56,203,37)],[22,28,17,1],'teal')]:
   tube('Tuft',[p(x,y,s*d) for x,y,d in coords],[i*.01 for i in r],m,7)
 bone('BombSacs',p(216,162));group('BombSacs')
 if "honey" not in M:mat('honey',(1,.20,.002),.26,emit=.92)
 for s in (-1,1):
  for x in (175,218,260):
   uv('Cell',p(x,160,63*s),(.25,.234,.248),'honey',12,8)
   ico('Glint',p(x+5,149,s*85),(.014,.034,.022),'eyeInner',1)
 group('Body','Chassis')
 uv('Bridge',p(271,97),(.65,.55,.42),'metal',12,6)
 for s,l in [(-1,'L'),(1,'R')]:
  group('Body','Chassis')
  before=set(C.objects)
  uv('Orbit',p(273,73,s*54),(.36,.49,.47),'metalDark',14,8)
  torus('Eyering',p(275,70,78*s),.362,.066,'metal',(0,pi/2,0),16)
  bone('Eye_'+l,p(275,69,77*s));group('Eye_'+l,'Eyes')
  uv('Amber',p(275,69,77*s),(.186,.332,.323),'amber',18,10)
  uv('Pupil',p(285,61,93*s),(.037,.078,.179),'black',14,8,(-.22,0,-s*.18))
  uv('Reflection',p(287,51,95*s),(.015,.033,.036),'white',8,5)
  pivot=Vector(p(275,70,78*s))
  T=Matrix.Translation(Vector(p(275,70,65*s)))@Matrix.Rotation(-.41*s,4,'Y')@Matrix.Translation(-pivot)
  for o in set(C.objects)-before:
   o.matrix_basis=T@o.matrix_basis
  bone('Eye_'+l,T@Vector(p(275,69,77*s)))
  for j,(x,dr) in enumerate([(193,-1),(213,1)]):
   a,b,c,e,f=[p(x+dr*t,y,s*d) for t,y,d in [(0,211,56),(37,222,78),(60,255,86),(52,281,81),(39,295,75)]]
   u='CrabUpper_'+l+str(j);v='CrabLower_'+l+str(j)
   bone(u,a,b);group(u,'CrabLegs')
   for i,(A,Z,r,R) in enumerate([(a,b,.153,.157),(b,c,.151,.122),(c,e,.125,.079),(e,f,.083,.014)]):
    if i==2:bone(v,c,e,u);group(v,'CrabLegs')
    A,Z=Vector(A),Vector(Z)
    if i<3:ico('Joint',A,(r*.87,)*3,'mouth',2)
    tube('Shell',[A.lerp(Z,t) for t in [0,.15,.80,1.00]],[r*.96,r*1.12,R*1.1,R*.96],'red' if i<2 else 'redDark',7)
 group('Body','Chassis')
 shaft(308,322,58,56,'mouth')
 uv('Throat',p(317,163),(.54,.12,.64),'mouth',12,8)
 for s in [-1,1]:
  tube('Cheek',[p(x,y,d*s) for x,y,d in [(306,103,50),(317,151,53),(317,185,53),(308,217,50)]],[.165,.089,.092,.146],'metalLight',8)
 for top in [True,False]:
  n='JawUpper' if top else 'JawLower'
  bone(n,p(304,118 if top else 209));group(n)
  poly=([(300,110),(316,75),(346,53),(368,48),(392,64),(392,70),(383,65),(356,85),(334,113),(307,121)] if top else [(303,219),(320,215),(339,223),(355,229),(372,227),(361,237),(344,238),(323,233)])
  def shell(d):
   t=abs(d)/56
   return [p(301+(x-301)*(1-.66*t**5),y+(36 if top else -21)*t**3,d) for x,y in poly]
  ringmesh('Visor',[shell(d) for d in [-56,-51,-42,-30,-16,0,16,30,42,51,56]],'metal' if top else 'rustDark')
  if top:
   for d in (-48,-32,0,32,48):
    pt=Vector(shell(d)[3]);seg('Stud',pt-Vector((0,0,.03)),pt+Vector((0,0,.03)),.031,.022,'rustDark',6)
  for s in (-1,1):
   for x,y,d in ([(341,77,41),(322,98,53),(369,55,18)] if top else [(329,227,40)]):
    seg('Stud',p(x,y+5,s*d),p(x,y-3,s*(d+4)),.033,.026,'rustDark',6)
   rows=([(375,70,12,397,105,12,13),(355,84,34,381,108,33,14),(333,104,45,358,125,41,13)] if top else [(354,230,13,384,206,11,11),(339,222,32,368,193,31,12),(324,214,43,346,187,39,13)])
   for x,y,d,X,Y,H,r in rows:
    A=Vector(p(x,y,s*d));Z=Vector(p(X,Y,s*H))
    tube('Ivory',[A,A.lerp(Z,.24)+Vector(p(238,158)),A.lerp(Z,.86),Z],[r*.009,r*.01,.042,.016],'tooth',7)
 an=p(296,173)
 bone('Tongue',an,p(349,171));group('Tongue')
 t=tube('Tongue',[p(*xy) for xy in [(296,173),(322,173),(348,168),(369,172),(402,192),(423,190),(436,175),(435,158),(424,147),(411,147),(406,155),(410,159)]],[.18,.19,.18,.165,.144,.133,.119,.108,.096,.083,.061,.023],'tongue',12,.94)
 for v in t.data.vertices:v.co.x*=1.51
 t['retract_anchor']=an;t['extended_scale']=6.25
 for n,pt in [('Socket_Muzzle',p(386,158)),('Socket_Grip',p(196,218)),('Socket_Top',p(210,85)),('Socket_Tongue',an)]:socket(n,pt)
 if k<4:
  for o in list(C.objects):
   if o.get('module')=='CrabLegs' or (k==2 and o.get('module')=='BombSacs'):bpy.data.objects.remove(o,do_unlink=True)
  for n in list(D):
   if n.startswith('Crab') or (k==2 and n=='BombSacs'):del D[n]
 if k==2:
  group('Body','Chassis')
  for s in (-1,1):
   box('Vent surround',p(215,160,s*62),(.12,1.2,.47),'metalDark',.04)
   for x in range(172,267,20):box('Slanted louvre',p(x,160,s*69),(.055,.105,.32),'metalLight',.015,(-.24,0,0))
 if k in [4,6]:
  bone('Shell',p(185,110),p(185,47));group('Shell')
  ico('Mantle bed',p(163,104),(.78,.667,.34),'mauve',2)
  for j in range(3):
   u=125+36*j;h=90-10*j
   ringmesh('Overlapping mantle',[[p(u+x,h+y+22*(d/77)**2,d) for x,y in [(-40,10),(-23,-14),(9,-19),(30,-10),(21,9),(-14,4)]] for d in (-78,-58,-31,0,31,58,78)],'mauve' if j==1 else 'mauveL')
   tube('Dorsal horn',[p(u,h-10),p(u-9,h-31),p(u-30,h-43)],[.15,.095,.006],'berry',7)
   for s in (-1,1):
    ico('Shell amber rivet',p(u-8,h+22,78*s),(.025,.055,.05),'brass',1)
    if j==0:ico('Tail guard',p(u-18,h+24,46*s),(.22,.31,.16),'coral',2)
 if k in [2,3]:
  group('Body','Chassis')
  prism('Grip',[(.31,-.49),(.75,-.49),(1.13,-1.43),(.69,-1.52)],'X',-.22,.22,'metalDark',.045)
  for j in range(5):box('Winding',(0,.61+.069*j,-.74-j*.147),(.46,.43,.14),'wrap' if j%2 else 'wrapLight',.018,(.38,0,0))
  tube('Guard',[(0,.4,-.54),(0,-.16,-.6),(0,-.11,-.94),(0,.55,-1.01)],[.055]*4,'metal',8)
  for o in C.objects:
   if o.get('socket_name')=='Socket_Grip':o.location=(0,.74,-1.04)
 a=assets[-1]
 convert_asset(a,Matrix.Translation((0,0,2.77 if k==6 else 0))@Matrix.Scale(scaled,4))
 t['retract_anchor']=D['Tongue'][1]
 if k==6:
  D['Root']=(None,(0,0,0),(0,0,.24))
  for s,L in [(-1,'L'),(1,'R')]:
   for j,w in enumerate([-1,1]):
    h=Vector((.46*s,.66*w,2.39));knee=Vector((1.14*s,1.68*w,1.93));f=Vector((1.58*s,2.47*w,.012))
    n='LegUpper_'+L+str(j);bone(n,h,knee);group(n,'Legs')
    seg('Piston',h,knee,.156,.145,'metalDark',10)
    for r in [0,.28,.66]:
     seg('Piston cuff',h.lerp(knee,r),h.lerp(knee,r+.15),.215,.218,'metal',8)
    q='LegLower_'+L+str(j);bone(q,knee,f,n);group(q,'Legs')
    for radius,dep,m in [(.32,.33,'metalDark'),(.24,.36,'metalLight'),(.178,.38,'metal'),(.078,.39,'rustDark')]:
     seg('Pivot',knee-Vector((dep,0,0)),knee+Vector((dep,0,0)),radius,radius,m,12)
    b=knee.lerp(f,.46)+Vector((.14*s,.19*w,.08))
    tube('Talon core',[knee,b,f],[.21,.201,.015],'redDark',8)
    for A,Z,r,R in [(knee,b,.29,.26),(b,f,.26,.012)]:
     tube('Scute',[A.lerp(Z,u) for u in [.05,.24,.89,.99]],[r*.9,r*1.14,R+.04,R],'red',7)
   bone('DanglingArm_'+L,(0,-s*.2,1.34),(0,-s*.29,.94),'Captive')
   bone('DanglingLeg_'+L,(0,-s*.10,1.05),(0,-s*.1,.66),'Captive')
  bone('Captive',(0,0,1.77),(0,0,.97))
  socket('Socket_Captive',(0,0,1.77));socket('Socket_Weakpoint',(0,-.4,3.54))
for i,n in enumerate(['Frog_Blaster','Living_Gun_Stage3','Living_Gun_Stage4','Living_Gun_Stage5','Dead_Gun_Boss']):evolve(n,i+2)
start('Scavenger','Character')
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
outer=[(0,2.02),(.17,1.91),(.32,1.77),(.42,1.49),(.37,1.43),(.23,1.39),(0,1.38),(-.23,1.39),(-.37,1.43),(-.42,1.49),(-.32,1.77),(-.17,1.91)]
inner=[(0,1.82),(.13,1.77),(.22,1.66),(.265,1.54),(.24,1.45),(.14,1.42),(0,1.41),(-.14,1.42),(-.24,1.45),(-.265,1.54),(-.22,1.66),(-.13,1.77)]
rim=[(x,-.288,z) for x,z in inner]
inside=[(x*.90,-.20,1.60+(z-1.60)*.9) for x,z in inner]
front=[(x,-.245-(.055 if z>1.65 else 0),z) for x,z in outer]
mid=[(x*1.02,.04,1.66+(z-1.66)*1.01) for x,z in outer]
rear=[(x*.72,.30,1.66+(z-1.66)*.82) for x,z in outer]
end=[(x*.15,.39,1.68+(z-1.66)*.18) for x,z in outer]
ringmesh('Hood_opening',[inside,rim,front,mid,rear,end],['teal'] if False else 'teal')
# dark face inside black hood cavity
ico('Shadowed_face',(0,-.219,1.59),(.228,.064,.175),'face',2)
for s in [-1,1]:
    poly=[(s*.034,1.66),(s*.138,1.70),(s*.181,1.672),(s*.154,1.59),(s*.103,1.565),(s*.058,1.604)]
    prism('Glowing_eye',poly,'Y',-.286,-.272,'amber',.006)
# irregular backward fold and inner edge accents
for j in range(3):leaf('Jagged_hood_rear',(0,.07,1.94-j*.15),(0,.48+j*.02,1.82-j*.15),.19-j*.018,'tealDark' if j%2 else 'teal',.065)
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
mesh('Scarf_tail',v,[(0,1,3,2),(2,3,5,4),(4,5,8,7,6)],'goldBright')
ico('Scarf_knot',(-.27,.05,1.34),(.092,.10,.10),'gold',1)
socket('Socket_Weapon_R',(.72,-.115,.75));socket('Socket_Backpack',(0,.50,1.03));socket('Socket_Head',(0,0,1.96))
print('BUILT hero',len(C.objects),flush=True)


start('Armoured_Crab','Enemy')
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

# Reference-specific humanoid variants. Their clothing and helmets differ in silhouette.
def medallion(p,r=.10,axis='Y',m='brass'):
    x,y,z=p; poly=[]
    for i in range(32):
        a=i*pi/16;rr=r if i%4 in [1,2] else r*.77;poly.append((x+rr*cos(a),z+rr*sin(a)))
    prism('Gear_medallion',poly,'Y',y-.022,y+.022,m,.005)
def variant(name,kind):
    start(name,'Character')
    wide=kind in ['demo','scrap'];w=1.16 if wide else .90 if kind in ['stalk','hive'] else 1.0;h=.94 if wide else 1.0
    D['Body']=('Root',(0,0,.78*h),(0,0,1.21*h))
    # boots and trousers, individually jointed
    for s,L in [(-1,'L'),(1,'R')]:
        x=s*.20*w
        bone('Thigh_'+L,(x,0,.78*h),(x,0,.48*h),'Root');group('Thigh_'+L,'Character')
        ico('Trouser',(x,0,.58*h),(.16*w,.18,.22*h),'cloth',2)
        bone('Shin_'+L,(x,0,.48*h),(x,0,.19),'Thigh_'+L);group('Shin_'+L,'Character')
        seg('Wrapped_shin',(x,0,.20),(x,0,.48*h),.10,.12,'leather' if wide else 'wrap',10)
        if not wide:
            for j in range(3):torus('Leg_wrap',(x,0,.25+j*.065),.106,.02,'wrapLight',(0,0,0),12)
        bone('Foot_'+L,(x,0,.19),(x,-.18,.08),'Shin_'+L);group('Foot_'+L,'Character')
        box('Boot_sole',(x,-.06,.065),(.29*w,.40,.10),'leatherDark',.025)
        box('Boot',(x,-.07,.15),(.28*w,.36,.19),'leather',.045)
        box('Toe_cap',(x,-.23,.14),(.25*w,.07,.10),'leafLime' if kind=='hive' else 'leatherDark',.016)
    group('Body','Character')
    coat='mauve' if kind=='stalk' else 'leafDark' if kind=='hive' else 'apron' if kind=='medic' else 'leather'
    ringmesh('Tunic',[elliptical(.55*h,.37*w,.25),elliptical(.74*h,.35*w,.25),elliptical(1.05*h,.31*w,.21),elliptical(1.22*h,.30*w,.17)],coat)
    if kind in ['stalk','hive','medic']:
        for j in range(10):
            a=j*2*pi/10;v=[(.34*w*cos(a-.27),.25*sin(a-.27),.89),(.34*w*cos(a+.27),.25*sin(a+.27),.89),(.43*w*cos(a+.24),.28*sin(a+.24),.55),(.45*w*cos(a),.30*sin(a),.46+(j%3)*.035),(.43*w*cos(a-.24),.28*sin(a-.24),.55)]
            mesh('Layered_tunic_hem',v,[(0,1,2,3,4)],'leafLime' if kind=='hive' else 'mauve' if kind=='stalk' else 'apron')
    ringmesh('Belt',[elliptical(.77*h,.37*w,.27),elliptical(.86*h,.36*w,.26)],'leatherDark')
    box('Belt_buckle',(0,-.28,.815*h),(.125,.05,.106),'brass',.012);box('Buckle_inset',(0,-.312,.815*h),(.064,.012,.054),'leatherDark',.005)
    for s in [-1,1]:
        box('Utility_pouch',(s*.30*w,-.19,.72*h),(.19,.17,.22),'leather',.035)
        box('Pouch_flap',(s*.30*w,-.285,.78*h),(.18,.05,.10),'leatherLight',.015)
        bolt('Pouch_rivet',(s*.30*w,-.318,.76*h),'brass','Y',.022)
        strap('Shoulder_harness',(s*.20*w,-.18,1.19*h),(s*.20*w,-.26,.86*h),.067,'leatherLight')
        box('Harness_buckle',(s*.20*w,-.23,1.08*h),(.082,.045,.080),'brass',.010)
    for s,L in [(-1,'L'),(1,'R')]:
        a=(s*.30*w,0,1.17*h);b=(s*.48*w,0,1.0*h);d=(s*.64*w,-.03,.82*h)
        bone('UpperArm_'+L,a,b,'Body');group('UpperArm_'+L,'Character')
        seg('Upper_arm',a,b,.13,.115,'paleBlue' if kind=='medic' else 'leafDark' if kind=='hive' else 'wrap' if kind=='stalk' else 'leatherDark',10)
        bone('Forearm_'+L,b,d,'UpperArm_'+L);group('Forearm_'+L,'Character')
        seg('Forearm',b,d,.113,.10,'wrap',10)
        for t in [.20,.60]:
            p=Vector(b)+(Vector(d)-Vector(b))*t;o=torus('Forearm_wrap',p,.108,.023,'wrapLight',(0,0,0),10);o.rotation_euler=(Vector(d)-Vector(b)).to_track_quat('Z','Y').to_euler()
        bone('Hand_'+L,d,(s*.72*w,-.05,.72*h),'Forearm_'+L);group('Hand_'+L,'Character')
        ico('Glove',(s*.67*w,-.04,.76*h),(.107,.105,.127),'leather',2,rot=(0,s*.50,0))
        for j in range(3):box('Finger',(s*.66*w+(j-1)*.040,-.12,.73*h),(.043,.047,.09),'leatherLight',.008,rot=(0,s*.42,0))
    group('Body','Character')
    # head and layered scarf, matching distinct reference helmets.
    z=1.54*h;bone('Head',(0,0,1.25*h),(0,0,z+.20),'Body');group('Head','Character')
    ico('Shadowed_face',(0,-.055,z-.035),(.29*w,.25,.23),'face',2)
    if kind in ['demo','scrap']:
        # helmet made of fitted dome and brim; eyes remain visible below rim.
        if kind=='demo':
            rings=[elliptical(z+.035,.40*w,.32),elliptical(z+.19,.37*w,.30),elliptical(z+.33,.25*w,.21),elliptical(z+.38,.09,.08)]
            ringmesh('Pot_helm',rings,'edge')
            ringmesh('Pot_brim',[elliptical(z+.02,.42*w,.34),elliptical(z+.075,.42*w,.34)],'cast')
            torus('Iron_pot_handle',(0,0,z+.43),.12,.039,'cast',(pi/2,0,0),14)
            medallion((0,-.30,z+.24),.10,m='wrapLight')
            for s in [-1,1]:ico('Helm_bolt',(s*.33*w,-.19,z+.16),(.05,.037,.05),'rustp',1)
        else:
            ico('Crab_cap',(0,.03,z+.15),(.39*w,.35,.27),'coralDark',2)
            for i in range(6):
                a=i*pi/3;leaf('Overlapping_crab_helmet',(.14*cos(a),.13*sin(a),z+.34),(.44*w*cos(a),.39*sin(a),z+.045),.18,'coral' if i%2 else 'coralLight',.10)
            ico('Crown_shell',(0,0,z+.38),(.21,.21,.10),'coralLight',1)
            box('Side_steel_patch',(.30,-.18,z+.20),(.20,.10,.21),'metal',.024,rot=(0,.35,-.3))
    elif kind=='medic':
        ico('Blue_hair',(0,.025,z+.09),(.35,.29,.30),'paleBlue',2)
        for j in range(5):leaf('Pointed_bangs',((j-2)*.12,-.16,z+.25),((j-2)*.15,-.27,z+.04),.08,'paleBlue',.05)
        for j in range(5):leaf('Topknot_spike',(0,.08,z+.34),((j-2)*.13,.14,z+.62-abs(j-2)*.035),.10,'paleBlue',.065)
        torus('Hair_tie',(0,.08,z+.36),.105,.026,'leatherDark',(0,0,0))
        for s in [-1,1]:ico('Ear',(s*.30,-.06,z),(.078,.06,.085),'wrapLight',2)
    else:
        color='leafLime' if kind=='hive' else 'mauve'
        outer=[(0,z+.44),(.22,z+.28),(.42,z+.01),(.27,z-.09),(0,z-.13),(-.27,z-.09),(-.42,z+.01),(-.22,z+.28)]
        inner=[(0,z+.23),(.15,z+.14),(.27,z-.04),(.20,z-.13),(0,z-.15),(-.20,z-.13),(-.27,z-.04),(-.15,z+.14)]
        ringmesh('Pointed_open_hood',[[(x*w,-.29,k) for x,k in inner],[(x*w,-.27,k) for x,k in outer],[(x*w,.04,k) for x,k in outer],[(x*.65*w,.28,z+(k-z)*.85) for x,k in outer],[(x*.05,.38,z+.14) for x,k in outer]],color,cap=False)
        if kind=='stalk':leaf('Bent_hood_tip',(0,.13,z+.38),(0,.53,z+.17),.16,'mauve',.09)
        else:
            for s,L in [(-1,'L'),(1,'R')]:
                n='Antenna_'+L;bone(n,(s*.13,.02,z+.36),(s*.34,.02,z+.69),'Head');group(n,'Character')
                tube('Insect_antenna',[(s*.13,.02,z+.36),(s*.20,.015,z+.56),(s*.30,-.02,z+.68)],[.034,.025,.014],'leather',7)
                leaf('Lime_antenna_tip',(s*.26,-.02,z+.64),(s*.35,-.03,z+.76),.045,'leafLime',.025)
    group('Head','Character')
    for s in [-1,1]:
        if kind in ['stalk','medic']:
            eyez=z+.28 if kind=='stalk' else z+.015
            torus('Goggle_rim',(s*.13,-.29,eyez),.104,.035,'edge',(pi/2,0,0),16)
            uv('Goggle_lens',(s*.13,-.315,eyez),(.086,.045,.09),'amber',14,8)
            uv('Lens_pupil',(s*.13,-.355,eyez),(.025,.013,.067),'black',12,6)
        if kind!='medic':
            uv('Glowing_eye',(s*.113,-.281,z-.018),(.064,.032,.087) if kind in ['stalk','hive'] else (.068,.032,.066),'amber',16,8)
    if kind=='hive':medallion((-.17,-.28,z+.20),.086,m='wrapLight')
    group('Body','Character')
    scarf='mauve' if kind=='stalk' else 'leafDark' if kind=='hive' else 'wrap'
    for i in range(2):torus('Layered_scarf',(0,-.01,1.25*h+i*.06),.28*w,.060,scarf,(0,0,0),16)
    prism('Folded_scarf_front',[(-.32*w,1.32*h),(-.10,1.28*h),(.27*w,1.33*h),(.31*w,1.26*h),(0,1.15*h),(-.27*w,1.24*h)],'Y',-.32,-.22,scarf,.013)
    if kind=='demo':
        # draped teal poncho with gold hem squares and side orange knot
        ringmesh('Poncho',[elliptical(1.28*h,.28*w,.22),elliptical(1.10*h,.44*w,.29),elliptical(.92*h,.52*w,.32),elliptical(.85*h,.43*w,.32)],'teal')
        for i in range(14):
            a=i*2*pi/14;box('Poncho_gold_trim',(.45*w*cos(a),.32*sin(a),.87*h),(.085,.06,.10),'wrapLight',.008,rot=(0,0,a-pi/2))
        medallion((.20,-.31,1.00*h),.095,m='wrapLight')
        for j in range(2):leaf('Orange_scarf_bow',(-.30,-.01,1.30*h),(-.54,.02,1.37*h-j*.17),.10,'orangeD',.045)
    elif kind=='scrap':
        box('Apron_plate',(0,-.31,.76*h),(.39,.075,.36),'wrap',.026)
        box('Stitched_patch',(.05,-.36,.74*h),(.15,.021,.12),'rustp',.009,rot=(0,.15,0))
        seg('Wrench_handle',(-.23,-.33,.67*h),(-.23,-.33,.94*h),.033,.033,'metalLight',8)
        torus('Wrench_end',(-.23,-.34,.94*h),.059,.021,'metalLight')
        torus('Wrench_end',(-.23,-.34,.67*h),.05,.021,'metalLight')
    elif kind=='hive':
        for s,L in [(-1,'L'),(1,'R')]:
            bone('Wing_'+L,(s*.10,.19,1.18),(s*.53,.35,.52),'Body');group('Wing_'+L,'Character')
            leaf('Long_insect_wing',(s*.11,.25,1.20),(s*.47,.39,.45),.23,'wingCream',.025)
            tube('Golden_wing_vein',[(s*.11,.26,1.18),(s*.29,.37,.87),(s*.47,.40,.45)],[.014,.012,.007],'leafLime',6)
        group('Body','Character')
        for j in range(6):
            a=j*pi/3;leaf('Leaf_collar',(.11*cos(a),.10*sin(a),1.29),(.37*cos(a),.30*sin(a),1.10),.12,'leafLime',.025)
    elif kind=='medic':
        prism('Face_mask',[(-.32,1.53),(-.24,1.42),(0,1.33),(.24,1.42),(.32,1.53),(0,1.56)],'Y',-.36,-.22,'apron',.018)
        box('Medic_pouch',(-.15,-.31,.74),(.22,.10,.20),'apron',.023)
        box('Red_cross',(-.15,-.37,.74),(.06,.018,.16),'coral',.004);box('Red_cross',(-.15,-.380,.74),(.16,.018,.06),'coral',.004)
        for s in [-1,1]:
            seg('Purple_back_vial',(s*.30,.27,.87),(s*.30,.27,1.19),.115,.115,'purpleGlow',12)
            for z0 in [.86,1.2]:seg('Vial_cap',(s*.30,.27,z0-.04),(s*.30,.27,z0+.04),.145,.145,'edge',12)
    if kind!='demo':
        box('Backpack',(0,.30,1.01*h),(.44*w,.28,.40),'leatherDark',.04)
        for s in [-1,1]:box('Backpack_strap',(s*.13,.46,1.0*h),(.065,.04,.35),'wrap',.009)
        if kind in ['scrap','stalk']:seg('Bedroll',(-.27,.31,1.28*h),(.27,.31,1.28*h),.115,.115,'leather',12)
    if kind in ['hive','stalk']:
        seg('Green_lantern',(-.30,-.28,.53),(-.30,-.28,.72),.085,.085,'greenGlow',12)
        for z0 in [.52,.73]:seg('Lantern_cap',(-.30,-.28,z0-.035),(-.30,-.28,z0+.035),.105,.105,'edge',10)
    socket('Socket_Weapon_R',(.66*w,-.075,.77*h));socket('Socket_Backpack',(0,.45,1.0*h));socket('Socket_Head',(0,0,z+.35))
for n,k in [('Scrapper','scrap'),('Stalker','stalk'),('Demolitionist','demo'),('Hivekeeper','hive'),('Alchemist','medic')]:variant(n,k)
for nm in ['Scavenger','Scrapper','Stalker','Hivekeeper','Demolitionist','Alchemist']:
 select_asset(nm,'Body','Character')
 wide=nm in ('Scrapper','Demolitionist')
 w=1.16 if wide else .9 if nm in ('Stalker','Hivekeeper') else 1
 h=.94 if wide else 1
 z=1.54*h
 for s,L in [(-1,'L'),(1,'R')]:
  group('Foot_'+L,'Character')
  x=s*.20*w
  if nm!='Scavenger':
   box('Boot welt',(x,-.06,.104),(.296*w,.405,.037),'leatherLight',.014)
   for i in [-1,1]:box('Boot stitch',(x+.055*i,-.254,.147),(.052,.015,.013),'wrap',.003)
  group('Body','Character')
  if nm in ['Scrapper','Stalker','Alchemist']:
   box('Pack latch',(s*.13,.47,.97*h),(.109,.041,.09),'brass',.011)
   box('Inset',(s*.13,.494,.97*h),(.06,.018,.05),'leatherDark',.006)
  if nm in ['Scrapper','Stalker']:
   torus('Bedroll binding',(s*.16,.31,1.28*h),.114,.022,'leatherDark',(0,pi/2,0),12)
   tube('Roll seam',[(s*.275,.31+(.09-i*.0038)*cos(i*.54),1.28*h+(.09-i*.0038)*sin(i*.54)) for i in range(21)],[.01]*21,'wrap',5)
  group('Head','Character')
  if nm=='Scavenger':
   for j in range(3):
    tube('Trailing hood fold',[(s*.22,.05,1.79-.09*j),(s*.24,.34,1.83-.11*j),(s*.17,.65-.054*j,1.74-.14*j)],[.13,.14,.006],'teal' if j!=1 else 'tealDark',6,.66)
  if nm=='Scrapper':
   for j in range(2):
    tube('Crab lappet',[(s*.29,.12,z+.24-j*.1),(s*.437,.035,z+.17-j*.12),(s*.55,.009,z+.033-j*.15)],[.155,.145,.009],'redDark' if j else 'red',7,.73)
   group('Body','Character')
   for j in range(5):box('Apron stitch',(s*.164,-.353,.60+j*.057),(.03,.015,.012),'leather',.003)
  if nm=='Alchemist':
   for j in range(3):leaf('Loose hair',(s*.23,-.03+j*.08,z+.16),(s*.38,.10+j*.084,z-.07+j*.04),.085,'paleBlue',.054)
   group('Body','Character')
   for j in range(3):box('Vial tick',(s*.407,.27, .96+.057*j),(.02,.07,.017),'wrapLight',.004)
  if nm=='Hivekeeper':
   group('Wing_'+L,'Character')
   for j in range(3):
    a=Vector((s*.11,.25,1.20));b=Vector((s*.47,.39,.45))
    seg('Wing rib',a.lerp(b,.25+j*.16),a.lerp(b,.38+j*.16)+Vector((.12*s,-.056,0)),.014,.005,'leafDark',5)
  if nm=='Stalker':
   ico('Lens glint',(s*.13+.033,-.359,z+.314),(.018,.012,.02),'white',1)
   group('Body','Character')
   prism('Cowl tail',[(.13*s,1.28),(.33*s,1.32),(.49*s,1.11),(.37*s,1.14),(.32*s,1.02)],'Y',-.20,.08,'mauve',.017)
  if nm=='Demolitionist':
   for i in range(4):
    a=i*.38;ico('Brim pin',(s*.474*sin(a),-.336*cos(a),z+.061),(.024,.022,.023),'brass',1)
   group('Body','Character')
   tube('Cape piping',[(s*.54*sin(a*.25),-.32*cos(a*.25),.875) for a in range(13)],[.018]*13,'gold',6)
 group('Body','Character')
 if nm=='Demolitionist':
  tube('Sling',[(-.36,-.22,1.22),(-.21,-.31,1.08),(.03,-.33,.94),(.31,-.27,.785)],[.039]*4,'leather',6)
 if nm=='Stalker':
  cog(.12,-.33,1.22,.082)
 if nm=='Hivekeeper':
  for j in range(4):
   x=(j-1.5)*.117
   prism('Leaf skirt',[(x-.082,.74),(x+.083,.74),(x+.064,.55),(x,.44+.06*(j%2)),(x-.061,.56)],'Y',-.267,-.221,'leafLime' if j%2 else 'leafDark',.009)
# Enemy reference sheets. All moving anatomy is split by module and assigned to named bones.
def front_eye(name,p,r,parent='Body',mod='Eyes',rim=True):
    x,y,z=p;bone(name,p,(x,y-.15,z),parent);group(name,mod)
    if rim:uv('Eye_rim',(x,y+.035,z),(r*1.14,r*.50,r*1.14),'cast',16,8)
    uv('Golden_eye',(x,y-.025,z),(r,r*.50,r),'amber',18,10)
    uv('Slit_pupil',(x+r*.08,y-.025-r*.51,z),(r*.22,r*.12,r*.70),'black',12,8)
    ico('Eye_glint',(x-r*.27,y-.025-r*.56,z+r*.35),(r*.14,r*.065,r*.17),'white',1)
def glow_pair(x=.16,y=-.36,z=.58,r=.075):
    for s in [-1,1]:uv('Glow_eye',(s*x,y,z),(r,r*.4,r*1.2),'amber',14,8)
def limb(name,a,b,c,parent='Body',matname='leather',low='edge',r=.11,mod='Legs'):
    bone('LegUpper_'+name,a,b,parent);group('LegUpper_'+name,mod)
    ico('Hip',a,(r,r,r),matname,1);seg('Upper_limb',a,b,r,r*.79,matname,8)
    bone('LegLower_'+name,b,c,'LegUpper_'+name);group('LegLower_'+name,mod)
    ico('Knee',b,(r*.86,r*.86,r*.86),low,1);seg('Lower_limb',b,c,r*.83,r*.44,low,8)
def enemy_sockets(z=.65):socket('Socket_Weakpoint',(0,-.32,z));socket('Socket_Drop',(0,0,z))
def creature(name,kind):
    start(name,'Enemy');D['Body']=('Root',(0,0,.51),(0,0,.85));group('Body','Body')
    if kind=='frog':
        # Approved continuous faceted mouth/body design rebuilt in game-scale coordinates.
        k=.63
        def V(x,y,z):return (x*k,y*k,z*k)
        rings=[(-.30,.19,.12,.95),(-.56,.62,.27,.94),(-.79,.79,.38,.96),(-.88,.84,.40,.96),(-.87,.90,.48,.96),(-.67,1.02,.68,.91),(-.29,1.13,.77,.88),(.27,1.09,.75,.86),(.68,.85,.58,.82),(.94,.44,.34,.77),(1.02,.07,.07,.75)]
        verts=[V(w*cos(j*pi/8),y,z+h*sin(j*pi/8)) for y,w,h,z in rings for j in range(16)]
        faces=[tuple(range(15,-1,-1))];indices=[0]
        for i in range(len(rings)-1):
            for j in range(16):
                q=(j+1)%16;faces.append((i*16+j,i*16+q,(i+1)*16+q,(i+1)*16+j))
                angle=(j+.5)*pi/8
                indices.append(0 if i==0 else 1 if i==1 else (2 if sin(angle)<.14 else 3) if i<4 else (2 if sin(angle)<-.28 else 3))
        faces.append(tuple((len(rings)-1)*16+j for j in range(16)));indices.append(3)
        mesh('Continuous_frog_body_mouth',verts,faces,['mouth','gum','frogBelly','limeFrog'],indices)
        for side,L in [(-1,'L'),(1,'R')]:
            a=V(side*.66,.23,.55);b=V(side*1.04,-.04,.36);c=V(side*1.04,-.32,.16)
            bone('LegUpper_'+L+'0',a,b,'Body');group('LegUpper_'+L+'0','Legs')
            ico('Haunch',V(side*.90,.25,.58),V(.46,.61,.54),'limeFrog',2,rot=(0,side*.18,side*.13))
            ico('Folded_thigh',b,V(.42,.43,.31),'limeFrog',2)
            bone('LegLower_'+L+'0',b,c,'LegUpper_'+L+'0');group('LegLower_'+L+'0','Legs')
            ico('Hind_foot',c,V(.38,.47,.16),'oliveFrog',2)
            for j in range(3):ico('Hind_toe',V(side*(.83+j*.20),-.64+j*.055,.105),V(.115,.23,.105),'frogBelly',2)
            a=V(side*.68,-.58,.48);b=V(side*.68,-.65,.32);c=V(side*.71,-.92,.17)
            bone('LegUpper_'+L+'1',a,b,'Body');group('LegUpper_'+L+'1','Legs')
            ico('Forelimb',V(side*.68,-.65,.39),V(.22,.37,.31),'limeFrog',2)
            bone('LegLower_'+L+'1',b,c,'LegUpper_'+L+'1');group('LegLower_'+L+'1','Legs')
            ico('Forefoot',c,V(.25,.23,.15),'limeFrog',2)
            for j in range(3):ico('Fore_toe',V(side*(.55+j*.16),-1.10+.035*j,.09),V(.092,.145,.09),'frogBelly',2)
            group('Body','Body');ico('Eye_mound',V(side*.63,-.44,1.53),V(.38,.39,.39),'oliveFrog',2)
            front_eye('Eye_'+L,V(side*.64,-.70,1.60),.185,rim=False)
            group('Body','Body');ico('Nostril',V(side*.19,-.805,1.34),V(.065,.025,.048),'oliveFrog',1)
        for x,y,z,sx,sy,r in [(-.42,.37,1.51,.19,.17,-.18),(.37,.42,1.53,.20,.16,.20),(0,.64,1.34,.20,.17,0),(-.78,.11,1.40,.14,.12,-.33),(.76,.11,1.41,.15,.13,.33),(0,-.09,1.65,.15,.11,0)]:
            ico('Olive_back_mark',V(x,y,z),V(sx,sy,.035),'oliveFrog',1,rot=(0,r,0))
        bone('Tongue',V(0,-.43,.78),V(0,-1.30,.33),'Body');group('Tongue','Tongue')
        pts=[V(0,-.43,.78),V(0,-.67,.75),V(0,-.94,.69),V(.025,-1.15,.59),V(.055,-1.29,.43),V(.06,-1.30,.33),V(.06,-1.27,.28)]
        t=tube('Frog_tongue',pts,[k*x for x in [.26,.27,.26,.22,.18,.13,.05]],'tongue',12,.48);t['retract_anchor']=pts[0];t['extended_scale']=6.25
    elif kind=='bomb':
        uv('Round_rust_bomb',(0,0,.62),(.51,.48,.52),'cast',20,10)
        ico('Recessed_face',(0,-.42,.66),(.32,.08,.23),'deep',2);glow_pair(.114,-.49,.68,.069)
        ringmesh('Brass_belt',[elliptical(.49,.525,.505),elliptical(.64,.525,.505)],'rustp')
        for i in range(12):
            a=i*pi/6;ico('Belt_rivet',(.528*cos(a),.508*sin(a),.57),(.037,.037,.037),'brass',1)
        medallion((0,-.522,.53),.14,m='brass')
        for s,L in [(-1,'L'),(1,'R')]:
            a=(s*.22,0,.22);b=(s*.27,-.015,.13);c=(s*.30,-.10,.055)
            limb(L+'0',a,b,c,matname='cast',low='leather',r=.10);box('Copper_boot',(s*.30,-.08,.10),(.26,.32,.18),'rustp',.035)
        bone('Fuse',(0,0,1.09),(0,0,1.34),'Body');group('Fuse','Fuse')
        seg('Fuse_socket',(0,0,1.07),(0,0,1.18),.17,.17,'edge',12)
        tube('Bent_rope_fuse',[(0,0,1.18),(0,0,1.28),(.08,0,1.39),(.17,0,1.43)],[.055,.052,.045,.035],'wrap',8)
        bone('Spark',(.17,0,1.43),(.27,0,1.51),'Fuse');group('Spark','Spark')
        for j in range(7):
            a=j*2*pi/7;seg('Spark_ray',(.17,0,1.43),(.17+.16*cos(a),0,1.43+.16*sin(a)),.05,.006,'orangeGlow',5)
        ico('Hot_spark',(.17,0,1.43),(.09,.07,.095),'yellowGlow',2)
    elif kind=='fungus':
        ico('Mushroom_body',(0,0,.41),(.45,.37,.31),'tealDark',2)
        ico('Shadowed_face',(0,-.34,.53),(.27,.075,.16),'deep',2);glow_pair(.105,-.40,.53,.057)
        bone('Cap',(0,0,.68),(0,0,1.05),'Body');group('Cap','Cap');cap('Spotted_teal_cap',0,0,.76,.69,.38)
        seg('Cap_cream_brim',(0,0,.68),(0,0,.78),.52,.62,'stem',16)
        group('Body','Leaves')
        for j in range(9):a=j*2*pi/9;leaf('Teal_leaf_collar',(.26*cos(a),.27*sin(a),.67),(.49*cos(a),.43*sin(a),.33),.13,'turqLight' if j%2 else 'teal',.065)
        bone('Cells',(0,0,.53),(0,0,.8),'Body');group('Cells','Cells')
        for s in [-1,1]:
            for y in [-.04,.23]:ico('Yellow_spore_sac',(s*.52,y,.53),(.17,.18,.19),'greenCenter',2)
        for s,L in [(-1,'L'),(1,'R')]:
            for j,y in enumerate([-.21,.22]):
                h=(s*.21,y,.36);k=(s*.32,y,.20);f=(s*.39,y-.05,.06)
                limb(L+str(j),h,k,f,matname='stem',low='leather',r=.115);box('Root_foot',f,(.17,.20,.10),'leather',.02)
    elif kind=='worm':
        # upward bent segmented drill worm from reference, ringed cream belly.
        points=[(0,.27,.15),(0,.32,.41),(0,.22,.69),(0,.04,.94),(0,-.24,1.15)]
        for j,p in enumerate(points):
            n='WormSegment_'+str(j);bone(n,p,(0,p[1]-.12,p[2]+.16),'Body' if j==0 else 'WormSegment_'+str(j-1));group(n,'Segments')
            r=.41-.025*j;ico('Orange_worm_segment',p,(r,r*.89,r*.73),'orangeD' if j%2 else 'sandyL',2)
            ico('Cream_belly',(0,p[1]-.23,p[2]-.09),(r*.83,r*.54,r*.52),'frogBelly',2)
            for s in [-1,1]:ico('Worm_shell_stud',(s*.29,p[1]+.06,p[2]+.17),(.11,.10,.10),'rustp',1)
        head=(0,-.34,1.17);bone('Head',head,(0,-.65,1.17),'WormSegment_4');group('Head','Head')
        ico('Circular_rust_head',head,(.40,.32,.39),'cast',2);torus('Drill_mount',(0,-.58,1.16),.29,.068,'edge')
        for j in range(8):
            a=j*pi/4;seg('Ivory_drill_tooth',(.29*cos(a),-.58,1.16+.29*sin(a)),(.21*cos(a),-.73,1.16+.21*sin(a)),.072,.009,'tooth2',6)
        for s,L in [(-1,'L'),(1,'R')]:front_eye('Eye_'+L,(s*.25,-.53,1.37),.14,'Head')
        bone('Drill',(0,-.62,1.16),(0,-1.24,1.16),'Head');group('Drill','Drill')
        for j in range(4):seg('Conical_drill_stage',(0,-.60-j*.15,1.16),(0,-.79-j*.15,1.16),.25-j*.055,.18-j*.051,'orangeFish',10)
    elif kind=='cactus':
        ico('Ridged_cactus',(0,0,.68),(.48,.44,.60),'leafDark',2)
        for j in range(8):a=j*pi/4;ico('Vertical_cactus_rib',(.27*cos(a),.27*sin(a),.68),(.20,.20,.53),'leafLime' if j%2 else 'limeFrog',2)
        ico('Wide_mouth',(0,-.43,.57),(.28,.11,.26),'deep',2);front_eye('Eye',(0,-.48,.93),.16)
        group('Body','Body')
        for s in [-1,1]:
            for x,z in [(s*.28,.83),(s*.31,.47),(s*.15,1.10)]:seg('Cream_thorn',(x,-.33,z),(x*1.18,-.44,z+.055),.064,.006,'tooth2',5)
            seg('Upper_fang',(s*.16,-.51,.71),(s*.15,-.52,.58),.054,.005,'tooth2',5)
        bone('Tongue',(0,-.47,.52),(0,-.76,.39),'Body');group('Tongue','Tongue')
        t=tube('Cactus_tongue',[(0,-.47,.52),(0,-.65,.48),(0,-.79,.35)],[.12,.115,.065],'tongue',10,.8);t['retract_anchor']=(0,-.47,.52);t['extended_scale']=6.25
        for s,L in [(-1,'L'),(1,'R')]:
            a=(s*.39,0,.70);b=(s*.59,0,.67);bone('UpperArm_'+L,a,b,'Body');group('UpperArm_'+L,'Arms')
            ico('Round_cactus_arm',b,(.22,.22,.23),'leafLime',2)
            for j in range(3):a0=j*2*pi/3;seg('Arm_thorn',(s*.65,-.13+.08*cos(a0),.67+.12*sin(a0)),(s*.78,-.13+.08*cos(a0),.67+.12*sin(a0)),.053,.004,'tooth2',5)
            limb(L+'0',(s*.24,0,.25),(s*.29,-.04,.15),(s*.35,-.10,.075),matname='leafDark',low='leather',r=.10)
            box('Cactus_boot',(s*.35,-.12,.10),(.27,.32,.20),'stem',.045,rot=(0,s*.14,0))
        bone('Flower',(0,0,1.18),(0,0,1.45),'Body');group('Flower','Flower')
        for j in range(8):a=j*pi/4;leaf('Pink_flower_petal',(0,0,1.24),(.35*cos(a),.35*sin(a),1.42),.125,'petalPink',.06)
        ico('Golden_flower_center',(0,0,1.36),(.15,.15,.12),'goldBright',2)
        for j in range(6):a=j*pi/3;seg('Flower_stamen',(.09*cos(a),.09*sin(a),1.38),(.14*cos(a),.14*sin(a),1.53),.025,.018,'goldBright',6)
    elif kind=='jelly':
        # violet bell, scalloped beige rim, six dangling electrical tendrils.
        bone('Bell',(0,0,1.02),(0,0,1.42),'Body');group('Bell','Bell')
        rings=[]
        for z,r in [(1.0,.60),(1.15,.59),(1.42,.47),(1.58,.26),(1.63,.045)]:
            rings.append([(r*cos(i*pi/10),r*sin(i*pi/10),z+(.035*cos(i*pi/5) if z<1.1 else 0)) for i in range(20)])
        ringmesh('Faceted_violet_bell',rings,'violetLight')
        pts=[(.60*cos(i*pi/10),.60*sin(i*pi/10),1.02+.035*cos(i*pi/5)) for i in range(21)]
        tube('Scalloped_cream_rim',pts,[.074]*len(pts),'apron',8)
        front_eye('Eye',(0,-.46,1.37),.20,'Bell')
        for j in range(6):
            a=j*pi/3;x=.32*cos(a);y=.32*sin(a);n='Tentacle_'+str(j)
            bone(n,(x,y,1.04),(x,y,.33),'Bell');group(n,'Tentacles')
            pts=[(x,y,1.04),(x+.07,y,.90),(x-.10,y+.05,.69),(x+.13,y,.47),(x+.06,y,.25),(x-.04,y,.20)]
            tube('Meandering_violet_tentacle',pts,[.08,.085,.07,.06,.05,.016],'violet' if j%2 else 'violetLight',10)
            tube('Luminous_bolt',[(x-.035,y-.07,.91),(x-.10,y-.07,.73),(x+.07,y-.06,.58),(x+.09,y-.05,.42)],[.010]*4,'purpleGlow',5)
    elif kind=='beetle':
        ico('Glowing_acid_abdomen',(0,.22,.55),(.39,.59,.39),'greenGlow',3)
        for j,y in enumerate([-.08,.20,.47]):
            ico('Red_shell_segment',(0,y,.76),(.47,.32,.20),'coral' if j%2 else 'coralLight',2)
            for s in [-1,1]:leaf('Armoured_flank',(s*.17,y,.76),(s*.43,y+.10,.52),.17,'coral',.06)
        torus('Abdomen_steel_ring',(0,.21,.56),.36,.06,'cast',(pi/2,0,0),16)
        bone('Head',(0,-.36,.49),(0,-.73,.51),'Body');group('Head','Head')
        ico('Rust_head',(0,-.40,.50),(.35,.34,.29),'cast',2)
        ico('Mouth_void',(0,-.66,.47),(.23,.075,.17),'deep',2)
        for up in [True,False]:
            n='JawUpper' if up else 'JawLower';bone(n,(0,-.52,.55 if up else .37),(0,-.88,.63 if up else .29),'Head');group(n,'Jaw')
            tube('Red_mandible',[(-.24,-.58,.58 if up else .36),(0,-.80,.65 if up else .29),(.24,-.58,.58 if up else .36)],[.075,.088,.075],'coral',9)
            for s in [-1,1]:seg('Mandible_fang',(s*.12,-.78,.60 if up else .34),(s*.10,-.82,.48 if up else .45),.048,.006,'tooth2',5)
        for s,L in [(-1,'L'),(1,'R')]:
            front_eye('Eye_'+L,(s*.23,-.59,.66),.12,'Head')
            n='Antenna_'+L;bone(n,(s*.18,-.42,.72),(s*.35,-.46,1.06),'Head');group(n,'Antennae')
            tube('Feeler',[(s*.18,-.42,.72),(s*.22,-.46,.90),(s*.32,-.46,1.04),(s*.45,-.43,1.08)],[.038,.030,.023,.012],'rustp',8)
            for j,y in enumerate([-.15,.19,.46]):limb(L+str(j),(s*.30,y,.46),(s*.52,y+.02,.32),(s*.74,y-.11,.05),matname='cast',low='edge',r=.075)
        socket('Socket_Muzzle',(0,-.87,.46))
    elif kind=='bird':
        ico('Bird_body',(0,.11,.95),(.33,.43,.34),'leather',2)
        for s,L in [(-1,'L'),(1,'R')]:
            bone('Wing_'+L,(s*.20,.09,1.06),(s*.36,.52,.76),'Body');group('Wing_'+L,'Wings')
            for j in range(5):leaf('Layered_feather',(s*.25,.06+j*.055,1.07-j*.04),(s*(.46+j*.02),.58+j*.06,.84-j*.07),.13,'apron' if j<3 else 'coral',.045)
            limb(L+'0',(s*.15,.06,.77),(s*.20,-.08,.41),(s*.24,-.04,.08),matname='leatherDark',low='wrap',r=.069)
            group('LegLower_'+L+'0','Legs')
            for j in range(3):tube('Clawed_toe',[(s*.24+(j-1)*.07,-.04,.11),(s*.24+(j-1)*.08,-.24,.08),(s*.24+(j-1)*.09,-.30,.04)],[.043,.044,.008],'tooth2',7)
        bone('Neck',(0,-.12,1.10),(0,-.27,1.59),'Body');group('Neck','Neck')
        for j in range(4):seg('Neck_band',(0,-.11-j*.05,1.10+j*.12),(0,-.16-j*.05,1.23+j*.12),.10,.094,'stem',8)
        bone('Head',(0,-.30,1.58),(0,-.56,1.64),'Neck');group('Head','Head')
        ico('Razorbird_head',(0,-.33,1.66),(.235,.235,.22),'cast',2)
        tube('Hooked_beak',[(0,-.45,1.72),(0,-.69,1.71),(0,-.79,1.60),(0,-.78,1.46)],[.16,.14,.095,.009],'edge',8,.85)
        bone('JawLower',(0,-.43,1.56),(0,-.68,1.40),'Head');group('JawLower','Jaw');tube('Lower_beak',[(0,-.43,1.51),(0,-.61,1.38),(0,-.73,1.43)],[.10,.065,.01],'stem',8)
        for s,L in [(-1,'L'),(1,'R')]:front_eye('Eye_'+L,(s*.15,-.52,1.70),.111,'Head')
        group('Head','Head')
        for j in range(5):leaf('Red_crest',(0,-.17,1.75-j*.025),(0,.23+j*.065,1.92-j*.09),.085,'coral' if j%2 else 'coralLight',.04)
        group('Body','Gear');box('Bird_pack',(0,.28,1.16),(.38,.30,.23),'leather',.045);strap('Pack_strap',(-.23,-.12,1.12),(.23,.12,.84),.065,'leatherDark')
        leaf('Teal_bandana',(0,-.22,1.22),(0,-.43,.85),.21,'teal',.04);medallion((0,-.44,1.02),.08,m='wrapLight')
    elif kind=='mimic':
        box('Stone_lower_body',(0,0,.46),(.85,.65,.56),'sandyD',.10)
        ico('Deep_eye_gap',(0,-.33,.81),(.40,.08,.19),'deep',2);glow_pair(.15,-.42,.83,.078)
        for j,x in enumerate([-.30,0,.30]):box('Lower_stone_course',(x,-.35,.49),(.28,.12,.28),'sandyL' if j%2 else 'sandy',.042)
        bone('Lid',(0,.09,.80),(0,0,1.20),'Body');group('Lid','Lid')
        ico('Chest_stone_helmet',(0,.02,1.02),(.58,.42,.33),'sandy',2)
        for j,x in enumerate([-.38,0,.38]):box('Helmet_front_block',(x,-.33,1.03),(.35,.20,.26),'sandyL',.05,rot=(0,(j-1)*.19,0))
        medallion((0,-.38,1.20),.12,m='wrapLight');tube('Iron_handle',[(-.16,0,1.29),(-.14,0,1.44),(.14,0,1.44),(.16,0,1.29)],[.035]*4,'cast',8)
        group('Body','Body');box('Key_plate',(0,-.39,.45),(.26,.08,.28),'sandyL',.025);box('Lock_inset',(0,-.44,.46),(.13,.02,.13),'sandyD',.012)
        for s,L in [(-1,'L'),(1,'R')]:
            a=(s*.45,0,.73);b=(s*.64,-.03,.51);d=(s*.72,-.17,.35)
            bone('UpperArm_'+L,a,b,'Body');group('UpperArm_'+L,'Arms');ico('Stone_arm',b,(.22,.23,.26),'sandy',1)
            bone('Forearm_'+L,b,d,'UpperArm_'+L);group('Forearm_'+L,'Arms');ico('Big_stone_fist',d,(.27,.26,.23),'sandyL',1)
            for j in range(3):box('Fist_stone_knuckle',(s*.72+(j-1)*.11,-.36,.35),(.11,.10,.15),'sandy',.02)
            limb(L+'0',(s*.25,0,.27),(s*.29,0,.14),(s*.29,-.10,.06),matname='sandyD',low='sandyL',r=.14);box('Stone_boot',(s*.30,-.07,.10),(.36,.35,.20),'sandyL',.05)
    elif kind=='puffer':
        ico('Round_orange_body',(0,0,.76),(.52,.49,.55),'orangeFish',3)
        ico('Golden_belly',(0,-.13,.53),(.45,.38,.35),'fishLight',2)
        for s in [-1,1]:
            for x,z in [(s*.22,.95),(s*.30,.49)]:uv('Orange_bomb_sac',(x,-.41,z),(.125,.075,.13),'yellowGlow',16,8)
        front_eye('Eye',(0,-.47,1.09),.17)
        bone('Muzzle',(0,-.41,.84),(0,-.69,.84),'Body');group('Muzzle','Muzzle')
        torus('Pink_puffer_mouth',(0,-.51,.82),.19,.065,'pinkMuzzle',(pi/2,0,0),18)
        ico('Dark_mouth',(0,-.535,.82),(.145,.055,.145),'deep',2)
        group('Body','Body')
        for j in range(12):
            a=j*pi/6;v=Vector((cos(a),-.35,sin(a))).normalized();p=Vector((0,0,.76))+v*.46;seg('Ivory_puffer_spike',p,p+v*.17,.085,.006,'tooth2',6)
        bone('Tail',(0,.43,.77),(0,.83,.77),'Body');group('Tail','Tail')
        leaf('Orange_tail_fin',(0,.45,.77),(0,.87,.80),.24,'orangeD',.04)
        for s,L in [(-1,'L'),(1,'R')]:
            limb(L+'0',(s*.20,0,.27),(s*.29,0,.17),(s*.36,-.09,.07),matname='orangeD',low='orangeFish',r=.10)
            for j in range(3):leaf('Fan_foot',(s*.27,0,.16),(s*(.23+j*.11),-.30,.05),.09,'fishLight',.035)
    elif kind=='snail':
        ico('Cream_slug',(0,-.01,.22),(.40,.78,.23),'apron',3);ico('Rising_slug_neck',(0,-.48,.49),(.29,.31,.43),'stem',2)
        ico('Snail_shell',(0,.21,.78),(.53,.57,.60),'coralDark',3)
        for s in [-1,1]:
            pts=[];rs=[]
            for j in range(30):
                a=j/29*2*pi*1.5;r=.46*(1-j/32);pts.append((s*.48,.18+r*cos(a),.78+r*sin(a)));rs.append(.075 if j<15 else .053)
            tube('Raised_shell_spiral',pts,rs,'sandyL',8)
            for j in range(5):
                a=j*pi/4;ico('Stone_shell_plate',(s*.42,.20+.39*cos(a),.78+.42*sin(a)),(.13,.19,.16),'sandy',1)
            # side shield in front of shell, rim bolts and golden cog detail
            ob=box('Brass_side_shield',(s*.47,-.15,.57),(.12,.45,.55),'edge',.055)
            for y0 in [-.31,.01]:
                for z in [.38,.75]:bolt('Shield_rivet',(s*.54,y0,z),'brass','X',.03)
            n='EyeStalk_'+('L' if s<0 else 'R');bone(n,(s*.15,-.46,.67),(s*.23,-.53,1.15),'Body');group(n,'EyeStalks')
            tube('Long_eye_stalk',[(s*.15,-.46,.67),(s*.17,-.49,.92),(s*.24,-.54,1.16)],[.068,.055,.045],'stem',8)
            front_eye('Eye_'+str(s),(s*.24,-.58,1.16),.125,n)
        group('Body','Body');ico('Snail_mouth',(0,-.71,.48),(.18,.072,.10),'deep',2)
        bone('Tongue',(0,-.70,.47),(0,-.90,.35),'Body');group('Tongue','Tongue')
        t=tube('Snail_tongue',[(0,-.70,.47),(0,-.85,.43),(0,-.89,.37)],[.07,.075,.04],'tongue',10,.7);t['retract_anchor']=(0,-.70,.47);t['extended_scale']=6.25
    enemy_sockets()
for n,k in [('Frog_Enemy','frog'),('Walking_Bomb','bomb'),('Mushroom_Crawler','fungus'),('Sandworm','worm'),('Cactus_Hopper','cactus'),('Shock_Jellyfish','jelly'),('Acid_Beetle','beetle'),('Razorbird','bird'),('Stone_Mimic','mimic'),('Pufferbeast','puffer'),('Armoured_Snail','snail')]:creature(n,k)
select_asset('Armoured_Crab','Body','Carapace')
for s in (-1,1):
 prism('Temple armour',[(s*.28,.84),(s*.47,1.005),(s*.77,.87),(s*.8,.72),(s*.57,.76),(s*.48,.69)],'Y',-.41,-.09,'red',.033)
 for j in range(3):ico('Sand stud',(s*(.41+j*.10),-.42,.852-j*.026),(.035,.025,.038),'stone',1)
prism('Crest',[(0,1.102),(.29,.98),(.214,.876),(0,.80),(-.214,.876),(-.29,.98)],'Y',-.563,-.28,'redLight',.023)
medallion((0,-.565,.951),.09,m='wrapLight')
select_asset('Walking_Bomb','Body','Body')
for z in [.49,.634]:torus('Strap piping',(0,0,z),.515,.024,'metalLight',(0,0,0),16)
for s in [-1,1]:
 box('Belt keeper',(.294*s,-.423,.56),(.077,.059,.19),'metal',.013,(0,0,s*.60))
 for j in range(3):ico('Spark droplet',(.17+s*(.13+.044*j),0,1.48+.092*(j%2)),(.027,.027,.039),'orangeGlow',1)['bone']='Spark'
select_asset('Frog_Enemy','Body','Body')
for s in (-1,1):
 for j in range(3):
  ico('Haunch marking',(s*(.572+.064*j),.18-.074*j,.692-.038*j),(.057,.061,.024),'oliveFrog',2,(0,s*.61,0))['bone']='LegUpper_'+('L' if s<0 else 'R')+'0'
 for j in range(3):ico('Cheek spots',(s*(.506+.036*j),-.477+.039*j,.726-.06*j),(.026,.023,.025),'oliveFrog',1)
select_asset('Mushroom_Crawler','Cap','Cap')
for i in range(18):
 a=i*pi/9
 seg('Cap gill',(.24*cos(a),.24*sin(a),.669),(.586*cos(a),.586*sin(a),.73),.031,.019,'wrapLight',6)
select_asset('Sandworm','Drill','Drill')
tube('Helix',[((.264-i*.0038)*cos(i*.31),-.615-i*.009,1.16+(.264-i*.0038)*sin(i*.31)) for i in range(62)],[.032-i*.00038 for i in range(62)],'orangeD',6)
for i in range(5):
 group('WormSegment_'+str(i),'Segments')
 y,z=[(.27,.15),(.32,.41),(.22,.69),(.04,.94),(-.24,1.15)][i]
 for s in [-1,1]:
  ico('Chitin',(s*(.33-.019*i),y+.025,z+.06),(.115,.257,.16),'orangeD',2)
  seg('Burr',(s*(.37-.019*i),y+.11,z+.11),(s*(.45-.019*i),y+.22,z+.225),.081,.006,'rustDark',6)
select_asset('Cactus_Hopper','Flower','Flower')
for j in range(9):
 a=j*pi*2/9
 leaf('Water lily',(0,0,1.21),(.37*cos(a),.37*sin(a),1.37+.048*(j%2)),.124,'petalPink' if j%2 else 'berry',.04)
 ico('Pollen',(.096*cos(a),.096*sin(a),1.425),(.04,.04,.055),'gold',1)
select_asset('Shock_Jellyfish','Bell','Bell')
for j in range(12):
 a=j*pi/6
 tube('Bell ridge',[(r*cos(a),r*sin(a),z) for r,z in [(.09,1.614),(.265,1.57),(.46,1.408),(.555,1.2),(.58,1.07)]],[.017,.043,.061,.065,.044],'mauveL',7)
 ico('Electric node',(.525*cos(a),.525*sin(a),.949),(.052,.052,.082),'purpleGlow',2)
select_asset('Acid_Beetle','Body','Body')
for s in (-1,1):
 for j in range(3):
  y=-.03+.25*j
  ico('Shell flap',(s*.36,y,.74),(.143,.186,.134),'rust' if j%2 else 'red',2,(0,s*.55,.16))
  ico('Bolt',(s*.482,y,.735),(.029,.031,.034),'brass',1)
  ico('Venom sac',(s*.343,y,.545),(.104,.137,.116),'greenGlow',2)
select_asset('Razorbird','Body','Gear')
prism('Scarf bib',[(-.188,1.196),(.192,1.185),(.119,.966),(.028,.854),(-.122,.95)],'Y',-.32,-.17,'teal',.022)
torus('Scarf collar',(0,-.16,1.17),.161,.049,'tealLight',(0,0,0))
for s,L in [(-1,'L'),(1,'R')]:
 group('Wing_'+L,'Wings')
 for j in range(4):
  y=.04+.105*j
  tube('Quill',[(s*.23,y,1.157),(s*.365,y+.14,1.098),(s*.429,y+.28,.989),(s*.485,y+.41,.804)],[.078,.115,.09,.009],'wrapLight' if j%2 else 'stone',6,.7)
 group('Head','Head')
 for j in range(3):tube('Crest feather',[(s*.095,-.25,1.77),(s*.135,-.06,1.861-.062*j),(s*.17,.239,2.025-.15*j)],[.07,.093,.003],'red' if j%2 else 'coral',7)
select_asset('Stone_Mimic','Body','Body')
for s in (-1,1):
 for j in range(3):box('Corner brick',(s*.388,-.297,.325+j*.145),(.168,.182,.128),'sandy' if j%2 else 'sandyL',.022)
tube('Carved spiral',[(-.114,-.466,.365),(-.114,-.466,.572),(.105,-.466,.572),(.105,-.466,.40),(-.031,-.466,.40),(-.031,-.466,.494),(.036,-.466,.494)],[.027]*7,'sandyD',4)
select_asset('Pufferbeast','Body','Body')
for s in (-1,1):
 for j in range(3):
  tube('Fin ray',[(s*.39,.112,.754),(s*.555,.24,.805-.058*j),(s*.67,.335,.935-.159*j)],[.07,.085,.033],'orangeD' if j==1 else 'fishLight',7)
 for j in range(4):
  a=j*pi/2+.47
  ico('Flank blister',(s*.42,.235*cos(a),.73+.235*sin(a)),(.108,.105,.099),'orangeGlow',2)
select_asset('Armoured_Snail','Body','Body')
for o in C.objects:
 if o.name.startswith(('Snail_shell','Raised_shell_spiral','Stone_shell_plate','Brass_side_shield','Shield_rivet')):o['bone']='Body'
for s in [-1,1]:
 for j in range(8):
  a=j*pi/4
  box('Sprocket tooth',(s*.55,-.16+.126*cos(a),.574+.126*sin(a)),(.064,.074,.065),'brass',.009,(a,0,0))
 torus('Shield sprocket',(s*.55,-.16,.574),.096,.036,'brass',(0,pi/2,0),12)
 for j in range(6):ico('Slug foot',(s*.255,-.49+j*.196,.134),(.15,.16,.083),'wrapLight',2)
# Use an actual scaled scavenger, not a simplified puppet proxy, for the dead-gun captive.
boss=next(a for a in assets if a['name']=='Dead_Gun_Boss')
hero=next(a for a in assets if a['name']=='Scavenger')
C=boss['collection'];ROOT=boss['root'];D=boss['bones']
for o in list(C.objects):
    if o.type=='MESH' and o.get('module')=='Captive':bpy.data.objects.remove(o,do_unlink=True)
bpy.context.view_layer.update()
T=Matrix.Translation(Vector((0,0,.66)))@Matrix.Rotation(-pi/2,4,'Z')@Matrix.Scale(.54,4)
for o in hero['collection'].objects:
    if o.type!='MESH':continue
    cp=o.copy();cp.data=o.data.copy();cp.name='Captive_'+o.name;C.objects.link(cp);cp.parent=ROOT
    cp.matrix_world=T@o.matrix_world;cp['bone']='Captive';cp['module']='Captive'
    if o.get('bone','').startswith(('UpperArm','Forearm','Hand')):
        s=-1 if o['bone'].endswith('_L') else 1;pt=Vector((s*.32,0,1.2));cp.matrix_world=T@Matrix.Translation(pt)@Matrix.Rotation(s*.53,4,'Y')@Matrix.Translation(-pt)@o.matrix_world
    bn=o.get('bone','Body')
    if bn.startswith(('UpperArm','Forearm','Hand')):cp['bone']='DanglingArm_'+bn[-1]
    if bn.startswith(('Thigh','Shin','Foot')):cp['bone']='DanglingLeg_'+bn[-1]
bpy.context.view_layer.update()
group('Body','Claws')
for side in [-1,1]:
    # dark articulated hanging tethers from gun underside to the former owner's harness.
    tube('Captive_tether',[(side*.18,0,2.24),(side*.19,0,2.02),(side*.16,0,1.80),(side*.10,0,1.65)],[.045,.042,.034,.028],'cast',8)
    for z in [2.12,1.95,1.79]:ico('Tether_joint',(side*.18,0,z),(.055,.055,.055),'edge',1)
# Standalone mutation models copied from full gun and creature assemblies.
# Their geometry and bones use the attachment pivot as origin, so they align with the host model's socket.
def mutation(name,source,mod,anchor_bone):
    a=next(a for a in assets if a['name']==source)
    orig=[o for o in a['collection'].objects if o.type=='MESH' and o.get('module')==mod]
    anchor=Vector(a['bones'][anchor_bone][1])
    start(name,'Mutation')
    bones=list(a['bones'].items())
    for n,(parent,h,t) in bones:D[n]=(parent,tuple(Vector(h)-anchor),tuple(Vector(t)-anchor))
    D['Root']=(None,(0,0,0),(0,0,.2))
    bpy.context.view_layer.update()
    for o in orig:
        cp=o.copy();cp.data=o.data.copy();cp.name=name+'_'+o.name;C.objects.link(cp);cp.parent=ROOT
        cp.matrix_world=Matrix.Translation(-anchor)@o.matrix_world
        if 'retract_anchor' in cp:cp['retract_anchor']=tuple(Vector(cp['retract_anchor'])-anchor)
    socket('Socket_Attach',(0,0,0))
for n,src,mod,b in [
('Mutation_Tongue','Living_Gun_Stage5','Tongue','Tongue'),('Mutation_Bomb_Sacs','Living_Gun_Stage5','BombSacs','BombSacs'),
('Mutation_Crab_Claw','Living_Gun_Stage5','CrabLegs','CrabUpper_L0'),('Mutation_Carapace','Living_Gun_Stage4','Shell','Shell'),
('Mutation_Eye','Living_Gun_Stage5','Eyes','Eye_L'),('Mutation_Venom_Sacs','Mantis_Carbine','Cells','Cells'),
('Mutation_Shock_Tentacle','Shock_Jellyfish','Tentacles','Tentacle_0'),('Mutation_Spore_Cap','Spore_Thrower','Fungi','Fungi')]:mutation(n,src,mod,b)
# Ruin kits: consistent grid sizes, bevelled irregular stone courses, sand-coloured strata, distinct silhouettes.
def stone(n,p,s,m='sandyL',rot=None):return box(n,p,s,m,min(s)*.13,rot=rot)
def prop(n,kind):
    start(n,'Environment');group('Body','Geometry')
    if kind in ['wall','broken']:
        for j,h in enumerate([3,3,3,3] if kind=='wall' else [3,3,2,1]):
            for k in range(h):
                x=(j-1.5)*.49+(0.04 if k%2 else -.04)
                stone('Eroded_sandstone_block',(x,0,.19+k*.36),(.48,.43,.35),'sandyL' if (j+k)%3 else 'sandy',rot=(0,random.uniform(-.02,.02),random.uniform(-.025,.025)))
                if (j+k)%3==0:box('Chip_shadow',(x-.15,-.225,.25+k*.36),(.075,.021,.055),'sandyD',.007,rot=(0,.2,0))
        for s in [-1,1]:stone('Wall_end_trim',(s*.97,0,.18),(.20,.49,.35),'sandy')
    elif kind=='arch':
        for s in [-1,1]:
            stone('Footing',(s*.92,0,.13),(.65,.65,.26),'sandyD')
            for j in range(4):stone('Column_course',(s*.92,0,.39+j*.35),(.52,.56,.34),'sandyL' if j%2 else 'sandy')
            stone('Column_capital',(s*.92,0,1.67),(.62,.65,.19),'sandyL')
        # actual individually tapered arch voussoirs
        for j in range(9):
            a=j*pi/9;b=(j+1)*pi/9;ri=.68;ro=1.15
            poly=[(ri*cos(a+.015),1.69+ri*sin(a+.015)),(ro*cos(a+.015),1.69+ro*sin(a+.015)),(ro*cos(b-.015),1.69+ro*sin(b-.015)),(ri*cos(b-.015),1.69+ri*sin(b-.015))]
            prism('Wedge_arch_stone',poly,'Y',-.28,.28,'sandyL' if j%2 else 'sandy',.03)
    elif kind=='pillar':
        stone('Foundation',(0,0,.12),(.80,.80,.24),'sandyD')
        for j in range(5):stone('Column_block',(0,0,.38+j*.37),(.56,.56,.36),'sandyL' if j%2 else 'sandy')
        stone('Capital',(0,0,2.24),(.81,.81,.26),'sandyL')
        for s in [-1,1]:box('Column_inset',(s*.285,0,1.27),(.02,.31,1.30),'sandyD',.008)
    elif kind in ['rock','boulder','rubble']:
        chunks=[(0,0,.54,1.0),(.72,.15,.22,.46),(-.58,-.16,.19,.38)] if kind!='rubble' else [(random.uniform(-.7,.7),random.uniform(-.45,.45),.09,random.uniform(.13,.33)) for j in range(11)]
        for j,(x,y,z,sz) in enumerate(chunks):
            ico('Faceted_desert_rock',(x,y,z*sz if kind=='rubble' else z),(.80*sz,.63*sz,.59*sz),'sandyL' if j%2 else 'sandy',1 if kind=='rubble' else 2,rot=(.13,.14,j*.5))
    elif kind=='succulent':
        for j in range(12):
            a=j*2*pi/12;leaf('Broad_succulent_leaf',(0,0,.06),(.65*cos(a),.65*sin(a),.72+(j%2)*.24),.19,'turqLight' if j%2 else 'teal',.075)
        for j in range(5):
            a=j*pi*2/5;leaf('Upright_inner_leaf',(0,0,.08),(.30*cos(a),.30*sin(a),1.25),.15,'tealDark',.065)
    elif kind=='cactus':
        tube('Tall_cactus',[(0,0,.03),(0,0,.65),(0,0,1.25),(0,0,1.52)],[.21,.22,.20,.13],'leafDark',10)
        ico('Cactus_crown',(0,0,1.49),(.15,.15,.12),'leafLime',2)
        for s in [-1,1]:
            tube('Cactus_branch',[(0,0,.55),(s*.30,0,.59),(s*.39,0,.82),(s*.39,0,1.00+(s>0)*.20)],[.13,.13,.11,.08],'leafLime',9)
            ico('Branch_cap',(s*.39,0,1.0+(s>0)*.20),(.087,.087,.10),'leafLime',2)
        for j in range(8):
            a=j*pi/4;seg('Vertical_cactus_rib',(.17*cos(a),.17*sin(a),.16),(.18*cos(a),.18*sin(a),1.28),.026,.018,'limeFrog',6)
    elif kind=='urn':
        ringmesh('Clay_urn',[elliptical(.03,.20,.20),elliptical(.14,.32,.32),elliptical(.40,.37,.37),elliptical(.62,.28,.28),elliptical(.74,.20,.20),elliptical(.79,.24,.24)],'rustp')
        torus('Urn_rim',(0,0,.80),.215,.047,'sandyL',(0,0,0),16);ico('Dark_opening',(0,0,.78),(.18,.18,.018),'deep',1)
        for z,r in [(.22,.34),(.57,.30)]:torus('Decorative_clay_band',(0,0,z),r,.022,'sandyL',(0,0,0),16)
        for s in [-1,1]:tube('Urn_handle',[(s*.22,0,.72),(s*.44,0,.62),(s*.43,0,.40),(s*.31,0,.37)],[.045]*4,'rustp',8)
    elif kind=='crate':
        for j in range(5):box('Timber_plank',((j-2)*.155,0,.36),(.15,.74,.72),'leatherLight' if j%2 else 'leather',.014)
        for s in [-1,1]:
            for x in [-.30,.30]:box('Crate_frame',(x,s*.39,.36),(.10,.075,.73),'leatherDark',.014)
            for z in [.07,.65]:box('Frame_rail',(0,s*.39,z),(.68,.075,.10),'leatherDark',.012)
            box('Diagonal_brace',(0,s*.43,.36),(.095,.060,.76),'leatherDark',.014,rot=(0,.74*s,0))
            for x in [-.30,.30]:
                for z in [.09,.64]:sidebolt('Crate_nail',(x,s*.435,z),.023)
    elif kind=='floor':
        stone('Floor_base',(0,0,.045),(2,2,.09),'sandyD')
        for i in range(3):
            for j in range(3):stone('Paver',((i-1)*.65,(j-1)*.65,.105),(.63,.63,.10),'sandyL' if (i+j)%3 else 'sandy')
for n,k in [('Wall_2m','wall'),('Broken_Wall','broken'),('Stone_Arch','arch'),('Stone_Pillar','pillar'),('Rock_Cluster','rock'),('Boulder','boulder'),('Desert_Succulent','succulent'),('Desert_Cactus','cactus'),('Clay_Urn','urn'),('Supply_Crate','crate'),('Ruined_Floor_Tile','floor'),('Rubble_Pile','rubble')]:prop(n,k)
def sprout(x,y,z,r):
 for i in range(7):
  a=i*2*pi/7
  leaf('Agave',(x,y,z),(x+r*cos(a),y+r*sin(a),z+r*(.55+i%3*.45)),r*.27,'teal' if i%2 else 'tealLight',r*.099)
def blossom(x,y,z,r):
 for i in range(7):
  a=i*pi*2/7
  leaf('Petal',(x,y,z),(x+r*cos(a),y+r*sin(a),z+r*(.68+.37*(i%2))),r*.36,'petalPink' if i%2 else 'berry',r*.18)
 ico('Pollen',(x,y,z+.59*r),(.43*r,)*3,'gold',2)
for a in assets:
 if a['category']!='Environment':continue
 n=a['name'];select_asset(n,'Body','Geometry')
 if n in ['Wall_2m','Broken_Wall','Stone_Arch','Stone_Pillar']:
  x={'Wall_2m':-.67,'Broken_Wall':-.66,'Stone_Arch':-.95,'Stone_Pillar':0}[n]
  y=-.34 if n=='Stone_Arch' else -.31 if n=='Stone_Pillar' else -.24
  z={'Wall_2m':1.074,'Broken_Wall':1.074,'Stone_Arch':1.76,'Stone_Pillar':2.37}[n]
  sprout(x,y+.13,z,.16)
  for j in range(2):
   points=[(x+j*.106+.042*sin(i*1.35),y-.025,z-.10*i) for i in range(7-2*j)]
   tube('Vine',points,[.017]*len(points),'leafDark',5)
   for i,(u,v,w) in enumerate(points):leaf('Vine leaf',(u,v,w),(u+.094*(-1)**i,v-.024,w-.129),.05,'tealLight' if i%2 else 'teal',.012)
  if n=='Stone_Arch':
   prism('Keystone',[(-.21,2.88),(.21,2.88),(.119,2.361),(0,2.267),(-.119,2.361)],'Y',-.36,.33,'sandyD',.024)
   medallion((0,-.372,2.64),.134,m='wrapLight')
  if n=='Stone_Pillar':
   for h in [.27,2.05]:box('Border',(0,0,h),(.68,.68,.095),'sandyD',.017)
   for i in range(3):box('Relief',(0,-.297,1.01+.236*i),(.141,.039,.141),'sandyD',.014,(0,.785,0))
 if n=='Boulder':
  for o in list(C.objects):
   if o.type=='MESH':
    if o.location.x!=0:bpy.data.objects.remove(o,do_unlink=True)
    else:
     for v in o.data.vertices:
      v.co.z=min(v.co.z*1.51,.673)+v.co.x*.21
      v.co.x*=1-.29*v.co.z
     o.location.z=.71
 if n in ['Rock_Cluster','Rubble_Pile']:sprout(-.27,-.38,.025,.296 if n=='Rock_Cluster' else .17)
 if n=='Desert_Cactus':
  blossom(0,0,1.568,.178);blossom(.39,0,1.265,.107)
  for i in range(7):
   for j in range(4):
    a=i*2*pi/7;z=.294*j+.28+.114*(i%2)
    seg('Spine',(.195*cos(a),.195*sin(a),z),(.272*cos(a),.272*sin(a),z+.056),.028,.002,'tooth',5)
 if n=='Desert_Succulent':
  seg('Stalk',(0,0,.55),(0,0,1.365),.048,.026,'tealLight',7);blossom(0,0,1.36,.213)
 if n=='Supply_Crate':
  for x in (-.39,.39):
   for z in (.09,.63):box('Bracket',(x,0,z),(.047,.79,.092),'metal',.016)
  medallion((0,-.476,.36),.107)
 if n=='Clay_Urn':
  for i in range(14):
   a=i*pi/7;box('Glaze',(.36*cos(a),.36*sin(a),.396),(.029,.11,.11),'teal' if i%2 else 'apron',.008,(pi/4,0,a))
 if n=='Ruined_Floor_Tile':
  for i in range(8):
   a=i*pi/4;box('Compass inlay',(.229*cos(a),.229*sin(a),.156),(.129,.043,.01),'sandyD',.003,(0,0,a))
  torus('Inlay',(0,0,.155),.12,.012,'sandyD',(0,0,0),12)
# Local mounts around attachment pivots
select_asset('Mutation_Eye','Body','Eyes')
for s in (-1,1):
 c=Vector(D['Eye_L' if s<0 else 'Eye_R'][1]);d=Vector((s*.919,0,.399))
 seg('Gimbal housing',c-d*.33,c-d*.04,.299,.397,'metalDark',12)
 torus('Lens rim',c-d*.02,.36,.045,'metal',(0,s*1.16,0),16)
select_asset('Mutation_Bomb_Sacs','Body','BombSacs')
for s in (-1,1):
 for z in (-.26,.26):
  box('Pressure rail',(.59*s,0,z),(.165,1.43,.101),'metal',.019)
  for y in (-.438,0,.412):
   box('Clip',(.62*s,y,z),(.18,.139,.163),'metalDark',.014)
   seg('Pin',(.7*s,y,z),(.74*s,y,z),.029,.026,'brass',6)
 for y in (-.67,.67):box('Brace',(.59*s,y,0),(.116,.095,.56),'metalDark',.01)
for y in (-.67,.67):box('Spine',(0,y,0),(1.18,.108,.174),'metal',.018)
select_asset('Mutation_Tongue','Body','Tongue')
torus('Root ferrule',(0,0,0),.24,.043,'metal',(pi/2,0,0))
ico('Palate',(0,.05,0),(.272,.136,.208),'mouth',2)
select_asset('Mutation_Crab_Claw','Body','CrabLegs')
for s in ('L','R'):
 A,Z=[Vector(D['CrabUpper_'+s+i][1]) for i in '01']
 seg('Link',A,Z,.11,.11,'metal',10)
for j in '01':seg('Saddle',D['CrabUpper_L'+j][1],D['CrabUpper_R'+j][1],.086,.086,'metalDark',8)
select_asset('Mutation_Shock_Tentacle','Body','Tentacles')
seg('Nerve junction',(.32,0,-.05),(.32,0,.1),.406,.306,'violet',12)
torus('Insulator',(.32,0,.053),.357,.034,'apron',(0,0,0))
select_asset('Mutation_Venom_Sacs','Body','Cells')
for side in [-1,1]:
 for j in range(3):ico('Bubble',(side*.38,-.13+.2*j,.055),(.018,.021,.022),'greenCenter',1)
import bmesh
from mathutils import Quaternion
# Correct closed mesh normals. Set dimensions and material appearance.
for a in assets:
    for o in a['collection'].objects:
        if o.type=='MESH':
            bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(o.data);bm.free()
    ms=[o for o in a['collection'].objects if o.type=='MESH']
    for o in ms:
        if any(abs(x-1)>1e-6 for x in o.scale):
            o.data.transform(Matrix.Diagonal((*o.scale,1.0)));o.scale=(1,1,1)
# Source assets placed apart for inspection.
for i,a in enumerate(assets):a['root'].location=((i%7)*6,(i//7)*6,0)
scene.world.color=(.15,.15,.15)
scene.world.use_nodes=True
nt=scene.world.node_tree
nodes=nt.nodes;nodes.clear()
out=nodes.new('ShaderNodeOutputWorld');light_path=nodes.new('ShaderNodeLightPath')
diffuse=nodes.new('ShaderNodeBackground');diffuse.inputs['Color'].default_value=(.24,.24,.24,1);diffuse.inputs['Strength'].default_value=.45
background=nodes.new('ShaderNodeBackground');background.inputs['Color'].default_value=(.94,.83,.72,1);background.inputs['Strength'].default_value=1.30
mix=nodes.new('ShaderNodeMixShader');nt.links.new(light_path.outputs['Is Camera Ray'],mix.inputs[0]);nt.links.new(diffuse.outputs[0],mix.inputs[1]);nt.links.new(background.outputs[0],mix.inputs[2]);nt.links.new(mix.outputs[0],out.inputs[0])
studio=bpy.data.collections.new('Studio');scene.collection.children.link(studio)
def st(o):
    for c in list(o.users_collection):c.objects.unlink(o)
    studio.objects.link(o)
def light(n,pos,power,sz,col):
    bpy.ops.object.light_add(type='AREA',location=pos);o=bpy.context.object;o.name=n;o.data.energy=power;o.data.shape='DISK';o.data.size=sz;o.data.color=col;o.rotation_euler=(Vector((0,0,.7))-o.location).to_track_quat('-Z','Y').to_euler();st(o)
light('Warm_Key',(-3,-4,6),640,4.0,(1,.94,.85));light('Soft_Fill',(-4,3,3),330,4,(.85,.94,1));light('Rim',(3,3,5),650,3,(1,.93,.84))
mat('StudioSand',(.65,.53,.42));bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.045));floor=bpy.context.object;floor.data.materials.append(M['StudioSand']);st(floor);floor.hide_set(True);floor.hide_render=True
bpy.ops.object.camera_add(location=(3,-6,3));cam=bpy.context.object;st(cam);cam.data.type='ORTHO';scene.camera=cam
scene.render.engine='CYCLES';scene.cycles.samples=36;scene.cycles.use_denoising=False;scene.render.resolution_x=1000;scene.render.resolution_y=650;scene.view_settings.view_transform='Standard';scene.view_settings.look='None';scene.view_settings.exposure=-.65
for scr in bpy.data.screens:
    for ar in scr.areas:
        if ar.type=='VIEW_3D':ar.spaces.active.region_3d.view_distance=14;ar.spaces.active.region_3d.view_location=(4.5,0,.8);ar.spaces.active.shading.type='MATERIAL'
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(P,'Blender','Master_Modeling_Source.blend'))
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
                if n in ['Fungi','Antennae','Fin','Tail','Captive','Flower','Bell'] or n.startswith(('Tentacle_','Antenna_','DanglingArm_','DanglingLeg_')):rot(b,(1,0,0),.045*w)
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
                if n.startswith(('Wing_','Tentacle_','WormSegment_')):rot(b,(0,1,0),.14*w)
                if n=='Root' and cat in ['Character','Enemy']:b.location=b.bone.matrix_local.to_3x3().inverted()@Vector((0,0,.045*abs(w)))
            if clip=='Attack':
                if n in ['Puffer','Reservoir','Cells','Plasma','Nozzle','Muzzle']:b.scale=(1+.09*pulse,)*3
                if n=="BarrelRotor":rot(b,(0,-1,0),4.3*phase)
                if n=='Drill':rot(b,(0,-1,0),2*pi*phase)
                if n.startswith('Tentacle_'):rot(b,(1,0,0),.28*pulse)
                if n=='Spark':b.scale=(1+.3*pulse,)*3
                if n=='Lid':rot(b,(1,0,0),.18*pulse)
                if n=='Valve':rot(b,(0,0,1),.6*pulse)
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
                if n=='Body' and cat in ['Weapon','Mutation']:b.location=b.bone.matrix_local.to_3x3().inverted()@Vector((0,.055*pulse,0))
                if name=='Walking_Bomb' and n=='Body':b.scale=(1+.21*pulse,)*3
                if name=='Razorbird' and n=='Neck':rot(b,(1,0,0),.59*pulse)
                if name=='Mushroom_Crawler' and n=='Cap':b.scale=(1+.20*pulse,1+.20*pulse,1-.23*pulse)
                if name=='Armoured_Snail' and n.startswith('EyeStalk'):rot(b,(1,0,0),.3*pulse)
                if name=='Shock_Jellyfish' and n=='Bell':b.scale=(1+.18*pulse,1+.18*pulse,1-.26*pulse)
                if n=='Shell':rot(b,(1,0,0),-.18*pulse)
                if n.startswith('Eye') and name=='Mutation_Eye':rot(b,(0,0,1),.24*pulse)
                if n=='Fungi':b.scale=(1+.15*pulse,)*3
            if clip=='Move':
                if name in ['Frog_Enemy','Cactus_Hopper','Mushroom_Crawler'] and n=='Root':b.location=b.bone.matrix_local.to_3x3().inverted()@Vector((0,0,.24*sin(phase*pi)))
                if n.startswith('EyeStalk'):rot(b,(1,0,0),.15*w)
            if clip=='Idle' and n=='Tail':rot(b,(0,0,1),.10*w)
            for path in ('location','rotation_quaternion','scale'):b.keyframe_insert(data_path=path,frame=f,group=n)
    rig.animation_data.action=None
    t=rig.animation_data.nla_tracks.new();t.name=clip;strip=t.strips.new(clip,1,a);strip.name=clip;strip.extrapolation='NOTHING'
    return t
# Isolate the active asset collection for rig/export so operators do not evaluate thousands of objects.
for a in assets:
    if a['collection'].name in scene.collection.children:scene.collection.children.unlink(a['collection'])
for a in assets:
    col=a['collection'];scene.collection.children.link(col);root=a['root'];old=root.location.copy();root.location=(0,0,0);bpy.context.view_layer.update()
    name=a['name'];cat=a['category'];ms=[o for o in col.objects if o.type=='MESH']
    folder=os.path.join(P,'FBX',{'Character':'Characters','Weapon':'Weapons','Enemy':'Enemies','Mutation':'Mutations','Boss':'Bosses','Environment':'Environment'}[cat]);os.makedirs(folder,exist_ok=True)
    f=os.path.join(folder,name+'.fbx')
    if cat=='Environment':
        bpy.ops.object.select_all(action='DESELECT')
        for o in ms:o.select_set(True)
        active=ms[0];bpy.context.view_layer.objects.active=active
        if len(ms)>1:bpy.ops.object.join()
        active.name=name+'_Mesh';bpy.ops.object.select_all(action='DESELECT')
        for o in col.objects:o.select_set(True)
        bpy.ops.export_scene.fbx(filepath=f,use_selection=True,object_types={'EMPTY','MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,bake_anim=False)
        active.data.calc_loop_triangles();manifest.append(dict(name=name,category=cat,file=os.path.relpath(f,P),triangles=len(active.data.loop_triangles),mesh_objects=1,bones=[],clips=[],sockets=[],modules=['Geometry']))
        root.location=old;print('EXPORTED',name,len(active.data.loop_triangles),flush=True);scene.collection.children.unlink(col);continue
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
    clips=['Idle','Attack'] if cat in ['Weapon','Mutation'] else ['Idle','Move','Attack']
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
    bpy.ops.export_scene.fbx(filepath=f,use_selection=True,object_types={'EMPTY','ARMATURE','MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,bake_anim=True,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=True,bake_anim_use_all_bones=True,add_leaf_bones=False,bake_anim_simplify_factor=0)
    # export weapon modules as independently selectable FBXs sharing the same armature and common origin.
    if name=='Living_Gun_Stage5':
        folder=os.path.join(P,'FBX','Modules',name);os.makedirs(folder,exist_ok=True)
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
    scene.collection.children.unlink(col)
for a in assets:scene.collection.children.link(a['collection'])
json.dump(manifest,open(os.path.join(P,'manifest.json'),'w'),indent=2)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(P,'Blender','Master_Rigged_Assets.blend'))
