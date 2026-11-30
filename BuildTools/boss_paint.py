from pathlib import Path
import tempfile
import numpy as np
from scipy.ndimage import gaussian_filter
from PIL import Image,ImageDraw
D=Path(tempfile.gettempdir())
h=Image.new('L',(2048,2048),150)
mark=Image.new('L',h.size)
d=ImageDraw.Draw(h)
for x in range(0,2048,512):
 for y in range(0,2048,512):
  pts=[(31,28),(397,28),(481,112),(481,434),(430,485),(61,485),(31,455),(31,28)]
  d.line([(x+a,y+b) for a,b in pts],45,width=5)
  for a,b in [(55,51),(456,136),(84,460),(416,460)]:
   d.ellipse((x+a-7,y+b-7,x+a+7,y+b+7),184,outline=62,width=2)
   d.line((x+a-3,y+b+1,x+a+3,y+b-1),74,width=2)
  if (x+y)%1024==0:
   for j in range(3):
    a=x+90+j*18
    ImageDraw.Draw(mark).polygon([(a,y+45),(a+9,y+45),(a+23,y+68),(a+14,y+68)],1+(x//512)%2)
h=gaussian_filter(np.asarray(h,dtype='f'),1)
grain=np.random.default_rng(19).normal(0,1,h.shape).astype('f')
dirt=gaussian_filter(grain,12,mode='wrap')*32
edge=gaussian_filter(h,6)-h
chip=(edge < -3.8)&(grain+dirt>1.65)
for key,base in [('slate',[74,82,92]),('ceramic',[156,164,174])]:
 rgb=np.broadcast_to(np.array(base,dtype='f'),(*h.shape,3)).copy()
 rgb[np.array(mark)==1]=[200,50,38]
 rgb[np.array(mark)==2]=[217,155,38]
 rgb[chip]=[174,182,188]
 rgb+=((h-150)*.36+grain*1.4+dirt*4+np.minimum(edge,0)*.32)[:,:,None]
 Image.fromarray(np.clip(rgb,0,255).astype('B')).save(D/(key+'.png'))
 rough=np.clip((118 if key=='slate' else 160)+dirt*10+grain*4+(150-h)*.4,0,255)
 metal=np.where(chip,245,196 if key=='slate' else 38)
 Image.fromarray(np.stack((np.full_like(h,255),rough,metal),2).astype('B')).save(D/(key+'-mr.png'))
dy,dx=np.gradient(h*.055+grain*.035)
normal=np.stack((-dx,dy,np.ones_like(h)),2)
normal/=np.linalg.norm(normal,axis=2,keepdims=True)
Image.fromarray(((normal*.5+.5)*255).astype('B')).save(D/'boss-panel-normal.png')
