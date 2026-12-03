from pathlib import Path
import re,base64
root=Path(__file__).parents[1]
s=Path(r'D:\Codex\2026-11-30\x20\work\colab\launch_final_parts.py').read_text(encoding='utf-8-sig')
s=s[:s.index('manifest=json.loads')]
encoded=re.search(r"base64.b64decode\('([^']+)'\)",s).group(1)
runner=base64.b64decode(encoded).decode().replace('texture_size=4096','texture_size=1024')
s=s.replace(encoded,base64.b64encode(runner.encode()).decode())
s=s.replace("OUT=pathlib.Path('/content/drive/MyDrive/3D_Studio_Colab/HowToVibeCoder_Floors2_4')","OUT=pathlib.Path('/content/drive/MyDrive/3D_Studio_Colab/HowToVibeCoder_Floors2_4/ReviewRepair');OUT.mkdir(exist_ok=True)")
s+='''
manifest=json.loads(pathlib.Path('/content/vibe_inputs/character_jobs.json').read_text())
manifest['output_root']=str(OUT)
specs={'f2_design_lead':('repair_design_lod55',227,55000),'f2_employee_remote':('repair_remote_lod55',257,55000),'f3_hr_kristina_body':('repair_kristina_lod55',83,55000),'f4_hr_viktoria_body':('repair_viktoria_lod55',97,55000),'f3_boss_leviathan_body':('repair_leviathan_body25',163,25000),'f3_boss_leviathan_arm':('repair_leviathan_arm8',167,8000)}
jobs=[]
for job in manifest['jobs']:
 if job['id'] in specs:
  job=dict(job);job['id'],job['seed'],job['decimation_target']=specs[job['id']];jobs.append(job)
manifest['jobs']=jobs
pathlib.Path('/content/vibe_inputs/review_lod_jobs.json').write_text(json.dumps(manifest))
for label,joblist in {'review_lod_a':'repair_design_lod55,repair_kristina_lod55,repair_leviathan_body25','review_lod_b':'repair_remote_lod55,repair_viktoria_lod55,repair_leviathan_arm8'}.items():
 log=open(OUT/(label+'.log'),'w')
 proc=subprocess.Popen([env_dir+'/bin/python',str(runner),'--manifest','/content/vibe_inputs/review_lod_jobs.json','--job-list',joblist],cwd='/content/TRELLIS.2',env=env,stdout=log,stderr=subprocess.STDOUT,start_new_session=True)
 print(label,proc.pid,joblist)
'''
(root/'launch_lods.py').write_text(s,encoding='utf-8')
