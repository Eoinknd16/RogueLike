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
start('Living_Gun_Stage5','Weapon')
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
mat('honey',(1,.20,.002),.26,emit=.92)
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
bone('Tongue',an,p(.49,171));group('Tongue')
t=tube('Tongue',[p(*xy) for xy in [(296,173),(322,173),(348,168),(369,172),(402,192),(423,190),(436,175),(435,158),(424,147),(411,147),(406,155),(410,159)]],[.18,.19,.18,.165,.144,.133,.119,.108,.096,.083,.061,.023],'tongue',12,.94)
for v in t.data.vertices:v.co.x*=1.51
t['retract_anchor']=an;t['extended_scale']=6.25
for n,pt in [('Socket_Muzzle',p(386,158)),('Socket_Grip',p(196,218)),('Socket_Top',p(210,85)),('Socket_Tongue',an)]:socket(n,pt)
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
for i,a in enumerate(assets):a['root'].location=((i%7)*4.5,(i//7)*4.5,0)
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
mat('StudioSand',(.65,.53,.42));bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.045));floor=bpy.context.object;floor.data.materials.append(M['StudioSand']);st(floor);floor.hide_render=True;floor.hide_set(True)
bpy.ops.object.camera_add(location=(3,-6,3));cam=bpy.context.object;st(cam);cam.data.type='ORTHO';scene.camera=cam
scene.render.engine='CYCLES';scene.cycles.samples=36;scene.cycles.use_denoising=False;scene.render.resolution_x=1000;scene.render.resolution_y=650;scene.view_settings.view_transform='Standard';scene.view_settings.look='None';scene.view_settings.exposure=-.65
for scr in bpy.data.screens:
    for ar in scr.areas:
        if ar.type=='VIEW_3D':ar.spaces.active.region_3d.view_distance=6;ar.spaces.active.region_3d.view_location=(0,0,0);ar.spaces.active.shading.type='MATERIAL'
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(P,'Blender','Gun_Source.blend'))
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
                if n=='BarrelRotor':rot(b,(0,-1,0),2*pi*phase)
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
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(P,'Blender','Gun_Rigged.blend'))
