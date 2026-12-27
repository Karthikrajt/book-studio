# Building blocks for the shop's pictures: materials and objects, all our own. Used by walk.py and product.py.
import bpy, bmesh, math, random, sys
from mathutils import Vector, Euler
random.seed(4)
def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
def link(o,p=None):
    bpy.context.scene.collection.objects.link(o)
    if p: o.parent=p
    return o
def empty(loc=(0,0,0),rot=(0,0,0),s=1,p=None):
    o=bpy.data.objects.new('e',None);o.location=loc;o.rotation_euler=[math.radians(a) for a in rot];o.scale=(s,)*3;return link(o,p)
def hexc(h):
    c=[int(h[i:i+2],16)/255 for i in(1,3,5)];return tuple(x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4 for x in c)+(1,)
def mat(name,col,rough=.5,**k):
    m=bpy.data.materials.new(name);m.use_nodes=True;b=m.node_tree.nodes['Principled BSDF'];b.inputs['Base Color'].default_value=hexc(col);b.inputs['Roughness'].default_value=rough
    for a,v in k.items():b.inputs[a.replace('_',' ')].default_value=v
    return m
def bump(m,scale=200,strength=.2,detail=4,kind='noise',dist=.01,stretch=(1,1,1)):
    t=m.node_tree;n=t.nodes;b=n['Principled BSDF'];tc=n.new('ShaderNodeTexCoord');mp=n.new('ShaderNodeMapping');mp.inputs['Scale'].default_value=stretch
    x=n.new({'noise':'ShaderNodeTexNoise','wave':'ShaderNodeTexWave','vor':'ShaderNodeTexVoronoi'}[kind]);x.inputs['Scale'].default_value=scale
    bp=n.new('ShaderNodeBump');bp.inputs['Strength'].default_value=strength;bp.inputs['Distance'].default_value=dist
    t.links.new(tc.outputs['Object'],mp.inputs[0]);t.links.new(mp.outputs[0],x.inputs['Vector']);t.links.new(x.outputs[0],bp.inputs['Height']);t.links.new(bp.outputs[0],b.inputs['Normal']);return m
def wood(name,a,b,scale=1.2,rough=.45,axis=(1,9,9),coat=0):
    m=mat(name,a,rough,Coat_Weight=coat,Coat_Roughness=.2);t=m.node_tree;n=t.nodes;p=n['Principled BSDF']
    tc=n.new('ShaderNodeTexCoord');mp=n.new('ShaderNodeMapping');mp.inputs['Scale'].default_value=axis
    oi=n.new('ShaderNodeObjectInfo');mm=n.new('ShaderNodeVectorMath');mm.operation='ADD';sc=n.new('ShaderNodeVectorMath');sc.operation='SCALE';sc.inputs[3].default_value=31
    t.links.new(oi.outputs['Random'],sc.inputs[0]);t.links.new(tc.outputs['Object'],mm.inputs[0]);t.links.new(sc.outputs[0],mm.inputs[1]);t.links.new(mm.outputs[0],mp.inputs[0])
    x=n.new('ShaderNodeTexNoise');x.inputs['Scale'].default_value=scale;x.inputs['Detail'].default_value=9;x.inputs['Roughness'].default_value=.62;x.inputs['Distortion'].default_value=.9
    r=n.new('ShaderNodeValToRGB');r.color_ramp.elements[0].position=.32;r.color_ramp.elements[1].position=.7;r.color_ramp.elements[0].color=hexc(b);r.color_ramp.elements[1].color=hexc(a)
    bp=n.new('ShaderNodeBump');bp.inputs['Strength'].default_value=.18;bp.inputs['Distance'].default_value=.01
    t.links.new(mp.outputs[0],x.inputs['Vector']);t.links.new(x.outputs[0],r.inputs[0]);t.links.new(r.outputs[0],p.inputs['Base Color']);t.links.new(x.outputs[0],bp.inputs['Height']);t.links.new(bp.outputs[0],p.inputs['Normal']);return m
