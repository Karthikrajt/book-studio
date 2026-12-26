from lib import *
import os, time
# Three doors stand in the clouds. The scroll walks from one to the next, and each swings open: books, toys, return gifts.
# args: width height samples frames(a:b:step or list) out cover-picture
W,H,SPP=map(int,sys.argv[1:4]);fr=sys.argv[4];OUT=sys.argv[5];WIDE=W>H;reset()
A=fr.split(':');F=[float(A[0])+k*float(A[2]) for k in range(int(round((float(A[1])-float(A[0]))/float(A[2])))+1)] if len(A)==3 else [float(x) for x in fr.split(',')]
ease=lambda t:(lambda u:u*u*u*(u*(6*u-15)+10))(max(0,min(1,t)))
seg=lambda f,a,b:ease((f-a)/(b-a))
def spring(f,a,b):   # jumps a little too far, then settles
    t=max(0,min(1,(f-a)/(b-a)));return 1-math.cos(t*math.pi*2.6)*math.exp(-4.2*t)*(1-t) if t<1 else 1
mix=lambda a,b,t:Vector(a).lerp(Vector(b),t)
s=bpy.context.scene;random.seed(11)

# --- materials
gold=mat('gold','#f0b93a',.22,Metallic=1.0);white=mat('white','#fffaf2',.35,Coat_Weight=.3)
red=mat('satin','#d81f33',.3,Sheen_Weight=.3);cream=mat('cream','#fff1d6',.5);pages=bump(mat('pages','#f7eeda',.85),60,.4,kind='wave',dist=.004,stretch=(.01,.01,6))
paint=lambda n,c:mat(n,c,.28,Coat_Weight=.5,Coat_Roughness=.12)
blue,pink,purple=paint('blue','#2467dd'),paint('pinkred','#e8344e'),paint('purple','#7a35bd')
yel,grn,teal=paint('yel','#ffc21f'),paint('grn','#2ca24c'),paint('teal','#19a7a8')
silk=lambda n,c:bump(mat(n,c,.36,Sheen_Weight=.6,Sheen_Roughness=.4,Anisotropic=.3),420,.12,dist=.003)
cl=mat('cloud','#ffffff',1,Emission_Strength=.16);cl.node_tree.nodes['Principled BSDF'].inputs['Emission Color'].default_value=hexc('#dfd8ff')

# --- shapes with an arched top
def outline(w,h,n=28):   # from bottom left up and over to bottom right
    r=w/2;return [(-r,0)]+[(-r*math.cos(math.pi*k/n),h-r+r*math.sin(math.pi*k/n)) for k in range(n+1)]+[(r,0)]
def solid(name,faces2d,y0,y1,m,p=None,loc=(0,0,0),r=.02):
    b=bmesh.new()
    for f in faces2d:b.faces.new([b.verts.new((x,y0,z)) for x,z in f])
    bmesh.ops.remove_doubles(b,verts=b.verts,dist=1e-5)
    e=bmesh.ops.extrude_face_region(b,geom=b.faces[:]);bmesh.ops.translate(b,vec=(0,y1-y0,0),verts=[v for v in e['geom'] if isinstance(v,bmesh.types.BMVert)]);bmesh.ops.recalc_face_normals(b,faces=b.faces)
    me=bpy.data.meshes.new(name);b.to_mesh(me);b.free();me.materials.append(m);o=bpy.data.objects.new(name,me);o.location=loc;link(o,p)
    x=o.modifiers.new('bv','BEVEL');x.width=r;x.segments=3;x.angle_limit=math.radians(40);smooth(o);o.modifiers.new('wn','WEIGHTED_NORMAL');return o
def ring(w,h,t):   # the frame round an arch
    a,b=outline(w+2*t,h+t),outline(w,h);return [[a[i],a[i+1],b[i+1],b[i]] for i in range(len(a)-1)]
shift=lambda pts,dx,dz=0:[(x+dx,z+dz) for x,z in pts]

