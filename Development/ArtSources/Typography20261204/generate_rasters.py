"""CPU-only staged typography replay. Each group isolated; never writes product Assets."""
import os
for k in ['OMP_NUM_THREADS','OPENBLAS_NUM_THREADS','MKL_NUM_THREADS','NUMEXPR_NUM_THREADS']:os.environ[k]='2'
from pathlib import Path
import sys,json,re,ast,io,math,random,shutil,hashlib,types
from PIL import Image,ImageDraw,ImageFont,ImageFilter
import argparse
parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument('group',choices=['upper','world','props','lift','print','legacy','hr','upper_dial','extra'])
parser.add_argument('--project',type=Path,required=True)
parser.add_argument('--output',type=Path,required=True)
parser.add_argument('--work',type=Path,required=True)
args=parser.parse_args();ROOT=args.project.resolve();OUT=args.output.resolve();HERE=args.work.resolve()
if OUT==ROOT/'Assets' or ROOT/'Assets' in OUT.parents:raise ValueError('Output inside Assets refused')
SRC=Path(__file__).parent/'raster_sources';OUT.mkdir(parents=True,exist_ok=True);HERE.mkdir(parents=True,exist_ok=True)
GROUP=args.group;WORK=HERE/'raster_work'/GROUP;WORK.mkdir(parents=True,exist_ok=True)
FONT=ROOT/'Assets/Fonts';draws=[];loads=[]
original_font=ImageFont.truetype;original_text=ImageDraw.ImageDraw.text

def selected(path):
 name=Path(str(path)).name.lower()
 if name.startswith('sourcecodepro'):return SRC/'fonts'/Path(str(path)).name
 if name.startswith(('bitter-','podkova-','sourcesans3-','notoserif')):return FONT/Path(str(path)).name
 technical=GROUP in ['upper','world','props','lift','upper_dial','hr','extra']
 if 'cjk' in name:return FONT/('NotoSerifCJKsc-Regular.otf' if technical else 'NotoSerifCJKsc-Bold.otf')
 if technical:
  return FONT/('Podkova-ExtraBold.ttf' if any(x in name for x in ['extrabold','russo','unbounded','arialbd']) else 'Podkova-SemiBold.ttf')
 if any(x in name for x in ['semibold','georgiab','segoeprb','comicbd']):return FONT/'Bitter-SemiBold.ttf'
 if any(x in name for x in ['bold','russo','arialbd','calibrib','segoeuib']):return FONT/'Bitter-Black.ttf'
 return FONT/'Bitter-Medium.ttf'

def fontload(path,size=10,*a,**kw):
 target=selected(path);loads.append(target.name)
 return original_font(str(target),size,*a,**kw)
ImageFont.truetype=fontload

def draw_text(self,xy,text,*a,**kw):
 font=kw.get('font')
 if font is not None:
  if 'NotoSerif' in str(getattr(font,'path','')):text=text.replace('₽','卢布')
  # Keep complete captions inside their authored image; preserve anchor and draw origin.
  while font.size>9:
   box=self.textbbox(xy,text,font=font,anchor=kw.get('anchor'),stroke_width=kw.get('stroke_width',0))
   if box[0]>=-1 and box[2]<=self._image.width+1:break
   font=font.font_variant(size=font.size-1)
  kw['font']=font
  draws.append({'text':text,'font':Path(str(font.path)).name,'size':font.size,'bounds':self.textbbox(xy,text,font=font,anchor=kw.get('anchor')),'image':self._image.size})
 return original_text(self,xy,text,*a,**kw)
ImageDraw.ImageDraw.text=draw_text

def execute(source,filename,scope=None):
 g={'__file__':str(filename),'__name__':'recipe'};g.update(scope or {});exec(compile(source,str(filename),'exec'),g);return g

def defs(name):
 source=(SRC/name).read_text(encoding='utf-8-sig')
 if name=='vending_extra.py':source=source.replace(' · ','   ')
 tree=ast.parse(source);nodes=[n for n in tree.body if isinstance(n,(ast.Import,ast.ImportFrom,ast.FunctionDef))]
 g={'UNITY':ROOT,'FONT':FONT,'scale':3};exec(compile(ast.Module(body=nodes,type_ignores=[]),name,'exec'),g);return g

def save(im,name):im.save(OUT/name)

