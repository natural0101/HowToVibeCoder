"""Replace only existing numeric glyph boxes on F1 lift albedo/emission, all locales."""
import os
for k in ['OMP_NUM_THREADS','OPENBLAS_NUM_THREADS','MKL_NUM_THREADS']:os.environ[k]='2'
from pathlib import Path
import math,json,hashlib
from PIL import Image,ImageDraw,ImageFont,ImageChops
import numpy as np
import argparse
parser=argparse.ArgumentParser();parser.add_argument('--project',type=Path,required=True);parser.add_argument('--output',type=Path,required=True);parser.add_argument('--work',type=Path,required=True)
args=parser.parse_args();R=args.project.resolve();O=args.output.resolve();S=Path(__file__).parent;REPORT=args.work.resolve();REPORT.mkdir(parents=True,exist_ok=True)
if O==R/'Assets' or R/'Assets' in O.parents:raise ValueError('Output inside Assets refused')
scope={'__file__':str(S/'raster_sources/lift_generate.py'),'__name__':'recipe'};exec(compile((S/'raster_sources/lift_generate.py').read_text(encoding='utf-8-sig'),'lift_recipe','exec'),scope)
font=R/'Assets/Fonts/Podkova-ExtraBold.ttf';orig={k:Image.open(R/'Assets/Models/_CompressedTextures'/p).convert('RGB') for k,p in scope['FILES'].items()}
records=[]
marquee_box=(270,120,480,275);blank,quality=scope['background'](orig['marquee'],marquee_box,False)
alpha=scope['alpha_from_original'](orig['marquee'],blank,marquee_box,(248,234,198));glow=scope['fitted_glow'](orig['marquee_em'],marquee_box,alpha)
mask,label=scope['text_mask']((210,155),'01',font,150,(180,120),(373-270,196-120))
number_patches=[]
for i in range(12):
 a=math.radians(171-i*162/11);x=1024+710*math.cos(a);y=963-710*math.sin(a);box=(round(x-48),round(y-31),round(x+48),round(y+31))
 bg,q=scope['background'](orig['dial'],box,True)
 m,l=scope['text_mask']((box[2]-box[0],box[3]-box[1]),f'{i+1:02}',font,66,(90,58),(x-box[0],y-box[1]))
 # Existing emissive background is constant inside each numeral's ink rectangle.
 em=np.asarray(orig['dial_em'].crop(box));color=np.median(em.reshape(-1,3),axis=0).astype('uint8');ebg=Image.new('RGB',bg.size,tuple(color));ink=tuple(np.min(em.reshape(-1,3),axis=0).tolist())
 number_patches.append((box,bg,ebg,m,ink));records.append({'number':i+1,'box':box,'backgroundFit':q,'emBackground':color.tolist(),'emInk':ink})
for lang in ['ru','en','zh']:
 for key in ['marquee','marquee_em','dial','dial_em']:
  path=O/f'review_f1_lift_{key}_{lang}.png';before=Image.open(path).convert('RGB');im=before.copy()
  if key=='marquee':im=scope['localized'](im,marquee_box,blank,mask,(248,234,198));boxes=[marquee_box]
  elif key=='marquee_em':im=scope['emission'](im,marquee_box,mask,glow);boxes=[marquee_box]
  else:
   for box,bg,ebg,m,ink in number_patches:im=scope['localized'](im,box,ebg if key=='dial_em' else bg,m,ink if key=='dial_em' else (53,43,31))
   boxes=[p[0] for p in number_patches]
  assert scope['unchanged_outside'](before,im,boxes);im.save(path)
(REPORT/'lift_numeric_receipt.json').write_text(json.dumps({'status':'STAGED_NUMERIC_BOXES_PASS','font':str(font),'marqueeBox':marquee_box,'marqueeFit':quality,'glow':glow,'numbers':records,'outsideBoxesUnchanged':True},indent=2))
print('PASS: 12 F1 albedo/emission files; 01 and12dialnumbers replaced within bounded boxes')
