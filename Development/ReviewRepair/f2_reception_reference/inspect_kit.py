"""CPU export topology, metric bounds and physical support verification."""
from pathlib import Path
import bpy,bmesh,json,struct
from mathutils import Vector
from mathutils.bvhtree import BVHTree
S=Path(__file__).parent;rows=[]
for path in sorted((S/'assets').glob('*.glb')):
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(path));meshes=[o for o in bpy.data.objects if o.type=='MESH'];assert len(meshes)==1,(path.name,len(meshes));o=meshes[0]
 bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=.0000001);non=sum(not e.is_manifold for e in bm.edges);bm.free()
 # glTF splits UV/normal seams, so manifold check is after welding exact seam duplicates.
 vs=[o.matrix_world@v.co for v in o.data.vertices];tree=BVHTree.FromPolygons(vs,[tuple(f.vertices) for f in o.data.polygons]);bounds=[[min(v[i] for v in vs) for i in range(3)],[max(v[i] for v in vs) for i in range(3)]]
 row={'asset':path.name,'meshCount':1,'nonManifoldAfterSeamWeld':non,'boundsBlender':bounds};assert non==0,(path.name,non)
 if 'counter' in path.name:
  tests=[]
  for name,wx,wz in [('LunTerminal',-13.25,9.82),('ExistingFolders',-12.72,9.58),('ExistingDeskLamp',-11.25,9.85),('AlisaNamePlate',-12,9.53)]:
   lx=-(wx+12);lz=-(wz-10);origin=Vector((-lx,-lz,1.3));hit=tree.ray_cast(origin,Vector((0,0,-1)),1.0);height=hit[0].z if hit[0] is not None else None;tests.append({'name':name,'supportHeight':height})
  row['retainedPropSupports']=tests
  assert all(t['supportHeight'] and abs(t['supportHeight']-1.095)<.003 for t in tests),tests
 rows.append(row)
(S/'export_inspection.json').write_text(json.dumps(rows,indent=2));print('INSPECTED',json.dumps(rows))