def imgmat(name,path,rough=.35):
    m=mat(name,'#ffffff',rough,Coat_Weight=.3,Coat_Roughness=.25);n=m.node_tree.nodes;i=n.new('ShaderNodeTexImage');i.image=bpy.data.images.load(path);m.node_tree.links.new(i.outputs[0],n['Principled BSDF'].inputs['Base Color']);return m
def smooth(o):
    for f in o.data.polygons:f.use_smooth=True
def box(w,d,h,m,loc=(0,0,0),p=None,r=.02,rot=(0,0,0),seg=4):
    me=bpy.data.meshes.new('b');b=bmesh.new();bmesh.ops.create_cube(b,size=1);bmesh.ops.scale(b,vec=(w,d,h),verts=b.verts);b.to_mesh(me);b.free();o=bpy.data.objects.new('b',me);o.location=loc;o.rotation_euler=[math.radians(a) for a in rot];link(o,p);me.materials.append(m)
    x=o.modifiers.new('bv','BEVEL');x.width=min(r,w/2.1,d/2.1,h/2.1);x.segments=seg;x.limit_method='NONE';smooth(o);wn=o.modifiers.new('wn','WEIGHTED_NORMAL');return o
def lathe(prof,m,loc=(0,0,0),p=None,rot=(0,0,0),seg=96,fold=None):
    vs=[];fs=[];N=len(prof)
    for i in range(seg):
        a=2*math.pi*i/seg
        for j,(r,z) in enumerate(prof):
            rr=r*(1+(fold(a,j/(N-1)) if fold else 0));vs.append((rr*math.cos(a),rr*math.sin(a),z))
    for i in range(seg):
        for j in range(N-1):
            a=i*N+j;b=((i+1)%seg)*N+j;fs.append((a,b,b+1,a+1))
    me=bpy.data.meshes.new('l');me.from_pydata(vs,[],fs);me.materials.append(m);o=bpy.data.objects.new('l',me);o.location=loc;o.rotation_euler=[math.radians(a) for a in rot];link(o,p);smooth(o);s=o.modifiers.new('s','SUBSURF');s.levels=s.render_levels=1;return o
def cyl(r,h,m,loc=(0,0,0),p=None,rot=(0,0,0),b=.02,seg=64):
    b=min(b,r*.45,h*.45);pr=[(0.0001,-h/2),(r-b,-h/2),(r-b*.3,-h/2+b*.3),(r,-h/2+b),(r,h/2-b),(r-b*.3,h/2-b*.3),(r-b,h/2),(.0001,h/2)]
    o=lathe(pr,m,loc,p,rot,seg);o.modifiers.clear();return o
