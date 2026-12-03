from pathlib import Path
import bpy,bmesh,json,math
s=Path(__file__).parent;o=s.parents[1]/'models/candidates/viktoria_layer_fit_v10c_20261203'
bpy.ops.wm.open_mainfile(filepath=str(o/'Viktoria_LOD0_Idle.blend'))
rows=[]
for name in ['Jacket_Collar','Shirt_Cuff_L','Shirt_Cuff_R']:
 obj=bpy.data.objects[name];bm=bmesh.new();bm.from_mesh(obj.data)
 invalid=sum(not (1<=sum(g.weight>1e-8 for g in v.groups)<=4) or abs(sum(g.weight for g in v.groups)-1)>1e-5 for v in obj.data.vertices)
 row={'name':name,'vertices':len(bm.verts),'faces':len(bm.faces),'nonManifoldEdges':sum(not e.is_manifold for e in bm.edges),'looseVertices':sum(not v.link_faces for v in bm.verts),'invalidSkinVertices':invalid,'nonFiniteVertices':sum(not all(math.isfinite(x) for x in v.co) for v in bm.verts)}
 bm.free();rows.append(row)
 assert all(row[k]==0 for k in ['nonManifoldEdges','looseVertices','invalidSkinVertices','nonFiniteVertices']),row
report={'status':'CLOSED_MANIFOLD_CLOTH_SHELLS_AND_SKIN_PASS','rows':rows}
(o/'shell_integrity_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps(report))
