from lib import *
import time
# One shot in two parts: the gift opens, then its ribbon leads you through the shop.
# args: part(1|2) width height samples from:to:step out-folder cover-picture
part,W,H,SPP=sys.argv[1],*map(int,sys.argv[2:5]);fr=sys.argv[5];OUT=sys.argv[6];WIDE=W>H;reset()
A=fr.split(':');F=[float(A[0])+k*float(A[2]) for k in range(int(round((float(A[1])-float(A[0]))/float(A[2])))+1)] if len(A)==3 else [float(x) for x in fr.split(',')]
ease=lambda t:(lambda u:u*u*u*(u*(6*u-15)+10))(max(0,min(1,t)))
seg=lambda f,a,b:ease((f-a)/(b-a))
red=mat('satin','#b3161f',.3,Sheen_Weight=.3,Anisotropic=.6,Specular_IOR_Level=.6)
C=lambda n,c,r=.6:bump(mat(n,c,r),300,.08)
green=C('green','#1d4236');cream=C('cream','#efe5d2');navy=C('navy','#1d2f4e');terra=C('terra','#b5492f');must=C('must','#d39a2c');plum=C('plum','#5a2440');teal=C('teal','#2c6d6a')
gold=mat('gold','#d9a441',.28,Metallic=1.0);pages=bump(mat('pages','#f3ead6',.85),60,.5,kind='wave',dist=.004,stretch=(.01,.01,6))
def glow(n,c,s):
    m=mat(n,'#000000',1);b=m.node_tree.nodes['Principled BSDF'];b.inputs['Emission Color'].default_value=hexc(c);b.inputs['Emission Strength'].default_value=s;return m
def strip(pts,w,wdir,old=None,th=.006,nrm=.03):
    """a ribbon mesh through many points; wdir(i) is its wide direction"""
    if old:
        d=old.data;bpy.data.objects.remove(old);bpy.data.meshes.remove(d)
    vs=[];fs=[];K=5
    for i,q in enumerate(pts):
        d=wdir(i).normalized();ww=w(i) if callable(w) else w
        for k in range(K+1):vs.append(Vector(q)+d*ww*(k/K-.5))
    for i in range(len(pts)-1):
        for k in range(K):a=i*(K+1)+k;fs.append((a,a+1,a+K+2,a+K+1))
    me=bpy.data.meshes.new('st');me.from_pydata(vs,[],fs);me.materials.append(red);o=bpy.data.objects.new('st',me);link(o);smooth(o);s=o.modifiers.new('so','SOLIDIFY');s.thickness=th;return o
def tree(o):
    r=[o]
    for c in o.children:r+=tree(c)
    return r
def inst(g,loc,rz=0,s=1,rot=None):
    """a copy of an object group that shares its meshes"""
    m={}
    for o in tree(g):c=o.copy();bpy.context.scene.collection.objects.link(c);m[o]=c
    for o,c in m.items():
        if o.parent in m:c.parent=m[o.parent];c.matrix_parent_inverse=o.matrix_parent_inverse
    r=m[g];r.location=loc;r.rotation_euler=[math.radians(a) for a in (rot or (0,0,rz))];r.scale=[k*s for k in g.scale];return r
s=bpy.context.scene;cam=bpy.data.cameras.new('c');co=bpy.data.objects.new('c',cam);link(co);s.camera=co;cam.sensor_fit='VERTICAL' if H>W else 'HORIZONTAL';cam.sensor_height=36;cam.dof.use_dof=True;cam.dof.aperture_fstop=2.8
wd=bpy.data.worlds.new('w');s.world=wd;wd.use_nodes=True;bgn=wd.node_tree.nodes['Background']
s.render.engine='CYCLES';y=s.cycles;y.device='CPU';y.samples=SPP;y.use_adaptive_sampling=True;y.adaptive_threshold=.06;y.use_denoising=True;y.denoiser='OPENIMAGEDENOISE';y.max_bounces=5;y.diffuse_bounces=3;y.sample_clamp_indirect=4;y.caustics_reflective=y.caustics_refractive=False;s.render.use_persistent_data=True
s.view_settings.view_transform='AgX';s.view_settings.look='AgX - Medium High Contrast';s.render.resolution_x,s.render.resolution_y=W,H;s.render.image_settings.file_format='JPEG';s.render.image_settings.quality=95
SH=0
def look(p,t,lens,foc):
    co.location=p;co.rotation_euler=(Vector(t)-Vector(p)).to_track_quat('-Z','Y').to_euler();cam.lens=lens;cam.shift_x=SH;cam.dof.focus_distance=max(.2,foc)
