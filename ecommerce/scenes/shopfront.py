from lib import *
import os
from bpy_extras.object_utils import world_to_camera_view
# The parts of the shop, drawn as cut-out pictures: the awning, three doors (room and leaf apart, so the page can swing
# the leaf) and the party table. args: samples outdir cover-picture [names]
SPP,OUT,COVER=int(sys.argv[1]),sys.argv[2],sys.argv[3];ONLY=sys.argv[4:];os.makedirs(OUT,exist_ok=True)
RED,WHITE,GOLD='#d0142f','#fffaf4','#f0b93a'
paint=lambda n,c:mat(n,c,.28,Coat_Weight=.5,Coat_Roughness=.12)
silk=lambda n,c:bump(mat(n,c,.36,Sheen_Weight=.6,Sheen_Roughness=.4,Anisotropic=.3),420,.12,dist=.003)
cloth=lambda n,c:bump(mat(n,c,.75,Sheen_Weight=.35),260,.1,dist=.003)
want=lambda n:not ONLY or n in ONLY
def shoot(name,w,h,cam,aim,lens,world=.8,clear=True):
    s=bpy.context.scene;wd=bpy.data.worlds.new('w');s.world=wd;wd.use_nodes=True;b=wd.node_tree.nodes['Background'];b.inputs[0].default_value=(.84,.9,1,1);b.inputs[1].default_value=world
    if not s.camera:
        c=bpy.data.cameras.new('c');c.lens=lens;o=bpy.data.objects.new('c',c);link(o);s.camera=o
    o=s.camera;o.location=cam;o.rotation_euler=(Vector(aim)-Vector(cam)).to_track_quat('-Z','Y').to_euler()
    s.render.engine='CYCLES';y=s.cycles;y.device='CPU';y.samples=SPP;y.use_adaptive_sampling=True;y.adaptive_threshold=.03;y.use_denoising=True;y.denoiser='OPENIMAGEDENOISE';y.max_bounces=5;y.sample_clamp_indirect=5;y.caustics_reflective=y.caustics_refractive=False
    s.render.film_transparent=clear;s.view_settings.view_transform='Khronos PBR Neutral';s.render.resolution_x,s.render.resolution_y=w,h;s.render.image_settings.file_format='PNG';s.render.image_settings.color_mode='RGBA' if clear else 'RGB';s.render.filepath=f'{OUT}/{name}.png';bpy.ops.render.render(write_still=True)

# --- the awning: sloping stripes, and a round flap under each
def awning(name,stripes,w,h):
    reset();a,b=cloth('red',RED),cloth('white',WHITE);W=.5
    for i in range(stripes):
        x=(i-(stripes-1)/2)*W;m=a if i%2==0 else b
        vs=[];fs=[];N,K=14,10
        for j in range(N+1):
            t=j/N
            for k in range(K+1):
                u=k/K-.5;vs.append((x+u*W,-1.05*t,.72*(1-t)**1.25+.035*math.cos(u*math.pi)*(.3+t)))
        M=12
        for j in range(1,M+1):   # the flap hangs down and ends round
            t=j/M
            for k in range(K+1):
                u=k/K-.5;drop=.13+.17*math.sqrt(max(0,1-(2*u)**2));vs.append((x+u*W,-1.05-.03*math.sin(t*3),.0105*math.cos(u*math.pi)+.03*math.cos(u*math.pi)*(1-t)-drop*t))
        R=N+M+1
        for j in range(R-1):
            for k in range(K):q=j*(K+1)+k;fs.append((q,q+1,q+K+2,q+K+1))
        me=bpy.data.meshes.new('s');me.from_pydata(vs,[],fs);me.materials.append(m);o=bpy.data.objects.new('s',me);link(o);smooth(o);z=o.modifiers.new('so','SOLIDIFY');z.thickness=.012
    L=stripes*W;cyl(.05,L+.1,mat('gold',GOLD,.25,Metallic=1.0),(0,0,.76),rot=(0,90,0),b=.01)
    area((-L*.3,-5,5),(0,-.5,0),3,270,(1,.96,.9));area((L*.4,-5,2),(0,-.5,0),3,160)
    s=bpy.context.scene;c=bpy.data.cameras.new('c');c.type='ORTHO';c.ortho_scale=L+.16;o=bpy.data.objects.new('c',c);link(o);s.camera=o
    shoot(name,w,h,(0,-9,1.6),(0,-.55,.2),50)
