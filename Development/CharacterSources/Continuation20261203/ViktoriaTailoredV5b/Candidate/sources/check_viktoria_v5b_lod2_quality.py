from pathlib import Path
import bpy,bmesh,json,math
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
S=Path(__file__).parent;BASE=S.parent/'models/candidates';SOURCE=BASE/'viktoria_tailored_modular_v5_20261203';O=BASE/'viktoria_optimized_v5b_20261203'
bpy.ops.wm.open_mainfile(filepath=str(SOURCE/'Viktoria_Tailored_Modular_v5.blend'));rig=bpy.data.objects['Armature'];objects=[o for o in bpy.context.scene.objects if o.type=='MESH' and o.parent==rig and not o.name.startswith('REFERENCE')]
def key(name):return 'jacket' if name in ['Jacket_Body','Jacket_Sleeve_L','Jacket_Sleeve_R'] else 'shirt' if name in ['Shirt_Body','Shirt_CollarStand'] else name
groups={};sourceUV={}
for o in objects:
 k=key(o.name);points,faces=groups.setdefault(k,([],[]));offset=len(points);points.extend([v.co.copy() for v in o.data.vertices]);o.data.calc_loop_triangles();faces.extend([tuple(i+offset for i in t.vertices) for t in o.data.loop_triangles]);sourceUV[o.name]=[uv.name for uv in o.data.uv_layers]
trees={k:BVHTree.FromPolygons(p,f,all_triangles=True) for k,(p,f) in groups.items()}
bpy.ops.wm.open_mainfile(filepath=str(O/'Viktoria_LOD2.blend'));rig=bpy.data.objects['Armature'];rows=[];shared={};seams=0;badseams=0
for o in [o for o in bpy.context.scene.objects if o.type=='MESH' and o.parent==rig and not o.name.startswith('REFERENCE')]:
 bm=bmesh.new();bm.from_mesh(o.data);zero=sum(f.calc_area()<1e-14 for f in bm.faces);nonman=sum(len(e.link_faces)>2 for e in bm.edges);bm.free();errors=np.array([trees[key(o.name)].find_nearest(v.co)[3] for v in o.data.vertices]);invalid=0
 for v in o.data.vertices:
  w={o.vertex_groups[g.group].name:g.weight for g in v.groups if g.weight>1e-7}
  if abs(sum(w.values())-1)>1e-4 or len(w)>4:invalid+=1
  if key(o.name) in ['jacket','shirt']:
   k=(key(o.name),tuple(round(x,7) for x in v.co))
   if k in shared and shared[k][0]!=o.name:
    seams+=1
    if shared[k][1]!=w:badseams+=1
   shared[k]=(o.name,w)
 uv=[u.name for u in o.data.uv_layers];assert uv==sourceUV[o.name],(o.name,uv,sourceUV[o.name])
 rows.append({'name':o.name,'vertices':len(o.data.vertices),'triangles':sum(len(f.vertices)-2 for f in o.data.polygons),'zeroArea':zero,'internalNonmanifold':nonman,'invalidWeights':invalid,'uvLayersPreserved':uv,'sourceMaxErrorMm':float(errors.max()*1000),'sourceP95ErrorMm':float(np.quantile(errors,.95)*1000),'sourceRmsErrorMm':float(np.sqrt(np.mean(errors**2))*1000)})
report={'status':'CPU_LOD2_CHECKED_FRESH_VISUAL_REQUIRED','rigBones':len(rig.data.bones),'modules':rows,'totalTriangles':sum(r['triangles'] for r in rows),'sharedSeamVertices':seams,'seamWeightMismatches':badseams,'structuralPass':badseams==0 and all(r['zeroArea']==r['internalNonmanifold']==r['invalidWeights']==0 for r in rows)}
(O/'lod2_quality.json').write_text(json.dumps(report,indent=2));print(json.dumps({k:v for k,v in report.items() if k!='modules'}));print(json.dumps([{'name':r['name'],'maxMm':r['sourceMaxErrorMm'],'p95Mm':r['sourceP95ErrorMm']} for r in rows]));assert report['structuralPass']