mix=lambda a,b,t:Vector(a).lerp(Vector(b),t)
if part=='1':
    table=wood('table','#6b4227','#38200f',1.1,.35,(.7,6,6))
    for i in range(-5,12):box(18,.62,.08,table,(random.uniform(-.6,.6),-2.6+i*.625,-.04),r=.008)
    box(30,.1,16,mat('wall','#23302d',.95),(0,6.5,4),r=.01)
    w=1.7;h=1.15;t=.03
    for x in(-1,1):box(t,w,h,green,(x*(w-t)/2,0,h/2),r=.008);box(w,t,h,green,(0,x*(w-t)/2,h/2),r=.008)
    for x in(-1,1):box(.02,.22,h,red,(x*(w/2+.002),0,h/2),r=.004);box(.22,.02,h,red,(0,x*(w/2+.002),h/2),r=.004)
    core=glow('core','#ffb45e',1);cb=core.node_tree.nodes['Principled BSDF'];box(w-.08,w-.08,.02,core,(0,0,.25),r=.002)
    lid=empty((0,0,h));lw=w*1.04
    box(lw,lw,.03,green,(0,0,.03),lid,.008)
    for x in(-1,1):box(.03,lw,.26,green,(x*(lw-.03)/2,0,-.085),lid,.008);box(lw,.03,.26,green,(0,x*(lw-.03)/2,-.085),lid,.008);box(.02,.225,.265,red,(x*(lw/2+.003),0,-.085),lid,.004);box(.225,.02,.265,red,(0,x*(lw/2+.003),-.085),lid,.004)
    box(lw+.01,.225,.012,red,(0,0,.047),lid,.003);box(.225,lw+.01,.012,red,(0,0,.047),lid,.003);bw=bow(.62,red,(0,0,.05),lid,(0,0,28))
    gl=bpy.data.lights.new('in','POINT');gl.color=(1,.62,.28);gl.shadow_soft_size=.35;go=bpy.data.objects.new('in',gl);go.location=(0,0,.75);link(go)
    area((-4,-3.5,5),(0,0,.6),2.2,420,(1,.86,.7));area((4,2.5,3.5),(0,0,.8),1.4,260,(.6,.8,1));area((0,1,6),(0,6.4,2),4,70,(.7,.9,.85))
    bgn.inputs[0].default_value=(.3,.4,.45,1);bgn.inputs[1].default_value=.12;R=None
    dust=glow('dust','#ffd089',9);dd=[(sph(random.uniform(.006,.016),dust,(0,0,-5),seg=10),random.uniform(0,6.28),random.uniform(.1,.62),random.uniform(.7,1.5),random.random()) for _ in range(60)]
    def frame(f):
        global R,SH
        un=seg(f,3,18);op=seg(f,12,30);dv=seg(f,19,40)
        bw.scale=(.62*(1-un*.999),)*3
        lid.location=(1.35*op,.9*op,h+1.75*op);lid.rotation_euler=(math.radians(-38*op),math.radians(48*op),math.radians(20*op))
        cb.inputs['Emission Strength'].default_value=.3+7*op;gl.energy=2+230*op
        # the ribbon comes off the lid, swirls up and dives into the box
        L=un*3.6;t0=seg(f,20,38)*3.3;pts=[];ang=[]
        for i in range(90):
            u=t0+(L-t0)*i/89;a=.6+u*2.3+f*.05;r=.12+.62*math.sin(min(1,u/3.6)*math.pi)
            pts.append((r*math.cos(a)*1.0,r*math.sin(a)-.15*u*(1-dv),h+.1+u*.52*(1-.75*dv)-1.1*dv*(u/3.6)));ang.append(a)
        if L-t0>.05:R=strip(pts,.2,lambda i:Vector((.35*math.cos(ang[i]),.35*math.sin(ang[i]),1)),R)
        elif R:R.location.z=-9
        for o,a,r,sp,ph in dd:
            k=max(0,op-.15*ph);o.location=(r*math.cos(a+f*.04),r*math.sin(a+f*.04),.4+k*sp*1.9) if k>0 else (0,0,-5)
        p=mix((.5,-7.2,2.5),(.05,-2.6,4.3),seg(f,6,30));p=mix(p,(0,-.12,1.0),dv**1.6);t=mix((0,0,1.15),(0,0,.5),seg(f,10,30));t=mix(t,(0,.0,.2),dv)
        SH=-.17*(1-dv) if WIDE else 0;look(p,t,38 if WIDE else 46,(p-Vector((0,0,h))).length)
        s.view_settings.exposure=.2+2.2*seg(f,33,40)
