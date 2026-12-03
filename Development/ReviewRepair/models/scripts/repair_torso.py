import bpy,sys,json,math,numpy as np
from pathlib import Path
from mathutils import Vector
from mathutils.kdtree import KDTree
from collections import defaultdict
src,out_path=sys.argv[sys.argv.index('--')+1:];out=Path(out_path);out.parent.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=src)
rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
body=next(o for o in bpy.context.scene.objects if o.type=='MESH' and o.visible_get())
action=rig.animation_data.action if rig.animation_data else None
if rig.animation_data:rig.animation_data.action=None
for pb in rig.pose.bones:pb.matrix_basis.identity()
bpy.context.view_layer.update()
coords=[body.matrix_world@v.co for v in body.data.vertices];h=max(p.z for p in coords)-min(p.z for p in coords)
bones={b.name:(rig.matrix_world@b.head_local,rig.matrix_world@b.tail_local) for b in rig.data.bones}
groups={g.name:g for g in body.vertex_groups};changed=0
def smooth(a,b,x):
 t=max(0,min(1,(x-a)/(b-a)));return t*t*(3-2*t)
def put(i,values):
 for e in list(body.data.vertices[i].groups):body.vertex_groups[e.group].remove([i])
 total=sum(values.values())
 for n,w in sorted(values.items(),key=lambda kv:kv[1],reverse=True)[:4]:
  if w>1e-5 and n in groups:groups[n].add([i],w/total,'REPLACE')
chestz=bones['Chest'][1].z;hipz=bones['Hips'][0].z
for i,p in enumerate(coords):
 side='Left' if p.x>=0 else 'Right';upper=bones[side+'UpperArm'];ax=abs(upper[0].x)
 # Continuous side-of-ribcage field prevents torso material following elbows.
 chest_blend=smooth(ax*.65,ax*1.12,abs(p.x))
 vertical=smooth(chestz-h*.20,chestz-h*.045,p.z)
 arm_fraction=chest_blend*vertical
 if hipz-h*.12 < p.z < chestz+h*.025 and abs(p.x)<ax*1.15:
  old={body.vertex_groups[e.group].name:e.weight for e in body.data.vertices[i].groups}
  arm={n:w for n,w in old.items() if n.startswith(side) and any(t in n for t in ('Shoulder','Arm','Hand'))}
  torso_t=smooth(hipz,chestz-h*.04,p.z)
  new={'Hips':(1-torso_t)*(1-arm_fraction),'Chest':torso_t*(1-arm_fraction)}
  arm_total=sum(arm.values())
  if arm_total:
   for n,w in arm.items():new[n]=w/arm_total*arm_fraction
  else:new['Chest']+=arm_fraction
  put(i,new);changed+=1
 # Long jacket panels follow hips rather than upper arms or a distant leg.
 if 'nda_warden' in out.stem and hipz-h*.18<p.z<hipz+h*.025 and abs(p.x)<h*.18:
  t=smooth(hipz-h*.12,hipz+h*.025,p.z);old={body.vertex_groups[e.group].name:e.weight for e in body.data.vertices[i].groups}
  new={n:w*(1-t) for n,w in old.items() if 'Arm' not in n and 'Shoulder' not in n and 'Hand' not in n};new['Hips']=new.get('Hips',0)+t;put(i,new)
# Average close garment shells and exact UV seams using a common spatial field.
kd=KDTree(len(coords))
for i,p in enumerate(coords):kd.insert(p,i)
kd.balance();old=[{body.vertex_groups[g.group].name:g.weight for g in v.groups} for v in body.data.vertices]
for i,p in enumerate(coords):
 if hipz-h*.2<p.z<chestz+h*.04:
  values=defaultdict(float);total=0
  for _,j,d in kd.find_n(p,16):
   if d>h*.006:continue
   f=(1-d/(h*.006))**2;total+=f
   for n,w in old[j].items():values[n]+=w*f
  put(i,{n:w/total for n,w in values.items()})
for img in bpy.data.images:
 if img.name not in {'Render Result','Viewer Node'} and max(img.size)>2048:img.scale(2048,2048);img.pack()
for m in body.data.materials:m.use_backface_culling=True
bpy.ops.object.select_all(action='DESELECT');body.select_set(True);bpy.context.view_layer.objects.active=body
bpy.ops.object.vertex_group_limit_total(limit=4);bpy.ops.object.vertex_group_normalize_all(lock_active=False)
if action:rig.animation_data_create();rig.animation_data.action=action
rig.select_set(True)
bpy.ops.wm.save_as_mainfile(filepath=str(out.with_suffix('.blend')))
bpy.ops.export_scene.gltf(filepath=str(out),export_format='GLB',use_selection=True,export_animations=True,export_force_sampling=True)
print('TORSO_REPAIR',json.dumps({'changed_vertices':changed,'height':h,'chest_z':chestz,'hips_z':hipz}))
