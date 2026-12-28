from lib import *
import os
# The New Year's world: a storybook lies open and a castle on its hill has risen from the pages, plus a cloud and the moon.
# All three have a clear background, so the page puts its own night sky and the children around them. args: samples outdir [scale in %] [only]
SPP,OUT=int(sys.argv[1]),sys.argv[2];SCALE=int(sys.argv[3]) if len(sys.argv)>3 else 100;ONLY=sys.argv[4] if len(sys.argv)>4 else '';os.makedirs(OUT,exist_ok=True)
paint=lambda n,c,r=.38:mat(n,c,r,Coat_Weight=.35,Coat_Roughness=.2)
def glowing(n,c,power):
    m=mat(n,c,.5);b=m.node_tree.nodes['Principled BSDF'];b.inputs['Emission Color'].default_value=hexc(c);b.inputs['Emission Strength'].default_value=power;return m
def shoot(name,w,h,cam,aim,lens,world,look='Khronos PBR Neutral'):
    s=bpy.context.scene;wd=bpy.data.worlds.new('w');s.world=wd;wd.use_nodes=True;b=wd.node_tree.nodes['Background'];b.inputs[0].default_value=(*world[0],1);b.inputs[1].default_value=world[1]
    c=bpy.data.cameras.new('c');c.lens=lens;o=bpy.data.objects.new('c',c);o.location=cam;o.rotation_euler=(Vector(aim)-Vector(cam)).to_track_quat('-Z','Y').to_euler();link(o);s.camera=o
    s.render.engine='CYCLES';y=s.cycles;y.device='CPU';y.samples=SPP;y.use_adaptive_sampling=True;y.adaptive_threshold=.04;y.use_denoising=True;y.denoiser='OPENIMAGEDENOISE';y.max_bounces=5;y.sample_clamp_indirect=4;y.caustics_reflective=y.caustics_refractive=False
    s.render.film_transparent=True;s.view_settings.view_transform=look;s.render.resolution_x,s.render.resolution_y=w,h;s.render.resolution_percentage=SCALE;s.render.image_settings.file_format='PNG';s.render.image_settings.color_mode='RGBA';s.render.filepath=f'{OUT}/{name}.png';bpy.ops.render.render(write_still=True)

