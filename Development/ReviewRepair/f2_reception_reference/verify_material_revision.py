from pathlib import Path
import bpy,bmesh,json,hashlib,struct
S=Path(__file__).parent;O=S/'chair_cad_candidate'
def fingerprint(path):
 bpy.ops.wm.open_mainfile(filepath=str(path));return {o.name:hashlib.sha256(b''.join(struct.pack('<3f',*v.co) for v in o.data.vertices)).hexdigest() for o in bpy.data.objects if o.type=='MESH'}
old=fingerprint(O/'f2_taxelle_boucle_chair_CAD.blend1');new=fingerprint(O/'f2_taxelle_boucle_chair_CAD.blend');assert old==new,'Chair geometry changed'
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(S/'assets/f2_taxelle_felt_arch.glb'));o=next(o for o in bpy.data.objects if o.type=='MESH');bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=.0000001);non=sum(not e.is_manifold for e in bm.edges);assert non==0
remaining=set(bm.verts);count=0
while remaining:
 count+=1;todo=[remaining.pop()]
 while todo:
  v=todo.pop()
  for edge in v.link_edges:
   other=edge.other_vert(v)
   if other in remaining:remaining.remove(other);todo.append(other)
assert count==1,count
bm.free();report={'chairRestGeometryUnchanged':True,'chairParts':len(new),'archConnectedClosedComponents':count,'archNonManifoldAfterSeamWeld':non,'scope':['assets/f2_taxelle_felt_arch.glb','chair_cad_candidate/f2_taxelle_boucle_chair_CAD.glb'],'status':'CPU_PASS_ROOT_LIVE_REVIEW_REQUIRED'};(S/'material_revision_verification.json').write_text(json.dumps(report,indent=2));print(json.dumps(report))