# --- the doors
DW,DH=1.5,2.55;X=[-5.4,0,5.4] if WIDE else [-2.2,0,2.2];LEAF=[];ROOM=[]
def door(i,col,inside,light):
    g=empty((X[i],0,.12));ROOM.append(g)
    solid('frame',ring(DW,DH,.17),-.16,.16,white,g,r=.035)
    solid('trim',ring(DW+.34,DH+.17,.045),-.1,.1,gold,g,r=.015)
    box(DW+.75,.8,.14,white,(0,-.12,-.07),g,.04)
    # the room behind the door
    rm=mat('room%d'%i,inside,.8);o=outline(DW+.5,DH+.22)
    solid('back',[o],1.55,1.6,rm,g,r=.002);solid('walls',ring(DW+.5,DH+.22,.05),.14,1.6,rm,g,r=.002);box(DW+.5,1.5,.05,mat('fl%d'%i,'#f3c98d',.5,Coat_Weight=.2),(0,.86,.0),g,.004)
    area((X[i],.55,2.45),(X[i],.9,0),.7,24,light);LEAF_L.append(area((X[i],-.1,1.6),(X[i],1.2,.7),.8,14,light))
    # the leaf turns on its left edge
    h=empty((-DW/2,-.06,.02),p=g);LEAF.append(h);w=DW-.03;hh=DH-.035
    solid('leaf',[shift(outline(w,hh),DW/2)],-.05,.05,col,h,r=.02)
    for sd in(-.052,.052):
        for x in(-1,1):solid('panel',[shift([(-.24,0),(-.24,.78),(.24,.78),(.24,0)],DW/2+x*.33,.2)],sd-.018,sd+.018,col,h,r=.017)
        up=outline(1.14,1.17);solid('top',[shift(up,DW/2,1.2)],sd-.018,sd+.018,col,h,r=.017)
    for sd in(-1,1):
        sph(.062,gold,(DW-.16,sd*.13,1.09),h,seg=32);cyl(.022,.12,gold,(DW-.16,sd*.08,1.09),h,(90,0,0),.004,24)
    for z in(.45,1.75):cyl(.028,.2,gold,(0,-.05,z),h,b=.006,seg=24)
    return g
LEAF_L=[]
def star(r,m,loc,p,t=.05):
    q=[(r*(1 if k%2==0 else .5)*math.sin(k*math.pi/5),r*(1 if k%2==0 else .5)*math.cos(k*math.pi/5)) for k in range(10)]
    c=[[(0,0),q[k],q[(k+1)%10]] for k in range(10)];return solid('star',c,-t,t,m,p,loc,.018)
g0=door(0,blue,'#ffd267',(1,.9,.7));g1=door(1,pink,'#8fd0f7',(1,.96,.9));g2=door(2,purple,'#ffb3c4',(1,.92,.85))
# what each door wears
star(.2,yel,(DW/2,-.1,1.78),LEAF[0]);star(.2,yel,(DW/2,-.1,1.78),LEAF[1]);bow(.42,yel,(DW/2,-.08,1.68),LEAF[2],(90,0,0))

# --- inside: every thing hops in when its door opens
POP=[[],[],[]]
def pop(i,o,late=0):POP[i].append((o,o.location.copy(),o.scale.copy(),late));return o
pl=lambda i,c,x,y,r,h:cyl(r,h,c,(x,y,h/2+.025),ROOM[i],b=.03,seg=80)
cover=imgmat('cover',sys.argv[6],.3)
pl(0,mat('plinth','#efe3d2',.5),.0,.62,.52,.3)
q=empty((0,.6,.33),(78,0,-9),1,g0);book(.92,1.3,.1,blue,pages,(0,.65,0),q,front=cover);pop(0,q)
z=.03
for k,(c,r) in enumerate([(pink,8),(teal,-6),(yel,12),(purple,-3)]):
    pop(0,book(.44,.6,.1,c,pages,(-.62,.45,z),g0,(0,0,r+80)),.6+k*.4);z+=.105
for k,(c,r) in enumerate([(grn,-20),(red,5)]):pop(0,book(.42,.58,.12,c,pages,(.6,.42,.03+k*.125),g0,(0,0,r+90)),1+k*.5)
star(.1,gold,(.6,.4,.42),g0)
WD={'base':wood('oak1','#f0c98f','#d39d5f',2,.45),'a':paint('t1','#e5322f'),'b':paint('t2','#1f7ae0'),'c':paint('t3','#ffc21f'),'wheel':paint('t4','#2ca24c'),'peg':wood('oak2','#f3d6a8','#dcb27a',3,.5),'dark':mat('dk','#24324d',.5)}
TD=teddy(.72,mat('skin','#8f5c33',.9),mat('hair','#c08a55',.75,Sheen_Weight=.4),bump(mat('pad','#f3dfbd',.9),200,.2),mat('eye','#120c08',.08),red,(.04,.78,.025),g1,rz=4);pop(1,TD)
pop(1,stacker([WD['a'],WD['c'],WD['b'],WD['wheel'],WD['a']],WD['base'],(-.62,.5,.025),g1,.5),1)
pop(1,train(WD,(.42,.02,.025),g1,rz=-14,s=.4),2);pop(1,sph(.17,teal,(.62,.62,.2),g1,seg=48),1.5)
for x,y,sc,c,rz,l in[(-.42,.72,.78,'#d3264f',10,0),(.45,.8,.74,'#1c9a8d',-20,1),(.05,.28,.6,'#f0a51e',35,2)]:pop(2,potli(sc,silk(c,c),gold,gold,(x,y,.025),g2,rz),l)
pop(2,gift(.34,.34,.28,blue,yel,(-.56,.12,.025),g2,14,.17,bw=.06),2.6);pop(2,gift(.32,.32,.3,cream,red,(.6,.16,.025),g2,-18,.17,bw=.06),3.2)