def world():
    reset();random.seed(27)
    red,sun,blue,cream,pink=[paint('p%d'%k,c) for k,c in enumerate(['#d8372f','#ffc845','#2f7fd0','#fff0d6','#e0588f'])]
    gold=mat('gold','#f0b93a',.22,Metallic=1.0);wall=bump(mat('wall','#ffe6c4',.7),9,.25,kind='vor',dist=.02);stone=bump(mat('stone','#e9c79c',.75),7,.35,kind='vor',dist=.02)
    grass=[bump(mat('g%d'%k,c,.85,Sheen_Weight=.4),26,.5,dist=.03) for k,c in enumerate(['#4f9f57','#3c8a5b','#6bb35a'])]
    leaf=[bump(mat('l%d'%k,c,.8),14,.7,dist=.05) for k,c in enumerate(['#2f7f55','#4d9c50','#e27fae'])];trunk=mat('trunk','#8a5a35',.7);lamp=glowing('lamp','#ffa836',3.2);path=bump(mat('path','#ffdf9a',.7),12,.4,kind='vor',dist=.02)
    # the open book
    box(13.4,6.5,.16,red,(0,-.2,-.08),r=.07);box(13.0,6.1,.03,gold,(0,-.2,.0),r=.01)
    top=lambda t:.1+.62*math.sin(math.pi*min(1,t*1.02)**.55)**.8*(1-.35*t)+.12*(1-t)
    paper=mat('paper','#fff6e2',.75);t=paper.node_tree;n=t.nodes;tc=n.new('ShaderNodeTexCoord');wv=n.new('ShaderNodeTexWave');wv.bands_direction='Z';wv.inputs['Scale'].default_value=9;wv.inputs['Distortion'].default_value=.4
    page=mat('page','#fff6e2',.8);rmp=n.new('ShaderNodeValToRGB');rmp.color_ramp.elements[0].color=hexc('#ecd3a4');rmp.color_ramp.elements[1].color=hexc('#fff3da');t.links.new(tc.outputs['Object'],wv.inputs['Vector']);t.links.new(wv.outputs[0],rmp.inputs[0]);t.links.new(rmp.outputs[0],n['Principled BSDF'].inputs['Base Color'])
    for side in(-1,1):
        N=60;vs=[];fs=[]
        for k in range(N+1):
            u=k/N;x=side*6.25*u;z=top(u)
            vs+=[(x,-3.05,.02),(x,-3.05,z),(x,2.65,z),(x,2.65,.02)]
        for k in range(N):
            a=4*k;fs+=[(a,a+4,a+5,a+1),(a+1,a+5,a+6,a+2),(a+2,a+6,a+7,a+3)]
        fs.append((4*N,4*N+1,4*N+2,4*N+3));me=bpy.data.meshes.new('pg');me.from_pydata(vs,[],fs);me.materials.append(paper);me.materials.append(page)
        for i,f in enumerate(me.polygons):
            f.material_index=1 if i%3==1 and i<3*N else 0;f.use_smooth=i%3==1 and i<3*N
        o=bpy.data.objects.new('pg',me);link(o)
        bm=bmesh.new();bm.from_mesh(me);bmesh.ops.recalc_face_normals(bm,faces=bm.faces);bm.to_mesh(me);bm.free()
    # the hills that rose from the pages
    for x,y,r,sx,sz,g in[(0,1.0,2.6,1.35,.62,0),(-3.6,1.2,1.7,1.15,.75,1),(3.7,1.25,1.75,1.1,.7,2),(-1.9,.1,1.25,1.3,.62,2),(2.0,.15,1.2,1.35,.58,1),(-5.0,.6,.8,1.1,.8,0),(5.05,.6,.8,1.1,.8,1)]:sph(r,grass[g],(x,y,.35),sc=(sx,.8,sz),seg=64)
    # the castle
    B=1.62;Y=1.15
    def tower(x,y,r,h,roof,z=B,wins=2,tall=1.5):
        cyl(r,h,wall,(x,y,z+h/2),b=.03);cyl(r*1.16,.17,stone,(x,y,z+h),b=.04)
        for k in range(10):
            a=k*math.pi/5;box(.17*r/.5,.14,.17,stone,(x+r*1.08*math.cos(a),y+r*1.08*math.sin(a),z+h+.15),r=.03,rot=(0,0,math.degrees(a)+90))
        lathe([(.0001,h+tall),(r*.12,h+tall*.86),(r*.5,h+tall*.42),(r*1.02,h+.1),(r*1.12,h+.06),(r*1.0,h+.04),(.0001,h+.04)],roof,(x,y,z))
        cyl(.018,.5,gold,(x,y,z+h+tall+.2),b=.004,seg=12);sph(.055,gold,(x,y,z+h+tall),seg=16)
        me=bpy.data.meshes.new('f');me.from_pydata([(0,0,.0),(.42,-.05,-.1),(0,0,-.24)],[],[(0,1,2)]);me.materials.append(sun if roof is not sun else red);o=bpy.data.objects.new('f',me);o.location=(x,y,z+h+tall+.45);link(o);o.modifiers.new('s','SOLIDIFY').thickness=.02
        for k in range(wins):
            zz=z+h*(.42+.36*k) if wins>1 else z+h*.62;yy=y-r*.985
            box(.2,.1,.3,stone,(x,yy,zz),r=.05);sph(.1,stone,(x,yy,zz+.15),sc=(1,.5,1),seg=20);box(.13,.12,.27,lamp,(x,yy-.012,zz),r=.03);sph(.065,lamp,(x,yy-.02,zz+.14),sc=(1,.7,1),seg=16)
    box(3.0,1.5,1.35,wall,(0,Y,B+.55),r=.05)
    for k in range(9):box(.2,.2,.2,stone,(-1.34+k*.335,Y-.72,B+1.3),r=.04)
    tower(0,Y+.35,.72,2.75,blue,wins=3,tall=1.75);tower(-1.55,Y-.2,.5,1.9,red,tall=1.35);tower(1.55,Y-.2,.5,1.9,red,tall=1.35);tower(-.92,Y+.5,.36,2.75,sun,wins=1,tall=1.05);tower(.94,Y+.5,.36,2.5,pink,wins=1,tall=1.05);tower(-2.35,Y+.2,.34,1.15,sun,z=B-.25,wins=1,tall=.95);tower(2.35,Y+.2,.34,1.15,blue,z=B-.25,wins=1,tall=.95)
    box(.86,.2,.82,stone,(0,Y-.76,B+.36),r=.05);cyl(.43,.21,stone,(0,Y-.772,B+.76),rot=(90,0,0),b=.03);box(.6,.22,.74,lamp,(0,Y-.8,B+.32),r=.02);cyl(.3,.22,lamp,(0,Y-.802,B+.7),rot=(90,0,0),b=.01)
    for x in(-.75,.75):box(.2,.1,.32,lamp,(x,Y-.74,B+.72),r=.04)
    # the path from the gate over the hill onto the page
    pts=[(0,Y-.85,B-.02),(.15,.0,1.62),(.55,-.55,1.42),(.35,-1.05,1.02),(-.3,-1.5,.78),(-.95,-2.0,.79),(-1.9,-2.45,.8)]
    ribbon(pts,.62,path,th=.06,dir=Vector((1,0,0)),taper=lambda u:.8+.75*u)
    # trees, bushes and lanterns
    for x,y,z,s,l in[(-3.2,.6,1.5,.62,0),(-4.05,.5,1.35,.5,2),(-2.75,-.35,.95,.42,1),(3.25,.55,1.45,.62,1),(4.1,.55,1.3,.5,2),(2.95,-.35,.92,.42,0),(-4.9,.2,.85,.42,1),(4.95,.2,.85,.42,0),(-3.6,1.6,1.55,.55,1),(3.7,1.6,1.5,.55,0)]:
        cyl(.07*s/.5,.6*s/.5,trunk,(x,y,z+.1),b=.01,seg=20)
        for dx,dy,dz,q in[(0,0,.62,1),(-.42,-.1,.42,.72),(.42,-.08,.45,.7),(.05,-.3,.4,.66),(0,.05,1.0,.66)]:sph(.5*s*q*1.35,leaf[l],(x+dx*s,y+dy*s,z+.3*s+dz*s*1.1),seg=28)
    for x,y,z in[(-.62,-.35,1.32),(1.05,-.9,.95),(-1.2,-1.75,.62),(.75,-2.2,.62)]:cyl(.03,.5,trunk,(x,y,z+.2),b=.005,seg=12);sph(.1,lamp,(x,y,z+.52),seg=20);lathe([(.0,.12),(.13,.03),(.0,.03)],red,(x,y,z+.55),seg=24)
    # little stars that came out of the book
    for x,y,z,s,m in[(-5.4,-1.9,.95,.3,sun),(5.4,-1.8,.95,.3,sun),(-4.4,-2.4,.62,.18,pink),(4.5,-2.45,.62,.18,blue)]:
        me=bpy.data.meshes.new('st');b=bmesh.new();v=[b.verts.new((s*(1 if k%2==0 else .5)*math.sin(k*math.pi/5),0,s*(1 if k%2==0 else .5)*math.cos(k*math.pi/5))) for k in range(10)];b.faces.new(v);b.to_mesh(me);b.free();me.materials.append(m);o=bpy.data.objects.new('st',me);o.location=(x,y,z);o.rotation_euler=(-.1,.15,0);link(o);k=o.modifiers.new('s','SOLIDIFY');k.thickness=.14;k.offset=0;k=o.modifiers.new('b','BEVEL');k.width=.04;k.segments=4;smooth(o)
    area((-9,-3,9),(0,1,2),4,900,(.62,.74,1));area((9,3,8),(0,1,2.5),4,900,(.72,.6,1));area((2,-11,6),(0,0,1.4),6,620,(1,.86,.68));area((0,-2.6,1.5),(0,1,2.2),1.2,40,(1,.72,.35))
    shoot('land',1500,1290,(0,-21,5.6),(0,0,2.72),47,((.42,.5,.95),.42))

