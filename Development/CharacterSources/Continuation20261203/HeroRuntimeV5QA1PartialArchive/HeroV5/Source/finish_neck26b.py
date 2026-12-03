"""Conservative texture gutters at tiny cut-boundary UV islands; no mesh change."""
from pathlib import Path
import bpy,json,hashlib,shutil,numpy as np,collections
O=Path(__file__).parent;src=O/'candidate_neck26';dest=O/'candidate_neck26b';dest.mkdir(exist_ok=True)
path=dest/'Hero_Garment26b_Neutral.blend';assert not path.exists()
bpy.ops.wm.open_mainfile(filepath=str(src/'Hero_Garment26_Neutral.blend'))
head=bpy.data.objects['MODULE_Head'];me=head.data;uv=me.uv_layers.active.data
ni=next(i for i,m in enumerate(me.materials) if m.name.startswith('Mat_Hero_Skin_Neck'))
si=next(i for i,m in enumerate(me.materials) if m.name.startswith('Mat_Hero_Skin_Seam'))
node=next(n for n in me.materials[si].node_tree.nodes if n.type=='TEX_IMAGE' and n.image and 'nrm' not in n.image.name)
neck=next(n.image for n in me.materials[ni].node_tree.nodes if n.type=='TEX_IMAGE' and n.image and 'nrm' not in n.image.name)
im=node.image;pix=np.array(im.pixels[:]).reshape(im.size[1],im.size[0],4);neckpix=np.array(neck.pixels[:]).reshape(neck.size[1],neck.size[0],4)
def sample(q):
 h,w=neckpix.shape[:2];x=np.clip(q.x*w-.5,0,w-1);y=np.clip(q.y*h-.5,0,h-1);ix=int(x);iy=int(y);fx=x-ix;fy=y-iy
 return (neckpix[iy,ix]*(1-fx)+neckpix[iy,min(ix+1,w-1)]*fx)*(1-fy)+(neckpix[min(iy+1,h-1),ix]*(1-fx)+neckpix[min(iy+1,h-1),min(ix+1,w-1)]*fx)*fy
seam=collections.defaultdict(dict)
for p in me.polygons:
 if p.material_index not in (si,ni):continue
 for li in p.loop_indices:seam[me.loops[li].vertex_index].setdefault(p.material_index,[]).append(uv[li].uv.copy())
acc=np.zeros_like(pix);weight=np.zeros(pix.shape[:2]);count=0
for vi,row in seam.items():
 if len(row)!=2:continue
 color=np.mean([sample(q) for q in row[ni]],axis=0);count+=1
 for q in row[si]:
  cx=q.x*im.size[0]-.5;cy=q.y*im.size[1]-.5
  for y in range(max(0,int(cy)-4),min(im.size[1],int(cy)+5)):
   for x in range(max(0,int(cx)-4),min(im.size[0],int(cx)+5)):
    d=np.hypot(x-cx,y-cy);w=float(np.clip((3.5-d)/2,0,1))
    if w:acc[y,x]+=color*w;weight[y,x]+=w
active=weight>0;mix=np.minimum(weight,1);mean=np.divide(acc,weight[...,None],out=np.zeros_like(acc),where=weight[...,None]>0);pix=pix*(1-mix[...,None])+mean*mix[...,None]
new=bpy.data.images.new('Hero_LowerHead_SeamGutters26b',width=im.size[0],height=im.size[1],alpha=True);new.colorspace_settings.name=im.colorspace_settings.name;new.pixels.foreach_set(pix.astype(np.float32).ravel());new.update();new.pack();node.image=new
bpy.ops.wm.save_as_mainfile(filepath=str(path))
manifest=json.loads((src/'manifest.json').read_text());manifest.update(sourceFile=path.name,sourceSha256=hashlib.sha256(path.read_bytes()).hexdigest(),status='CPU_AUDIT_PENDING_ROOT_VISUAL_PENDING');(dest/'manifest.json').write_text(json.dumps(manifest,indent=2));shutil.copy2(src/'bone_basis.json',dest/'bone_basis.json')
report=json.loads((src/'receipt.json').read_text());report.update(candidateSha256=manifest['sourceSha256'],textureGutterSeamVertices=count,textureGutterPixels=int(active.sum()),parentCandidateSha256=hashlib.sha256((src/'Hero_Garment26_Neutral.blend').read_bytes()).hexdigest());(dest/'receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps({'candidate':str(path),'seamVertices':count,'gutterPixels':int(active.sum())}))
