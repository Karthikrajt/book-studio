from lib import *
import os
# The three category cards: books, toys and return gifts on a table in a warm room. args: samples outdir cover-picture [names]
SPP,OUT,COVER=int(sys.argv[1]),sys.argv[2],sys.argv[3];ONLY=sys.argv[4:];os.makedirs(OUT,exist_ok=True)
W,H=1080,560
paint=lambda n,c:mat(n,c,.3,Coat_Weight=.45,Coat_Roughness=.15)
silk=lambda n,c:bump(mat(n,c,.36,Sheen_Weight=.6,Sheen_Roughness=.4,Anisotropic=.3),420,.12,dist=.003)
def room(wall):
    reset();random.seed(7)
    box(14,3.4,.12,wood('table','#e9bd86','#c98f55',1.1,.42,axis=(1,8,8),coat=.25),(0,.1,-.06),r=.03)
    box(16,.1,8,mat('wall',wall,.9),(0,4.2,2),r=.001)
def shelf(x,z,cols,n=9):
    box(2.7,.5,.07,wood('shelf','#d9a468','#b27a42',1.2,.5),(x,3.6,z),r=.01)
    for k in range(n):
        h=random.uniform(.55,.8);box(random.uniform(.13,.2),.4,h,cols[k%len(cols)],(x-1.1+k*.25,3.6,z+.035+h/2),r=.01,rot=(0,random.choice([0,0,0,7]),0))
def shoot(name,aim=(0,0,.62),cam=(0,-6.4,1.55),lens=55):
    area((-3.4,-3.6,4.6),(0,0,.5),2.2,300,(1,.93,.82));area((3.6,-2.8,2.4),(0,0,.6),2.2,70,(.92,.95,1));area((0,2.6,4.6),(0,4,1),3,110,(1,.93,.84))
    s=bpy.context.scene;wd=bpy.data.worlds.new('w');s.world=wd;wd.use_nodes=True;b=wd.node_tree.nodes['Background'];b.inputs[0].default_value=(1,.94,.86,1);b.inputs[1].default_value=.55
    c=bpy.data.cameras.new('c');c.lens=lens;c.dof.use_dof=True;c.dof.aperture_fstop=.55;o=bpy.data.objects.new('c',c);o.location=cam;o.rotation_euler=(Vector(aim)-Vector(cam)).to_track_quat('-Z','Y').to_euler();link(o);s.camera=o;c.dof.focus_distance=(Vector((0,-.3,.6))-Vector(cam)).length
    s.render.engine='CYCLES';y=s.cycles;y.device='CPU';y.samples=SPP;y.use_adaptive_sampling=True;y.adaptive_threshold=.03;y.use_denoising=True;y.denoiser='OPENIMAGEDENOISE';y.max_bounces=5;y.sample_clamp_indirect=5;y.caustics_reflective=y.caustics_refractive=False
    s.view_settings.view_transform='Khronos PBR Neutral';s.render.resolution_x,s.render.resolution_y=W,H;s.render.image_settings.file_format='PNG';s.render.filepath=f'{OUT}/card-{name}.png';bpy.ops.render.render(write_still=True)
def palette():return [paint('p%d'%k,c) for k,c in enumerate(['#2f7fb8','#d8372f','#ffc845','#3f8f4b','#f3e6cf','#1f4f86','#e98a4b'])]
def books():
    room('#f6e3cb');c=palette();pages=bump(mat('pages','#f7eeda',.85),60,.4,kind='wave',dist=.004,stretch=(.01,.01,6))
    shelf(-3.3,1.5,c);shelf(3.3,1.5,c)
    q=empty((.62,-.35,0),(80,0,-14),1);book(1.02,1.45,.1,c[1],pages,(0,.73,0),q,front=imgmat('cover',COVER,.35))
    for k,(m,h) in enumerate([(5,1.25),(3,1.1),(2,1.2),(6,1.05),(0,1.28),(4,1.12),(1,1.18)]):   # a row of books, seen from their backs
        g=empty((-1.35+k*.185,.1,0),(0,3 if k==6 else 0,0),1);box(.17,.85,h,c[m],(0,0,h/2),g,.03);box(.174,.86,.03,c[4] if m!=4 else c[1],(0,0,h*.82),g,.004);box(.174,.86,.03,c[4] if m!=4 else c[1],(0,0,h*.2),g,.004)
    z=.0
    for m,r in[(1,6),(2,-5)]:book(.62,.86,.13,c[m],pages,(-1.95,-.3,z),None,(0,0,r+84));z+=.135
def toys():
    room('#f3e0cf');c=palette();shelf(-3.1,1.35,c);shelf(3.1,1.35,c)
    w={'base':wood('oak1','#f0c98f','#d39d5f',2,.45),'a':paint('a','#d8372f'),'b':paint('b','#2f7fb8'),'c':paint('c','#ffc845'),'wheel':paint('w','#3f8f4b'),'peg':wood('oak2','#f3d6a8','#dcb27a',3,.5),'dark':mat('dk','#24324d',.5)}
    teddy(1.0,mat('skin','#8f5c33',.9),mat('hair','#c08a55',.75,Sheen_Weight=.4),bump(mat('pad','#f3dfbd',.9),200,.2),mat('eye','#120c08',.08),mat('sat','#d8372f',.3),(.05,.1,0),rz=4)
    stacker([w['a'],w['c'],w['b'],w['wheel'],w['a']],w['base'],(1.42,-.2,0),s=.98);train(w,(-1.0,-.42,0),rz=-14,s=.6)
    for x,y,k,r in[(.98,-.85,'c',18),(-.72,.35,'b',-12)]:box(.24,.24,.24,w[k],(x,y,.12),r=.02,rot=(0,0,r))
def gifts():
    room('#f7dcd2');c=palette();g=mat('gold','#f0b93a',.22,Metallic=1.0);cream=mat('cream','#fdeccd',.4,Sheen_Weight=.3);yel=mat('yel','#ffc845',.35,Sheen_Weight=.3)
    gift(.95,.95,.98,c[0],cream,(.05,.35,0),rz=-20,bs=.44,bw=.14);gift(.78,.78,.62,c[1],yel,(-.86,-.3,0),rz=16,bs=.38,bw=.12);gift(.66,.66,.5,c[2],mat('r2','#d8372f',.35,Sheen_Weight=.3),(.62,-.62,0),rz=-12,bs=.32,bw=.1)
    for x,y,k,h,r in[(1.42,.1,.8,'#d3264f',12),(1.95,-.35,.62,'#1c9a8d',-20),(-1.75,.15,.7,'#f0a51e',30)]:potli(k,silk(h,h),g,g,(x,y,0),rz=r)
for n,f in[('books',books),('toys',toys),('gifts',gifts)]:
    if not ONLY or n in ONLY:f();shoot(n)