# --- clouds: soft balls, joined in heaps
tx=bpy.data.textures.new('puff','CLOUDS');tx.noise_scale=.34;tx.noise_depth=3
def heap(k):
    rr=random.Random(k);b=bmesh.new()
    for j in range(8):
        a=rr.uniform(0,6.28);d=rr.uniform(0,.95);r=rr.uniform(.38,.62)*(1.1-.35*d);v0=len(b.verts)
        n=bmesh.ops.create_icosphere(b,subdivisions=5,radius=r);bmesh.ops.translate(b,vec=(math.cos(a)*d*1.25,math.sin(a)*d*.7,r*.45+rr.uniform(0,.12)),verts=n['verts'])
    me=bpy.data.meshes.new('heap');b.to_mesh(me);b.free();me.materials.append(cl)
    o=bpy.data.objects.new('h',me);link(o);
    x=o.modifiers.new('r','REMESH');x.mode='VOXEL';x.voxel_size=.028;x=o.modifiers.new('sm','SMOOTH');x.iterations=5
    x=o.modifiers.new('d','DISPLACE');x.texture=tx;x.strength=.15;x.mid_level=.45;x=o.modifiers.new('sm2','SMOOTH');x.iterations=8
    dg=bpy.context.evaluated_depsgraph_get();me2=bpy.data.meshes.new_from_object(o.evaluated_get(dg));bpy.data.objects.remove(o);[setattr(p_,'use_smooth',True) for p_ in me2.polygons];return me2
HP=[heap(k) for k in range(5)];CL=[]
def cloud(x,y,z,sc,drift=0):
    o=bpy.data.objects.new('c',random.choice(HP));o.location=(x,y,z);o.scale=(sc*random.uniform(1,1.25),sc,sc*random.uniform(.75,.95));o.rotation_euler=(0,0,random.uniform(0,6.28));link(o);CL.append((o,Vector((x,y,z)),drift));return o
for row,(y,n,sc,z) in enumerate([(3.6,12,1.5,-.55),(1.9,13,1.0,-.7),(-1.1,16,.62,-.42),(-2.1,14,.75,-.62),(-3.4,13,.9,-.95),(-5,11,1,-1.25),(-7,12,1.2,-1.9),(-9.6,12,1.5,-2.9)]):
    n=int(n*(1.6 if WIDE else 1))
    for k in range(n):cloud((-9+18*(k+.5*(row%2))/(n-1))*(1.6 if WIDE else 1),y+random.uniform(-.2,.2),z+random.uniform(-.08,.08),sc*random.uniform(.85,1.15))
for x in(-1.38,1.38):
    for k in range(3):cloud(x+random.uniform(-.15,.15),.3-k*.5,-.28,.42)
for x in((-7.9,-2.7,2.7,7.9) if WIDE else (-4.2,4.2)):cloud(x,.9,-.1,.75);cloud(x*1.12,1.7,.3,.9)
SKY=[cloud(x,y,z,sc,d) for x,y,z,sc,d in[(-5.4,6,4.4,.9,.02),(-1.6,7,5.4,.7,.03),(2.7,6.5,4.7,.8,-.025),(6.3,7,5.2,1,.02),(-8,8,6.5,1,.02),(0,9,7,1,.02)]]
NEAR=[cloud(x,y,z,sc,0) for x,y,z,sc in[(-2.4,-8.2,.1,.8),(2.5,-8.6,-.1,.85),(-1.6,-9.3,3.2,.55),(1.9,-9.1,3.5,.6)]]
# gold stars that float round the doors
FL=[(star(random.uniform(.05,.1),random.choice([yel,gold]),(0,0,0),None,.02),random.uniform(-4.3,4.3),random.uniform(-1.6,.0),random.uniform(1.2,3.9),random.random()*6) for _ in range(20)]

