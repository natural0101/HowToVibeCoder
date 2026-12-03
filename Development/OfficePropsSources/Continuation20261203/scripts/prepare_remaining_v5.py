from pathlib import Path
import base64
p=Path('office_props_20261203')
renderer=(p/'render_cloud_chair.py').read_text().replace("HowToVibeCoder_OfficeProps_20261203/office_boucle_chair')", "HowToVibeCoder_OfficeProps_20261203/clean_atlas_v5')")
(p/'render_clean_v5.py').write_text(renderer)
lines=['#@title Chair clean v5 remaining LODs and previews','from pathlib import Path','import os,subprocess,base64,json,time',"out=Path('/content/drive/MyDrive/3D_Studio_Colab/HowToVibeCoder_OfficeProps_20261203')",f"Path('/content/render_clean_v5.py').write_bytes(base64.b64decode('{base64.b64encode(renderer.encode()).decode()}'))", "envdir='/root/micromamba/envs/trellis2'", "env=dict(os.environ,PYTHONPATH='/content/TRELLIS.2',PYTHONUNBUFFERED='1',OMP_NUM_THREADS='2',OPENBLAS_NUM_THREADS='2')", "env['LD_LIBRARY_PATH']=envdir+'/lib:'+env.get('LD_LIBRARY_PATH','')", "assert (out/'clean_atlas_v5/export_LOD0.json').is_file()", "assert not any('export_clean_v5.py --level' in x for x in subprocess.check_output(['ps','-eo','args'],text=True).splitlines()),'Export already running'", "commands=[]"]
for level in [1,2]:lines.append(f"commands.append(envdir+'/bin/python /content/export_clean_v5.py --level {level}')")
for level in range(3):lines.append(f"commands.append('CHAIR_PREVIEW_INPUT=/content/vibe_candidates/office_boucle_chair_clean_v5/office_boucle_chair_clean_LOD{level}.glb CHAIR_PREVIEW_NAME=chair_clean_LOD{level}_preview.png '+envdir+'/bin/python /content/render_clean_v5.py')")
lines += ["proc=subprocess.Popen(['bash','-c','set -e\\n'+'\\n'.join(commands)],env=env,stdout=open(out/'chair_clean_v5_remaining.log','w'),stderr=subprocess.STDOUT,start_new_session=True)","receipt={'pid':proc.pid,'utc':time.strftime('%Y-%m-%dT%H:%M:%SZ',time.gmtime())};(out/'clean_v5_remaining_launch.json').write_text(json.dumps(receipt));print(json.dumps(receipt))"]
Path('launch_remaining_v5.py').write_text('\n'.join(lines)+'\n')
for name in ['package_clean_chair.py','verify_clean_chair.py']:
 Path(name.replace('.py','_v5.py')).write_text(Path(name).read_text().replace('clean_atlas_v4','clean_atlas_v5'))
