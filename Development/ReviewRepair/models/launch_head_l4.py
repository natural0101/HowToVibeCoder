import pathlib,json,subprocess,os,time
root=pathlib.Path('/content/drive/MyDrive/3D_Studio_Colab');out=root/'HowToVibeCoder_Floors2_4/ReviewRepair';local=pathlib.Path('/content/vibe_inputs')
source=local/'viktoria_head_reference.png'
assert source.is_file() and source.stat().st_size>10000,'Head upload missing'
runner=local/'run_review_head.py';code=(local/'run_review_lod.py').read_text().replace('texture_size=1024','texture_size=int(job.get("texture_size",1024))');runner.write_text(code)
jobs=[{'id':'repair_viktoria_head45','image':source.name,'height_m':.34,'seed':607,'ready':True,'decimation_target':45000,'texture_size':2048},{'id':'repair_viktoria_head10','image':source.name,'height_m':.34,'seed':607,'ready':True,'decimation_target':10000,'texture_size':1024}]
mp=local/'review_head_jobs.json';mp.write_text(json.dumps({'jobs':jobs,'source_root':str(local),'output_root':str(out)}))
env=dict(os.environ);ed='/root/micromamba/envs/trellis2';env.update(CUDA_HOME=ed,CUDA_PATH=ed,PATH=ed+'/bin:'+env.get('PATH',''),LD_LIBRARY_PATH=ed+'/targets/x86_64-linux/lib:'+ed+'/lib:'+env.get('LD_LIBRARY_PATH',''),PYTHONPATH='/content/TRELLIS.2',HF_HOME=str(root/'_cache/hf_home'),VIBE_MODEL_DIR=str(root/'_cache/trellis2_4b_local'),ATTN_BACKEND='flash_attn',TORCH_CUDA_ARCH_LIST='8.9',PYTHONUNBUFFERED='1')
log='review_head_l4.log';p=subprocess.Popen([ed+'/bin/python',str(runner),'--manifest',str(mp)],cwd='/content/TRELLIS.2',env=env,stdout=open(out/log,'w'),stderr=subprocess.STDOUT,start_new_session=True);(out/'active_worker_pid.txt').write_text(str(p.pid));(out/'active_log.txt').write_text(log)
print('HEAD_WORKER_STARTED',p.pid,subprocess.getoutput('nvidia-smi --query-gpu=name,memory.total,memory.used --format=csv'))
