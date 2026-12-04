"""Reproduce selected static fonts outside Unity; never edits a registry or source code."""
from pathlib import Path
import argparse,hashlib,json,os,shutil,threading
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont
import psutil
HERE=Path(__file__).resolve().parent

def digest(path): return hashlib.sha256(Path(path).read_bytes()).hexdigest()

def main():
 p=argparse.ArgumentParser(description=__doc__)
 p.add_argument('--output',type=Path,required=True)
 p.add_argument('--noto-source-dir',type=Path,required=True)
 a=p.parse_args();a.output.mkdir(parents=True,exist_ok=True)
 psutil.Process().cpu_affinity(psutil.Process().cpu_affinity()[:2])
 timer=threading.Timer(120,lambda:os._exit(124));timer.daemon=True;timer.start()
 manifest=json.loads((HERE/'sources.json').read_text(encoding='utf-8'));rows=[]
 variable=HERE/'Bitter-Variable.ttf'
 assert digest(variable)==manifest['bitter']['font']['sha256']
 for style,weight in [('Black',900),('SemiBold',600),('Medium',500)]:
  font=TTFont(variable,recalcTimestamp=False)
  font=instantiateVariableFont(font,{'wght':weight},inplace=True,updateFontNames=True)
  font.recalcTimestamp=False
  assert 'fvar' not in font and 'gvar' not in font and font['OS/2'].usWeightClass==weight
  assert font['name'].getDebugName(6)=='Bitter-'+style
  dest=a.output/('Bitter-'+style+'.ttf');font.save(dest)
  rows.append({'filename':dest.name,'sha256':digest(dest),'bytes':dest.stat().st_size,'weight':weight,'family':font['name'].getDebugName(1),'style':font['name'].getDebugName(2),'fullName':font['name'].getDebugName(4),'postScriptName':font['name'].getDebugName(6),'typographicFamily':font['name'].getDebugName(16),'typographicStyle':font['name'].getDebugName(17),'variable':False,'source':'Bitter original variable font, pinned in sources.json'})
 for entry in manifest['noto']['fonts']:
  src=a.noto_source_dir/entry['file'];assert digest(src)==entry['sha256']
  dest=a.output/entry['file'];shutil.copyfile(src,dest);font=TTFont(dest,lazy=True)
  assert 'fvar' not in font
  rows.append({'filename':dest.name,'sha256':digest(dest),'bytes':dest.stat().st_size,'weight':font['OS/2'].usWeightClass,'family':font['name'].getDebugName(1),'style':font['name'].getDebugName(2),'fullName':font['name'].getDebugName(4),'postScriptName':font['name'].getDebugName(6),'variable':False,'source':'Unmodified official static Noto Serif CJK SC OTF'})
 report={'status':'STATIC_FONT_BYTES_VERIFIED','fonts':rows,'fontToolsVersion':__import__('fontTools').__version__,'cpuWorkers':2,'hardSeconds':120,'unityLaunched':False}
 (a.output/'static-fonts.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8');timer.cancel();print(json.dumps(report))
if __name__=='__main__':main()