if GROUP=='upper':
 base=(SRC/'upper_base.py').read_text(encoding='utf-8-sig');(WORK/'make_screen_art.py').write_text(base,encoding='utf-8')
 s=(SRC/'upper_localize.py').read_text(encoding='utf-8-sig')
 s=s.replace("for lang,index in [('en',0),('zh',1)]:","for lang,index in [('ru',-1),('en',0),('zh',1)]:")
 s=s.replace('if text in lookup:text=lookup[text][index]','if index<0:pass\n  elif text in lookup:text=lookup[text][index]')
 s=s.replace("('Onest-SemiBold.ttf' if lang=='en' else 'NotoSansCJKsc-Bold.otf')","('Onest-SemiBold.ttf' if lang!='zh' else 'NotoSansCJKsc-Bold.otf')")
 execute(s,WORK/'localize_screen_art.py')
 for lang in ['ru','en','zh']:
  for p in (WORK/'localized'/lang).glob('*.png'):shutil.copyfile(p,OUT/f'review_{p.stem}_{lang}.png')
elif GROUP=='world':
 data=json.loads((SRC/'world_recipes.json').read_text(encoding='utf-8'))
 for screen in data['screens']:
  for language,index in [('ru',-1),('en',0),('zh',1)]:
   code=screen['recipe'];extra=screen['extraArgs'][:]
   if index>=0:
    for ru,pair in data['screenTranslations'].items():code=code.replace(ru,pair[index]);extra=[x.replace(ru,pair[index]) for x in extra]
   path=OUT/(screen['key']+'_'+language+'.png');font=FONT/('Onest-SemiBold.ttf' if language!='zh' else 'NotoSansCJKsc-Bold.otf')
   sys.argv=['recipe',str(path),str(font)]+extra;execute(code,WORK/'screen.py')
elif GROUP=='props':
 data=json.loads((SRC/'world_recipes.json').read_text(encoding='utf-8'));trans=data['f1Translations']
 g=defs('remaining.py')
 from typography_prop_overrides import install
 install(g)
 for lang in ['ru','en','zh']:
  for key in ['kyc_placard_unban','kyc_placard_tokens','kyc_placard_access']:save(g['placard'](key,lang),key+'_'+lang+'.png')
  save(g['barricade'](lang),'kyc_barricade_front_'+lang+'.png')
  for key,fn in [('xerox_panel','copier'),('xerox_printed_pass','printedpass'),('bug_terminal_screen','terminal')]:
   if lang!='zh' or fn in ['copier','printedpass']:im=g[fn](lang)
   else:
    old=g['text']
    def zh(im,caption,xy,size,color,lang='ru',anchor='mm',bold=True,maxwidth=None):return old(im,trans.get(caption,caption),xy,size,color,'zh',anchor,bold,maxwidth)
    g['text']=zh
    try:im=g[fn]('en')
    finally:g['text']=old
   save(im,key+'_'+lang+'.png')
 v=defs('vending.py')
 for lang in ['ru','en','zh']:
  active=v
  if lang=='zh':
   source=data['f1Functions']['vending_signs']
   for en,zh in sorted(trans.items(),key=lambda x:-len(x[0])):source=source.replace(repr(en),repr(zh))
   source=source.replace("('Onest-SemiBold.ttf' if bold else 'Onest-Regular.ttf')","'NotoSansCJKsc-Bold.otf'")
   active=execute(source,WORK/'vending_zh.py',{'Image':Image,'ImageDraw':ImageDraw,'ImageFont':ImageFont,'io':io,'FONT':FONT,'scale':3})
  for key,size in [('vending_marquee',(1024,256)),('vending_plaque',(512,256)),('vending_lcd',(512,192)),('vending_push',(1024,384)),('vending_payment',(512,512))]:
   (OUT/f'{key}_{lang}.png').write_bytes(active['texture'](key,'en' if lang=='zh' else lang,size))
elif GROUP=='lift':
 s=(SRC/'lift_generate.py').read_text(encoding='utf-8-sig')
 s=s.replace("for lang in ['en','zh']:","for lang in ['ru','en','zh']:")
 s=s.replace("text={'title':'ENTROPIC — LOBBY' if lang=='en' else '熵能 — 大堂','subtitle':'MOSCOW CITY   TOWER 2000' if lang=='en' else '莫斯科城   2000塔','dial':'FLOOR' if lang=='en' else '楼层'}","text=({'title':'ЭНТРОПИК — ЛОББИ','subtitle':'МОСКВА-СИТИ   БАШНЯ 2000','dial':'ЭТАЖ'} if lang=='ru' else {'title':'ENTROPIC — LOBBY' if lang=='en' else '熵能 — 大堂','subtitle':'MOSCOW CITY   TOWER 2000' if lang=='en' else '莫斯科城   2000塔','dial':'FLOOR' if lang=='en' else '楼层'})")
 shutil.copyfile(SRC/'lift_sources.json',WORK/'source-sha256.json')
 sys.argv=['lift','--project',str(ROOT),'--output',str(OUT)];g=execute(s,WORK/'generate.py');g['main']()
