# Joins the two rendered parts into one numbered row of WebP pictures. args: part1 part2 out quality
import sys,os
from glob import glob
from concurrent.futures import ThreadPoolExecutor
from PIL import Image
a,b,out,q=sys.argv[1],sys.argv[2],sys.argv[3],int(sys.argv[4]);os.makedirs(out,exist_ok=True)
A=sorted(glob(a+'/*.jpg'));B=sorted(glob(b+'/*.jpg'))
row=[(p,None,0) for p in A]+[(A[-1],B[0],k/4) for k in(1,2,3)]+[(p,None,0) for p in B]   # three pictures melt the glow into the shop
def one(n):
    p,r,k=row[n];im=Image.open(p).convert('RGB')
    if r:im=Image.blend(im,Image.open(r).convert('RGB'),k)
    im.save(f'{out}/{n:03d}.webp',quality=q,method=6)
with ThreadPoolExecutor(4) as x:list(x.map(one,range(len(row))))
print(len(row),sum(os.path.getsize(f) for f in glob(out+'/*.webp'))/1e6,'MB')
