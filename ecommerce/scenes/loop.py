# Makes a film loop without a visible join: it goes from A to B and softly back. args: film A B out width height. Needs ffmpeg and opencv.
import cv2,sys,math,subprocess
src,a,b,out,w,h=sys.argv[1],float(sys.argv[2]),float(sys.argv[3]),sys.argv[4],int(sys.argv[5]),int(sys.argv[6])
subprocess.run(f'ffmpeg -y -v error -ss {a} -t {b-a+.1} -i {src} -vf minterpolate=fps=48:mi_mode=mci:mc_mode=aobmc:vsbmc=1 -c:v libx264 -preset ultrafast -crf 10 {out}.tmp.mp4',shell=True,check=True)
c=cv2.VideoCapture(out+'.tmp.mp4');f=[]
while 1:
    ok,x=c.read()
    if not ok:break
    f.append(x)
m=int((b-a)*48)-1;half=int((b-a)*math.pi/2/1.15*24);print(len(f),m,half*2/24)
p=subprocess.Popen(f'ffmpeg -y -v error -f rawvideo -pix_fmt bgr24 -s {w}x{h} -r 24 -i - -c:v libx264 -preset slow -crf 26 -pix_fmt yuv420p -movflags +faststart -an {out}'.split(),stdin=subprocess.PIPE)
for i in range(half*2):p.stdin.write(f[min(len(f)-1,round(m*(1-math.cos(math.pi*i/half))/2))].tobytes())
p.stdin.close();p.wait()