elif GROUP=='print':
 s=(SRC/'print_generate.py').read_text(encoding='utf-8-sig')
 shutil.copyfile(SRC/'print_recipes.json',WORK/'recipes.json');shutil.copyfile(SRC/'print_translations.json',WORK/'translations.json')
 s=s.replace("for language,index in [('en',0),('zh',1)]:","for language,index in [('ru',-1),('en',0),('zh',1)]:")
 s=s.replace("caption=translations.get(caption,[caption,caption])[index]","caption=caption if index<0 else translations.get(caption,[caption,caption])[index]")
 s=s.replace("if re.search('[А-Яа-яЁё]',caption):","if index>=0 and re.search('[А-Яа-яЁё]',caption):")
 s=s.replace("for language in ['en','zh']:","for language in ['ru','en','zh']:")
 needle="            specs=[((40,56,472,84)"
 insert="            if language=='ru':texts=['АО «ЭНТРОПИЯ»   МОСКВА-СИТИ','РАБОТАЕМ','ЗА ОПЦИОН','Выплата после релиза ядра. Перерыв — по согласованию с HR.','ИНВ. № 1998-01   ОТДЕЛ КАДРОВ И ТАРО   ЭТАЖ 01']\n"
 assert needle in s;s=s.replace(needle,insert+needle)
 g=execute(s,WORK/'generate.py');g['generate'](ROOT,OUT)
elif GROUP=='legacy':
 s=(SRC/'legacy_decals.py').read_text(encoding='utf-8-sig')
 # Replay only current basic decals and holo, never superseded KYC placards.
 start=s.index('# 6. kyc_barricade_front');end=s.index('# 10. decal_poster_moscow_city')
 s=s[:start]+s[end:]
 s=s.replace("paint_gold_text(dt_clean, 'TECH ROOM', F_UNB","paint_gold_text(dt_clean, 'TECH ROOM', os.path.join(fonts_dir,'Podkova-ExtraBold.ttf')").replace("paint_gold_text(ds_clean, 'STAFF ONLY', F_UNB","paint_gold_text(ds_clean, 'STAFF ONLY', os.path.join(fonts_dir,'Podkova-ExtraBold.ttf')")
 s=s.replace('int(W*0.155), int(H*0.35), int(W*0.845)','int(W*0.132), int(H*0.35), int(W*0.868)').replace('noise_std=1.6, feather=5','noise_std=1.6, feather=0')
 s=re.sub(r"^decals_dir = .*",'decals_dir = '+repr(WORK.as_posix()),s,flags=re.M)
 s=re.sub(r"^kyc_dir    = .*",'kyc_dir = '+repr(WORK.as_posix()),s,flags=re.M)
 s=re.sub(r"^fonts_dir  = .*",'fonts_dir = '+repr(FONT.as_posix()),s,flags=re.M)
 for key in ['decal_arcana_banner','decal_door_tech','decal_door_service','decal_quarantine_glass','decal_poster_moscow_city','decal_poster_option']:
  shutil.copyfile(ROOT/'Assets/Art/Decals'/(key+'.png'),WORK/(key+'.png'))
 shutil.copyfile(ROOT/'Assets/Models/_CompressedTextures/tex_0a0657ac2cf3.png',WORK/'tex_holo_kyc_text.png')
 # Bound tracked text to the original centre band; serif widths differ from old lettering.
 anchor='    widths = [int(mask_draw.textlength(ch, font=font)) for ch in text]'
 adapt="    while font.size > 9 and sum(mask_draw.textlength(ch,font=font) for ch in text)+spacing*max(0,len(text)-1)>mask_draw._image.width*(.70 if .80<cy/mask_draw._image.height<.84 else .82):\n        font=font.font_variant(size=font.size-1)\n"
 assert anchor in s;s=s.replace(anchor,adapt+anchor)
 execute(s,WORK/'legacy.py')
 ru={
 'HR DEPARTMENT':'ОТДЕЛ КАДРОВ','TECH ROOM':'ТЕХ. ПОМЕЩЕНИЕ','STAFF ONLY':'СЛУЖЕБНЫЙ ВХОД',
 'CLOSED: QUARANTINE':'ЗАКРЫТО: КАРАНТИН','RESTRICTED AREA   SECURITY PROTOCOL':'ЗОНА ОГРАНИЧЕННОГО ДОСТУПА   ПРОТОКОЛ СБ',
 'FAILED':'НЕ ПРОЙДЕН','MOSCOW CITY':'МОСКВА-СИТИ','ENTROPIC TOWER   2026':'БАШНЯ «ЭНТРОПИК»   1998',
 'ENTROPIC CORPORATION':'АКЦИОНЕРНОЕ ОБЩЕСТВО «ЭНТРОПИК»','WORK FOR':'РАБОТАЕМ','OPTIONS':'ЗА ОПЦИОН',
 '4-YEAR VESTING — BRIGHT FUTURE!':'ВЕСТИНГ ЧЕТЫРЕ ГОДА — СВЕТЛОЕ БУДУЩЕЕ!','MOSCOW CITY   ENTROPIC TOWER   2026':'МОСКВА-СИТИ   БАШНЯ «ЭНТРОПИК»   1998'}
 for en,caption in sorted(ru.items(),key=lambda x:-len(x[0])):s=s.replace(repr(en),repr(caption))
 s=s.replace('_en.png','_ru.png');execute(s,WORK/'legacy_ru.py')
 for file in WORK.glob('*.png'):
  if re.search(r'_(ru|en|zh)\.png$',file.name):
   im=Image.open(file)
   if 'quarantine' in file.name:
    import numpy as np
    a=np.array(im.convert('RGBA'));mask=a[36:-36,28:-28,3]>80;a[36:-36,28:-28,3][mask]=255;im=Image.fromarray(a)
   save(im,file.name)