if want('awning'):awning('awning',21,1680,250)
if want('awning-phone'):awning('awning-phone',9,820,250)

# --- the doors
DW,DH=1.5,2.45
def outline(w,h,n=28):
    r=w/2;return [(-r,0)]+[(-r*math.cos(math.pi*k/n),h-r+r*math.sin(math.pi*k/n)) for k in range(n+1)]+[(r,0)]
def solid(name,faces2d,y0,y1,m,p=None,loc=(0,0,0),r=.02):
    b=bmesh.new()
    for f in faces2d:b.faces.new([b.verts.new((x,y0,z)) for x,z in f])
    bmesh.ops.remove_doubles(b,verts=b.verts,dist=1e-5)
    e=bmesh.ops.extrude_face_region(b,geom=b.faces[:]);bmesh.ops.translate(b,vec=(0,y1-y0,0),verts=[v for v in e['geom'] if isinstance(v,bmesh.types.BMVert)]);bmesh.ops.recalc_face_normals(b,faces=b.faces)
    me=bpy.data.meshes.new(name);b.to_mesh(me);b.free();me.materials.append(m);o=bpy.data.objects.new(name,me);o.location=loc;link(o,p)
    x=o.modifiers.new('bv','BEVEL');x.width=r;x.segments=3;x.angle_limit=math.radians(40);smooth(o);o.modifiers.new('wn','WEIGHTED_NORMAL');return o
def ring(w,h,t):
    a,b=outline(w+2*t,h+t),outline(w,h);return [[a[i],a[i+1],b[i+1],b[i]] for i in range(len(a)-1)]
shift=lambda pts,dx,dz=0:[(x+dx,z+dz) for x,z in pts]
def star(r,m,loc,p=None,t=.05):
    q=[(r*(1 if k%2==0 else .5)*math.sin(k*math.pi/5),r*(1 if k%2==0 else .5)*math.cos(k*math.pi/5)) for k in range(10)]
    return solid('star',[[(0,0),q[k],q[(k+1)%10]] for k in range(10)],-t,t,m,p,loc,.018)