def sph(r,m,loc=(0,0,0),p=None,sc=(1,1,1),seg=48):
    me=bpy.data.meshes.new('s');b=bmesh.new();bmesh.ops.create_uvsphere(b,u_segments=seg,v_segments=seg//2,radius=r);b.to_mesh(me);b.free();o=bpy.data.objects.new('s',me);o.location=loc;o.scale=sc;link(o,p);me.materials.append(m);smooth(o);return o
def ribbon(pts,w,m,p=None,loc=(0,0,0),rot=(0,0,0),taper=None,th=.004,dir=Vector((0,1,0)),res=14):
    # smooth strip through pts, wide along dir (or per-point direction)
    P=[Vector(q) for q in pts];out=[]
    for i in range(len(P)-1):
        a,b,c,d=P[max(i-1,0)],P[i],P[i+1],P[min(i+2,len(P)-1)]
        for k in range(res):
            t=k/res;out.append(.5*((2*b)+(c-a)*t+(2*a-5*b+4*c-d)*t*t+(3*b-a-3*c+d)*t**3))
    out.append(P[-1]);n=len(out);vs=[];fs=[];K=6
    for i,q in enumerate(out):
        u=i/(n-1);ww=w*(taper(u) if taper else 1);dd=dir(u) if callable(dir) else dir
        for k in range(K+1):
            s=k/K-.5;vs.append(q+dd*ww*s+Vector((0,0,1))*(.03*ww*math.cos(s*math.pi)))
    for i in range(n-1):
        for k in range(K):a=i*(K+1)+k;fs.append((a,a+1,a+K+2,a+K+1))
    me=bpy.data.meshes.new('r');me.from_pydata(vs,[],fs);me.materials.append(m);o=bpy.data.objects.new('r',me);o.location=loc;o.rotation_euler=[math.radians(a) for a in rot];link(o,p);smooth(o);s=o.modifiers.new('so','SOLIDIFY');s.thickness=th;s=o.modifiers.new('s','SUBSURF');s.levels=s.render_levels=1;return o
def bow(s,m,loc,p=None,rot=(0,0,0)):
    g=empty(loc,rot,s,p);tp=lambda u:.42+.58*math.sin(math.pi*u)**.7
    for k,(a,l,h) in enumerate([(12,1,.62),(168,1,.62),(-32,.82,.8),(212,.82,.8)]):
        q=empty((0,0,.02*k),(0,0,a),1,g);ribbon([(0,0,.05),(.35*l,0,h*.55),(.75*l,0,h*.95),(1.05*l,0,h*.62),(.85*l,0,.16),(.4*l,0,.05),(0,0,.04)],.36,m,q,taper=tp)
    for a,l in[(-62,1.25),(-118,1.35)]:
        q=empty((0,0,0),(0,0,a),1,g);ribbon([(0,0,.06),(.3*l,.02,.14),(.7*l,-.05,.03),(1.0*l,.06,.09),(1.25*l,0,.02)],.3,m,q,taper=lambda u:.45+.55*min(1,u*2.5))
    o=ribbon([(-.13,0,.03),(-.12,0,.2),(0,0,.27),(.12,0,.2),(.13,0,.03)],.3,m,g,th=.02);return g
def gift(w,d,h,paper,rib,loc,p=None,rz=0,bs=.55,lid=True,bw=.16):
    g=empty(loc,(0,0,rz),1,p);box(w,d,h*.8,paper,(0,0,h*.4),g,.012)
    box(w*1.035,d*1.035,h*.24,paper,(0,0,h*.88),g,.012);e=.008
    box(bw,d+e,h*.8,rib,(0,0,h*.4),g,.004);box(w+e,bw,h*.8,rib,(0,0,h*.4),g,.004)
    box(bw,d*1.035+e,h*.24+e,rib,(0,0,h*.88),g,.004);box(w*1.035+e,bw,h*.24+e,rib,(0,0,h*.88),g,.004)
    if bs:bow(bs,rib,(0,0,h+.005),g,(0,0,28))
    return g
def book(w,h,t,cover,pages,loc,p=None,rot=(0,0,0),front=None):
    g=empty(loc,rot,1,p);c=.018
    box(w,h,c,cover,(0,0,c/2),g,.006);box(w,h,c,cover,(0,0,t-c/2),g,.006);box(w-.05,h-.05,t-2*c,pages,(.005,0,t/2),g,.004)
    s=lathe([(t/2,-h/2),(t/2,h/2)],cover,(-w/2+.004,0,t/2),g,(90,0,0),48);s.modifiers.clear();s.scale=(.55,1,1)
    if front:
        me=bpy.data.meshes.new('f');a,b=w/2-.004,h/2-.004;me.from_pydata([(-a,-b,0),(a,-b,0),(a,b,0),(-a,b,0)],[],[(0,1,2,3)]);uv=me.uv_layers.new();[setattr(uv.data[i],'uv',q) for i,q in enumerate([(0,0),(1,0),(1,1),(0,1)])];me.materials.append(front);o=bpy.data.objects.new('f',me);o.location=(0,0,t+.0012);link(o,g)
    return g
def potli(s,cloth,trim,cord,loc,p=None,rz=0):
    g=empty(loc,(0,0,rz),s,p);pr=[(.02,0),(.3,.0),(.44,.06),(.52,.2),(.5,.38),(.38,.55),(.22,.67),(.13,.73),(.12,.76),(.16,.82),(.26,.92),(.33,1.0),(.36,1.04)]
    pk=random.random()*6
    f=lambda a,t:(.02+.16*max(0,(t-.3))**1.1)*math.sin(a*17+pk)+.03*math.sin(a*5+pk+t*4)
    lathe(pr,cloth,(0,0,0),g,seg=272,fold=f);o=lathe([(.333,1.005),(.362,1.045),(.367,1.04),(.338,1.0)],trim,(0,0,0),g,seg=272,fold=lambda a,t:f(a,.98))
    lathe([(.505,.17),(.522,.2),(.52,.25),(.506,.29)],trim,(0,0,0),g,seg=272,fold=lambda a,t:f(a,.27)+.006)
    for z in(.735,.765):
        q=lathe([(.145+.02*math.cos(b),z+.02*math.sin(b)) for b in [i*math.pi/4 for i in range(9)]],cord,(0,0,0),g)
    for sx in(-1,1):
        ribbon([(.1*sx,-.13,.75),(.2*sx,-.3,.66),(.27*sx,-.46,.42),(.24*sx,-.53,.2)],.025,cord,g,th=.022);sph(.042,trim,(.24*sx,-.53,.17),g);lathe([(.012,.0),(.035,-.03),(.045,-.13),(.0,-.13)],cord,(.24*sx,-.53,.15),g)
    return g
def fur(o,m,n,l,rad=.0025):
    o.data.materials.append(m);x=o.modifiers.new('h','PARTICLE_SYSTEM');s=x.particle_system.settings;s.type='HAIR';s.count=n;s.hair_length=l;s.hair_step=3;s.child_type='INTERPOLATED';s.child_percent=6;s.rendered_child_count=14;s.roughness_1=.03;s.roughness_2=.06;s.roughness_endpoint=.03;s.clump_factor=.25;s.root_radius=1;s.tip_radius=.3;s.radius_scale=rad;s.material=len(o.data.materials);s.brownian_factor=l*.25
def teddy(s,skin,hair,pad,eye,rib,loc,p=None,rz=0):
    g=empty(loc,(0,0,rz),s,p)
    for r,l,sc,n in[(.4,(0,0,.42),(1,.88,1.08),5200),(.34,(0,-.02,1.02),(1.05,.95,.95),4300),(.13,(-.27,0,1.3),(1,.6,1),900),(.13,(.27,0,1.3),(1,.6,1),900),(.155,(-.42,-.12,.56),(.85,.85,1.55),1500),(.155,(.42,-.12,.56),(.85,.85,1.55),1500),(.19,(-.26,-.38,.17),(.9,1.45,.9),2000),(.19,(.26,-.38,.17),(.9,1.45,.9),2000)]:
        o=sph(r,skin,l,g,sc,32);fur(o,hair,n,.05)
        if l[2]==.56:o.rotation_euler=(math.radians(28),math.radians(-22 if l[0]<0 else 22),0)
    o=sph(.155,pad,(0,-.3,.95),g,(1.1,.75,.85),32)
    for x in(-.26,.26):sph(.11,pad,(x,-.625,.17),g,(1,.28,1),32)
    for x in(-.125,.125):sph(.05,eye,(x*1.05,-.352,1.12),g)
    sph(.05,eye,(0,-.425,1.0),g,(1.3,.7,.85));bow(.3,rib,(0,-.33,.72),g,(80,0,0));return g
def train(m,loc,p=None,rz=0,s=1):
    g=empty(loc,(0,0,rz),s,p);W=m
    def wh(xs,g,r=.13):
        for x in xs:
            for y in(-.25,.25):cyl(r,.07,W['wheel'],(x,y,r),g,(90,0,0),.015);cyl(.035,.09,W['peg'],(x,y*1.02,r),g,(90,0,0),.01)
    box(1.1,.4,.1,W['base'],(0,0,.21),g,.02);cyl(.19,.62,W['a'],(.18,0,.46),g,(0,90,0),.03);cyl(.055,.07,W['peg'],(.52,0,.46),g,(0,90,0),.015);box(.36,.42,.5,W['b'],(-.32,0,.5),g,.03);box(.46,.5,.05,W['base'],(-.32,0,.78),g,.02);box(.18,.426,.17,W['dark'],(-.32,0,.6),g,.03);lathe([(.0,0),(.05,0),(.055,.12),(.085,.2),(.085,.23),(.0,.23)],W['base'],(.32,0,.63),g);sph(.06,W['peg'],(.08,0,.66),g);wh([-.35,.02,.38],g)
    for i,k in enumerate(['c','a']):
        q=empty((-1.05-i*1.0,0,0),(0,0,0),1,g);box(.8,.4,.1,W['base'],(0,0,.21),q,.02);box(.76,.38,.18,W[k],(0,0,.33),q,.02);wh([-.24,.24],q);cyl(.02,.24,W['peg'],(.5,0,.2),q,(0,90,0),.005)
    return g
def stacker(cols,peg,loc,p=None,s=1):
    g=empty(loc,(0,4,0),s,p);cyl(.42,.08,peg,(0,0,.04),g);cyl(.05,1.0,peg,(0,0,.55),g)
    for i,c in enumerate(cols):
        R=.36-.045*i;o=lathe([(R-.13+.13*math.cos(a)-0,.17+i*.165+.082*math.sin(a)) for a in [k*math.pi/8 for k in range(17)]],c,(0,0,0),g)
    sph(.09,cols[0],(0,0,1.1),g);return g
def area(loc,target,size,power,col=(1,1,1),sy=None):
    l=bpy.data.lights.new('a','AREA');l.energy=power;l.size=size;l.color=col
    if sy:l.shape='RECTANGLE';l.size_y=sy
    o=bpy.data.objects.new('a',l);o.location=loc;o.rotation_euler=(Vector(target)-Vector(loc)).to_track_quat('-Z','Y').to_euler();return link(o)
def render(path,w,h,spp,cam,tgt,lens,focus,f=2.8,shift=(0,0),world=((.05,.05,.06),1),exp=0,look='AgX - Medium High Contrast'):
    s=bpy.context.scene;c=bpy.data.cameras.new('c');c.lens=lens;c.sensor_fit='HORIZONTAL' if w>h else 'VERTICAL';c.sensor_height=24 if w>h else 36;c.shift_x,c.shift_y=shift;c.dof.use_dof=True;c.dof.aperture_fstop=f;o=bpy.data.objects.new('c',c);o.location=cam;o.rotation_euler=(Vector(tgt)-Vector(cam)).to_track_quat('-Z','Y').to_euler();link(o);s.camera=o;c.dof.focus_distance=(Vector(focus)-Vector(cam)).length
    wd=bpy.data.worlds.new('w');s.world=wd;wd.use_nodes=True;wd.node_tree.nodes['Background'].inputs[0].default_value=(*world[0],1);wd.node_tree.nodes['Background'].inputs[1].default_value=world[1]
    s.render.engine='CYCLES';y=s.cycles;y.device='CPU';y.samples=spp;y.use_adaptive_sampling=True;y.adaptive_threshold=.03;y.use_denoising=True;y.denoiser='OPENIMAGEDENOISE';y.max_bounces=7;y.sample_clamp_indirect=6;y.caustics_reflective=y.caustics_refractive=False
    s.view_settings.view_transform='AgX'
    try:s.view_settings.look=look
    except Exception as e:print(e)
    s.view_settings.exposure=exp;s.render.resolution_x,s.render.resolution_y=w,h;s.render.image_settings.file_format='JPEG';s.render.image_settings.quality=94;s.render.filepath=path;bpy.ops.render.render(write_still=True)
