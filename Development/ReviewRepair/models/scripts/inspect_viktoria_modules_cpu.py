import bpy,json,bmesh
from pathlib import Path
root=Path(__file__).parents[1];base=root/'candidates/viktoria_modular_cpu_20261203'
bpy.ops.wm.open_mainfile(filepath=str(base/'portrait_candidate.blend'))
report=[]
for o in bpy.context.scene.objects:
    if o.type!='MESH':continue
    coords=[o.matrix_world@v.co for v in o.data.vertices]
    row={'name':o.name,'vertices':len(coords),'bounds':[[min(p[k] for p in coords),max(p[k] for p in coords)] for k in range(3)],'materials':[m.name for m in o.data.materials]}
    if o.name.startswith('viktoria_HeadSkin'):
        bm=bmesh.new();bm.from_mesh(o.data)
        eye_boundary=[v.co.copy() for v in bm.verts if v.is_boundary and .025<v.co.x<.14 and .07<v.co.z<.18 and v.co.y<-.27]
        row['eye_boundary_count']=len(eye_boundary)
        row['eye_boundary_points']=[list(p) for p in eye_boundary[::max(1,len(eye_boundary)//24)]]
        bm.free()
        row['ear_sections']=[]
        for z in [-.10,-.05,0,.05,.10,.15,.20]:
            pts=[p for p in coords if abs(p.z-z)<.015 and p.x>.17]
            if pts:row['ear_sections'].append({'z':z,'bounds':[[min(p[k] for p in pts),max(p[k] for p in pts)] for k in range(3)]})
    report.append(row)
(base/'module_geometry_inspection.json').write_text(json.dumps(report,indent=2));print(json.dumps(report))
