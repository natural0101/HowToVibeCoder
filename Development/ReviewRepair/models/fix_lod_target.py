import pathlib,subprocess,os,signal,json,time
root=pathlib.Path('/content/drive/MyDrive/3D_Studio_Colab')
out=root/'HowToVibeCoder_Floors2_4/ReviewRepair'
runner=pathlib.Path('/content/vibe_inputs/run_review_lod.py')
s=runner.read_text().replace('decimation_target=250000','decimation_target=int(job.get("decimation_target",55000))')
s=s.replace("if candidate.exists() and (target / 'generation.json').exists():", "if candidate.exists() and (target / 'generation.json').exists() and json.loads((target / 'generation.json').read_text()).get('export_target') == job.get('decimation_target'):")
s=s.replace("evidence = {'job':job,", "evidence = {'export_target':job.get('decimation_target'),'job':job,")
# Preserve completed wrong-target masters as separate review evidence.
for p in out.glob('*/generation.json'):
 d=json.loads(p.read_text())
 if 'export_target' not in d:
  candidate=pathlib.Path(d['candidate'])
  if candidate.exists():candidate.rename(candidate.with_name(candidate.stem+'_master250.glb'))
  p.rename(p.with_name('generation_master250.json'))
os.kill(10496,signal.SIGTERM)
for i in range(50):
 if not pathlib.Path('/proc/10496').exists():break
 time.sleep(.1)
runner.write_text(s)
env=dict(os.environ);ed='/root/micromamba/envs/trellis2'
env.update(CUDA_HOME=ed,CUDA_PATH=ed,PATH=ed+'/bin:'+env.get('PATH',''),LD_LIBRARY_PATH=ed+'/targets/x86_64-linux/lib:'+ed+'/lib:'+env.get('LD_LIBRARY_PATH',''),PYTHONPATH='/content/TRELLIS.2',HF_HOME=str(root/'_cache/hf_home'),VIBE_MODEL_DIR=str(root/'_cache/trellis2_4b_local'),ATTN_BACKEND='flash_attn',TORCH_CUDA_ARCH_LIST='8.9',PYTHONUNBUFFERED='1')
p=subprocess.Popen([ed+'/bin/python',str(runner),'--manifest','/content/vibe_inputs/review_lod_jobs.json'],cwd='/content/TRELLIS.2',env=env,stdout=open(out/'review_l4_targetfix.log','w'),stderr=subprocess.STDOUT,start_new_session=True)
print('TARGET_FIXED_WORKER',p.pid)
(out/'active_worker_pid.txt').write_text(str(p.pid))
