from pathlib import Path
import bpy,json,collections,math,hashlib
O=Path(__file__).parent;bpy.ops.wm.open_mainfile(filepath=str(O/'Hero_PhysicalCollar_Preview.blend'));deps=bpy.context.evaluated_depsgraph_get();rows=[]
for name in ['MODULE_ShirtBody_Sewn','MODULE_ShirtCollar_Fabric']:
    ob=bpy.data.objects[name];me=ob.data;edges=collections.defaultdict(list);dots=[]
    for p in me.polygons:
        for i,a in enumerate(p.vertices):
            b=p.vertices[(i+1)%len(p.vertices)];edges[tuple(sorted((a,b)))].append((a,b))
        dots.extend(me.corner_normals[i].vector.dot(p.normal) for i in p.loop_indices)
    ev=ob.evaluated_get(deps);posed=ev.to_mesh();posed_dots=[posed.corner_normals[i].vector.dot(p.normal) for p in posed.polygons for i in p.loop_indices]
    r={'module':name,'vertices':len(me.vertices),'faces':len(me.polygons),'boundaryEdges':sum(len(v)==1 for v in edges.values()),'nonmanifoldEdges':sum(len(v)>2 for v in edges.values()),'windingConflicts':sum(len(v)==2 and v[0]==v[1] for v in edges.values()),'degenerateRest':sum(p.area<1e-14 for p in me.polygons),'degeneratePosed':sum(p.area<1e-14 for p in posed.polygons),'negativeCornerNormalsRest':sum(v<0 for v in dots),'negativeCornerNormalsPosed':sum(v<0 for v in posed_dots),'minimumCornerDotFace':min(dots),'finite':all(math.isfinite(c) for v in posed.vertices for c in v.co),'weightMaxError':max(abs(sum(g.weight for g in v.groups)-1) for v in me.vertices),'backfaceCulling':all(m.use_backface_culling for m in me.materials)}
    ev.to_mesh_clear();rows.append(r)
r={'scope':'Physical collar correction; body positions/weights/shading are inherited V12. Existing body normal/deformation warnings are recorded, not accepted.','modules':rows,'blendSHA256':hashlib.sha256((O/'Hero_PhysicalCollar_Preview.blend').read_bytes()).hexdigest()};(O/'cpu_check.json').write_text(json.dumps(r,indent=2));print(json.dumps(r))
assert rows[1]['boundaryEdges']==0
assert all(x['nonmanifoldEdges']==x['windingConflicts']==x['degenerateRest']==x['degeneratePosed']==0 for x in rows)
assert rows[1]['negativeCornerNormalsRest']==rows[1]['negativeCornerNormalsPosed']==0
assert all(x['finite'] and x['weightMaxError']<1e-5 and x['backfaceCulling'] for x in rows)
