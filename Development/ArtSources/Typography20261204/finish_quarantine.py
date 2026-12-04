"""Text-only quarantine cleanup preserving exact warning triangles and border pixels."""
from pathlib import Path
import json
import numpy as np
from PIL import Image,ImageDraw,ImageFont,ImageFilter
import argparse
parser=argparse.ArgumentParser();parser.add_argument('--project',type=Path,required=True);parser.add_argument('--output',type=Path,required=True);parser.add_argument('--work',type=Path,required=True)
args=parser.parse_args();R=args.project.resolve();O=args.output.resolve();S=Path(__file__).parent;REPORT=args.work.resolve();REPORT.mkdir(parents=True,exist_ok=True)
if O==R/'Assets' or R/'Assets' in O.parents:raise ValueError('Output inside Assets refused')
scope={'__file__':str(S/'raster_sources/lift_generate.py'),'__name__':'recipe'};exec(compile((S/'raster_sources/lift_generate.py').read_text(encoding='utf-8-sig'),'fit','exec'),scope)
source=Image.open(R/'Assets/Art/Decals/decal_quarantine_glass.png').convert('RGB');boxes=[(155,198,869,276),(125,280,902,330)];blanks=[];proof=[]
for b in boxes:
 pixels=np.asarray(source.crop(b),dtype=float);h,w=pixels.shape[:2]
 top=np.median(pixels[:7],axis=0);bottom=np.median(pixels[-7:],axis=0)
 t=np.linspace(0,1,h)[:,None,None];fit=top[None,:,:]*(1-t)+bottom[None,:,:]*t
 fitted=Image.fromarray(np.uint8(np.clip(np.rint(fit),0,255)))
 ink=(pixels[:,:,0]>150)&(pixels[:,:,1]>120)
 mask=Image.fromarray(np.uint8(ink*255)).filter(ImageFilter.MaxFilter(15))
 blank=Image.composite(fitted,source.crop(b),mask)
 blanks.append(blank);proof.append({'mode':'per-column clean top/bottom strip interpolation','topBottomSamples':7,'oldInkDilation':15})
labels={'ru':['ЗАКРЫТО: КАРАНТИН','ЗОНА ОГРАНИЧЕННОГО ДОСТУПА   ПРОТОКОЛ СБ'],'en':['CLOSED: QUARANTINE','RESTRICTED AREA   SECURITY PROTOCOL'],'zh':['封闭：隔离区','限制通行区域   安保协议']}
for lang,lines in labels.items():
 im=source.copy()
 for i,(box,blank,text) in enumerate(zip(boxes,blanks,lines)):
  path=R/'Assets/Fonts'/('NotoSerifCJKsc-Regular.otf' if lang=='zh' else 'Podkova-ExtraBold.ttf' if i==0 else 'Podkova-SemiBold.ttf');font=ImageFont.truetype(str(path),49 if i==0 else 26)
  maxw,maxh=box[2]-box[0]-12,box[3]-box[1]-12
  while font.getbbox(text)[2]-font.getbbox(text)[0]>maxw or font.getbbox(text)[3]-font.getbbox(text)[1]>maxh:font=font.font_variant(size=font.size-1)
  mask,label=scope['text_mask'](blank.size,text,path,font.size,(maxw,maxh),(512-box[0],(236 if i==0 else 306)-box[1]))
  tile=Image.composite(Image.new('RGB',blank.size,(246,206,108) if i==0 else (242,232,208)),blank,mask);im.paste(tile,box[:2])
 assert scope['unchanged_outside'](source,im,boxes)
 # Preserve original alpha, including exact warning triangles and banner edges.
 rgba=im.convert('RGBA');rgba.putalpha(Image.open(R/'Assets/Art/Decals/decal_quarantine_glass.png').convert('RGBA').getchannel('A'));rgba.save(O/f'decal_quarantine_glass_{lang}.png')
(REPORT/'quarantine_text_receipt.json').write_text(json.dumps({'boxes':boxes,'fit':proof,'outsideBoxesUnchanged':True,'alphaUnchanged':True},indent=2));print('PASS quarantine glyphboxes only, original triangles/borders/alpha unchanged')
