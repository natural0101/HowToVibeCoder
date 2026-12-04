"""Regenerate six F1 EN/ZH print textures from exact editable drawing recipes.
Windows + Pillow; no Unity, Blender, GPU, network or writes into Assets.
"""
from pathlib import Path
import argparse,json,math,random,re,subprocess,tempfile,hashlib,types
from PIL import Image,ImageDraw,ImageFont,ImageFilter

HERE=Path(__file__).parent
def digest(path):return hashlib.sha256(path.read_bytes()).hexdigest()

def generate(project,output):
    project=project.resolve();output=output.resolve()
    if output==project/'Assets' or project/'Assets' in output.parents:raise ValueError('Output inside Assets refused')
    output.mkdir(parents=True,exist_ok=True)
    recipes=json.loads((HERE/'recipes.json').read_text(encoding='utf-8'))
    translations=json.loads((HERE/'translations.json').read_text(encoding='utf-8'))
    font_dir=project/'Assets/Fonts';cjk=font_dir/'NotoSansCJKsc-Bold.otf'
    if not cjk.is_file():raise FileNotFoundError(cjk)
    records=[];hashes={}
    for language,index in [('en',0),('zh',1)]:
        state={'kind':'whiteboard','panel':'front'}
        class DrawProxy:
            def __init__(self,img,*a,**kw):self.draw=ImageDraw.Draw(img,*a,**kw)
            def __getattr__(self,key):return getattr(self.draw,key)
            def text(self,xy,caption,*a,**kw):
                original=caption;caption=translations.get(caption,[caption,caption])[index]
                if re.search('[А-Яа-яЁё]',caption):raise ValueError('Untranslated '+caption)
                font=kw['font'];x,y=xy
                if language=='zh':font=ImageFont.truetype(str(cjk),font.size)
                if state['kind']=='sticky':width=206;height=45
                elif state['panel']=='back':
                    width=300 if y<356 else 900;height=34 if y==382 else 32
                    if y==16:width=950
                else:
                    width=980-x;height=26
                    if (x,y)==(34,16):width=330;height=36
                    elif (x,y)==(480,16):width=500;height=36
                    elif x==52:width=182
                    elif x==344:width=224
                    elif x==602:width=64;height=24
                    elif x in (696,692):width=192;height=34 if y==84 else 25
                    elif x==514:width=250;height=24
                    elif x==54:width=210
                    elif x==420:width=270 if y<318 else 524;height=22
                    elif x==704:width=180;height=22
                    elif x==44:width=270
                    elif x==224:width=150;height=30
                    elif x==238:width=95
                    elif x==416:width=430 if y>=404 else 525;height=28
                while True:
                    box=font.getbbox(caption)
                    if box[2]-box[0]<=width and box[3]-box[1]<=height:break
                    if font.size<=10:raise ValueError('Unfittable '+caption)
                    font=font.font_variant(size=font.size-1)
                # Preserve authored draw origin, matching the original Pillow recipe.
                kw['font']=font;self.draw.text(xy,caption,*a,**kw)
                bbox=self.draw.textbbox(xy,caption,font=font)
                records.append({'language':language,'kind':state['kind'],'panel':state['panel'],'source':original,'text':caption,'bbox':bbox,'maxWidth':width,'size':font.size})
        namespace={'math':math,'random':random,'Path':Path,'Image':Image,'ImageDraw':types.SimpleNamespace(Draw=DrawProxy),'ImageFont':ImageFont,'ImageFilter':ImageFilter,'OUT_DIR':output}
        exec(compile(recipes['whiteboardPython'],'editable-whiteboard-recipe','exec'),namespace)
        front=namespace['gen_whiteboard_front_panel']();state['panel']='back';back=namespace['gen_whiteboard_back_panel']()
        board=Image.new('RGB',(1024,1024));board.paste(front,(0,0));board.paste(back,(0,512))
        target=output/f'review_f1_whiteboard_{language}.png';board.save(target);hashes[target.name]=digest(target)
        state['kind']='sticky';namespace['gen_sticky_notes_atlas']()
        target=output/f'review_f1_sticky_{language}.png';(output/'sticky_notes_atlas.png').replace(target);hashes[target.name]=digest(target)

    # Execute exact GDI drawing recipe with only text calls removed. All non-text
    # artwork (paper fibres, frame line, red sun and tower) remains byte-equivalent.
    with tempfile.TemporaryDirectory(prefix='htvc-f1-poster-') as name:
        work=Path(name);background=work/'background.png';script=work/'draw.ps1'
        ps=recipes['posterPowerShell'].replace('__OUTPUT_PNG__',str(background))
        ps='\n'.join(line for line in ps.splitlines() if not line.lstrip().startswith('$g.DrawString('))
        script.write_text(ps,encoding='utf-8-sig')
        subprocess.run(['powershell','-NoProfile','-ExecutionPolicy','Bypass','-File',str(script)],check=True,timeout=120,capture_output=True)
        base=Image.open(background).convert('RGB')
        for language in ['en','zh']:
            poster=base.copy();draw=ImageDraw.Draw(poster)
            texts=(['ENTROPY JSC   MOSCOW CITY','WE WORK','FOR OPTIONS','Paid after core release. Breaks require HR approval.','INV. 1998-01   HR & TAROT   FLOOR 01'] if language=='en' else ['熵股份公司   莫斯科城','工作只为','股票期权','核心发布后发薪。休息须经人力资源部批准。','资产编号 1998-01   人事与塔罗部   1楼'])
            specs=[((40,56,472,84),16,(88,82,74),'Georgia'),((36,424,476,492),58,(24,26,31),'Arial'),((36,488,476,556),58,(162,28,38),'Arial'),((44,578,468,608),15,(88,82,74),'Georgia'),((44,622,468,646),13,(88,82,74),'Consolas')]
            for caption,(box,size,color,family) in zip(texts,specs):
                fontpath=cjk if language=='zh' else Path('C:/Windows/Fonts')/({'Georgia':'georgiab.ttf','Arial':'arialbd.ttf','Consolas':'consolab.ttf'}[family])
                font=ImageFont.truetype(str(fontpath),size)
                while True:
                    bounds=font.getbbox(caption)
                    if bounds[2]-bounds[0]<=box[2]-box[0] and bounds[3]-bounds[1]<=box[3]-box[1]:break
                    font=font.font_variant(size=font.size-1)
                # Centre actual ink inside the original source's text rectangle.
                x=(box[0]+box[2]-bounds[2]-bounds[0])/2;y=(box[1]+box[3]-bounds[3]-bounds[1])/2
                draw.text((x,y),caption,font=font,fill=color)
                records.append({'language':language,'kind':'poster','text':caption,'bbox':draw.textbbox((x,y),caption,font=font),'container':box,'size':font.size})
            target=output/f'review_f1_poster_{language}.png';poster.save(target);hashes[target.name]=digest(target)
    (output/'layout-receipt.json').write_text(json.dumps(records,ensure_ascii=False,indent=2),encoding='utf-8')
    expected=HERE/'expected-png-sha256.json'
    if expected.exists() and json.loads(expected.read_text())!=hashes:raise ValueError('Generated PNG hashes differ from approved recipe output')
    print(json.dumps({'pngs':len(hashes),'textDraws':len(records),'hashes':hashes},indent=2))
    return hashes

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--project',type=Path,default=HERE.parents[2]);p.add_argument('--output',type=Path,required=True);a=p.parse_args();generate(a.project,a.output)
