"""Deterministic, text-box-only F1 lift localization on exact current pixels.
No model edits, GPU, Unity or upper-floor texture writes. Candidate until root review.
"""
import os
for key in ['OMP_NUM_THREADS','OPENBLAS_NUM_THREADS','MKL_NUM_THREADS']:os.environ[key]='2'
from pathlib import Path
import argparse,json,hashlib
import numpy as np
from PIL import Image,ImageDraw,ImageFont,ImageFilter,ImageChops

HERE=Path(__file__).parent
FILES={'marquee':'tex_2109bf77ff8b.png','marquee_em':'tex_7320f92a4060.png','dial':'tex_135f0fe797f1.png','dial_em':'tex_6b51621ff7f8.png'}
BOXES={'title':(580,120,1810,250),'subtitle':(850,250,1510,320),'dial':(930,505,1118,570)}
def sha(path):return hashlib.sha256(path.read_bytes()).hexdigest()

def background(image,box,bright):
    values=np.asarray(image.crop(box),dtype=np.float64);height,width=values.shape[:2];y,x=np.mgrid[-1:1:complex(height),-1:1:complex(width)]
    terms=np.stack([x**i*y**j for i in range(4) for j in range(4-i)],axis=-1).reshape(-1,10)
    rgb=values.reshape(-1,3);selected=(rgb[:,0]>200) if bright else (rgb[:,0]<65)
    # Iteratively remove antialiased ink from background samples; source gradients
    # are smooth, and fitting touches only the declared text rectangle.
    for _ in range(4):
        coeff=np.linalg.lstsq(terms[selected][::3],rgb[selected][::3],rcond=None)[0];fit=terms@coeff
        residual=np.max(np.abs(fit-rgb),axis=1);selected &= residual<1.2
    quality={'backgroundSamples':int(selected.sum()),'retainedBackgroundP99Error':float(np.quantile(residual[selected],.99))}
    if quality['retainedBackgroundP99Error']>1.2 or selected.mean()<.15:raise ValueError('Unreliable local background fit')
    return Image.fromarray(np.uint8(np.clip(np.rint(fit.reshape(height,width,3)),0,255))),quality

def alpha_from_original(image,bg,box,color):
    pix=np.asarray(image.crop(box),dtype=float);base=np.asarray(bg,dtype=float);ink=np.asarray(color,dtype=float)
    alpha=np.clip((pix[:,:,0]-base[:,:,0])/(ink[0]-base[:,:,0]),0,1)
    return Image.fromarray(np.uint8(np.rint(alpha*255)))

def fitted_glow(original,box,alpha):
    target=np.asarray(original.crop(box),dtype=float).reshape(-1,3);a=np.asarray(alpha,dtype=float).reshape(-1)/255;best=None
    for radius in [1,2,3,4,5,6,7,8,9,10,12]:
        blur=np.asarray(alpha.filter(ImageFilter.GaussianBlur(radius)),dtype=float).reshape(-1)/255
        design=np.stack([np.ones_like(a),a,blur],axis=1);coeff=np.linalg.lstsq(design[::3],target[::3],rcond=None)[0]
        error=float(np.mean(np.abs(design@coeff-target)))
        if best is None or error<best[0]:best=(error,radius,coeff)
    if best[0]>2.5:raise ValueError('Cannot reproduce existing glow sufficiently: '+str(best[0]))
    return {'meanAbsoluteError':best[0],'radius':best[1],'coefficients':best[2].tolist()}

def text_mask(size,text,fontpath,font_size,max_ink,center):
    font=ImageFont.truetype(str(fontpath),font_size)
    while True:
        bbox=font.getbbox(text)
        if bbox[2]-bbox[0]<=max_ink[0] and bbox[3]-bbox[1]<=max_ink[1]:break
        font=font.font_variant(size=font.size-1)
    mask=Image.new('L',size);draw=ImageDraw.Draw(mask);x=center[0]-(bbox[2]+bbox[0])/2;y=center[1]-(bbox[3]+bbox[1])/2
    draw.text((x,y),text,font=font,fill=255)
    return mask,{'text':text,'fontSize':font.size,'inkBounds':mask.getbbox()}

def localized(original,box,bg,mask,color):
    out=original.copy();paint=Image.new('RGB',bg.size,color);tile=Image.composite(paint,bg,mask);out.paste(tile,box[:2]);return out