elif GROUP=='hr':
 s=(SRC/'legacy_hr.py').read_text(encoding='utf-8-sig');s=s[s.index('# 2. Generate'):]
 s=s.replace("os.path.join(scratch_dir, 'extracted_nameplate_albedo.png')","str(ROOT/'Assets/Models/_CompressedTextures/tex_b259702365fa.png')")
 s=s.replace("os.path.join(scratch_dir, 'extracted_nameplate_emissive.png')","str(ROOT/'Assets/Models/_CompressedTextures/tex_fdb2450a2129.png')")
 s=s.replace("specs = [","specs = [\n    ('ru', 'HR / ТАРО', font_en),")
 # Fit all three original content variants inside the existing metal inscription well.
 anchor='    bbox = da.textbbox((0, 0), text, font=font)'
 s=s.replace(anchor,"    while font.getlength(text)>1380:font=font.font_variant(size=font.size-1)\n"+anchor)
 execute(s,WORK/'hr.py',{'os':os,'Image':Image,'ImageDraw':ImageDraw,'ImageFont':ImageFont,'ROOT':ROOT,'decals_dir':str(OUT),'fonts_dir':str(FONT)})
elif GROUP=='upper_dial':
 tree=ast.parse((SRC/'upper_dial.py').read_text(encoding='utf-8-sig'));fn=next(x for x in tree.body if isinstance(x,ast.FunctionDef) and x.name=='dial')
 g={'Image':Image,'ImageDraw':ImageDraw,'ImageFont':ImageFont,'math':math,'S':OUT};exec(compile(ast.Module(body=[fn],type_ignores=[]),'dial','exec'),g)
 for floor in [2,3,4]:g['dial'](floor)
