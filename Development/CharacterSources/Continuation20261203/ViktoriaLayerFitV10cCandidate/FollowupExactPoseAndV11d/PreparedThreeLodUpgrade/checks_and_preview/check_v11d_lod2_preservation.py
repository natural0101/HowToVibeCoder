from pathlib import Path
import bpy,json,hashlib,bmesh
s=Path(__file__).parent;base=s.parents[1]/'models/candidates';src=base/'viktoria_layer_fit_v10c_lods_20261203';out=base/'viktoria_inner_shirt_fit_v11d_lods_20261203';snapshots=[]
for folder in [src,out]:
 bpy.ops.wm.open_mainfile(filepath=str(folder/'Viktoria_LOD2_Idle.blend'));rig=bpy.data.objects['Armature'];data={}
 for o in bpy.context.scene.objects:
  if o.type!='MESH' or o.parent!=rig or o.name.startswith('REFERENCE'):continue
  bm=bmesh.new();bm.from_mesh(o.data);topo={'vertices':len(bm.verts),'faces':len(bm.faces),'boundaryEdges':sum(e.is_boundary for e in bm.edges),'nonManifoldEdges':sum(not e.is_manifold for e in bm.edges)};bm.free()
  data[o.name]={'positions':[tuple(v.co) for v in o.data.vertices],'faces':[tuple(p.vertices) for p in o.data.polygons],'weights':[[(o.vertex_groups[g.group].name,g.weight) for g in v.groups] for v in o.data.vertices],'normals':[tuple(n.vector) for n in o.data.corner_normals],'materials':[m.name for m in o.data.materials],'topology':topo}
 snapshots.append(data)
old,new=snapshots;rows=[]
for name in old:
 equal={k:old[name][k]==new[name][k] for k in old[name]};assert equal['faces'] and equal['weights'] and equal['materials'] and equal['topology'],(name,equal)
 if name!='Shirt_Body':assert equal['positions'],name
 if name not in ['Jacket_Sleeve_L','Jacket_Sleeve_R','Shirt_Body']:assert all(equal.values()),name
 rows.append({'module':name,'equal':equal})
shirtold=old['Shirt_Body']['positions'];shirtnew=new['Shirt_Body']['positions'];assert all(a==b for a,b in zip(shirtold,shirtnew) if abs(a[0])<=.04 or a[2]<=1.425)
report={'status':'V11D_SOURCE_PRESERVATION_PASS','all29SourceWeightsFacesMaterialsAndTopologyExactToV10c':True,'unchanged26ModulesExact':True,'shirtCentralFrontAndLowerBodyGeometryExact':True,'shirtTopology':new['Shirt_Body']['topology'],'rows':rows};(out/'lod2_source_preservation_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps({k:v for k,v in report.items() if k!='rows'}))
