from lib import *
# Sample product pictures. args: potli|book|teddy size samples out cover-picture
what,S,SPP,OUT=sys.argv[1],int(sys.argv[2]),int(sys.argv[3]),sys.argv[4];reset()
red=mat('satin','#b3161f',.3,Sheen_Weight=.3,Anisotropic=.6);gold=mat('gold','#d9a441',.28,Metallic=1.0)
box(30,20,.1,mat('floor','#dfe5e1',.6),(0,4,-.05),r=.001);box(30,.1,14,mat('back','#dfe5e1',.9),(0,3.2,6),r=.001)
cyl(1.25,.3,mat('pl','#2b5047',.55),(0,0,.15),b=.03,seg=128)
silk=lambda n,c:bump(mat(n,c,.38,Sheen_Weight=.6,Sheen_Roughness=.4,Anisotropic=.3),420,.12,dist=.003)
if what=='potli':
    for c,x,y,s,r in[('#8e2147',-.55,.25,.9,10),('#1f5a52',.55,.3,.88,-20),('#d9962b',.02,-.5,.82,35)]:potli(s,silk(c,c),gold,gold,(x,y,.3),rz=r)
if what=='book':
    navy=bump(mat('navy','#1d2f4e',.6),300,.08);pages=bump(mat('pages','#f3ead6',.85),60,.5,kind='wave',dist=.004,stretch=(.01,.01,6))
    g=empty((0,.1,.31),(80,0,14));book(1.12,1.6,.12,navy,pages,(0,.8,0),g,front=imgmat('cover',sys.argv[5]))
if what=='teddy':
    teddy(1.02,mat('skin','#8a5a34',.9),mat('hair','#b07a48',.75,Sheen_Weight=.4),bump(mat('pad','#e9d3ae',.9),200,.2),mat('eye','#120c08',.08),red,(0,.1,.3),rz=10)
area((-4,-4,5),(0,0,.8),2.2,480,(1,.93,.84));area((4.5,-3,3),(0,0,.8),3,170,(.85,.93,1));area((1,2.8,4),(0,0,.9),1.5,160)
render(OUT,S,S,SPP,(0,-7.2,2.3),(0,0,.88),84,(0,-.4,.9),8,(0,0),((.7,.75,.8),.5),.1)
