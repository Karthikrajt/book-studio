from lib import *
import os
# The return gift promotion: a party table in the evening, with ready-packed boxes, potli bags and lights. args: samples outdir [scale in %]
# The wall is the page's navy, so the picture has no edge against the section it stands in.
SPP,OUT=int(sys.argv[1]),sys.argv[2];SCALE=int(sys.argv[3]) if len(sys.argv)>3 else 100;os.makedirs(OUT,exist_ok=True)
paint=lambda n,c:mat(n,c,.3,Coat_Weight=.45,Coat_Roughness=.15)
silk=lambda n,c:bump(mat(n,c,.36,Sheen_Weight=.6,Sheen_Roughness=.4,Anisotropic=.3),420,.12,dist=.003)
satin=lambda n,c:mat(n,c,.35,Sheen_Weight=.3)
def glowing(n,c,power):
    m=mat(n,c,.5);b=m.node_tree.nodes['Principled BSDF'];b.inputs['Emission Color'].default_value=hexc(c);b.inputs['Emission Strength'].default_value=power;return m
reset();random.seed(11);g=mat('gold','#f0b93a',.22,Metallic=1.0)
red,blue,sun,cream,green,sky=[paint('p%d'%k,c) for k,c in enumerate(['#d8372f','#2f7fb8','#ffc845','#f8ead0','#3f8f4b','#8cc8e6'])]
s_red,s_sun,s_cream=satin('sr','#d8372f'),satin('ss','#ffc845'),satin('sc','#fdeccd')
box(30,.1,12,mat('wall','#2b3a68',.95),(0,3.6,3),r=.001)
box(14,2.9,.12,wood('table','#e9bd86','#c98f55',1.1,.42,axis=(1,8,8),coat=.25),(0,.1,-.06),r=.03)
# ready-packed boxes in the middle, stacked like a little hill
gift(1.25,1.0,.95,blue,s_cream,(-.15,.55,0),rz=-8,bs=0,bw=.15);gift(.92,.8,.66,red,s_sun,(-.12,.55,.99),rz=14,bs=.46,bw=.13)
gift(.86,.8,.7,sun,s_red,(1.02,.35,0),rz=18,bs=.4,bw=.12);gift(.7,.66,.56,cream,s_red,(-1.18,.3,0),rz=-20,bs=.36,bw=.1)
gift(.5,.5,.4,green,s_sun,(.42,-.55,0),rz=24,bs=.27,bw=.08);gift(.46,.46,.36,sky,s_cream,(-.52,-.62,0),rz=-14,bs=.25,bw=.07)
# potli bags on both sides, one row for the guests in front
for x,y,k,c,r in[(1.86,.15,.88,'#d3264f',12),(2.6,.4,.74,'#1c9a8d',-20),(-2.0,.2,.84,'#7a35bd',30),(-2.72,.45,.72,'#f0a51e',-8),(1.22,-.58,.52,'#f0a51e',20),(1.95,-.66,.48,'#7a35bd',-14),(-1.32,-.6,.52,'#d3264f',8),(-2.02,-.6,.48,'#1c9a8d',40)]:potli(k,silk(c+str(x),c),g,g,(x,y,0),rz=r)
# two strings of flags and one of small lights
def string(a,b,sag,n,y):return [Vector((a[0]+(b[0]-a[0])*k/n,y,a[1]+(b[1]-a[1])*k/n-sag*4*(k/n)*(1-k/n))) for k in range(n+1)]
pt=[red,sun,sky,green,cream]
for j,(a,b,sag) in enumerate([((-4.6,3.35),(.2,3.3),.55),((.2,3.3),(4.8,3.45),.6)]):
    P=string(a,b,sag,15,2.7);ribbon(P,.016,cream,th=.01,res=4)
    for k in range(15):
        q=(P[k]+P[k+1])/2;me=bpy.data.meshes.new('f');me.from_pydata([(-.125,0,0),(.125,0,0),(0,-.02,-.3)],[],[(0,1,2)]);me.materials.append(pt[(k+j)%5]);o=bpy.data.objects.new('f',me);o.location=q;link(o);z=o.modifiers.new('so','SOLIDIFY');z.thickness=.01
lamp=glowing('lamp','#ffd890',9)
for a,b,sag in[((-4.6,2.45),(-.2,2.62),.32),((-.2,2.62),(4.8,2.4),.34)]:
    P=string(a,b,sag,13,3.1);ribbon(P,.012,mat('wire','#3a2c22',.6),th=.01,res=4)
    for q in P[1:]:sph(.05,lamp,q-Vector((0,0,.07)),sc=(1,1,1.25),seg=20)
for x,y,z,m,r in[(-3.5,2.2,1.5,red,.38),(-3.95,2.0,.95,sun,.34),(-3.1,2.3,.85,sky,.32),(3.5,2.2,1.55,sun,.38),(3.95,2.0,1.0,red,.34),(3.1,2.3,.9,green,.32)]:
    sph(r,m,(x,y,z),sc=(1,1,1.16));lathe([(.0,.05),(.05,-.03),(.0,-.03)],m,(x,y,z-r*1.17))
# confetti on the table
for k in range(60):
    x,y=random.uniform(-3.4,3.4),random.uniform(-1.15,-.2);cyl(.028,.006,pt[k%5],(x,y,.004),b=.001,seg=16)
area((-3.2,-4,4.6),(0,0,.6),2.2,330,(1,.92,.8));area((3.8,-3,2.6),(0,0,.6),2.4,90,(.86,.91,1));area((0,2.4,4.4),(0,.4,.5),2.4,120,(1,.86,.64))
s=bpy.context.scene;wd=bpy.data.worlds.new('w');s.world=wd;wd.use_nodes=True;b=wd.node_tree.nodes['Background'];b.inputs[0].default_value=(.72,.8,1,1);b.inputs[1].default_value=.32
cam,aim=(0,-8.2,2.25),(0,0,1.18)
c=bpy.data.cameras.new('c');c.lens=48;c.dof.use_dof=True;c.dof.aperture_fstop=1.4;o=bpy.data.objects.new('c',c);o.location=cam;o.rotation_euler=(Vector(aim)-Vector(cam)).to_track_quat('-Z','Y').to_euler();link(o);s.camera=o;c.dof.focus_distance=(Vector((0,-.1,.6))-Vector(cam)).length
s.render.engine='CYCLES';y=s.cycles;y.device='CPU';y.samples=SPP;y.use_adaptive_sampling=True;y.adaptive_threshold=.03;y.use_denoising=True;y.denoiser='OPENIMAGEDENOISE';y.max_bounces=5;y.sample_clamp_indirect=5;y.caustics_reflective=y.caustics_refractive=False
s.view_settings.view_transform='Khronos PBR Neutral';s.render.resolution_x,s.render.resolution_y=1400,900;s.render.resolution_percentage=SCALE;s.render.image_settings.file_format='PNG';s.render.filepath=f'{OUT}/promo.png';bpy.ops.render.render(write_still=True)
