"""CPU source checks only. Visual gate stays with root."""
from pathlib import Path
import bpy,json,math,bmesh
O=Path(__file__).parent.parent/'models/candidates/viktoria_tailored_modular_v5_20261203'
bpy.ops.wm.open_mainfile(filepath=str(O/'Viktoria_Tailored_Modular_v5.blend'))
rig=bpy.data.objects['Armature'];meshes=[o for o in bpy.context.scene.objects if o.type=='MESH' and o.parent==rig and not o.name.startswith('REFERENCE')]
report={'status':'CPU_SOURCE_CHECKS_ONLY_ROOT_VISUAL_REQUIRED','modules':[],'sharedJacketSeamVertices':0,'seamWeightMismatches':0,'invalidWeights':0,'nonfinitePositions':0,'zeroAreaFaces':0,'internalNonmanifoldEdges':0}
shared={}
for o in meshes:
 bm=bmesh.new();bm.from_mesh(o.data)
 entry={'name':o.name,'vertices':len(o.data.vertices),'zeroAreaFaces':sum(f.calc_area()<1e-14 for f in bm.faces),'internalNonmanifoldEdges':sum(len(e.link_faces)>2 for e in bm.edges),'boundaryEdges':sum(e.is_boundary for e in bm.edges)}
 for key in ['zeroAreaFaces','internalNonmanifoldEdges']:report[key]+=entry[key]
 bm.free()
 for v in o.data.vertices:
  if not all(math.isfinite(x) for x in v.co):report['nonfinitePositions']+=1
  w={o.vertex_groups[g.group].name:g.weight for g in v.groups if g.weight>1e-6}
  if abs(sum(w.values())-1)>1e-4 or len(w)>4:report['invalidWeights']+=1
  if o.name in ['Jacket_Body','Jacket_Sleeve_L','Jacket_Sleeve_R']:
   key=tuple(round(x,7) for x in v.co)
   if key in shared and shared[key][0]!=o.name:
    report['sharedJacketSeamVertices']+=1
    if shared[key][1]!=w:report['seamWeightMismatches']+=1
   shared[key]=(o.name,w)
 report['modules'].append(entry)
report['headHashUnchanged']=json.loads((O/'source_manifest.json').read_text())['faceAndTorsoRestGeometryUnchanged']
from mathutils import Vector
from mathutils.bvhtree import BVHTree
def bvh(o):return BVHTree.FromPolygons([v.co.copy() for v in o.data.vertices],[tuple(p.vertices) for p in o.data.polygons])
ht=bvh(next(o for o in meshes if o.name.startswith('viktoria_HeadSkin')));st=[bvh(bpy.data.objects[n]) for n in ['Shirt_Body','Shirt_CollarStand']]
clear=[]
for z in [1.456,1.460,1.465,1.470,1.475,1.480,1.485,1.490]:
 for x in [-.04,-.02,0,.02,.04]:
  hp=ht.ray_cast(Vector((x,-.4,z)),Vector((0,1,0)))[0];sp=[t.ray_cast(Vector((x,-.4,z)),Vector((0,1,0)))[0] for t in st];sp=[p for p in sp if p is not None]
  if hp is not None:
   if not sp:raise RuntimeError(('Shirt missing in skin test',x,z))
   clear.append((hp.y-min(p.y for p in sp))*1000)
report['neckSkinTests']=len(clear);report['minimumShirtAheadOfSkinMm']=round(min(clear),4);report['neckSkinPenetrations']=sum(v<0 for v in clear)
report['jacketCollarPresent']='Jacket_Collar' in bpy.data.objects
(O/'source_checks.json').write_text(json.dumps(report,indent=2));print(json.dumps({k:v for k,v in report.items() if k!='modules'}))



