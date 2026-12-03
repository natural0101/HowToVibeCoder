"""Regenerate the fourteen canonical localized world rasters from editable recipes.

Needs Pillow. Reads project fonts and existing compressed artwork; writes only --output.
No Blender, Unity, network, GPU, registry, save-file or runtime-localizer operations.
"""
from pathlib import Path
import argparse,hashlib,io,json,re,sys
from PIL import Image,ImageDraw,ImageFont

def generate(project,output):
 source=Path(__file__).parent;data=json.loads((source/'recipes.json').read_text(encoding='utf-8'))
 project=project.resolve(strict=True);output=output.resolve()
 if output.is_relative_to(project/'Assets'):raise ValueError('Generate to staging, review, then install through the normal asset workflow')
 output.mkdir(parents=True,exist_ok=True)
 for screen in data['screens']:
  for language,index in [('en',0),('zh',1)]:
   code=screen['recipe'];extra=screen['extraArgs'][:]
   for ru,variants in data['screenTranslations'].items():
    code=code.replace(ru,variants[index]);extra=[x.replace(ru,variants[index]) for x in extra]
   path=output/(screen['key']+'_'+language+'.png');font=project/'Assets/Fonts'/('Onest-SemiBold.ttf' if language=='en' else 'NotoSansCJKsc-Bold.otf')
   previous=sys.argv;sys.argv=['art-recipe',str(path),str(font)]+extra
   try:exec(compile(code,screen['key'],'exec'),{})
   finally:sys.argv=previous
 scope={'Image':Image,'ImageDraw':ImageDraw,'ImageFont':ImageFont,'FONT':project/'Assets/Fonts','UNITY':project,'io':io,'scale':3}
 vending=data['f1Functions']['vending_signs'];translations=data['f1Translations']
 for english,chinese in sorted(translations.items(),key=lambda x:-len(x[0])):vending=vending.replace(repr(english),repr(chinese))
 vending=vending.replace("('Onest-SemiBold.ttf' if bold else 'Onest-Regular.ttf')","'NotoSansCJKsc-Bold.otf'")
 exec(compile(vending,'vending-zh','exec'),scope)
 for key,size in [('vending_marquee',(1024,256)),('vending_plaque',(512,256)),('vending_lcd',(512,192)),('vending_push',(1024,384)),('vending_payment',(512,512))]:
  (output/(key+'_zh.png')).write_bytes(scope['texture'](key,'en',size))
 exec(compile(data['f1Functions']['remaining_signs'],'remaining-zh','exec'),scope)
 original_text=scope['text']
 def chinese_text(im,caption,xy,size,color,lang='ru',anchor='mm',bold=True,maxwidth=None):
  if caption not in translations and re.search('[A-Za-z]',caption):raise ValueError('Untranslated authored label: '+caption)
  return original_text(im,translations.get(caption,caption),xy,size,color,'zh',anchor,bold,maxwidth)
 scope['text']=chinese_text
 for key,function in [('xerox_panel','copier'),('xerox_printed_pass','printedpass'),('bug_terminal_screen','terminal')]:scope[function]('en').save(output/(key+'_zh.png'))
 expected=json.loads((source/'expected-png-sha256.json').read_text());actual={name:hashlib.sha256((output/name).read_bytes()).hexdigest() for name in expected}
 if actual!=expected:raise RuntimeError('Generated PNG bytes differ from the accepted package; review recipe/font/Pillow changes before updating hashes')
 return actual

if __name__=='__main__':
 parser=argparse.ArgumentParser(description=__doc__);parser.add_argument('--project',type=Path,default=Path(__file__).resolve().parents[3]);parser.add_argument('--output',type=Path,required=True);args=parser.parse_args()
 manifest=generate(args.project,args.output);print('PASS: regenerated '+str(len(manifest))+' canonical textures, exact SHA256 match')
