"""Build static Podkova and copy unmodified official Adobe static Source Sans 3. No Unity/Assets writes."""
from pathlib import Path
import argparse,hashlib,json,os,shutil,threading
import psutil
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont
HERE=Path(__file__).resolve().parent
sha=lambda p: hashlib.sha256(Path(p).read_bytes()).hexdigest()
def main():
 p=argparse.ArgumentParser(description=__doc__);p.add_argument('--output',type=Path,required=True);p.add_argument('--repo',type=Path,required=True);a=p.parse_args()
 psutil.Process().cpu_affinity(psutil.Process().cpu_affinity()[:2]);timer=threading.Timer(120,lambda:os._exit(124));timer.daemon=True;timer.start()
 a.output.mkdir(exist_ok=True,parents=True)
 manifest=json.loads((HERE/'sources.json').read_text(encoding='utf-8'))
 for row in manifest['files']:assert sha(HERE/row['file'])==row['sha256']
 rows=[]
 for name in ['SourceSans3-Regular.ttf','SourceSans3-Semibold.ttf']:
  shutil.copyfile(HERE/name,a.output/name)
 for style,weight in [('SemiBold',600),('ExtraBold',800)]:
  f=TTFont(HERE/'Podkova-Variable.ttf',recalcTimestamp=False)
  f=instantiateVariableFont(f,{'wght':weight},inplace=True,updateFontNames=True);f.recalcTimestamp=False
  assert f['name'].getDebugName(6)=='Podkova-'+style
  f.save(a.output/('Podkova-'+style+'.ttf'))
 loc=json.loads((a.repo/'Assets/Config/Localization_RU_EN.json').read_text(encoding='utf-8-sig'))['ruToEn']
 chars=set(''.join(loc.keys())+''.join(loc.values()))|set('АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюяABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789')
 for dest in sorted(a.output.glob('*.ttf')):
  f=TTFont(dest);cmap=f.getBestCmap();assert 'fvar' not in f and 'gvar' not in f
  missing=[f'U+{ord(c):04X}' for c in sorted(chars) if not c.isspace() and ord(c) not in cmap]
  rows.append({'file':dest.name,'sha256':sha(dest),'bytes':dest.stat().st_size,'weight':f['OS/2'].usWeightClass,'family':f['name'].getDebugName(1),'style':f['name'].getDebugName(2),'fullName':f['name'].getDebugName(4),'postScriptName':f['name'].getDebugName(6),'typographicFamily':f['name'].getDebugName(16),'typographicStyle':f['name'].getDebugName(17),'variable':False,'localeMissingGlyphs':missing,'symbols':{c:ord(c) in cmap for c in '↑→↗₽★♪●×'}})
 for name in ['SourceSans3-OFL.txt','Podkova-OFL.txt']:shutil.copyfile(HERE/name,a.output/name)
 report={'status':'STAGED_ONLY','fonts':rows,'fontToolsVersion':__import__('fontTools').__version__,'cpuWorkers':2,'hardSeconds':120,'ruEnDistinctChars':len([c for c in chars if not c.isspace()]),'localeSHA256':sha(a.repo/'Assets/Config/Localization_RU_EN.json'),'unityLaunched':False}
 (a.output/'verification.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8');print(json.dumps(report,ensure_ascii=True));timer.cancel()
if __name__=='__main__':main()