else:
    floor=wood('floor','#8d5f3c','#55351f',1.1,.3,(6,.7,6));oak=wood('oak','#b98a5a','#7d5533',1.6,.45,(6,1,6));backm=mat('back','#1f3b36',.85)
    for i in range(-9,10):box(.36,26,.06,floor,(i*.364,5,-.03),r=.005)
    wallm=mat('wall','#1f3b36',.9);box(12,.1,8,wallm,(0,10.2,3),r=.01);box(12,28,.1,mat('ceil','#2a211b',.9),(0,4,4.1),r=.01)
    for x in(-1,1):box(.1,28,8,wallm,(x*2.75,4,2),r=.01)
    W1={'base':wood('oak1','#dcb37c','#b98550',2,.5),'a':mat('p1','#a93226',.42),'b':mat('p2','#24504a',.42),'c':mat('p3','#d8a033',.42),'wheel':wood('wal','#8a5a35','#5d381d',2.5,.5),'peg':wood('oak2','#e8c795','#cfa369',3,.5),'dark':mat('dk','#2a1c14',.6)}
    led=glow('led','#ffc98a',7);far=(0,0,-30)
    cover=imgmat('cover',sys.argv[7]);cols=[navy,terra,must,green,cream,plum,teal]
    BK=[book(.42,.6,random.uniform(.05,.12),c,pages,far) for c in cols];BT=[.09]*7
    FC=book(.46,.65,.06,navy,pages,far,front=cover)
    FO=[]
    for c in(navy,plum,green,terra):   # plain cloth covers with a gold frame and a gold star
        g=book(.46,.65,.06,c,pages,far);FO.append(g)
        for x in(-1,1):box(.006,.55,.003,gold,(x*.18,0,.061),g,.001)
        for y_ in(-1,1):box(.366,.006,.003,gold,(0,y_*.275,.061),g,.001)
        me=bpy.data.meshes.new('star');me.from_pydata([((.085 if i%2==0 else .036)*math.sin(i*math.pi/5),(.085 if i%2==0 else .036)*math.cos(i*math.pi/5),0) for i in range(10)],[],[tuple(range(9,-1,-1))]);me.materials.append(gold);o=bpy.data.objects.new('star',me);o.location=(0,.05,.0635);link(o,g)
    silk=lambda n,c:bump(mat(n,c,.38,Sheen_Weight=.6,Sheen_Roughness=.4,Anisotropic=.3),420,.12,dist=.003)
    PT=[potli(.55,silk('s'+c,c),gold,gold,far) for c in['#8e2147','#1f5a52','#d9962b','#2b3f74','#b5442c','#7a3a6b']]
    for g in PT:
        for o in tree(g):
            for m in o.modifiers:
                if m.type=='SUBSURF':m.render_levels=0
    GF=[gift(.46,.46,.36,a,b,far,bs=.2,bw=.07) for a,b in[(cream,red),(green,gold),(navy,cream),(terra,cream)]]
    TD=teddy(.5,mat('skin','#8a5a34',.9),mat('hair','#b07a48',.75,Sheen_Weight=.4),bump(mat('pad','#e9d3ae',.9),200,.2),mat('eye','#120c08',.08),red,far)
    ST=stacker([W1['a'],W1['c'],W1['b'],W1['a'],W1['c']],W1['base'],far,s=.5);TR=train(W1,far,s=.36)
    blk=[box(.16,.16,.16,W1[k],far,r=.015) for k in'abc']
    zs=[.18,.86,1.54,2.22];Lb=2.0
    for sd in(-1,1):
        face=-90*sd   # items look towards the aisle
        for b in range(4):
            y0=-.6+b*Lb;x=sd*1.72
            box(.62,.06,3.0,oak,(x,y0,1.5),r=.008)
            if b==3:box(.62,.06,3.0,oak,(x,y0+Lb,1.5),r=.008)
            box(.62,Lb,.05,oak,(x,y0+Lb/2,2.95),r=.008)
            kind=['book','toy','gift','book'][b]
            for zi,z in enumerate(zs):
                box(.6,Lb-.06,.045,oak,(x,y0+Lb/2,z-.0225),r=.006);box(.02,Lb-.1,.012,led,(x-sd*.27,y0+Lb/2,z+.61),r=.002)
                fx=x-sd*.08
                if kind=='book':
                    q=y0+.12
                    if (zi+b+(sd>0))%2==0:
                        for k in range(3):inst(FC if (k+zi+b)%2==0 else random.choice(FO),(fx,y0+.42+k*.58,z+.33),rot=(76,0,face+0))
                    else:
                        while q<y0+Lb-.16:
                            g=random.choice(BK);sc=random.uniform(.86,1);inst(g,(x-sd*.02,q,z+.3*sc),s=sc,rot=(90,0,0) if sd>0 else (90,0,180));q+=.118
                if kind=='toy':
                    a=(zi+(sd>0))%3
                    if a==0:inst(TD,(fx,y0+.5,z),face+8);inst(ST,(fx,y0+1.05,z));inst(TD,(fx,y0+1.55,z),face-10)
                    if a==1:
                        inst(TR,(fx,y0+(1.35 if sd>0 else .65),z),90*sd)
                        for k in range(3):inst(blk[k],(fx,y0+(.28 if sd>0 else 1.55)+k*.17,z+.081),k*9)
                    if a==2:inst(ST,(fx,y0+.4,z));inst(GF[zi%4],(fx,y0+1.0,z),20);inst(ST,(fx,y0+1.6,z))
                if kind=='gift':
                    for k in range(3):
                        if zi%2:inst(PT[(k+zi+(sd>0)*3)%6],(fx,y0+.4+k*.6,z),k*25)
                        else:inst(GF[(k+zi)%4],(fx,y0+.4+k*.6,z),12-k*14)
    # the end of the shop: a lit arch with the gift the ribbon ties itself to
    arch=glow('arch','#ffb870',2.6);cyl(1.12,.1,arch,(0,10.1,1.95),rot=(90,0,0),b=.005,seg=128);box(2.24,.1,1.95,arch,(0,10.1,.975),r=.002)
    cyl(.95,.75,mat('pl','#2b5047',.55),(0,8.6,.375),b=.03,seg=96);G=gift(1.0,1.0,.74,cream,red,(0,8.6,.75),rz=-24,bs=0,bw=.14);BW=bow(.5,red,(0,8.6,1.49),None,(0,0,10))
    inst(TD,(-.62,8.05,.75),14,.8);inst(PT[0],(.6,8.0,.75),20,.8)
    for i in range(5):area((0,-.5+i*2.1,4),(0,-.5+i*2.1,0),.9,95,(1,.86,.68))
    area((0,6.2,3.6),(0,8.6,1.1),.8,120,(1,.88,.72))
    for o in tree(TD):
        for m in o.modifiers:
            if m.type=='PARTICLE_SYSTEM':q=m.particle_system.settings;q.hair_length*=.55;q.radius_scale*=.6
    lamp=glow('lamp','#ffd9a0',5)
    for i in range(6):
        for x in(-.62,.62):sph(.085,lamp,(x,-1.2+i*1.7,3.15-.12*(i%2)),seg=32);cyl(.006,.9,gold,(x,-1.2+i*1.7,3.65),b=.001,seg=8)
    bgn.inputs[0].default_value=(.4,.4,.45,1);bgn.inputs[1].default_value=.15;R=None
    def frame(f):
        global R,SH
        SH=-.16*seg(f,80,100) if WIDE else 0
        v=.078;cy=-2.6+v*f if f<85 else -2.6+v*(85+(lambda q:q-q*q/36)(min(18,f-85)))
        B=lambda c,w:math.exp(-((cy-c)/w)**2);tl_=-1.75*B(-.75,.8)+1.75*B(1.1,.75)-1.75*B(2.95,.7);tk=B(-.75,.8)+B(1.1,.75)+B(2.95,.7)
        p=Vector((-.22*math.sin(cy*1.1),cy,1.42-.02*cy));t=Vector((tl_,cy+3.2-1.55*min(1,tk),1.3))
        t=mix(t,(0,8.6,1.32),seg(f,78,100));look(p,t,(26 if WIDE else 30),mix((2.4,0,0),(8.6-cy,0,0),seg(f,78,98)).x)
        # ribbon: its head runs ahead of the camera and ends on the gift
        hd=min(8.6,cy+2.2+3.2*seg(f,0,82));tl=cy+1.15;tl=tl+(8.55-tl)*seg(f,90,106);pts=[];N=140
        for i in range(N):
            y_=tl+(hd-tl)*i/(N-1);e=max(0,min(1,(y_-6.6)/2.0));e=e*e*(3-2*e);am=1-e;ph=f*.09
            near=math.exp(-(y_-tl)*1.3)
            pts.append((am*(.42*math.sin(y_*1.25-ph)+.35*near),y_,(1.62+.24*math.sin(y_*1.7-ph*1.2)+.45*near)*am+1.52*e))
        R=strip(pts,lambda i:.2*min(1,.15+3*i/N,.25+4*(1-i/N)),lambda i:Vector((math.sin(pts[i][1]*1.5-f*.05)*.9,0,1)),R)
        R.hide_render=hd-tl<.12
        k=seg(f,92,106);BW.scale=(.001+.5*k,)*3;s.view_settings.exposure=.35+2.1*(1-seg(f,0,7))
import os
os.makedirs(OUT,exist_ok=True)
for n,f in enumerate(F):
    s.render.filepath=p=f'{OUT}/{n:03d}.jpg'
    if os.path.exists(p):continue
    q=time.time();frame(f);bpy.ops.render.render(write_still=True);open(OUT+'.log','a').write(f'{n} {f:.2f} {time.time()-q:.1f}\n')