def cloud():
    reset();m=mat('c','#ffffff',.95,Subsurface_Weight=.5,Subsurface_Radius=(1,.9,1),Subsurface_Scale=.3);random.seed(6)
    for x,z,r in[(-2.2,.1,.8),(-1.3,.55,1.0),(-.2,.95,1.3),(1.05,.7,1.1),(2.05,.2,.85),(2.85,-.1,.6),(-3.0,-.15,.55),(0,.0,1.1),(1.1,-.05,.95),(-1.2,-.1,.95)]:
        sph(r,m,(x,random.uniform(-.3,.3),z),sc=(1,.8,.95 if z>.1 else .7),seg=96)
    r=bpy.context.scene.collection.objects;first=r[0];bpy.context.view_layer.objects.active=first
    for o in r:o.select_set(True)
    bpy.ops.object.join();x=first.modifiers.new('r','REMESH');x.mode='VOXEL';x.voxel_size=.05;x.use_smooth_shade=True;x=first.modifiers.new('s','SMOOTH');x.factor=.7;x.iterations=9
    area((-5,-5,7),(0,0,.5),3,900,(1,.93,.86));area((5,1,4),(0,0,.4),4,420,(.7,.66,1));area((0,-5,-4),(0,0,0),5,120,(.62,.66,1))
    shoot('cloud',720,400,(0,-16,.6),(0,0,.42),62,((.66,.7,1),.4))

def moon():
    reset();m=bump(mat('m','#ffeab8',.85),3.2,.35,dist=.06);t=m.node_tree;o=sph(1,m,seg=256);random.seed(9)
    for f in(.3,.26,.22,.2,.17,.15,.13,.12,.1,.1,.09,.2,.16):
        a,b=random.uniform(-1.1,1.1),random.uniform(-1.1,1.1);d=Vector((math.sin(a)*math.cos(b),-math.cos(a)*math.cos(b),math.sin(b)))
        for v in o.data.vertices:
            k=(v.co.normalized()-d).length/f
            if k<1.25:v.co*=1-.32*f*(1-k**2) if k<1 else 1+.05*f*(1-abs(k-1.12)/.13)
    b=t.nodes['Principled BSDF'];b.inputs['Emission Color'].default_value=hexc('#ffdc94');b.inputs['Emission Strength'].default_value=.55
    area((-6,-3,4),(0,0,0),.6,560,(1,.95,.85))
    shoot('moon',520,520,(0,-9,0),(0,0,0),152,((.6,.6,1),.3))
for name,draw in(('land',world),('cloud',cloud),('moon',moon)):
    if ONLY in('',name):draw()
