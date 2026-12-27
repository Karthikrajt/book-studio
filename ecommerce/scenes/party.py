from lib import *
import os
from bpy_extras.object_utils import world_to_camera_view
# The party table of the return gift finder. args: samples outdir
SPP,OUT=int(sys.argv[1]),sys.argv[2];os.makedirs(OUT,exist_ok=True)
GOLD='#f0b93a'
paint=lambda n,c:mat(n,c,.28,Coat_Weight=.5,Coat_Roughness=.12)
cloth=lambda n,c:bump(mat(n,c,.75,Sheen_Weight=.35),260,.1,dist=.003)
def shoot(name,w,h,cam,aim,lens,world=.8,clear=True):
    s=bpy.context.scene;wd=bpy.data.worlds.new('w');s.world=wd;wd.use_nodes=True;b=wd.node_tree.nodes['Background'];b.inputs[0].default_value=(.84,.9,1,1);b.inputs[1].default_value=world
    if not s.camera:
        c=bpy.data.cameras.new('c');c.lens=lens;o=bpy.data.objects.new('c',c);link(o);s.camera=o
    o=s.camera;o.location=cam;o.rotation_euler=(Vector(aim)-Vector(cam)).to_track_quat('-Z','Y').to_euler()
    s.render.engine='CYCLES';y=s.cycles;y.device='CPU';y.samples=SPP;y.use_adaptive_sampling=True;y.adaptive_threshold=.03;y.use_denoising=True;y.denoiser='OPENIMAGEDENOISE';y.max_bounces=5;y.sample_clamp_indirect=5;y.caustics_reflective=y.caustics_refractive=False
    s.render.film_transparent=clear;s.view_settings.view_transform='Khronos PBR Neutral';s.render.resolution_x,s.render.resolution_y=w,h;s.render.image_settings.file_format='PNG';s.render.image_settings.color_mode='RGBA' if clear else 'RGB';s.render.filepath=f'{OUT}/{name}.png';bpy.ops.render.render(write_still=True)

def solid(name,faces2d,y0,y1,m,p=None,loc=(0,0,0),r=.02):
    b=bmesh.new()
    for f in faces2d:b.faces.new([b.verts.new((x,y0,z)) for x,z in f])
    bmesh.ops.remove_doubles(b,verts=b.verts,dist=1e-5)
    e=bmesh.ops.extrude_face_region(b,geom=b.faces[:]);bmesh.ops.translate(b,vec=(0,y1-y0,0),verts=[v for v in e['geom'] if isinstance(v,bmesh.types.BMVert)]);bmesh.ops.recalc_face_normals(b,faces=b.faces)
    me=bpy.data.meshes.new(name);b.to_mesh(me);b.free();me.materials.append(m);o=bpy.data.objects.new(name,me);o.location=loc;link(o,p)
    x=o.modifiers.new('bv','BEVEL');x.width=r;x.segments=3;x.angle_limit=math.radians(40);smooth(o);o.modifiers.new('wn','WEIGHTED_NORMAL');return o

# --- the party table: a long cloth with flags and balloons behind it. The page lays the gifts on it.
reset();random.seed(5);gold=mat('gold',GOLD,.25,Metallic=1.0);wall=mat('wall','#a5d3ec',.9);cl=cloth('cloth','#fffaf0')
box(16,.1,9,wall,(0,3.2,3),r=.001);box(16,12,.1,mat('floor','#d9b98f',.7),(0,-2,-1.75),r=.001)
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
