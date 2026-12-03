from pathlib import Path
import numpy as np,torch,trimesh,math,os
from PIL import Image,ImageDraw
from trellis2.representations.mesh.base import MeshWithPbrMaterial,PbrMaterial,Texture
from trellis2.renderers import MeshRenderer
from trellis2.utils.render_utils import yaw_pitch_r_fov_to_extrinsics_intrinsics
root=Path('/content/drive/MyDrive/3D_Studio_Colab/HowToVibeCoder_OfficeProps_20261203/clean_atlas_v5')
scene=trimesh.load(os.environ.get('CHAIR_PREVIEW_INPUT','/content/vibe_candidates/office_boucle_chair/office_boucle_chair_candidate.glb'),force='scene')
mesh=scene.dump(concatenate=True)
v=np.asarray(mesh.vertices).copy();v=v[:,[0,2,1]];v[:,1]*=-1
v-=(v.min(axis=0)+v.max(axis=0))/2
v/=(v[:,2].max()-v[:,2].min())
faces=np.asarray(mesh.faces).astype(np.int32);uv=np.asarray(mesh.visual.uv).copy();uv[:,1]=1-uv[:,1]
tex=np.asarray(mesh.visual.material.baseColorTexture.convert('RGB')).astype(np.float32)/255
material=PbrMaterial(base_color_texture=Texture(torch.tensor(tex,device='cuda')),metallic_factor=0,roughness_factor=.85)
sample=MeshWithPbrMaterial(torch.tensor(v,device='cuda'),torch.tensor(faces,device='cuda'),torch.zeros(len(faces),dtype=torch.int32,device='cuda'),torch.tensor(uv[faces],dtype=torch.float32,device='cuda'),[material]).cuda()
renderer=MeshRenderer({'resolution':512,'near':.1,'far':10,'ssaa':2})
canvas=Image.new('RGB',(2048,1088),(227,228,224));draw=ImageDraw.Draw(canvas)
for i,angle in enumerate([45,135,225,315]):
 ex,intr=yaw_pitch_r_fov_to_extrinsics_intrinsics(math.radians(angle),.15,2.1,40)
 out=renderer.render(sample,ex,intr,return_types=['mask','normal','attr'])
 mask=out['mask'].detach().cpu().numpy()[...,None]
 normal=out['normal'].detach().cpu().numpy().transpose(1,2,0)*2-1
 shade=(.35+.65*np.maximum(0,(normal*np.array([-.35,.45,.82])).sum(axis=-1)))[...,None]
 color=out['base_color'].detach().cpu().numpy().transpose(1,2,0)
 for row,arr in enumerate([color*shade,np.ones_like(color)*.65*shade]):
  rgb=np.clip(arr*mask+(1-mask)*np.array([.89,.894,.878]),0,1)
  canvas.paste(Image.fromarray((rgb*255).astype(np.uint8)),(i*512,row*544))
  draw.text((i*512+12,row*544+514),f'{angle} degrees - '+('texture' if row==0 else 'clay'),fill=(35,35,35))
path=root/os.environ.get('CHAIR_PREVIEW_NAME','chair_raw_cloud_preview.png');canvas.save(path);print('CLOUD_PREVIEW_READY',str(path),path.stat().st_size,flush=True)
