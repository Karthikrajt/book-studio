from lib import *
import os
# The sample products and loose clouds as cut-out pictures with a see-through ground. args: size samples outdir cover-picture [names]
S,SPP,OUT,COVER=int(sys.argv[1]),int(sys.argv[2]),sys.argv[3],sys.argv[4];ONLY=sys.argv[5:];os.makedirs(OUT,exist_ok=True)
paint=lambda n,c:mat(n,c,.28,Coat_Weight=.5,Coat_Roughness=.12)
silk=lambda n,c:bump(mat(n,c,.36,Sheen_Weight=.6,Sheen_Roughness=.4,Anisotropic=.3),420,.12,dist=.003)
def shot(name,make,cam=(0,-7,2.3),aim=(0,0,.62),lens=92,shadow=True):
    if ONLY and name not in ONLY:return
    reset();random.seed(6);s=bpy.context.scene;make()
    if shadow:
        g=box(9,9,.02,mat('ground','#ffffff',.9),(0,0,-.01),r=.001);g.is_shadow_catcher=True
    wd=bpy.data.worlds.new('w');s.world=wd;wd.use_nodes=True;b=wd.node_tree.nodes['Background'];b.inputs[0].default_value=(.8,.87,1,1);b.inputs[1].default_value=.75
    area((-3.2,-4,5),(0,0,.5),2,330,(1,.95,.87));area((4,-2,2.6),(0,0,.6),2.4,90,(.9,.93,1));area((0,3.5,4),(0,0,.7),1.6,140)
    c=bpy.data.cameras.new('c');c.lens=lens;o=bpy.data.objects.new('c',c);o.location=cam;o.rotation_euler=(Vector(aim)-Vector(cam)).to_track_quat('-Z','Y').to_euler();link(o);s.camera=o
    s.render.engine='CYCLES';y=s.cycles;y.device='CPU';y.samples=SPP;y.use_denoising=True;y.denoiser='OPENIMAGEDENOISE';y.max_bounces=5;y.sample_clamp_indirect=5;y.caustics_reflective=y.caustics_refractive=False
    s.render.film_transparent=True;s.view_settings.view_transform='Khronos PBR Neutral';s.render.resolution_x=s.render.resolution_y=S;s.render.image_settings.file_format='PNG';s.render.image_settings.color_mode='RGBA';s.render.filepath=f'{OUT}/{name}.png';bpy.ops.render.render(write_still=True)
gold=lambda:mat('gold','#f0b93a',.22,Metallic=1.0);red=lambda:mat('satin','#d81f33',.3,Sheen_Weight=.3)
def toys():return {'base':wood('oak1','#f0c98f','#d39d5f',2,.45),'a':paint('t1','#e5322f'),'b':paint('t2','#1f7ae0'),'c':paint('t3','#ffc21f'),'wheel':paint('t4','#2ca24c'),'peg':wood('oak2','#f3d6a8','#dcb27a',3,.5),'dark':mat('dk','#24324d',.5)}
def potlis():
    g=gold()
    for c,x,y,k,r in[('#d3264f',-.5,.3,.92,10),('#1c9a8d',.5,.34,.9,-20),('#f0a51e',.02,-.42,.78,35)]:potli(k,silk(c,c),g,g,(x,y,0),rz=r)
def mini():g=gold();potli(1.05,silk('p','#7a35bd'),g,g,(0,0,0),rz=8)
def bk():
    q=empty((0,.2,.02),(80,0,16));pg=bump(mat('pages','#f7eeda',.85),60,.4,kind='wave',dist=.004,stretch=(.01,.01,6));book(.98,1.4,.1,paint('navy','#2467dd'),pg,(0,.7,0),q,front=imgmat('cover',COVER))
def bear():teddy(.92,mat('skin','#8f5c33',.9),mat('hair','#c08a55',.75,Sheen_Weight=.4),bump(mat('pad','#f3dfbd',.9),200,.2),mat('eye','#120c08',.08),red(),(0,0,0),rz=10)
def rings():w=toys();stacker([w['a'],w['c'],w['b'],w['wheel'],w['a']],w['base'],(0,0,0),s=1.12)
def tr():train(toys(),(.5,0,0),rz=-24,s=.62)
def box1():gift(.86,.86,.7,paint('bl','#2467dd'),mat('ye','#ffc21f',.3,Sheen_Weight=.3),(0,0,0),rz=-26,bs=.46,bw=.14)
shot('potli',potlis);shot('mini-potli',mini);shot('book',bk,aim=(0,0,.68));shot('teddy',bear);shot('rings',rings);shot('train',tr,aim=(0,0,.35));shot('gift',box1,aim=(0,0,.55))
def heap(k):
    def make():
        cl=mat('cloud','#ffffff',1,Emission_Strength=.2);cl.node_tree.nodes['Principled BSDF'].inputs['Emission Color'].default_value=hexc('#e6e0ff')
        rr=random.Random(k);b=bmesh.new()
        for j in range(9):
            a=rr.uniform(0,6.28);d=rr.uniform(0,1);r=rr.uniform(.36,.6)*(1.15-.4*d);n=bmesh.ops.create_icosphere(b,subdivisions=5,radius=r);bmesh.ops.translate(b,vec=(math.cos(a)*d*1.05,math.sin(a)*d*.6,.55+r*.4+rr.uniform(-.05,.16)),verts=n['verts'])
        me=bpy.data.meshes.new('h');b.to_mesh(me);b.free();me.materials.append(cl);o=bpy.data.objects.new('h',me);link(o);tx=bpy.data.textures.new('puff','CLOUDS');tx.noise_scale=.34;tx.noise_depth=3
        x=o.modifiers.new('r','REMESH');x.mode='VOXEL';x.voxel_size=.02;x.use_smooth_shade=True;x=o.modifiers.new('d','DISPLACE');x.texture=tx;x.strength=.17;x.mid_level=.45;x=o.modifiers.new('s','SMOOTH');x.iterations=10
    return make
for k in(1,2,3):shot(f'cloud-{k}',heap(k),cam=(0,-9,1.9),aim=(0,0,.75),lens=88,shadow=False)
