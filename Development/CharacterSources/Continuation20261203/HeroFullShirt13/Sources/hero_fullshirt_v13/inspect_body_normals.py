from pathlib import Path
import bpy,json,collections
O=Path(__file__).parent;bpy.ops.wm.open_mainfile(filepath=str(O/'Hero_PhysicalCollar_Preview.blend'));ob=bpy.data.objects['MODULE_ShirtBody_Sewn'];ev=ob.evaluated_get(bpy.context.evaluated_depsgraph_get());me=ev.to_mesh();rows=[]
for p in me.polygons:
    dots=[me.corner_normals[i].vector.dot(p.normal) for i in p.loop_indices]
    if min(dots)<0:rows.append({'face':p.index,'center':list(p.center),'restCenter':list(ob.data.polygons[p.index].center),'cornerDots':dots,'area':p.area})
print(json.dumps(rows));(O/'body_fold_normals.json').write_text(json.dumps(rows,indent=2));ev.to_mesh_clear()
