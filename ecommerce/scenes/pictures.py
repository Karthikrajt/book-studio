# Turns the cut-out pictures of things.py into WebP for the page, and lays the loose clouds in one row (cloud-edge.webp).
# args: folder of things.py, public folder of the page
import sys
from PIL import Image,ImageFilter
import random,glob,os
P=sys.argv[2]+'/';O=P+'pictures/';os.makedirs(O,exist_ok=True)
for n in 'potli mini-potli book teddy rings train gift cloud-1 cloud-2 cloud-3'.split():
    im=Image.open(f'{sys.argv[1]}/{n}.png')
    if 'cloud' in n: im=im.crop(im.getbbox())
    else:
        w,h=im.size;e=Image.new('L',(w,h));e.putdata([min(255,int(min(x,y,w-1-x,h-1-y)*4)) for y in range(h) for x in range(w)]);from PIL import ImageChops;im.putalpha(ImageChops.multiply(im.getchannel('A'),e))
    im.save(O+n+'.webp',quality=82,alpha_quality=88,method=6);print(n,im.size,os.path.getsize(O+n+'.webp')//1000)
cs=[Image.open(f'{sys.argv[1]}/cloud-{k}.png').crop(Image.open(f'{sys.argv[1]}/cloud-{k}.png').getbbox()) for k in(1,2,3)]
W,H=1400,220;s=Image.new('RGBA',(W,H));r=random.Random(3);x=0;i=0
items=[]
for row in range(2):
    for k in range(13):items.append((k*W/13+row*54+r.uniform(-15,15),(30 if row==0 else 70)+r.uniform(-14,18),r.uniform(.3,.42)))
items += [(-10, 40, .44), (30, 62, .4)]   # closes the gap where the row starts again
for x,y,z in items:
    c=r.choice(cs);c=c.resize((int(c.width*z),int(c.height*z)),3)
    if r.random()<.5:c=c.transpose(0)
    for dx in(-W,0,W):
        q=Image.new('RGBA',(W,H));q.paste(c,(int(x+dx-c.width/2),int(y)));s=Image.alpha_composite(s,q)
# the lower part runs out into the page's white
px=s.load()
w=Image.new('RGBA',(W,H),(253,250,252,255));m=Image.new('L',(1,H));[m.putpixel((0,y),max(0,min(255,int((y-56)/34*255)))) for y in range(H)]
s=Image.composite(w,s,m.resize((W,H)));s.save(O+'cloud-edge.webp',quality=80,alpha_quality=90,method=6);print('edge',os.path.getsize(O+'cloud-edge.webp')//1000)
