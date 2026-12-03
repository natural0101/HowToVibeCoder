from pathlib import Path
import bpy,bmesh,json
from mathutils import Vector
from mathutils.bvhtree import BVHTree
S=Path(__file__).parent;O=S/'chair_cad_candidate'
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(O/'f2_taxelle_boucle_chair_CAD.glb'));meshes=[o for o in bpy.data.objects if o.type=='MESH'];assert len(meshes)==1;o=meshes[0]
bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=.0000001);non=sum(not e.is_manifold for e in bm.edges);bm.free();assert non==0,non
vs=[o.matrix_world@v.co for v in o.data.vertices];tree=BVHTree.FromPolygons(vs,[tuple(f.vertices) for f in o.data.polygons]);holes=[]
for x in [-.15,0,.15]:
 hit=tree.ray_cast(Vector((x,-1,.60)),Vector((0,1,0)),2);holes.append(hit[0] is None)
assert all(holes),'Required real arch opening is occluded'
assert tree.ray_cast(Vector((0,-1,.77)),Vector((0,1,0)),2)[0] is not None,'Upper padded back missing'
assert abs(min(v.z for v in vs))<.00001,'Chair not on floor'
report={'meshCount':1,'nonManifoldAfterSeamWeld':non,'clearOpeningAt600mmAcross300mm':all(holes),'groundY':min(v.z for v in vs),'status':'CPU_CONTRACT_PASS_VISUAL_REVIEW_PENDING'};(O/'export_inspection.json').write_text(json.dumps(report,indent=2));print('CHAIR_INSPECTION',json.dumps(report))
# Two convenient review cameras, only scene metadata; no render call.
bpy.ops.wm.open_mainfile(filepath=str(O/'f2_taxelle_boucle_chair_CAD.blend'));specs=[('ChairFront',(0,-2.1,1.02)),('ChairThreeQuarter',(1.3,-1.7,1.0)),('ChairSide',(2.1,0,1.0))]
for name,p in specs:
 cam=bpy.data.cameras.new(name);ob=bpy.data.objects.new(name,cam);bpy.context.scene.collection.objects.link(ob);ob.location=Vector(p);ob.rotation_euler=(Vector((0,.02,.44))-ob.location).to_track_quat('-Z','Y').to_euler();cam.type='ORTHO';cam.ortho_scale=1.15
bpy.context.scene.camera=bpy.data.objects['ChairThreeQuarter'];bpy.ops.wm.save_as_mainfile(filepath=str(O/'f2_taxelle_boucle_chair_CAD.blend'))
