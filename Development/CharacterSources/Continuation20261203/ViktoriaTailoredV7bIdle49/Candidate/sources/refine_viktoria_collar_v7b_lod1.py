"""Re-evaluate original anatomical arm gate at tucked neckline positions."""
from pathlib import Path
import bpy,json,shutil,hashlib,struct,math
S=Path(__file__).parent;BASE=S.parent/'models/candidates';OLD=BASE/'viktoria_collar_v6_20261203';O=BASE/'viktoria_collar_v7b_20261203'
assert not O.exists(),'Candidate path must be fresh';O.mkdir()
for lod in [0,1,2]:
 for ext in ['blend','glb']:shutil.copy2(OLD/f'Viktoria_LOD{lod}_Idle.{ext}',O/f'Viktoria_LOD{lod}_Idle.{ext}')
bpy.ops.wm.open_mainfile(filepath=str(BASE/'viktoria_idle49_v1_20261203/Viktoria_LOD1_Idle.blend'));original=[v.co.copy() for v in bpy.data.objects['Jacket_Body'].data.vertices]
def smooth(a,b,x):
 t=max(0,min(1,(x-a)/(b-a)));return t*t*(3-2*t)
bpy.ops.wm.open_mainfile(filepath=str(OLD/'Viktoria_LOD1_Idle.blend'));rig=bpy.data.objects['Armature'];o=bpy.data.objects['Jacket_Body'];before=hashlib.sha256(b''.join(struct.pack('3f',*v.co) for v in o.data.vertices)).hexdigest();changed=[]
for v in o.data.vertices:
 if (v.co-original[v.index]).length<1e-8:continue
 oldgate=smooth(.055,.105,abs(original[v.index].x));newgate=smooth(.055,.105,abs(v.co.x))
 if oldgate<1e-8 or newgate>=oldgate:continue
 ratio=newgate/oldgate;old={o.vertex_groups[g.group].name:g.weight for g in v.groups if g.weight>1e-8};new=dict(old)
 for name in ['LeftUpperArm','LeftLowerArm','RightUpperArm','RightLowerArm']:
  w=new.get(name,0);new[name]=w*ratio;new['Chest']=new.get('Chest',0)+w*(1-ratio)
 new={n:w for n,w in new.items() if w>1e-8};total=sum(new.values());new={n:w/total for n,w in new.items()}
 if max(abs(new.get(n,0)-old.get(n,0)) for n in old.keys()|new.keys())<1e-8:continue
 for group in list(v.groups):o.vertex_groups[group.group].remove([v.index])
 for name,w in new.items():o.vertex_groups[name].add([v.index],w,'REPLACE')
 changed.append({'vertex':v.index,'position':list(v.co),'old':old,'new':new,'oldArmGate':oldgate,'newArmGate':newgate})
assert before==hashlib.sha256(b''.join(struct.pack('3f',*v.co) for v in o.data.vertices)).hexdigest()
bpy.context.scene.frame_set(1);bpy.context.preferences.filepaths.save_version=0;bpy.ops.wm.save_as_mainfile(filepath=str(O/'Viktoria_LOD1_Idle.blend'))
from io_scene_gltf2.blender.exp.primitive_extract import PrimitiveCreator
fn=PrimitiveCreator._PrimitiveCreator__get_bone_data;assert .0001 in fn.__code__.co_consts
fn.__code__=fn.__code__.replace(co_consts=tuple(1e-8 if isinstance(c,float) and c==.0001 else c for c in fn.__code__.co_consts))
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True)
for m in bpy.context.scene.objects:
 if m.type=='MESH' and m.parent==rig and not m.name.startswith('REFERENCE'):m.select_set(True)
bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.gltf(filepath=str(O/'Viktoria_LOD1_Idle.glb'),export_format='GLB',use_selection=True,export_skins=True,export_animations=True,export_animation_mode='ACTIVE_ACTIONS',export_nla_strips_merged_animation_name='Idle',export_force_sampling=True,export_frame_range=True,export_frame_step=1)
report={'status':'ANATOMICAL_NECK_ARM_GATE_CANDIDATE_CHECKS_PENDING','cause':'Tucked neckline retained shoulder influence at old wider coordinates; its upper-arm gradient inverted one small LOD1 triangle during arm lift. Nearest LOD0 field transfer did not fix the spacing error.','method':'Re-evaluate the exact original smooth(.055,.105,abs(x)) cloth arm gate at new neckline coordinates, fold removed arm influence into Chest. Geometry and neck weights unchanged.','restGeometryUnchanged':True,'changedVertices':changed,'lod0AndLod2ByteIdenticalToV6':all((OLD/f'Viktoria_LOD{l}_Idle.{e}').read_bytes()==(O/f'Viktoria_LOD{l}_Idle.{e}').read_bytes() for l in [0,2] for e in ['blend','glb'])}
(O/'lod1_neck_weight_refinement.json').write_text(json.dumps(report,indent=2));print('LOD1_ANATOMICAL_GATE',len(changed),report['lod0AndLod2ByteIdenticalToV6'])