elif GROUP=='extra':
 s=(SRC/'workstation.py').read_text(encoding='utf-8-sig')
 s=s.replace("'C:/Windows/Fonts/consola.ttf'",repr(str(SRC/'fonts/SourceCodePro-Regular.ttf')))
 s=s.replace('def label(x, y, value, color=FG, size=24):','def label(x, y, value, color=FG, size=24, code=False):')
 s=s.replace('font = monospace(size)',"font = monospace(size) if code else ImageFont.truetype("+repr(str(FONT/'SourceSans3-Regular.ttf'))+",size)")
 s=s.replace('str(i+1).rjust(2),MUTED,23)','str(i+1).rjust(2),MUTED,23,code=True)').replace('token,color,23)','token,color,23,code=True)')
 s=s.replace('name,FG if i!=3 else GOLD,22)','name,FG if i!=3 else GOLD,22,code=True)')
 s=s.replace("f'14:27:{i+12:02d}  ',MUTED)","f'14:27:{i+12:02d}  ',MUTED,code=True)").replace("else GREEN,25)","else GREEN,25,code=True)")
 sys.argv=['workstation',str(WORK)];execute(s,WORK/'workstation.py')
 for name,key in [('ide','cad_monitor_wide'),('terminal','cad_monitor_portrait')]:
  for lang in ['ru','en','zh']:shutil.copyfile(WORK/f'{name}.png',OUT/f'{key}_{lang}.png')
 items=json.loads((SRC/'key_legends.json').read_text());im=Image.new('RGB',(2048,1024),(43,47,50));d=ImageDraw.Draw(im)
 for i,item in enumerate(items):
  x=i%16*128;y=i//16*128
  if item['brass']:d.rectangle((x,y,x+127,y+127),fill=(168,132,78))
  f=ImageFont.truetype(str(FONT/'Podkova-SemiBold.ttf'),47 if len(item['text'])==1 else 28)
  while f.getlength(item['text'])>116:f=f.font_variant(size=f.size-1)
  d.text((x+64,y+64),item['text'],font=f,fill=(222,213,189) if not item['brass'] else (35,35,30),anchor='mm')
 for lang in ['ru','en','zh']:save(im,f'cad_keyboard_{lang}.png')
 for lang,labels in {'ru':['ЭНТРОПИК','ГОСТЬ','ПРОПУСК','ЭТАЖ 01','001'],'en':['ENTROPIC','GUEST','PASS','FLOOR 01','001'],'zh':['熵能','访客','通行证','一楼','001']}.items():
  im=Image.new('RGB',(512,768),(222,213,189));d=ImageDraw.Draw(im)
  for caption,y,size in zip(labels,[72,280,385,560,666],[49,87,33,37,54]):
   f=ImageFont.truetype(str(FONT/('NotoSerifCJKsc-Regular.otf' if lang=='zh' else 'Podkova-SemiBold.ttf')),size)
   while f.getlength(caption)>476:f=f.font_variant(size=f.size-1)
   d.text((256,y),caption,font=f,fill=(34,47,41),anchor='mm')
  save(im,f'cad_guest_badge_{lang}.png')
 v=defs('vending_extra.py');v.update(OUT_DIR=str(WORK),FONT_DIR=str(FONT))
 v['load_font']=lambda name,size:ImageFont.truetype(name,size)
 original_center=v['draw_centered_text']
 def fit_center(draw,box,text,font,*a,**kw):
  while font.size>9:
   b=draw.textbbox((0,0),text,font=font,stroke_width=kw.get('stroke_width',0))
   if b[2]-b[0]<=box[2]-box[0]-4 and b[3]-b[1]<=box[3]-box[1]-4:break
   font=font.font_variant(size=font.size-1)
  return original_center(draw,box,text,font,*a,**kw)
 v['draw_centered_text']=fit_center
 for fn in ['make_price_rails_texture','make_snack_atlas','make_beverage_atlas']:
  v['load_font']=(lambda name,size:ImageFont.truetype(name,size)) if fn=='make_price_rails_texture' else (lambda name,size:ImageFont.truetype(str(FONT/('Bitter-SemiBold.ttf' if 'bold' in name.lower() or 'bd' in name.lower() or name.lower().endswith('b.ttf') else 'Bitter-Medium.ttf')),size))
  v[fn]()
 v['load_font']=lambda name,size:ImageFont.truetype(name,size)
 v['make_control_textures']()
 for name,key in [('vend_price_rails_bc','vending_prices'),('vend_snacks_atlas_bc','vending_snacks'),('vend_beverages_atlas_bc','vending_beverages'),('vend_keypad_atlas_bc','vending_keypad')]:
  for lang in ['ru','en','zh']:shutil.copyfile(WORK/f'{name}.png',OUT/f'{key}_{lang}.png')
else:raise ValueError(GROUP)
# Persist typography provenance for this CPU group. Rendering against the selected fonts is not in-game acceptance.
rows=[]
for p in sorted(OUT.glob('*.png')):
 with Image.open(p) as im:rows.append({'name':p.name,'size':im.size,'sha256':hashlib.sha256(p.read_bytes()).hexdigest()})
(HERE/f'raster_{GROUP}_receipt.json').write_text(json.dumps({'group':GROUP,'fonts':sorted(set(loads)),'draws':draws,'outputs_snapshot':rows},ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'group':GROUP,'fonts':sorted(set(loads)),'draws':len(draws),'all_candidate_pngs':len(rows)}))