# --- light, sky, camera
wd=bpy.data.worlds.new('w');s.world=wd;wd.use_nodes=True;n=wd.node_tree.nodes;l=wd.node_tree.links;bg=n['Background'];tc=n.new('ShaderNodeTexCoord');sx=n.new('ShaderNodeSeparateXYZ');rp=n.new('ShaderNodeValToRGB')
l.new(tc.outputs['Generated'],sx.inputs[0]);l.new(sx.outputs[2],rp.inputs[0]);l.new(rp.outputs[0],bg.inputs[0]);e=rp.color_ramp.elements;e[0].position=0;e[0].color=hexc('#ffe1dc');e[1].position=.55;e[1].color=hexc('#5f9bf2');m_=e.new(.16);m_.color=hexc('#c3d6ff')
bg.inputs[1].default_value=.95
sun=bpy.data.lights.new('sun','SUN');sun.energy=2.6;sun.angle=.25;sun.color=(1,.93,.82);so=bpy.data.objects.new('sun',sun);so.rotation_euler=(math.radians(48),0,math.radians(32));link(so)
cam=bpy.data.cameras.new('c');co=bpy.data.objects.new('c',cam);link(co);s.camera=co;cam.sensor_fit='VERTICAL' if not WIDE else 'HORIZONTAL';cam.sensor_height=36;cam.sensor_width=36;cam.dof.use_dof=True;cam.dof.aperture_fstop=4
s.render.engine='CYCLES';y=s.cycles;y.device='CPU';y.samples=SPP;y.use_adaptive_sampling=True;y.adaptive_threshold=.04;y.use_denoising=True;y.denoiser='OPENIMAGEDENOISE';y.max_bounces=5;y.diffuse_bounces=3;y.sample_clamp_indirect=5;y.caustics_reflective=y.caustics_refractive=False
s.view_settings.view_transform='Khronos PBR Neutral';s.render.resolution_x,s.render.resolution_y=W,H;s.render.image_settings.file_format='JPEG';s.render.image_settings.quality=94

# --- the shot. OPEN: when each door swings. The camera rests in front of each one.
OPEN=[(26,42),(58,74),(90,106)]
if WIDE:FAR,NEARD,LENS,DX,FT,NT=(0,-16.8,2.7),-6.1,42,-1.15,(0,0,2.0),1.45
else:FAR,NEARD,LENS,DX,FT,NT=(0,-16.6,2.6),-7.6,50,0,(0,0,2.05),1.72
stops=[(FAR,FT)]+[((x+DX+(.35 if WIDE else .3),NEARD,1.75),(x+DX,0,NT)) for x in X]+[((0,-17 if WIDE else -13,5.2),(0,0,3.4))]
MOVE=[(16,34),(48,66),(80,98),(112,130)]
def frame(f):
    p,t=mix(stops[0][0],stops[0][0],0),Vector(stops[0][1])
    p.y-=2.2*(1-seg(f,0,14))
    for k,(a,b) in enumerate(MOVE):
        u=seg(f,a,b);p=p.lerp(Vector(stops[k+1][0]),u);t=t.lerp(Vector(stops[k+1][1]),u)
        if 0<k<3:p.y-=.9*math.sin(math.pi*u)   # steps back a little on the way to the next door
    co.location=p;co.rotation_euler=(t-p).to_track_quat('-Z','Y').to_euler();cam.lens=LENS;cam.dof.focus_distance=max(2,-p.y)
    for i,(a,b) in enumerate(OPEN):
        LEAF[i].rotation_euler.z=-math.radians(112)*seg(f,a,b);on=seg(f,a,a+6);LEAF_L[i].data.energy=.1+14*on
        for o,l0,s0,late in POP[i]:
            k=max(.0001,spring(f,a+5+late,a+17+late)) if f>a+5+late else .0001
            o.scale=s0*k;o.location=l0+Vector((0,0,.28*math.sin(math.pi*min(1,max(0,(f-a-5-late)/9)))))
    for o,l0,d in CL:
        if d:o.location=l0+Vector((d*f,0,0))
    for k,o in enumerate(NEAR):o.location=CL[len(CL)-len(NEAR)+k][1]+Vector(((-1 if k%2==0 else 1)*seg(f,0,18)*2.6,0,0))
    for o,x,y_,z_,ph in FL:o.location=(x+.12*math.sin(f*.05+ph),y_,z_+.14*math.sin(f*.07+ph*2));o.rotation_euler=(0,.3*math.sin(f*.06+ph),f*.035+ph)
    s.view_settings.exposure=.0+3.2*(1-seg(f,-3,8))+3.4*seg(f,121,131)
os.makedirs(OUT,exist_ok=True)
for n_,f in enumerate(F):
    s.render.filepath=p=f'{OUT}/{n_:03d}.jpg'
    if os.path.exists(p):continue
    q=time.time();frame(f);bpy.ops.render.render(write_still=True);open(OUT+'.log','a').write(f'{n_} {f:.2f} {time.time()-q:.1f}\n')
