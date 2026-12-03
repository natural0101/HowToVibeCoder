import bpy,bmesh,json,struct,math,hashlib
from pathlib import Path
from mathutils import Vector
S=Path(__file__).parent
p=S/'prop_coffee_machine.glb'
data=p.read_bytes();length=struct.unpack_from('<I',data,12)[0];g=json.loads(data[20:20+length])
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(p))
objects=[o for o in bpy.data.objects if o.type=='MESH']
pts=[o.matrix_world@v.co for o in objects for v in o.data.vertices]
report={'sha256':hashlib.sha256(data).hexdigest(),'bytes':len(data),'meshes':len(objects),'triangles':sum(len(f.vertices)-2 for o in objects for f in o.data.polygons),'materialPrimitives':sum(len(m['primitives']) for m in g['meshes']),'materials':len(g.get('materials',[])),'embeddedImages':len(g.get('images',[])),'externalUris':[x['uri'] for key in ['buffers','images'] for x in g.get(key,[]) if 'uri' in x],'doubleSidedMaterials':[m.get('name') for m in g.get('materials',[]) if m.get('doubleSided',False)],'alphaMaterials':[m.get('name') for m in g.get('materials',[]) if m.get('alphaMode','OPAQUE')!='OPAQUE'],'boundsBlenderZUp':[[min(p[k] for p in pts) for k in range(3)],[max(p[k] for p in pts) for k in range(3)]],'finite':all(math.isfinite(c) for p in pts for c in p),'topology':[]}
for o in objects:
 bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=0.000001)
 bad=[e for e in bm.edges if not e.is_manifold]
 report['topology'].append({'mesh':o.name,'verticesAfterSeamWeld':len(bm.verts),'boundaryEdges':sum(e.is_boundary for e in bm.edges),'nonManifoldEdges':len(bad),'wireEdges':sum(e.is_wire for e in bm.edges),'badEdgeMaterials':sorted(set(o.data.materials[f.material_index].name for e in bad for f in e.link_faces))})
 bm.free()
report['passStructure']=report['finite'] and not report['externalUris'] and not report['doubleSidedMaterials'] and abs(report['boundsBlenderZUp'][0][2])<0.00001
(S/'audit_export.json').write_text(json.dumps(report,indent=2))
print(json.dumps(report,indent=2))
assert report['passStructure']