def emission(original,box,mask,model):
    a=np.asarray(mask,dtype=float)/255;b=np.asarray(mask.filter(ImageFilter.GaussianBlur(model['radius'])),dtype=float)/255;c=np.asarray(model['coefficients'])
    result=c[0]+a[:,:,None]*c[1]+b[:,:,None]*c[2];out=original.copy();out.paste(Image.fromarray(np.uint8(np.clip(np.rint(result),0,255))),box[:2]);return out

def unchanged_outside(a,b,boxes):
    delta=ImageChops.difference(a,b)
    for box in boxes:delta.paste((0,0,0),box)
    return all(channel.getbbox() is None for channel in delta.split())

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--project',type=Path,required=True);p.add_argument('--output',type=Path,required=True);a=p.parse_args();project=a.project.resolve();output=a.output.resolve()
    if output==project/'Assets' or project/'Assets' in output.parents:raise ValueError('Output in Assets refused')
    output.mkdir(parents=True,exist_ok=True);source=project/'Assets/Models/_CompressedTextures';fonts=project/'Assets/Fonts'
    hashes={key:sha(source/file) for key,file in FILES.items()};expected=HERE/'source-sha256.json'
    if expected.exists() and json.loads(expected.read_text())!=hashes:raise ValueError('Exact current texture inputs changed')
    images={key:Image.open(source/file).convert('RGB') for key,file in FILES.items()}
    colors={'title':(248,234,198),'subtitle':(214,188,136),'dial':(118,94,58)}
    blanks={};fit={};glow={}
    for key in ['title','subtitle','dial']:
        src=images['dial' if key=='dial' else 'marquee'];blanks[key],fit[key]=background(src,BOXES[key],key=='dial')
        if key!='dial':glow[key]=fitted_glow(images['marquee_em'],BOXES[key],alpha_from_original(src,blanks[key],BOXES[key],colors[key]))
    report={'scope':'F1 textboxes candidate, no Assets/Unity','sourceHashes':hashes,'textBoxes':BOXES,'backgroundFit':fit,'glowFit':glow,'variants':[]}
    for lang in ['en','zh']:
        text={'title':'ENTROPIC — LOBBY' if lang=='en' else '熵能 — 大堂','subtitle':'MOSCOW CITY   TOWER 2000' if lang=='en' else '莫斯科城   2000塔','dial':'FLOOR' if lang=='en' else '楼层'}
        outputs={k:im.copy() for k,im in images.items()};labels=[]
        for key in ['title','subtitle','dial']:
            box=BOXES[key];width,height=box[2]-box[0],box[3]-box[1]
            font=fonts/('NotoSansCJKsc-Bold.otf' if lang=='zh' else ('Onest-Regular.ttf' if key=='subtitle' else 'Onest-Bold.ttf'))
            center={'title':(1184-box[0],188-box[1]),'subtitle':(1184-box[0],280-box[1]),'dial':(1024-box[0],538-box[1])}[key]
            mask,label=text_mask((width,height),text[key],font,{'title':104,'subtitle':42,'dial':46}[key],{'title':(1190,85),'subtitle':(640,42),'dial':(180,46)}[key],center);label['key']=key;labels.append(label)
            name='dial' if key=='dial' else 'marquee';outputs[name]=localized(outputs[name],box,blanks[key],mask,colors[key])
            if key!='dial':outputs['marquee_em']=emission(outputs['marquee_em'],box,mask,glow[key])
        for key,img in outputs.items():
            boxes=[] if key=='dial_em' else [BOXES['dial']] if key=='dial' else [BOXES['title'],BOXES['subtitle']]
            assert unchanged_outside(images[key],img,boxes),'Pixels escaped declared text boxes'
            name='review_f1_lift_'+key.replace('_em','')+('_em' if key.endswith('_em') else '')+'_'+lang+'.png';target=output/name
            if key=='dial_em':target.write_bytes((source/FILES[key]).read_bytes())
            else:img.save(target)
            report['variants'].append({'file':name,'sha256':sha(target),'size':img.size,'unchangedOutsideBoxes':True,'entireEmissionByteIdentical':key=='dial_em','labels':labels})
    expected_outputs=HERE/'expected-png-sha256.json'
    if expected_outputs.exists() and json.loads(expected_outputs.read_text())!={v['file']:v['sha256'] for v in report['variants']}:raise ValueError('Generated candidate pixels differ from frozen outputs')
    (output/'candidate-receipt.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8');print(json.dumps({'status':'CANDIDATE_PIXELS_PASS','files':len(report['variants']),'backgroundFit':fit,'glowFit':glow},indent=2))
if __name__=='__main__':main()