def door(kind,colour,inside,light):
    reset();random.seed(11);col=mat('leafpaint',colour,.45,Coat_Weight=.12,Coat_Roughness=.35);gold=mat('gold',GOLD,.22,Metallic=1.0);white=mat('white',WHITE,.35,Coat_Weight=.3);pages=bump(mat('pages','#f7eeda',.85),60,.4,kind='wave',dist=.004,stretch=(.01,.01,6))
    blue,yel,red=paint('b','#2467dd'),paint('y','#ffc21f'),paint('r','#e5322f');teal,green,purple=paint('t','#19a7a8'),paint('g','#2ca24c'),paint('p','#7a35bd')
    room=empty();solid('frame',ring(DW,DH,.17),-.16,.16,white,room,r=.035);solid('trim',ring(DW+.34,DH+.17,.045),-.1,.1,gold,room,r=.015);box(DW+.5,.62,.14,white,(0,-.05,-.07),room,.04)
    rm=mat('room',inside,.8);solid('back',[outline(DW+.5,DH+.22)],1.3,1.35,rm,room,r=.002);solid('walls',ring(DW+.5,DH+.22,.05),.14,1.35,rm,room,r=.002);box(DW+.5,1.3,.05,mat('fl','#f3c98d',.5,Coat_Weight=.2),(0,.74,0),room,.004)
    dim=.45 if kind=='books' else 1   # the light must not wash out the cover
    area((0,.45,2.35),(0,.8,0),.7,15*dim,light);area((0,-.3,1.7),(0,1,.7),.8,5*dim,light)
    if kind=='books':
        cyl(.55,.34,mat('plinth','#efe3d2',.5),(0,.62,.195),room,b=.03,seg=80);q=empty((0,.62,.37),(78,0,-9),1,room);book(1.0,1.42,.1,blue,pages,(0,.71,0),q,front=imgmat('cover',COVER,.3))
        z=.03
        for c,r in[(red,8),(teal,-6),(yel,12)]:book(.44,.6,.1,c,pages,(-.52,.2,z),room,(0,0,r+80));z+=.105
        for k,(c,r) in enumerate([(green,-20),(purple,5)]):book(.42,.58,.12,c,pages,(.52,.18,.03+k*.125),room,(0,0,r+90))
    if kind=='toys':
        w={'base':wood('oak1','#f0c98f','#d39d5f',2,.45),'a':red,'b':blue,'c':yel,'wheel':green,'peg':wood('oak2','#f3d6a8','#dcb27a',3,.5),'dark':mat('dk','#24324d',.5)}
        teddy(.92,mat('skin','#8f5c33',.9),mat('hair','#c08a55',.75,Sheen_Weight=.4),bump(mat('pad','#f3dfbd',.9),200,.2),mat('eye','#120c08',.08),mat('sat','#d81f33',.3),(.08,.72,.025),room,rz=4)
        stacker([red,yel,blue,green,red],w['base'],(-.5,.32,.025),room,.56);train(w,(.5,.0,.025),room,rz=-12,s=.42);sph(.19,teal,(.56,.55,.22),room,seg=48)
    if kind=='gifts':
        for x,y,sc,c,rz in[(-.38,.62,.92,'#d3264f',10),(.42,.7,.86,'#1c9a8d',-20),(.03,.2,.68,'#f0a51e',35)]:potli(sc,silk(c,c),gold,gold,(x,y,.025),room,rz)
        gift(.34,.34,.3,blue,yel,(-.53,.08,.025),room,14,.17,bw=.06);gift(.3,.3,.3,paint('c','#fff1d6'),red,(.55,.1,.025),room,-18,.17,bw=.06)
    leaf=empty();w=DW-.03;hh=DH-.03
    solid('leaf',[outline(w,hh)],-.05,.05,col,leaf,r=.02)
    for x in(-1,1):solid('panel',[shift([(-.24,0),(-.24,.76),(.24,.76),(.24,0)],x*.33,.18)],-.09,-.03,col,leaf,r=.017)
    solid('top',[shift(outline(1.14,1.12),0,1.13)],-.09,-.03,col,leaf,r=.017)
    if kind=='gifts':bow(.44,yel,(0,-.1,1.62),leaf,(90,0,0))
    else:star(.21,yel,(0,-.12,1.68),leaf)
    sph(.066,gold,(DW/2-.17,-.17,1.05),leaf,seg=32);cyl(.022,.12,gold,(DW/2-.17,-.1,1.05),leaf,(90,0,0),.004,24)
    for z in(.42,1.7):cyl(.03,.2,gold,(-DW/2+.02,-.05,z),leaf,b=.006,seg=24)
    area((-2.6,-4,4.4),(0,0,1.2),2.4,120,(1,.95,.87));area((3,-3.5,2),(0,0,1.2),2.4,45,(.9,.94,1))
    def show(top,on):
        for o in [top,*top.children_recursive]:o.hide_render=not on
    cam,aim=(0,-9,1.45),(0,0,1.14)
    show(leaf,False);W_=.55 if kind!='books' else .38;shoot(f'room-{kind}',600,860,cam,aim,95,W_)
    show(leaf,True);show(room,False);shoot(f'leaf-{kind}',600,860,cam,aim,95,.55)
    s=bpy.context.scene;print('hinge',[round(v,4) for v in world_to_camera_view(s,s.camera,Vector((-DW/2+.015,-.05,1.2)))])
