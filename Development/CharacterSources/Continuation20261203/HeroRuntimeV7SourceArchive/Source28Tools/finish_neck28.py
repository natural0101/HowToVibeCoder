"""CPU source28: broad lateral normal-height taper only. No render/Assets changes."""
from pathlib import Path
import bpy,json,hashlib,struct,collections,shutil,ast,numpy as np
O=Path(__file__).parent;src=O/'candidate_neck27';dest=O/'candidate_neck28';dest.mkdir(exist_ok=True)
source=src/'Hero_Garment27_Neutral.blend';out=dest/'Hero_Garment28_Neutral.blend';assert not out.exists()
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
assert sha(source)=='b646a4d8c92ad70513eb05ff2fdfd9a71f0f5370e27fae9a8ced4beb30700b2d'
c=json.loads((src/'normal_field_coefficients.json').read_text());zs=np.array(c['z']);coefs=np.array(c['coefficients']);slopes=np.array(c['heightSlopes']);center=np.array([0.,.021])
t=ast.parse((O/'finish_neck27.py').read_text());exec(compile(ast.Module(body=[n for n in t.body if isinstance(n,ast.FunctionDef) and n.name in ('basis','deriv','field','signature')],type_ignores=[]),'source27-functions','exec'))
t=ast.parse((O.parent/'hero_v6_side_diagnosis/evaluate_proposed_field.py').read_text());exec(compile(ast.Module(body=[n for n in t.body if isinstance(n,ast.FunctionDef) and n.name in ('smooth','proposal')],type_ignores=[]),'approved-broad-proposal','exec'))
bpy.ops.wm.open_mainfile(filepath=str(source));head=bpy.data.objects['MODULE_Head'];me=head.data;me.calc_loop_triangles()
mods=[o for o in bpy.data.objects if o.type=='MESH' and o.name.startswith('MODULE_')];before={o.name:signature(o,o!=head) for o in mods};assert len(mods)==33
rig=bpy.data.objects['Armature'];bones={b.name:([list(r) for r in b.matrix_local],b.parent.name if b.parent else None) for b in rig.data.bones};assert len(bones)==49
textures={im.name:hashlib.sha256(bytes(im.packed_file.data)).hexdigest() for im in bpy.data.images if im.packed_file}
materials=[m.name for m in me.materials];geometry=np.array([v.co[:] for v in me.vertices]);old_normals=np.array([n.vector[:] for n in me.corner_normals]);old_encoded=[tuple(v.value) for v in me.attributes['custom_normal'].data];old_sharp=[e.use_edge_sharp for e in me.edges]
ni=next(i for i,m in enumerate(me.materials) if m.name.startswith('Mat_Hero_Skin_Neck'));si=next(i for i,m in enumerate(me.materials) if m.name.startswith('Mat_Hero_Skin_Seam'))
result=old_normals.copy();changed=np.zeros(len(me.loops),dtype=bool)
for p in me.polygons:
 if p.material_index not in (si,ni):continue
 for li in p.loop_indices:
  vi=me.loops[li].vertex_index;point=geometry[vi];z=point[2];theta=np.arctan2(point[0],point[1]-.021)
  if z<=1.455 or z>=1.515 or abs(np.sin(theta))<=.35:continue
  result[li]=proposal(point[None],old_normals[li][None])[0];changed[li]=True
assert changed.any()
me.normals_split_custom_set(result.tolist());assert old_sharp==[e.use_edge_sharp for e in me.edges],'Unexpected normal fan/sharp flag change'
encoded=me.attributes['custom_normal'].data
for li in np.where(~changed)[0]:encoded[int(li)].value=old_encoded[int(li)]
me.update();actual=np.array([n.vector[:] for n in me.corner_normals]);error=float(np.linalg.norm(actual[changed]-result[changed],axis=1).max());assert error<.001,error
assert np.array_equal(old_normals[~changed],actual[~changed]),'Untouched decoded normal changed'
assert all(signature(o,o!=head)==before[o.name] for o in mods)
assert materials==[m.name for m in me.materials]
assert textures=={im.name:hashlib.sha256(bytes(im.packed_file.data)).hexdigest() for im in bpy.data.images if im.packed_file}
assert bones=={b.name:([list(r) for r in b.matrix_local],b.parent.name if b.parent else None) for b in rig.data.bones}
lengths=np.linalg.norm(actual,axis=1);assert lengths.min()>.99999 and lengths.max()<1.00001
seam=collections.defaultdict(list)
for p in me.polygons:
 if p.material_index not in (si,ni):continue
 for li in p.loop_indices:seam[me.loops[li].vertex_index].append((p.material_index,actual[li]))
shared=[r for r in seam.values() if len(set(i for i,n in r))>1];seamdot=min(float(a@b) for row in shared for _,a in row for _,b in row);assert len(shared)==220 and seamdot>.999999
# Boundary weights converge continuously to the exact original field.
angles=np.linspace(0,2*np.pi,720,endpoint=False);boundaries=[]
for boundary in (1.455,1.515):
 p=np.column_stack([.05*np.sin(angles),.021+.05*np.cos(angles),np.full(len(angles),boundary)]);near=p.copy();near[:,2]+=1e-6 if boundary==1.455 else -1e-6
 n=proposal(near);base=field(near);change=float(np.linalg.norm(n-base,axis=1).max());assert change<1e-6
 boundaries.append({'height':boundary,'oneMicrometerInsidePatchMaxDeltaVector':change})
bpy.ops.wm.save_as_mainfile(filepath=str(out));manifest=json.loads((src/'manifest.json').read_text());manifest.update(sourceFile=out.name,sourceSha256=sha(out),status='LATERAL_NORMAL_FIELD28_CPU_PASS_ROOT_PIXELS_PENDING',baseEvidenceNote='Source27 geometry/UV/skin/materials unchanged. Only lateral lower neck/head normals changed by broad height taper; root pixels and imported acceptance pending.');(dest/'manifest.json').write_text(json.dumps(manifest,indent=2));shutil.copy2(src/'bone_basis.json',dest/'bone_basis.json');shutil.copy2(src/'normal_field_coefficients.json',dest/'base27_normal_field_coefficients.json')
report={'status':'LATERAL_NORMAL_FIELD28_CPU_PASS_ROOT_PIXELS_PENDING','sourceSHA':sha(source),'candidateSHA':sha(out),'changedCornerNormals':int(changed.sum()),'patchHeightRange':[1.455,1.515],'fullHeightWeightRange':[1.466,1.495],'angularAbsSinZeroFull':[.35,.65],'decodedDesiredFieldMaxVectorError':error,'unmodifiedCornerEncodedAndDecodedExact':True,'allSharpFlagsExact':True,'other32ModulesExact':True,'geometryTopologyUVWeightsMaterialsTexturesExact':True,'bones49RestHierarchyExact':True,'seamSharedVertices':len(shared),'seamMinimumNormalDot':seamdot,'fadeBoundaryChecks':boundaries,'assetsWritten':False,'rendered':False,'method':'Exact approved broad lateral taper from evaluate_proposed_field.py; linear endpoint unit-normal field in height, smooth angular and height fades'}
(dest/'normal_field_audit.json').write_text(json.dumps(report,indent=2));print(json.dumps(report,indent=2))