for k,*a in[('books','#2467dd','#ffd267',(1,.9,.7)),('toys','#23984a','#8fd0f7',(1,.96,.9)),('gifts','#7a35bd','#ffb3c4',(1,.92,.85))]:
    if want(k):door(k,*a)

# --- the party table: a long cloth with flags and balloons behind it. The page lays the gifts on it.
if want('party'):
    reset();random.seed(5);gold=mat('gold',GOLD,.25,Metallic=1.0);wall=mat('wall','#6a35b4',.9);cl=cloth('cloth','#fff3df')
    box(16,.1,9,wall,(0,3.2,3),r=.001);box(16,12,.1,mat('floor','#4f2392',.7),(0,-2,-1.75),r=.001)
    TW,TD=5.4,2.5
    # the cloth: flat on top, and it falls in soft folds in front
    vs=[];fs=[];N,D,F=240,4,26
    for i in range(N+1):
        u=i/N-.5;x=u*TW
        for j in range(D+1):vs.append((x,TD/2-TD*j/D,0))
        for j in range(1,F+1):
            t=j/F;wave=math.sin(u*TW*6.4)*.07+math.sin(u*TW*3.1+1)*.04;vs.append((x*(1+.02*t),-TD/2-.03*min(1,t*6)-wave*t-.05*t,-1.05*t-.03*(1-abs(math.sin(u*TW*5.2)))*t))
    R=D+F+1
    for i in range(N):
        for j in range(R-1):q=i*R+j;fs.append((q,q+1,q+R+1,q+R))
    me=bpy.data.meshes.new('c');me.from_pydata(vs,[],fs);me.materials.append(cl);o=bpy.data.objects.new('c',me);link(o);smooth(o);z=o.modifiers.new('so','SOLIDIFY');z.thickness=.02;z.offset=1
    cols=['#ffc21f','#e8344e','#2fa7e0','#2ca24c','#ff8a3c'];pt=[paint('p%d'%k,c) for k,c in enumerate(cols)]
    # flags on a string
    P=lambda t:Vector((-4.2+8.4*t,2.9,2.55-1.15*math.sin(math.pi*((t*2)%1 or (1 if t==1 else 0)))*.55))
    n=22
    for k in range(n):
        t=(k+.5)/n;q=P(t);c=pt[k%5];solid('flag',[[(-.15,0),(.15,0),(0,-.36)]],-.006,.006,c,None,q,r=.003)
    ribbon([P(k/24) for k in range(25)],.02,gold,th=.012,res=4)
    for x,y,z,c,r in[(-2.95,2.3,1.35,1,.36),(-3.35,2.0,.85,0,.33),(-2.7,2.1,.72,2,.3),(2.95,2.3,1.35,4,.36),(3.35,2.0,.85,2,.33),(2.7,2.1,.72,3,.3)]:
        b=sph(r,mat('bal','%s'%cols[c],.16,Coat_Weight=.6,Subsurface_Weight=.1),(x,y,z),sc=(1,1,1.16));lathe([(.0,.05),(.05,-.03),(.0,-.03)],pt[c],(x,y,z-r*1.17));ribbon([(x,y,z-r*1.2),(x+.05,y,z-r*1.2-.5),(x-.04,y,z-r*1.2-1.1)],.012,gold,th=.01)
    area((-3,-3.5,5.5),(0,0,0),3,620,(1,.95,.88));area((3.5,-3,4),(0,.5,0),3,260,(.95,.92,1));area((0,1,4.6),(0,3,1.4),3,130,(1,.9,1))
    cam,aim=(0,-8.4,4.3),(0,.35,.38);shoot('party',1200,860,cam,aim,58,.5,False)
    s=bpy.context.scene
    print('table',[[round(v,4) for v in world_to_camera_view(s,s.camera,Vector(p))[:2]] for p in[(-TW/2+.45,TD/2-.35,.02),(TW/2-.45,TD/2-.35,.02),(TW/2-.45,-TD/2+.3,.02),(-TW/2+.45,-TD/2+.3,.02)]])
